using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace LumaLauncher;
public partial class MainWindow
{
 readonly HashSet<string> deletingVersions=new(StringComparer.OrdinalIgnoreCase);
 void CheckVersionDeletion(LocalVersion version)
 {
  if(GameActive(version))throw new IOException("请先取消启动或退出此版本的游戏，再彻底删除版本。");
  if(deletingVersions.Contains(version.GameDir))throw new IOException("此版本正在删除，请等待操作完成。");
 }
 bool ConfirmVersionDeletion(LocalVersion version)
 {
  var dialog=new Window{Owner=this,Title="彻底删除版本文件",Width=510,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Brush("#171F2D"),Foreground=Brush("#EAF0F8"),ShowInTaskbar=false};
  var warning=Text("确认要删除此版本吗？\n此操作不可逆。",19,Brush("#FFC2C5"));warning.Margin=new(0,0,0,15);var path=Text(version.GameDir,11,Muted);path.Margin=new(0,7,0,0);
  var cancel=Button("取消",()=>dialog.DialogResult=false);cancel.IsCancel=true;cancel.IsDefault=true;
  var confirm=Button("确认删除",()=>dialog.DialogResult=true);confirm.Name="ConfirmDeleteButton";confirm.Background=Brush("#A63845");confirm.Foreground=Brush("#FFF4F4");
  var actions=Row(cancel,confirm);actions.HorizontalAlignment=HorizontalAlignment.Right;actions.Margin=new(0,18,0,0);
  dialog.Content=new Border{Padding=new(26),Child=Column(warning,Text(version.Id,14),Text("将删除此版本文件夹内的游戏文件、存档、模组与资源。",12,Muted),path,actions)};return dialog.ShowDialog()==true;
 }
 async Task DeleteVersion(LocalVersion version)
 {
  CheckVersionDeletion(version);if(!ConfirmVersionDeletion(version))return;
  if(!deletingVersions.Add(version.GameDir))return;RefreshLaunchState();
  try
  {
   await Run("彻底删除 "+version.Id,async task=>{await Dispatcher.InvokeAsync(()=>{if(GameActive(version))throw new IOException("此版本正在运行，未删除游戏文件。");});task.Detail="正在检查目录并彻底删除版本文件，请等待完成";VersionDeletion.Delete(version);},()=>{if(settings.Root.Equals(version.Root,StringComparison.OrdinalIgnoreCase)&&settings.SelectedVersion==version.Id)settings.SelectedVersion="";RefreshVersions();settings.Save();Show("home");},download:false);
  }
  finally{deletingVersions.Remove(version.GameDir);RefreshLaunchState();}
 }
}
