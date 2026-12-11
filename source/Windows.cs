using System.Drawing.Imaging;
using System.Reflection;
namespace FormulaSnip;
internal static class Ui {
 internal static Icon Icon()=>new(Assembly.GetExecutingAssembly().GetManifestResourceStream("FormulaSnip.app.ico")!);
 internal static void Style(Form form,string title,Size size){form.Text=title;form.Icon=Icon();form.Font=new Font("Microsoft YaHei UI",10);form.AutoScaleDimensions=new SizeF(96,96);form.AutoScaleMode=AutoScaleMode.Dpi;form.ClientSize=size;form.StartPosition=FormStartPosition.CenterScreen;}
}
internal sealed class CaptureOverlay:Form {
 readonly Bitmap frame;readonly Rectangle desktop;Point start,mouse;bool dragging;
 internal Rectangle Selection{get;private set;}
 internal CaptureOverlay(Bitmap image,Rectangle bounds){frame=image;desktop=bounds;FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;AutoScaleMode=AutoScaleMode.None;Bounds=bounds;ShowInTaskbar=false;TopMost=true;DoubleBuffered=true;Cursor=Cursors.Cross;KeyPreview=true;}
 internal static Rectangle Normalize(Point a,Point b,Size limits){int x=Math.Clamp(Math.Min(a.X,b.X),0,limits.Width),y=Math.Clamp(Math.Min(a.Y,b.Y),0,limits.Height);int right=Math.Clamp(Math.Max(a.X,b.X),0,limits.Width),bottom=Math.Clamp(Math.Max(a.Y,b.Y),0,limits.Height);return new Rectangle(x,y,right-x,bottom-y);}
 internal static Bitmap? Take(){var bounds=SystemInformation.VirtualScreen;if(bounds.Width<=0||bounds.Height<=0||(long)bounds.Width*bounds.Height>64000000)throw new InvalidOperationException("桌面尺寸过大，无法安全截图。");using var image=new Bitmap(bounds.Width,bounds.Height,PixelFormat.Format24bppRgb);using(var g=Graphics.FromImage(image))g.CopyFromScreen(bounds.Location,Point.Empty,bounds.Size,CopyPixelOperation.SourceCopy);using var overlay=new CaptureOverlay(image,bounds);if(overlay.ShowDialog()!=DialogResult.OK)return null;if((long)overlay.Selection.Width*overlay.Selection.Height>12000000)throw new InvalidOperationException("选区过大，请只框选公式区域。");return image.Clone(overlay.Selection,PixelFormat.Format24bppRgb);}
 protected override void OnShown(EventArgs e){base.OnShown(e);Bounds=desktop;mouse=PointToClient(Cursor.Position);Activate();}
 protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(e.Button==MouseButtons.Right){DialogResult=DialogResult.Cancel;Close();return;}if(e.Button==MouseButtons.Left){start=mouse=e.Location;dragging=true;Capture=true;}}
 protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);mouse=e.Location;if(dragging)Selection=Normalize(start,mouse,ClientSize);Invalidate();}
 protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);if(!dragging||e.Button!=MouseButtons.Left)return;dragging=false;Capture=false;Selection=Normalize(start,e.Location,ClientSize);DialogResult=Selection.Width>=8&&Selection.Height>=8?DialogResult.OK:DialogResult.Cancel;Close();}
 protected override bool ProcessCmdKey(ref Message msg,Keys data){if(data==Keys.Escape){DialogResult=DialogResult.Cancel;Close();return true;}return base.ProcessCmdKey(ref msg,data);}
 protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);var g=e.Graphics;g.DrawImageUnscaled(frame,0,0);using var veil=new SolidBrush(Color.FromArgb(105,0,0,0));g.FillRectangle(veil,ClientRectangle);if(Selection.Width>0&&Selection.Height>0){g.DrawImage(frame,Selection,Selection,GraphicsUnit.Pixel);using var pen=new Pen(Color.FromArgb(90,170,255),2);g.DrawRectangle(pen,Selection);}using var font=new Font("Microsoft YaHei UI",12);string hint=dragging?$"{Selection.Width} × {Selection.Height}  松开鼠标识别":"拖动框选公式 · Esc/右键取消";Point pos=new(Math.Clamp(mouse.X+16,0,Math.Max(0,Width-350)),Math.Clamp(mouse.Y+20,0,Math.Max(0,Height-38)));var size=TextRenderer.MeasureText(hint,font);g.FillRectangle(Brushes.White,new Rectangle(pos,size));TextRenderer.DrawText(g,hint,font,pos,Color.FromArgb(36,59,107));}
}
internal sealed class ResultWindow:Form {
 readonly Label state=new(){Dock=DockStyle.Top,Height=32,Text="准备识别"};
 readonly TextBox text=new(){Multiline=true,ReadOnly=true,Dock=DockStyle.Fill,ScrollBars=ScrollBars.Vertical,WordWrap=true,Font=new Font("Consolas",11)};
 internal ResultWindow(){SuspendLayout();Ui.Style(this,"公式截图 → LaTeX",new Size(600,300));MinimumSize=new Size(380,210);Padding=new Padding(14);ShowInTaskbar=false;TopMost=true;MaximizeBox=false;MinimizeBox=false;Controls.Add(text);Controls.Add(state);ResumeLayout(true);}
 internal void Display(string value,string status,bool error=false){text.ForeColor=state.ForeColor=error?Color.Firebrick:SystemColors.ControlText;text.Text=value;state.Text=status;text.SelectionStart=0;text.SelectionLength=0;text.ScrollToCaret();if(!Visible)Show();}
 internal void Place(Point point){StartPosition=FormStartPosition.Manual;var area=Screen.FromPoint(point).WorkingArea;Location=new Point(Math.Clamp(point.X+16,area.Left,Math.Max(area.Left,area.Right-Width)),Math.Clamp(point.Y+16,area.Top,Math.Max(area.Top,area.Bottom-Height)));}
 internal string Latex=>text.Text;
}
internal sealed class SettingsWindow:Form {
 readonly TextBox shortcut=new(){Dock=DockStyle.Fill,ReadOnly=true,ShortcutsEnabled=false};readonly Label hint=new(){Dock=DockStyle.Fill,Text="点击输入框，按下Ctrl/Alt（可加Shift）与字母/数字/F键。"};
 readonly Hotkey hotkey;readonly Action<Settings> save;uint modifiers,key;
 internal SettingsWindow(Settings settings,Hotkey hotkey,Action<Settings> save){this.hotkey=hotkey;this.save=save;modifiers=settings.Modifiers;key=settings.Key;SuspendLayout();Ui.Style(this,"公式截图 · 设置",new Size(640,260));MinimumSize=new Size(600,260);MaximizeBox=false;
  var layout=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(20),ColumnCount=1,RowCount=5};layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));foreach(int h in new[]{32,38,70})layout.RowStyles.Add(new RowStyle(SizeType.Absolute,h));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,42));layout.Controls.Add(new Label{Text="截图识别快捷键",AutoSize=true},0,0);shortcut.Text=Shortcut.Text(modifiers,key);layout.Controls.Add(shortcut,0,1);layout.Controls.Add(hint,0,2);var button=new Button{Text="保存",Size=new Size(110,34),Anchor=AnchorStyles.Right};button.Click+=(_,_)=>Save();layout.Controls.Add(button,0,4);Controls.Add(layout);AcceptButton=button;
  shortcut.Enter+=(_,_)=>hotkey.Pause();shortcut.Leave+=(_,_)=>Resume();Deactivate+=(_,_)=>Resume();Activated+=(_,_)=>{if(shortcut.ContainsFocus)hotkey.Pause();};FormClosing+=(_,_)=>Resume();shortcut.KeyDown+=Record;ResumeLayout(true);
 }
 void Resume(){try{hotkey.Resume();}catch(Exception e){hint.Text=e.Message;hint.ForeColor=Color.Firebrick;}}
 void Record(object? sender,KeyEventArgs e){if(e.KeyCode==Keys.Tab)return;e.SuppressKeyPress=true;e.Handled=true;if(e.KeyCode is Keys.ControlKey or Keys.ShiftKey or Keys.Menu)return;uint m=(e.Control?2u:0u)|(e.Alt?1u:0u)|(e.Shift?4u:0u),k=(uint)e.KeyCode;try{Shortcut.Validate(m,k);modifiers=m;key=k;shortcut.Text=Shortcut.Text(m,k);hint.ForeColor=SystemColors.ControlText;hint.Text="保存后立即生效；冲突时保留原快捷键。";}catch(Exception ex){hint.ForeColor=Color.Firebrick;hint.Text=ex.Message;}}
 void Save(){try{save(new Settings{Modifiers=modifiers,Key=key});Close();}catch(Exception e){MessageBox.Show(this,e.Message,"无法保存",MessageBoxButtons.OK,MessageBoxIcon.Warning);}}
}

