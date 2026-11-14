namespace LumaLauncher;
public partial class MainWindow
{
 Task QueueVersionInstall(string name,Func<Transfer,Task> install,Action? done,int originRevision)=>Run(name,install,done,started:()=>
 {
  if(page=="install"&&navigationRevision==originRevision)Show("release");
 });
}
