using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace LumaLauncher;
public partial class MainWindow
{
 readonly HashSet<string> deletingGameRoots=new(StringComparer.OrdinalIgnoreCase);
 readonly HashSet<string> missingGameRoots=new(StringComparer.OrdinalIgnoreCase);
 int rootRegistrationRevision;bool rootPruneRunning;DateTime nextRootPrune;
 bool ForgetGameRoot(string root)
 {
  var changed=missingGameRoots.Add(GameRootDeletion.FullPath(root));
  changed|=settings.ExtraRoots.RemoveAll(p=>GameRootDeletion.Within(p,root))>0;
  foreach(var key in settings.Profiles.Keys.ToList()){var profileRoot=key.Split('|',2)[0];if(profileRoot=="PORTABLE")profileRoot=Path.Combine(Settings.Base,".minecraft");if(GameRootDeletion.Within(profileRoot,root)){settings.Profiles.Remove(key);changed=true;}}
  if(GameRootDeletion.Within(settings.Root,root)){changed|=settings.GameRoot!=".minecraft"||settings.SelectedVersion!="";settings.GameRoot=".minecraft";settings.SelectedVersion="";}
  if(changed)rootRegistrationRevision++;return changed;
 }
 void ScheduleMissingRootCleanup()
 {
  if(windowClosing||rootPruneRunning||DateTime.UtcNow<nextRootPrune||operations.Count>0||deletingGameRoots.Count>0||deletingVersions.Count>0)return;
  nextRootPrune=DateTime.UtcNow.AddSeconds(2);_=PruneMissingGameRoots();
 }
 async Task PruneMissingGameRoots()
 {
  rootPruneRunning=true;
  try
  {
   var paths=AllGameRootPaths().Select(GameRootDeletion.FullPath).ToArray();var revision=rootRegistrationRevision;
   var results=await Task.Run(()=>paths.Select(root=>
   {
    // Network/offline/removable media errors must not erase saved registrations.
    try
    {
     if(root.StartsWith(@"\\",StringComparison.Ordinal))return (Root:root,State:0);
     var drive=new DriveInfo(Path.GetPathRoot(root)!);if(drive.DriveType!=DriveType.Fixed||!drive.IsReady)return (Root:root,State:0);
     return (Root:root,State:(File.GetAttributes(root)&FileAttributes.Directory)!=0?1:-1);
    }
    catch(FileNotFoundException){return (Root:root,State:-1);}catch(DirectoryNotFoundException){return (Root:root,State:-1);}catch(IOException){return (Root:root,State:0);}catch(UnauthorizedAccessException){return (Root:root,State:0);}
   }).ToArray());
   if(windowClosing||revision!=rootRegistrationRevision||operations.Count>0||deletingGameRoots.Count>0||deletingVersions.Count>0||!paths.SequenceEqual(AllGameRootPaths().Select(GameRootDeletion.FullPath),StringComparer.OrdinalIgnoreCase))return;
   var previousRoot=settings.Root;var changed=false;
   foreach(var result in results)
   {
    if(result.State>0){changed|=missingGameRoots.Remove(result.Root);continue;}
    if(result.State==0||gameSessions.Any(p=>p.Value.Active&&(GameRootDeletion.Within(p.Key,result.Root)||GameRootDeletion.Within(result.Root,p.Key))))continue;
    changed|=ForgetGameRoot(result.Root);
    if(page=="game-roots")foreach(var card in PageContent.Children.OfType<Border>().Where(b=>b.Tag is string path&&GameRootDeletion.Within(path,result.Root)).ToList())PageContent.Children.Remove(card);
   }
   if(changed){settings.Save();if(previousRoot.Equals(settings.Root,StringComparison.OrdinalIgnoreCase))ApplyVersionList(installed);else RefreshVersions();}
  }
  catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){/* Retry on the next pulse without changing saved roots. */}
  finally{rootPruneRunning=false;}
 }
 void ManageGameRootsClick(object sender,RoutedEventArgs e)=>Show("game-roots");
 void BuildGameRoots()
 {
  var top=Row(Button("‹ 返回",()=>Show("home")),Text("管理游戏文件夹",23));top.Margin=new(0,0,0,10);PageContent.Children.Add(top);
  var help=Text("每个游戏文件夹可以包含多个版本。删除将永久移除整个目录，以及其中的存档、模组和共享资源。",12,Muted);help.Margin=new(0,0,0,20);PageContent.Children.Add(help);
  foreach(var choice in RootChoices().OrderByDescending(r=>GameRootDeletion.FullPath(r.Path).Equals(GameRootDeletion.FullPath(settings.Root),StringComparison.OrdinalIgnoreCase)))
  {
   var root=GameRootDeletion.FullPath(choice.Path);var current=root.Equals(GameRootDeletion.FullPath(settings.Root),StringComparison.OrdinalIgnoreCase);
   var name=Text(Path.GetFileName(root)+(current?" · 当前使用":""),16,current?Mint:null);name.FontWeight=FontWeights.SemiBold;
   var path=Text(root,11,Muted);path.Margin=new(0,9,0,0);var details=Text("正在检测游戏文件夹…",11,Muted);details.Margin=new(0,9,0,0);
   var delete=AsyncButton("删除游戏文件夹",()=>DeleteGameRoot(root));delete.Tag=root;delete.Background=Brush("#A63845");delete.Foreground=Brush("#FFF4F4");delete.ToolTip="永久删除此文件夹及其中所有版本，不保留备份";delete.IsEnabled=false;
   var card=Card(Column(name,path,details,Row(Button("使用此文件夹",()=>{rootRegistrationRevision++;settings.GameRoot=choice.Path;settings.SelectedVersion="";RefreshVersions();settings.Save();Show("home");}),delete)));card.Tag=root;PageContent.Children.Add(card);
   _=LoadGameRootStatus(root,details,delete,card,navigationRevision);
  }
 }
 async Task LoadGameRootStatus(string root,TextBlock details,Button delete,Border card,int revision)
 {
  try
  {
   var result=await Task.Run(()=>{var exists=Directory.Exists(root);return (Exists:exists,Count:exists?Minecraft.Scan(root).Count:0);});
   if(windowClosing||page!="game-roots"||navigationRevision!=revision)return;
   if(!result.Exists){PageContent.Children.Remove(card);return;}details.Text=result.Count+" 个游戏版本";delete.IsEnabled=true;
  }
  catch(Exception ex)
  {
   if(windowClosing||page!="game-roots"||navigationRevision!=revision)return;details.Text="目录暂不可用，可继续管理其他游戏文件夹";details.ToolTip=ex.Message;delete.IsEnabled=false;
  }
 }
 void CheckGameRootDeletion(string root)
 {
  if(deletingGameRoots.Count>0||deletingVersions.Count>0)throw new IOException("正在删除游戏文件，请等待完成。");
  if(gameSessions.Any(p=>p.Value.Active&&(GameRootDeletion.Within(p.Key,root)||GameRootDeletion.Within(root,p.Key))))throw new IOException("请先取消启动或退出此文件夹内的游戏，再删除游戏文件夹。");
  if(operations.Count>0)throw new IOException("请先等待下载或文件管理任务完成，再删除游戏文件夹。");
  GameRootDeletion.Validate(root,RootChoices().Select(r=>r.Path));
 }
 bool ConfirmGameRootDeletion(string root)
 {
  var dialog=new Window{Owner=this,Title="删除游戏文件夹",Width=540,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Brush("#171F2D"),Foreground=Brush("#EAF0F8"),ShowInTaskbar=false};
  var warning=Text("确认要删除此游戏文件夹吗？\n此操作不可逆。",19,Brush("#FFC2C5"));warning.Margin=new(0,0,0,15);var path=Text(root,12);path.Margin=new(0,10,0,0);
  var cancel=Button("取消",()=>dialog.DialogResult=false);cancel.IsCancel=true;cancel.IsDefault=true;
  var confirm=Button("确认删除",()=>dialog.DialogResult=true);confirm.Name="ConfirmDeleteGameRootButton";confirm.Background=Brush("#A63845");confirm.Foreground=Brush("#FFF4F4");
  var actions=Row(cancel,confirm);actions.HorizontalAlignment=HorizontalAlignment.Right;actions.Margin=new(0,18,0,0);
  dialog.Content=new Border{Padding=new(26),Child=Column(warning,Text("将彻底删除文件夹内的所有版本、存档、模组、资源包、光影和共享游戏资源，不保留备份。",12,Muted),path,actions)};return dialog.ShowDialog()==true;
 }
 async Task DeleteGameRoot(string root)
 {
  CheckGameRootDeletion(root);if(!ConfirmGameRootDeletion(root))return;
  CheckGameRootDeletion(root);var target=GameRootDeletion.FullPath(root);var registered=RootChoices().Select(r=>r.Path).ToArray();deletingGameRoots.Add(target);IsEnabled=false;RefreshLaunchState();
  try
  {
   await Run("删除游戏文件夹 "+Path.GetFileName(target),task=>{task.Detail="正在检查目录并彻底删除游戏文件夹，请等待完成";GameRootDeletion.Delete(target,registered);return Task.CompletedTask;},()=>
   {
    ForgetGameRoot(target);
    foreach(var key in gameSessions.Keys.Where(p=>GameRootDeletion.Within(p,target)).ToList())gameSessions.Remove(key);
    settings.Save();RefreshVersions();Show("home");
   },download:false);
  }
  finally{deletingGameRoots.Remove(target);IsEnabled=true;RefreshLaunchState();}
 }
}
