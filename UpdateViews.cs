using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace LumaLauncher;
public partial class MainWindow
{
 internal void OpenUpdatePage(){settingsSection="updates";Show("settings");}
 UpdateOffer? updateOffer;
 bool updateChecking,updateDownloading,updateCheckSucceeded;
 DateTime? lastUpdateCheck;
 CancellationTokenSource? updateCancel;
 string updateMessage="让每次更新，都轻一点。";
 double updatePercent;
 bool OnUpdatePage=>page=="settings"&&settingsSection=="updates";
 bool UpdateAvailable=>updateOffer!=null&&Updates.IsNewer(updateOffer.Manifest);
 void RefreshUpdateIndicators(){var visibility=UpdateAvailable?Visibility.Visible:Visibility.Collapsed;SettingsUpdateDot.Visibility=visibility;if(settingsTabUpdateDot!=null)settingsTabUpdateDot.Visibility=visibility;}
 string UpdateCache=>PortableLayout.Updates(Settings.Base);
 void LogUpdate(Exception error)
 {
  try{Directory.CreateDirectory(Settings.Logs);File.AppendAllText(Path.Combine(Settings.Logs,"updates.log"),DateTime.Now.ToString("O")+" "+error+"\n");}catch{}
 }
 async Task CheckUpdate(bool explicitCheck)
 {
  if(updateChecking)return;updateChecking=true;updateMessage="正在检查微光正式版…";
  try
  {
   using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(25));
   updateOffer=await Updates.Check(settings.UpdateDirectory,timeout.Token);
   Directory.CreateDirectory(UpdateCache);File.WriteAllText(Path.Combine(UpdateCache,"cached-feed.json"),updateOffer.Envelope);
   bool available=Updates.IsNewer(updateOffer.Manifest);updateCheckSucceeded=true;
   updateMessage=available?"微光 "+updateOffer.Manifest.Version+" 已准备就绪":"你已拥有最新的微光";
   RefreshUpdateIndicators();
  }
  catch(Exception ex)
  {
   LogUpdate(ex);updateCheckSucceeded=false;updateMessage="暂时无法连接更新服务，请稍后重试。";
   if(updateOffer==null)try{var envelope=File.ReadAllText(Path.Combine(UpdateCache,"cached-feed.json"));updateOffer=new(settings.UpdateDirectory,Updates.VerifyEnvelope(envelope),envelope);updateMessage+=" 正在显示上次的版本记录。";}catch{}
  }
  finally{updateChecking=false;lastUpdateCheck=DateTime.Now;if(!windowClosing){RefreshUpdateIndicators();if(OnUpdatePage)SettingsPage();}}
 }
 async Task InstallUpdate()
 {
  if(updateDownloading||updateOffer==null||!Updates.IsNewer(updateOffer.Manifest))return;
  if(operations.Count>0||gameSessions.Values.Any(x=>x.State==GameState.Preparing)){Status("请先完成下载任务或取消正在准备的游戏启动，再更新微光。");return;}
  updateDownloading=true;updatePercent=0;updateMessage="正在下载更新…";updateCancel=new();var offer=updateOffer;
  try
  {
   var staged=await Updates.Stage(offer,Settings.Base,(percent,detail)=>{updatePercent=percent;updateMessage=detail;},updateCancel.Token);
   if(operations.Count>0||gameSessions.Values.Any(x=>x.State==GameState.Preparing)){updateMessage="更新已下载。请先完成当前任务，再点击继续更新。";return;}
   updateCancel.Token.ThrowIfCancellationRequested();settings.Save();using var parent=Process.GetCurrentProcess();
   var plan=Updates.Prepare(offer,staged,Environment.ProcessPath!,parent);Updates.StartHelper(staged,plan);updateMessage="更新已准备好，即将重新打开微光…";Close();
  }
  catch(OperationCanceledException){updateMessage="已取消下载，随时可以继续。";}
  catch(Exception ex){LogUpdate(ex);updateMessage="更新暂未完成，当前版本仍可使用。请稍后重试。";Status(updateMessage);}
  finally{updateDownloading=false;updateCancel?.Dispose();updateCancel=null;if(!windowClosing&&OnUpdatePage)SettingsPage();}
 }
 ReleaseNote[] LocalReleaseHistory()
 {
  try{using var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("LumaLauncher.ReleaseHistory.json");return stream==null?[]:JsonSerializer.Deserialize<ReleaseNote[]>(stream,Updates.Json)??[];}catch{return [];}
 }
 void BuildUpdateSettings()
 {
  var symbol=VersionIcons.Create("launcher",70);symbol.Margin=new(0,0,22,0);
  var title=Text("微光 "+Updates.CurrentVersion,30);title.FontWeight=FontWeights.SemiBold;
  var caption=Text("正式版  ·  构建 "+Updates.CurrentBuild,11,Muted);caption.Margin=new(0,8,0,0);
  var hero=Row(symbol,Column(title,caption));var heroCard=Card(hero);heroCard.Background=new LinearGradientBrush((Color)ColorConverter.ConvertFromString("#233E39"),(Color)ColorConverter.ConvertFromString("#1B2735"),20);heroCard.Padding=new(25,24,25,18);PageContent.Children.Add(heroCard);
  var line=Text(updateMessage,16,Mint);var detail=Text("",11,Muted);detail.Margin=new(0,9,0,4);
  var progress=new ProgressBar{Minimum=0,Maximum=100,Height=5,Margin=new(0,14,0,12)};
  var check=AsyncButton("检查更新",()=>CheckUpdate(true));var install=AsyncButton("下载并重启更新",InstallUpdate,true);var cancel=Button("取消下载",()=>updateCancel?.Cancel());
  var content=Card(Column(line,detail,progress,Row(check,install,cancel),Text("校验签名与完整性后安装，自动保留旧版备份。你的设置、Java 和游戏会随你一起保留。",11,Muted)));
  void Refresh()
  {
   line.Text=updateMessage;detail.Text=updateOffer!=null&&Updates.IsNewer(updateOffer.Manifest)?"可用版本 "+updateOffer.Manifest.Version+"  ·  "+(updateOffer.Manifest.Size/1048576.0).ToString("0.0")+" MB":lastUpdateCheck!=null?(updateCheckSucceeded?"上次检查 ":"上次尝试 ")+lastUpdateCheck.Value.ToString("MM-dd HH:mm"):"微光官方更新源 · 签名验证";
   progress.IsIndeterminate=updateChecking;progress.Value=updatePercent;progress.Visibility=updateChecking||updateDownloading?Visibility.Visible:Visibility.Collapsed;
   check.IsEnabled=!updateChecking&&!updateDownloading;install.Visibility=updateOffer!=null&&Updates.IsNewer(updateOffer.Manifest)?Visibility.Visible:Visibility.Collapsed;install.IsEnabled=!updateChecking&&!updateDownloading;
   cancel.Visibility=updateDownloading?Visibility.Visible:Visibility.Collapsed;
  }
  var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(160)};timer.Tick+=(_,_)=>Refresh();content.Loaded+=(_,_)=>timer.Start();content.Unloaded+=(_,_)=>timer.Stop();PageContent.Children.Add(content);Refresh();
  var auto=new CheckBox{Content="打开微光时检查更新",IsChecked=settings.CheckUpdatesOnStartup};auto.Click+=(_,_)=>{settings.CheckUpdatesOnStartup=auto.IsChecked==true;settings.Save();};
  PageContent.Children.Add(Card(Column(Text("微光官方更新源",16),Text("自动获取正式版本与更新历史",11,Muted),auto)));
  try{var result=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(UpdateCache,"last-result.json")));if(result.TryGetProperty("Success",out var success)&&success.GetBoolean())Note("最近一次更新","已完成更新，旧版备份已保留。");}catch{}
  var heading=Text("每一步，都有记录",20);heading.Margin=new(0,8,0,16);PageContent.Children.Add(heading);
  var history=(updateOffer?.Manifest.History??[]).Concat(LocalReleaseHistory()).DistinctBy(x=>x.Version).OrderByDescending(x=>Updates.VersionNumber(x.Version));int index=0;
  foreach(var note in history)
  {
   var changes=Column();foreach(var change in note.Changes){var text=Text("· "+change,12,Muted);text.Margin=new(0,6,0,6);changes.Children.Add(text);}
   var fold=Fold(note.Version+(note.Version==Updates.CurrentVersion?"   当前版本":""),Text(note.Date,11,Muted),changes);AddFold(fold);Entrance((Border)fold.Tag,index++);if(note.Version==Updates.CurrentVersion)fold.IsExpanded=true;
  }
  if(lastUpdateCheck==null&&!updateChecking)_=CheckUpdate(true);
 }
}
