using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Data;
using Microsoft.Win32;

namespace LumaLauncher;
public partial class MainWindow : Window
{
 readonly Settings settings=Settings.Load(); readonly Minecraft mc=new(); readonly Resources resources=new();
 readonly ObservableCollection<Transfer> transfers=[]; readonly SemaphoreSlim workQueue=new(1,1); readonly HashSet<string> operations=[];
 List<LocalVersion> installed=[]; JsonNode? manifest; string page="home"; CancellationTokenSource? searchCancel,avatarCancel;
 string lastDownload="release",avatarKey=""; bool downloadExpanded,updatingAccount;
 int navigationRevision;
 readonly System.Windows.Threading.DispatcherTimer nameSaveTimer=new(){Interval=TimeSpan.FromMilliseconds(500)};
 Brush Mint=>Brush("#8CE8C2"); Brush Muted=>Brush("#939FB2");
 public MainWindow()
 {
  SmoothScroll.AnimationsEnabled=settings.Animations;InitializeComponent();BuildCaption.Text="LUMA  /  "+Updates.CurrentVersion+" STABLE";UpdateEditionUi();BrandIcon.Source=VersionIcons.Get("launcher"); ApplyPersonalization(true); Loaded+=async(_,_)=>{ RefreshVersions(); Show("home"); Ambient();if(settings.CheckUpdatesOnStartup)_=CheckUpdate(false); if(!IsBedrock)await LoadManifest(); }; Closing+=OnClosing;
  InitializeDownloadFeedback();nameSaveTimer.Tick+=(_,_)=>{nameSaveTimer.Stop();CommitOfflineName(false);};
  var pulse=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(450)};pulse.Tick+=(_,_)=>{RefreshLaunchState();ScheduleMissingRootCleanup();var active=transfers.FirstOrDefault(t=>t.Status=="进行中");if(active!=null)Status(active.Name+" · "+active.Percent.ToString("F0")+"% · "+active.Detail);};pulse.Start();
 }
 static Brush Brush(string hex)=>new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
 void HeroSizeChanged(object sender,SizeChangedEventArgs e)=>HeroPanel.Clip=new RectangleGeometry(new Rect(0,0,HeroPanel.ActualWidth,HeroPanel.ActualHeight),16,16);
 void Status(string s)=>StatusText.Text=s;
 void Error(Exception ex) { Status(ex.Message); MessageBox.Show(this,ex.Message,"微光 · 提示",MessageBoxButton.OK,MessageBoxImage.Information); }
 void Ambient()
 {
  Moon.BeginAnimation(OpacityProperty,null); Stars.BeginAnimation(OpacityProperty,null); if(!settings.Animations)return;
  Moon.BeginAnimation(OpacityProperty,new DoubleAnimation(.65,.95,TimeSpan.FromSeconds(5)){AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever});
  Stars.BeginAnimation(OpacityProperty,new DoubleAnimation(.3,1,TimeSpan.FromSeconds(3)){AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever});
 }
 void RefreshVersions()
 {
  ApplyVersionList(Minecraft.Scan(settings.Root));EnsureGameMonitor();
 }
 void ApplyVersionList(List<LocalVersion> versions)
 {
  updatingGameSelection=true;try{installed=versions.Select(v=>v with{DisplayName=Preferences(v).Name}).OrderByDescending(v=>Preferences(v).Favorite).ToList();HomeRoots.ItemsSource=RootChoices();HomeRoots.SelectedItem=((IEnumerable<RootChoice>)HomeRoots.ItemsSource).FirstOrDefault(r=>GameRootDeletion.FullPath(r.Path).Equals(GameRootDeletion.FullPath(settings.Root),StringComparison.OrdinalIgnoreCase));HomeRoots.ToolTip=settings.Root;HomeVersions.ItemsSource=installed;var current=Selected;HomeVersions.SelectedItem=current;if(current!=null)settings.SelectedVersion=current.Id;HomeVersionDetail.Text=current==null?"先下载游戏，或添加已有游戏文件夹":current.Kind+" · Minecraft "+current.Minecraft+" · "+current.Id;HomeVersions.ToolTip=current?.Id??"暂无版本";}finally{updatingGameSelection=false;}RefreshHomeAccount();RefreshLaunchState();
 }
 LocalVersion? Selected=>installed.FirstOrDefault(x=>x.Id==settings.SelectedVersion)??installed.FirstOrDefault();
 void HomeVersionChanged(object sender,SelectionChangedEventArgs e) { if(!updatingGameSelection&&HomeVersions.SelectedItem is LocalVersion v){settings.SelectedVersion=v.Id; settings.Save(); HomeVersionDetail.Text=v.Kind+" · Minecraft "+v.Minecraft+" · "+v.Id;HomeVersions.ToolTip=v.Id;RefreshLaunchState();} }
 void Navigate(object sender,RoutedEventArgs e)=>Show(((Button)sender).Tag.ToString()!);
 static bool DownloadCategory(string name)=>name is "release" or "snapshot" or "mod" or "modpack" or "resourcepack" or "shader";
 static string CategoryTitle(string name)=>name switch{"release"=>"原版游戏","snapshot"=>"测试版","mod"=>"模组","modpack"=>"整合包","resourcepack"=>"资源包","shader"=>"光影包",_=>"下载资源"};
 void SetDownloadExpanded(bool expanded)
 {
  downloadExpanded=expanded;DownloadChevron.Text=expanded?"⌃":"⌄";
  double from=DownloadMenu.ActualHeight;DownloadMenu.BeginAnimation(HeightProperty,null);
  if(!settings.Animations){DownloadMenu.Height=expanded?185:0;DownloadMenu.Visibility=expanded?Visibility.Visible:Visibility.Collapsed;return;}
  if(expanded)DownloadMenu.Visibility=Visibility.Visible;
  var animation=new DoubleAnimation(from,expanded?185:0,TimeSpan.FromMilliseconds(230)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}};
  animation.Completed+=(_,_)=>{if(!downloadExpanded)DownloadMenu.Visibility=Visibility.Collapsed;};DownloadMenu.Height=expanded?185:0;DownloadMenu.BeginAnimation(HeightProperty,animation);
 }
 void ToggleDownloadMenu(object sender,RoutedEventArgs e)
 {
  if(DownloadCategory(page)||page is "install" or "resource-detail"){SetDownloadExpanded(!downloadExpanded);return;}Show(lastDownload);
 }
 void Show(string name)
 {
  name=name=="download"?"release":name=="resources"?"mod":name=="library"?"manage":name;
  if(name=="updates"){settingsSection="updates";name="settings";}
  page=name;navigationRevision++; searchCancel?.Cancel();
  bool download=DownloadCategory(name)||name is "install" or "resource-detail" or "bedrock-release" or "bedrock-resource";if(DownloadCategory(name))lastDownload=name;SetDownloadExpanded(download);
  foreach(var b in new[]{NavHome,NavRelease,NavMod,NavModpack,NavResourcepack,NavShader,NavTasks,NavSettings,NavAbout}) { bool selected=b.Tag.ToString()==name; b.Background=selected?Brush("#293C3D"):Brushes.Transparent; b.Foreground=selected?Mint:Brush("#B5C0D1");b.BorderBrush=Mint;b.BorderThickness=new(selected?3:0,0,0,0); }
  NavDownload.Foreground=download?Mint:Brush("#B5C0D1");
  HomePage.Visibility=name=="home"&&!IsBedrock?Visibility.Visible:Visibility.Collapsed; OtherPage.Visibility=name=="home"&&!IsBedrock?Visibility.Collapsed:Visibility.Visible; PageContent.Children.Clear();PageContent.Margin=new(0);InstallFooter.Visibility=Visibility.Collapsed;InstallFooter.Children.Clear();OtherPage.ScrollToTop();
  if(IsBedrock&&(name=="home"||DownloadCategory(name))){if(name=="home")BedrockHome();else if(name is "release" or "snapshot")BedrockVersions();else BedrockResources(name);}
  else switch(name){case "home":RefreshHomeAccount();break;case "game-roots":BuildGameRoots();break;case "manage":BuildManagement();break;case "release":DownloadPage(false);break;case "snapshot":DownloadPage(true);break;case "mod":case "modpack":case "resourcepack":case "shader":ResourcesPage(name);break;case "tasks":TasksPage();break;case "settings":SettingsPage();break;case "about":AboutPage();break;}
  PageHost.BeginAnimation(OpacityProperty,null); if(settings.Animations) { PageHost.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(280)){EasingFunction=new SineEase{EasingMode=EasingMode.EaseOut}});var group=new TransformGroup();var zoom=new ScaleTransform();var move=new TranslateTransform();group.Children.Add(zoom);group.Children.Add(move);PageHost.RenderTransform=group;PageHost.RenderTransformOrigin=new(.5,.35);move.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(14,0,TimeSpan.FromMilliseconds(380)){EasingFunction=new QuarticEase{EasingMode=EasingMode.EaseOut}});zoom.BeginAnimation(ScaleTransform.ScaleXProperty,new DoubleAnimation(.988,1,TimeSpan.FromMilliseconds(380)));zoom.BeginAnimation(ScaleTransform.ScaleYProperty,new DoubleAnimation(.988,1,TimeSpan.FromMilliseconds(380))); }
 }
 TextBlock Text(string text,double size=13,Brush? color=null) => new(){Text=text,FontSize=size,Foreground=color??Brush("#E7EDF6"),TextWrapping=TextWrapping.Wrap};
 StackPanel Column(params UIElement[] children) { var s=new StackPanel();foreach(var c in children)s.Children.Add(c);return s; }
 WrapPanel Row(params UIElement[] children){var s=new WrapPanel{Margin=new(0,8,0,8)};foreach(var c in children){if(c is FrameworkElement f)f.Margin=new(0,0,10,8);s.Children.Add(c);}return s;}
 Button Button(string title,Action action,bool primary=false) { var b=new Button{Content=title}; if(primary)b.Style=(Style)FindResource("Primary");b.Click+=(_,_)=>{try{action();}catch(Exception ex){Error(ex);}};return b; }
 Button AsyncButton(string title,Func<Task> action,bool primary=false) { var b=new Button{Content=title};if(primary)b.Style=(Style)FindResource("Primary");b.Click+=async(_,_)=>{b.IsEnabled=false;try{await action();}catch(OperationCanceledException){}catch(Exception ex){Error(ex);}finally{b.IsEnabled=true;}};return b; }
 Border Card(UIElement content) {var card=new Border{BorderBrush=Brush("#304052"),BorderThickness=new(1),CornerRadius=new(15),Padding=new(22),Margin=new(0,0,0,15),Child=content};card.SetResourceReference(Border.BackgroundProperty,"Panel");card.Loaded+=(_,_)=>{if(card.RenderTransform is not TransformGroup)Entrance(card,Math.Max(0,PageContent.Children.IndexOf(card)));};return card;}
 void Heading(string title,string desc) {var heading=Text(title,27);heading.FontWeight=FontWeights.SemiBold;PageContent.Children.Add(heading);var t=Text(desc,12,Muted);t.Margin=new(0,9,0,24);PageContent.Children.Add(t); }
 void Note(string title,string body) { var a=Text(title,15,Mint);a.Margin=new(0,0,0,8);PageContent.Children.Add(Card(Column(a,Text(body,12,Muted)))); }
 void Field(StackPanel parent,string label,UIElement control,string? help=null) { var t=Text(label,12,Muted);t.Margin=new(0,10,0,8);parent.Children.Add(t); parent.Children.Add(control);if(help!=null){var h=Text(help,11,Muted);h.Margin=new(0,7,0,6);parent.Children.Add(h);} }
 static void Open(string path) => Process.Start(new ProcessStartInfo(path){UseShellExecute=true});
 async Task LoadManifest()
 {
  Status("正在连接 Mojang 官方版本源…");try{manifest=await mc.Manifest();if(!IsBedrock){Status("官方版本列表已就绪 · "+manifest["latest"]?.S("release"));if(page is "release" or "snapshot")Show(page);}}catch(Exception ex){Status("官方版本列表暂不可用："+ex.Message);}
 }
 async Task Run(string name,Func<Transfer,Task> action,Action? done=null,bool download=true,Action? started=null)
 {
  if(download&&deletingGameRoots.Count>0)throw new IOException("游戏文件夹正在删除，请等待完成后再下载资源。");
  if(!operations.Add(name)){Status("相同任务已在队列中");return;}rootRegistrationRevision++;
  var t=new Transfer{Name=name,IsDownload=download};transfers.Insert(0,t);Status("任务已加入队列："+name);if(page=="tasks")Show("tasks");
  try { await workQueue.WaitAsync(t.Cancellation.Token); try { t.Status="进行中";if(download)DownloadNotice(name,"正在下载");started?.Invoke();await Task.Run(()=>action(t),t.Cancellation.Token);t.Cancellation.Token.ThrowIfCancellationRequested();RefreshVersions();done?.Invoke(); t.Status="已完成"; t.Percent=100; Status("已完成："+name);if(download&&!t.Removed)DownloadNotice(name,"下载完成"); }finally{workQueue.Release();} }
  catch(OperationCanceledException){t.Status="已取消";t.Detail="可以重新发起任务，已校验文件会复用。";Status("已取消："+name);if(download&&!t.Removed)DownloadNotice(name,"已取消");}
  catch(Exception ex){t.Status="失败";t.Detail=ex.Message;Status("任务失败："+ex.Message);try{Directory.CreateDirectory(Settings.Logs);File.AppendAllText(Path.Combine(Settings.Logs,"errors.log"),DateTime.Now+" "+name+" "+ex+"\n");}catch{}if(!t.Removed){if(download)DownloadNotice(name,"下载失败");else MessageBox.Show(this,ex.Message,"微光 · 任务失败",MessageBoxButton.OK,MessageBoxImage.Information);}}
  finally{operations.Remove(name);}
 }
 void RootShortcut(object sender,RoutedEventArgs e)=>ManagePage();
 void MinimizeWindow(object sender,RoutedEventArgs e)=>WindowState=WindowState.Minimized;
 void MaximizeWindow(object sender,RoutedEventArgs e)=>WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;
 void CloseWindow(object sender,RoutedEventArgs e)=>Close();
 async void OnClosing(object? sender,CancelEventArgs e)
 {
  if(deletingVersions.Count>0||deletingGameRoots.Count>0){e.Cancel=true;Status("正在彻底删除游戏文件，请等待操作完成后关闭。");return;}
  if(windowClosing&&gameSessions.Values.Any(s=>s.State==GameState.Preparing)){e.Cancel=true;return;}
  if(!windowClosing&&operations.Count>0&&MessageBox.Show(this,"还有任务正在下载。关闭后会取消任务，已校验的文件会保留。确定关闭？","关闭微光",MessageBoxButton.YesNo)!=MessageBoxResult.Yes){e.Cancel=true;return;}
  windowClosing=true;gameMonitor?.Dispose();gameMonitor=null;StopDownloadFeedback();updateCancel?.Cancel();var pending=gameSessions.Values.Where(s=>s.State==GameState.Preparing).ToArray();foreach(var session in pending)session.Cancel();
  foreach(var t in transfers)t.Cancellation.Cancel();searchCancel?.Cancel();avatarCancel?.Cancel();nameSaveTimer.Stop();CommitOfflineName(false);settings.Save();
  if(pending.Length>0){e.Cancel=true;IsEnabled=false;Status("正在取消启动，请稍候…");await Task.WhenAll(pending.Select(s=>s.Startup));Close();}
 }
 async Task ImportPackDialog()
 {
  var d=new OpenFileDialog{Filter="Modrinth 整合包|*.mrpack",Title="导入整合包"};if(d.ShowDialog(this)!=true)return;
  var root=settings.Root;var importSettings=new Settings{GameRoot=root};string? id=null;await Run("导入 "+Path.GetFileName(d.FileName),async t=>id=await resources.ImportPack(d.FileName,importSettings,t),()=>{if(settings.Root==root)settings.SelectedVersion=id??"";settings.Save();RefreshVersions();ManagePage();});
 }
 Task SelectFile(ProjectHit hit){ResourceDetailPage(hit);return Task.CompletedTask;}
 async Task LoginDialog()
 {
  using var cts=new CancellationTokenSource(TimeSpan.FromMinutes(16));
  var dialog=new Window{Owner=this,Title="浏览器登录 Minecraft",Width=640,Height=365,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Brush("#171F2D"),Foreground=Brushes.White,ResizeMode=ResizeMode.NoResize};
  var code=Text("正在获取登录代码…",27,Mint);code.Margin=new(0,22,0,18);var description=Text("即将打开系统默认浏览器，请在 Microsoft 网页中完成登录。",12,Muted);var progress=new ProgressBar{IsIndeterminate=true,Height=3,Margin=new(0,6,0,16)};string verification="",userCode="";
  var reopen=Button("重新打开网页",()=>Open(verification));var copy=Button("复制代码",()=>{Clipboard.SetText(userCode);description.Text="登录代码已复制，请粘贴到 Microsoft 登录网页。";});reopen.IsEnabled=copy.IsEnabled=false;
  var configure=Button("登录应用设置",()=>dialog.DialogResult=true);dialog.Content=new Border{Padding=new(28),Child=Column(Text("登录 Minecraft",23),description,code,progress,Row(reopen,copy,configure,Button("取消",()=>dialog.Close())))};dialog.Closed+=(_,_)=>cts.Cancel();
  dialog.Loaded+=async(_,_)=>
  {
   if(!Guid.TryParse(settings.ClientId,out _)){code.Text="尚未配置登录应用";description.Text="Microsoft 浏览器授权需要启动器的应用注册信息。此启动器尚未配置 Microsoft 应用 Client ID，暂时无法生成授权代码。配置有效的登录应用后，点击登录会自动打开 Microsoft 网页，无需在启动器中输入账号或密码。";progress.Visibility=Visibility.Collapsed;return;}
   configure.IsEnabled=false;
   try
   {
    var a=await Accounts.Login(settings.ClientId,(c,u)=>Dispatcher.Invoke(()=>
    {
     if(!Uri.TryCreate(u,UriKind.Absolute,out var uri)||uri.Scheme!="https"||!(uri.Host=="microsoft.com"||uri.Host.EndsWith(".microsoft.com")||uri.Host=="login.live.com"))throw new IOException("登录服务返回了无法识别的验证地址。");
     userCode=c;verification=u;code.Text=c;reopen.IsEnabled=copy.IsEnabled=true;bool copied=false;
     try{Clipboard.SetText(c);copied=true;}catch{}
     description.Text="请在打开的 Microsoft 网页中输入下方代码"+(copied?"（已自动复制）。":"。可点击“复制代码”。");
     try{Open(verification);}catch{description.Text+=" 网页未能自动打开，请点击“重新打开网页”。";}
    }),cts.Token);
    settings.UseMicrosoft=true;settings.Save();dialog.Close();avatarKey="";RefreshVersions();Status("已登录："+a.Name);
   }
   catch(OperationCanceledException){configure.IsEnabled=true;if(dialog.IsVisible){description.Text="本次登录已超时，请关闭后重新登录。";code.Text="登录已结束";progress.Visibility=Visibility.Collapsed;reopen.IsEnabled=copy.IsEnabled=false;}}
   catch(Exception ex){configure.IsEnabled=true;if(dialog.IsVisible){description.Text=ex.Message;code.Text="登录未完成";progress.Visibility=Visibility.Collapsed;reopen.IsEnabled=copy.IsEnabled=false;}}
  };
  if(dialog.ShowDialog()==true&&ConfigureLoginClient()){await LoginDialog();return;}Show("home");await Task.CompletedTask;
 }
}
