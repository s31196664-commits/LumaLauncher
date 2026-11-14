using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace LumaLauncher;
public partial class MainWindow
{
 void AboutPage()
 {
  Heading("关于微光","让每次出发，都轻一点。");
  var brand=VersionIcons.Create("launcher",76);brand.Margin=new(0,0,22,0);var hero=new Grid();hero.ColumnDefinitions.Add(new(){Width=GridLength.Auto});hero.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});hero.Children.Add(brand);var text=Column(Text("微光 · Luma Launcher",27),Text(Updates.CurrentVersion+"  /  JAVA + BEDROCK",12,Mint),Text("薄荷微光，方块世界。",13,Muted));Grid.SetColumn(text,1);hero.Children.Add(text);PageContent.Children.Add(Card(hero));
  PageContent.Children.Add(Card(Column(Text("关于这束微光",18),Text("微光是一款由 KK 制作的 Minecraft 启动器。以 PCL2 的简洁布局与交互为参考，进行界面二次设计，并以独立代码实现游戏管理、资源下载与便携更新。",14),Text("我们希望把繁琐的配置留在幕后：从 Java 到基岩，从一个人的世界到与朋友相遇，让每一段冒险都能轻松出发。",13,Muted),Text("布局灵感来自 PCL2；微光并非 PCL2 的官方版本，也未使用 PCL2 源代码构建。",11,Muted))));
  var image=new BitmapImage(new Uri("pack://application:,,,/LumaLauncher;component/Assets/creator_kk.png"));image.Freeze();var avatar=new Border{Width=92,Height=92,CornerRadius=new(46),Background=new ImageBrush(image){Stretch=Stretch.UniformToFill},Margin=new(0,0,22,0)};
  var creator=new Grid();creator.ColumnDefinitions.Add(new(){Width=GridLength.Auto});creator.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});creator.Children.Add(avatar);var details=Column(Text("KK",26),Text("制作人员 · 设计与制作",12,Mint),Row(Button("个人主页 ↗",()=>Open("http://8.137.216.136:10000"),true)));Grid.SetColumn(details,1);creator.Children.Add(details);PageContent.Children.Add(Card(creator));
  PageContent.Children.Add(Card(Column(Text("版本与资源",18),Text("当前版本 "+Updates.CurrentVersion+" · 构建 "+Updates.CurrentBuild,12,Mint),Text("游戏版本信息来自 Mojang / Microsoft。社区项目与图标、纹理归各自作者所有，感谢每一位创作者。",12,Muted),Row(Button("版本更新",()=>Show("updates")),Button("查看更新历史",()=>Show("updates"))))));
 }
}
