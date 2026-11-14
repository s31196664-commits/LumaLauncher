namespace LumaLauncher;
public partial class MainWindow
{
 GameFolderMonitor? gameMonitor;
 void EnsureGameMonitor()
 {
  if(windowClosing)return;var root=settings.Root;if(gameMonitor!=null&&gameMonitor.Root.Equals(root,StringComparison.OrdinalIgnoreCase))return;
  gameMonitor?.Dispose();var monitor=new GameFolderMonitor(root,installed);gameMonitor=monitor;
  monitor.Changed+=versions=>
  {
   if(Dispatcher.HasShutdownStarted)return;
   try{Dispatcher.BeginInvoke(new Action(()=>{if(!windowClosing&&ReferenceEquals(gameMonitor,monitor)&&settings.Root.Equals(root,StringComparison.OrdinalIgnoreCase))ApplyVersionList(versions);}));}catch(InvalidOperationException)when(Dispatcher.HasShutdownStarted){}
  };
 }
}
