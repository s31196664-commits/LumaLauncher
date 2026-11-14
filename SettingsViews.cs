using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace LumaLauncher;
public partial class MainWindow
{
 string settingsSection="general";
 Border? settingsTabUpdateDot;
 void SettingsPage()
 {
  PageContent.Children.Clear();settingsTabUpdateDot=null;Heading("随心，刚刚好。","为你的下一次出发，留一份熟悉的舒适。");
  var tabs=Row();tabs.Margin=new(0,0,0,18);
  foreach(var (key,label) in new[]{("general","常规"),("appearance","个性化"),("memory","性能优化"),("services","账户与下载"),("updates","版本更新")})
  {
   var button=Button(label,()=>{settingsSection=key;SettingsPage();AnimateSettings();},settingsSection==key);button.Tag=key;button.Padding=new(17,11,17,11);button.Margin=new(0,0,8,8);
   if(key=="updates"){var content=new Grid();var text=Text(label);text.Foreground=button.Foreground;text.Margin=new(0,0,6,0);content.Children.Add(text);settingsTabUpdateDot=new Border{Name="SettingsTabUpdateDot",Width=7,Height=7,CornerRadius=new(4),Background=Mint,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Margin=new(0,-5,-7,0),ToolTip="有新版本可更新",Visibility=UpdateAvailable?Visibility.Visible:Visibility.Collapsed};content.Children.Add(settingsTabUpdateDot);button.Content=content;System.Windows.Automation.AutomationProperties.SetName(button,label);}
   tabs.Children.Add(button);
  }
  PageContent.Children.Add(tabs);RefreshUpdateIndicators();
  if(settingsSection=="updates"){BuildUpdateSettings();return;}
  if(settingsSection=="appearance")
  {
   PageContent.Children.Add(PersonalizationCard());PageContent.Children.Add(GameWindowCard());var animation=new CheckBox{Content="流畅动效与环境光",IsChecked=settings.Animations};
   animation.Click+=(_,_)=>{settings.Animations=animation.IsChecked==true;SmoothScroll.AnimationsEnabled=settings.Animations;settings.Save();Ambient();};
   PageContent.Children.Add(Card(Column(Text("动静，由你",18),animation,Text("柔和入场、卡片悬停、列表展开与平滑滚动。关闭后立即响应，减少动态效果。",12,Muted))));return;
  }
  if(settingsSection=="memory"){PageContent.Children.Add(MemoryCard());PageContent.Children.Add(PerformanceCard());var compatible=new CheckBox{Content="第三方 FPS 浮层兼容模式（重启启动器后生效）",IsChecked=settings.SoftwareRendering};compatible.Click+=(_,_)=>{settings.SoftwareRendering=compatible.IsChecked==true;settings.Save();Status("渲染偏好已保存，重启启动器后生效；Minecraft 渲染不受影响。");};PageContent.Children.Add(Card(Column(Text("渲染兼容",18),compatible,Text("使用软件渲染可用于排查第三方 FPS 浮层兼容问题，可能降低启动器帧率、增加 CPU 占用；不会修改游戏或第三方工具设置，不能保证所有浮层都不再显示。默认关闭以保持界面流畅。",12,Muted))));return;}
  if(settingsSection=="services")
  {
   var client=new TextBox{Text=settings.ClientId};var curse=new PasswordBox{Password=settings.CurseForgeKey};var github=new PasswordBox{Password=settings.GitHubToken};var form=new StackPanel();
   Field(form,"Microsoft 应用 Client ID",client,"正版登录需要获准访问 Minecraft API 的公共客户端应用。账户与离线名称在首页管理。");
   Field(form,"CurseForge API Key",curse,"未配置时可以使用 Modrinth。密钥由当前 Windows 用户加密保存。");Field(form,"GitHub Token · 可选",github,"公开仓库遇到限流时使用，仅发送给 GitHub API。");
   form.Children.Add(Row(Button("保存服务设置",()=>{settings.ClientId=client.Text.Trim();settings.CurseForgeKey=curse.Password.Trim();settings.GitHubToken=github.Password.Trim();settings.Save();Status("账户与下载服务已保存");},true),Button("管理账户",()=>Show("home"))));
   PageContent.Children.Add(Card(Column(Text("账户与下载服务",18),form)));return;
  }
  PageContent.Children.Add(JavaSettingsCard());var chinese=new CheckBox{Content="新安装游戏默认简体中文",IsChecked=settings.ChineseNewGames};
  var basics=new StackPanel();basics.Children.Add(chinese);
  basics.Children.Add(Row(Button("保存启动偏好",()=>{settings.ChineseNewGames=chinese.IsChecked==true;settings.Save();Status("启动偏好已保存");},true)));
  PageContent.Children.Add(Card(Column(Text("启动偏好",18),basics)));
  var folders=new Grid();folders.ColumnDefinitions.Add(new());folders.ColumnDefinitions.Add(new());
  var wg=Column(Text("WG",24,Mint),Text("设置、Java、缓存、日志与更新",12,Muted));var game=Column(Text(".minecraft",24,Mint),Text("游戏版本、资源与独立存档",12,Muted));Grid.SetColumn(game,1);folders.Children.Add(wg);folders.Children.Add(game);
  PageContent.Children.Add(Card(Column(Text("轻装出发",18),folders,Row(Button("打开启动器目录",()=>Open(Settings.Base)),Button("打开游戏目录",()=>Open(settings.Root)),Button("查看日志",()=>{Directory.CreateDirectory(Settings.Logs);Open(Settings.Logs);})),Text("移动 EXE 时，带上 WG 和 .minecraft，一起带走你的冒险。",11,Muted))));
  Note("微光 "+Updates.CurrentVersion+" · 正式版","Minecraft Java 与基岩双模式启动器。方块小鸡，薄荷微光。Windows x64 · 自带运行环境 · Java 按需准备。");
 }
 void AnimateSettings(){if(settings.Animations)Entrance(PageContent);OtherPage.ScrollToTop();}
}
