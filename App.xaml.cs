using System.IO;
using System.Windows;

namespace LumaLauncher;
public partial class App : Application
{
 protected override async void OnStartup(StartupEventArgs e)
 {
  LauncherRendering.Apply(e.Args,!e.Args.Contains("--apply-update")&&Settings.Load().SoftwareRendering);
  if(e.Args.Length==2&&e.Args[0]=="--apply-update"){ShutdownMode=ShutdownMode.OnExplicitShutdown;_ = ApplyUpdate(e.Args[1]);return;}
  if(e.Args.Contains("--self-test")) { ShutdownMode=ShutdownMode.OnExplicitShutdown; _=RunTests(); return; }
  DispatcherUnhandledException += (_, a) => { try { Directory.CreateDirectory(Settings.Logs);File.AppendAllText(Path.Combine(Settings.Logs,"crash.log"), DateTime.Now+" "+a.Exception+"\n"); } catch {} MessageBox.Show("发生错误："+a.Exception.Message,"微光"); a.Handled=true; };
  if(e.Args.Contains("--updated"))await Task.Delay(1000);
  base.OnStartup(e);
  var main=new MainWindow();if(e.Args.Contains("--updated"))main.Loaded+=(_,_)=>main.OpenUpdatePage();main.Show();
 }
 async Task ApplyUpdate(string path){int code;try{code=await Updates.Apply(path);}catch(Exception ex){MessageBox.Show(ex.Message,"微光更新");code=1;}Shutdown(code);}
 async Task RunTests() { int code; try { code=await SelfTest.Run(); } catch(Exception ex) { Console.WriteLine(ex); code=1; } Shutdown(code); }
}
