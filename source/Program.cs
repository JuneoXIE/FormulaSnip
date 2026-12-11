using System.Diagnostics;
using System.Drawing.Imaging;
using System.Text.Json;
namespace FormulaSnip;
internal sealed record Recognition(string? Latex,string? Error,long ElapsedMs);
internal static class Program {
 [STAThread]static int Main(string[] args){
  if(args.Length==2&&args[0]=="--worker")return Worker(args[1]);
  using var mutex=new Mutex(true,"Local\\FormulaSnip-11DA6A4D",out bool first);if(!first)return 0;
  Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new Tray());return 0;
 }
 static int Worker(string job){
  if(!Directory.Exists(job)||!Jobs.Valid(job)||!File.Exists(Path.Combine(job,"input.png")))return 2;
  var watch=Stopwatch.StartNew();try{try{Process.GetCurrentProcess().PriorityClass=ProcessPriorityClass.BelowNormal;}catch{}string assets=AssetBundle.Extract(job);string latex=FormulaOcr.Recognize(assets,Path.Combine(job,"input.png"));File.WriteAllText(Path.Combine(job,"result.json"),JsonSerializer.Serialize(new Recognition(latex,null,watch.ElapsedMilliseconds)));return 0;}
  catch(Exception e){try{File.WriteAllText(Path.Combine(job,"result.json"),JsonSerializer.Serialize(new Recognition(null,e.Message,watch.ElapsedMilliseconds)));}catch{}return 2;}
 }
}
internal sealed class Tray:ApplicationContext {
 readonly NotifyIcon icon;readonly Hotkey hotkey=new();Settings settings=Settings.Load();SettingsWindow? editor;ResultWindow? result;CancellationTokenSource? running;Task? current;bool selecting,closing;
 internal Tray(){var menu=new ContextMenuStrip();menu.Items.Add("设置",null,(_,_)=>OpenSettings());menu.Items.Add("退出",null,async(_,_)=>await Shutdown());icon=new NotifyIcon{Icon=Ui.Icon(),Text="公式截图 · "+Shortcut.Text(settings.Modifiers,settings.Key),Visible=true,ContextMenuStrip=menu};icon.MouseClick+=(_,e)=>{if(e.Button==MouseButtons.Left)menu.Show(Cursor.Position);};hotkey.Trigger+=()=>{if(closing||selecting)return;if(running!=null){running.Cancel();return;}current=CaptureAndRecognize();};try{hotkey.Apply(settings.Modifiers,settings.Key,()=>{});}catch(Exception e){MessageBox.Show(e.Message+"\r\n请点击托盘图标进入设置修改。","公式截图",MessageBoxButtons.OK,MessageBoxIcon.Warning);}}
 void OpenSettings(){if(editor is{IsDisposed:false}){editor.Activate();return;}editor=new SettingsWindow(settings,hotkey,next=>{hotkey.Apply(next.Modifiers,next.Key,next.Save);settings=next;icon.Text="公式截图 · "+Shortcut.Text(next.Modifiers,next.Key);});editor.Show();}
 ResultWindow Box(Point point){if(result==null||result.IsDisposed){result=new ResultWindow();result.FormClosed+=(_,_)=>running?.Cancel();result.Place(point);}return result;}
 async Task CaptureAndRecognize(){
  if(running!=null){running.Cancel();return;}selecting=true;Point point=Cursor.Position;Bitmap? crop=null;
  try{if(result is{IsDisposed:false})result.Hide();await Task.Delay(100);if(closing)return;crop=CaptureOverlay.Take();if(crop==null){if(result is{IsDisposed:false})result.Show();return;}}
  catch(Exception e){if(!closing)Box(point).Display(e.Message,"截图失败",true);return;}
  finally{selecting=false;}
  if(closing){crop?.Dispose();return;}
  using var cancel=new CancellationTokenSource();running=cancel;string? job=null;ResultWindow box=Box(point);box.Display("","正在本地识别公式…");
  try{
   job=Jobs.Create();using(crop)crop!.Save(Path.Combine(job,"input.png"),ImageFormat.Png);
   var start=new ProcessStartInfo(Environment.ProcessPath!){UseShellExecute=false,CreateNoWindow=true};start.ArgumentList.Add("--worker");start.ArgumentList.Add(job);
   using var worker=Process.Start(start)??throw new IOException("无法启动本地识别进程。");using var registration=cancel.Token.Register(()=>{try{if(!worker.HasExited)worker.Kill(true);}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}});
   using var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel.Token);timeout.CancelAfter(TimeSpan.FromSeconds(60));
   try{await worker.WaitForExitAsync(timeout.Token);}catch(OperationCanceledException){try{if(!worker.HasExited)worker.Kill(true);}catch(InvalidOperationException){}await worker.WaitForExitAsync();cancel.Token.ThrowIfCancellationRequested();throw new TimeoutException("识别超过60秒，已停止。请缩小选区或使用更清晰截图。");}
   cancel.Token.ThrowIfCancellationRequested();string output=Path.Combine(job,"result.json");if(!File.Exists(output)||new FileInfo(output).Length>1048576)throw new IOException("识别进程未生成有效结果，请重试。");var response=JsonSerializer.Deserialize<Recognition>(File.ReadAllText(output))??throw new IOException("识别结果无效。");if(response.Error!=null)throw new IOException(response.Error);if(worker.ExitCode!=0)throw new IOException("本地识别进程异常退出，请重试。");if(string.IsNullOrWhiteSpace(response.Latex))throw new IOException("未识别出公式，请重新框选。");
   if(!closing&&!box.IsDisposed){box.Display(response.Latex,"识别完成，正在复制…");bool copied=false;for(int i=0;i<8;i++){cancel.Token.ThrowIfCancellationRequested();try{Clipboard.SetText(response.Latex);copied=true;break;}catch(System.Runtime.InteropServices.ExternalException){await Task.Delay(50);}}
    if(!closing&&!box.IsDisposed)box.Display(response.Latex,copied?"已复制到剪贴板":"剪贴板正忙，请手动选择公式后按Ctrl+C复制。",!copied);}
  }catch(OperationCanceledException){if(!closing&&!box.IsDisposed)box.Display("本次识别已停止，请再次按快捷键重新截图。","已取消，剪贴板未更改");}catch(Exception e){if(!closing&&!box.IsDisposed)box.Display(e.Message,"识别失败，剪贴板未更改",true);}
  finally{crop?.Dispose();if(job!=null)await Task.Run(()=>Jobs.Delete(job));if(running==cancel)running=null;}
 }
 async Task Shutdown(){if(closing)return;closing=true;running?.Cancel();foreach(var overlay in Application.OpenForms.OfType<CaptureOverlay>().ToArray()){overlay.DialogResult=DialogResult.Cancel;overlay.Close();}if(current!=null)await current;if(editor is{IsDisposed:false})editor.Close();if(result is{IsDisposed:false})result.Close();hotkey.Dispose();icon.Visible=false;icon.Dispose();ExitThread();}
}


