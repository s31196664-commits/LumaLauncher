using System.Diagnostics;
using System.Runtime.InteropServices;

namespace LumaLauncher;
public static class GameWindowPreferences
{
 public static ProcessPriorityClass Priority(string value)=>value switch{"high"=>ProcessPriorityClass.High,"low"=>ProcessPriorityClass.BelowNormal,_=>ProcessPriorityClass.Normal};
 public static (int Width,int Height) Size(Settings s)=>(Math.Clamp(s.GameWindowWidth,640,7680),Math.Clamp(s.GameWindowHeight,360,4320));
 public static void Arguments(List<string> args,Settings s)
 {
  if(s.GameWindowMode is not ("fullscreen" or "launcher" or "custom"))return;
  for(int i=args.Count-1;i>=0;i--)if(args[i] is "--width" or "--height" or "--fullscreen")
  {if(i+1<args.Count&&!args[i+1].StartsWith("--"))args.RemoveAt(i+1);args.RemoveAt(i);}
  if(s.GameWindowMode=="fullscreen")args.Add("--fullscreen");else{var size=Size(s);args.AddRange(["--width",size.Width.ToString(),"--height",size.Height.ToString()]);}
 }
 public static void Apply(Process process,Settings settings)
 {
  try{process.PriorityClass=Priority(settings.GamePriority);}catch(System.ComponentModel.Win32Exception){}catch(InvalidOperationException){}
  if(settings.GameWindowMode!="maximized"&&string.IsNullOrWhiteSpace(settings.GameWindowTitle)&&settings.GamePriority=="normal")return;
  _=Task.Run(async()=>
  {
   bool maximized=false;
   while(true)
   {
    await Task.Delay(750);
    try
    {
     process.Refresh();if(process.HasExited)return;
     try{var priority=Priority(settings.GamePriority);if(process.PriorityClass!=priority)process.PriorityClass=priority;}catch(System.ComponentModel.Win32Exception){}
     var handle=process.MainWindowHandle;if(handle==IntPtr.Zero)continue;
     if(settings.GameWindowMode=="maximized"&&!maximized){ShowWindowAsync(handle,3);maximized=true;}
     if(!string.IsNullOrWhiteSpace(settings.GameWindowTitle)){var title=settings.GameWindowTitle.Trim()[..Math.Min(128,settings.GameWindowTitle.Trim().Length)];if(process.MainWindowTitle!=title)SetWindowText(handle,title);}else if(maximized&&settings.GamePriority=="normal")return;
    }catch(InvalidOperationException){return;}catch(System.ComponentModel.Win32Exception){return;}
   }
  });
 }
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool SetWindowText(IntPtr hWnd,string text);
 [DllImport("user32.dll")]static extern bool ShowWindowAsync(IntPtr hWnd,int command);
}
