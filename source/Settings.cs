using System.Text.Json;
namespace FormulaSnip;
internal sealed class Settings {
 public uint Modifiers{get;set;}=2;public uint Key{get;set;}=77;
 internal static string PathName=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FormulaSnip","settings.json");
 internal static Settings Load(){try{var s=JsonSerializer.Deserialize<Settings>(File.ReadAllText(PathName))??new();Shortcut.Validate(s.Modifiers,s.Key);return s;}catch{return new();}}
 internal void Save(){Shortcut.Validate(Modifiers,Key);Directory.CreateDirectory(Path.GetDirectoryName(PathName)!);string temp=PathName+".tmp";try{File.WriteAllText(temp,JsonSerializer.Serialize(this));if(File.Exists(PathName))File.Replace(temp,PathName,null,true);else File.Move(temp,PathName);}finally{if(File.Exists(temp))File.Delete(temp);}}
}
internal static class Shortcut {
 internal static void Validate(uint m,uint k){if((m&3)==0||(m&~7u)!=0||!((k>=65&&k<=90)||(k>=48&&k<=57)||(k>=112&&k<=123)))throw new InvalidDataException("请使用Ctrl/Alt（可加Shift）搭配字母、数字或F1–F12。");}
 internal static string Text(uint m,uint k){Validate(m,k);return ((m&2)!=0?"Ctrl+":"")+((m&1)!=0?"Alt+":"")+((m&4)!=0?"Shift+":"")+(k>=112?"F"+(k-111):((char)k).ToString());}
}
internal sealed class Hotkey:NativeWindow,IDisposable {
 [System.Runtime.InteropServices.DllImport("user32.dll",SetLastError=true)]static extern bool RegisterHotKey(IntPtr h,int id,uint m,uint k);
 [System.Runtime.InteropServices.DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr h,int id);
 int active;uint modifiers,key;bool configured;
 internal event Action? Trigger;
 internal Hotkey(){CreateHandle(new CreateParams());}
 internal void Apply(uint m,uint k,Action commit){Shortcut.Validate(m,k);if(active!=0&&configured&&m==modifiers&&k==key){commit();return;}int next=active==1?2:1;if(!RegisterHotKey(Handle,next,m|0x4000,k))throw new InvalidOperationException(Shortcut.Text(m,k)+" 已被占用或被系统保留，原设置未更改。");try{commit();}catch{UnregisterHotKey(Handle,next);throw;}if(active!=0)UnregisterHotKey(Handle,active);active=next;modifiers=m;key=k;configured=true;}
 internal void Pause(){if(active!=0){UnregisterHotKey(Handle,active);active=0;}}
 internal void Resume(){if(active==0&&configured)Apply(modifiers,key,()=>{});}
 protected override void WndProc(ref Message m){if(m.Msg==0x312&&active!=0&&m.WParam.ToInt32()==active)Trigger?.Invoke();base.WndProc(ref m);}
 public void Dispose(){Pause();DestroyHandle();}
}
