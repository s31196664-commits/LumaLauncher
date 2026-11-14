using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Win32;

namespace LumaLauncher;
public partial class MainWindow
{
 Expander Fold(string title,TextBlock status,UIElement content)
 {
  var header=new Grid();header.ColumnDefinitions.Add(new(){Width=new GridLength(170)});header.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});var label=Text(title,15);label.FontWeight=FontWeights.SemiBold;label.VerticalAlignment=VerticalAlignment.Center;status.VerticalAlignment=VerticalAlignment.Center;status.Margin=new(0,0,15,0);header.Children.Add(label);Grid.SetColumn(status,1);header.Children.Add(status);
  var inner=new Border{Padding=new(19,0,19,17),Child=content};var host=new Border{Height=0,Opacity=0,ClipToBounds=true,Child=inner,IsHitTestVisible=false,IsEnabled=false};var fold=new Expander{Header=header,Content=host,HorizontalContentAlignment=HorizontalAlignment.Stretch};var card=Card(fold);card.Padding=new(0);card.Margin=new(0,0,0,10);fold.Tag=card;int revision=0;
  void Animate(bool expanded)
  {
   int current=++revision;double from=host.ActualHeight,fromOpacity=host.Opacity;host.BeginAnimation(HeightProperty,null);host.BeginAnimation(OpacityProperty,null);host.IsHitTestVisible=expanded;host.IsEnabled=expanded;
   if(!settings.Animations||!SystemParameters.ClientAreaAnimation){host.Height=expanded?double.NaN:0;host.Opacity=expanded?1:0;return;}
   inner.Measure(new Size(Math.Max(100,card.ActualWidth>0?card.ActualWidth:PageContent.ActualWidth),double.PositiveInfinity));double target=expanded?inner.DesiredSize.Height:0;host.Height=from;
   var animation=new DoubleAnimation(from,target,TimeSpan.FromMilliseconds(expanded?280:220)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}};animation.Completed+=(_,_)=>{if(current!=revision)return;host.BeginAnimation(HeightProperty,null);host.Height=expanded?double.NaN:0;};host.BeginAnimation(HeightProperty,animation);host.BeginAnimation(OpacityProperty,new DoubleAnimation(fromOpacity,expanded?1:0,TimeSpan.FromMilliseconds(180)));
  }
  fold.Expanded+=(_,_)=>Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{if(fold.IsExpanded)Animate(true);}));fold.Collapsed+=(_,_)=>Animate(false);return fold;
 }
 void AddFold(Expander fold)=>PageContent.Children.Add((Border)fold.Tag);
 Button FoldCancel(Expander fold,string title,Func<Task> clear)
 {
  var button=new Button{Content="×",Width=28,Height=28,Padding=new(0),FontSize=21,Foreground=Mint,Background=Brush("#2D403E"),Margin=new(0,0,8,0),Visibility=Visibility.Collapsed,ToolTip="取消选择 "+title};System.Windows.Automation.AutomationProperties.SetName(button,"取消选择 "+title);
  if(fold.Header is Grid header){header.ColumnDefinitions.Add(new(){Width=GridLength.Auto});Grid.SetColumn(button,2);header.Children.Add(button);}
  button.Click+=async(_,e)=>{e.Handled=true;button.IsEnabled=false;try{await clear();}catch(OperationCanceledException){}catch(Exception ex){Error(ex);}finally{button.IsEnabled=true;}};return button;
 }
 void ResourceDetailPage(ProjectHit hit)
 {
  Show("resource-detail");searchCancel=new();var ct=searchCancel.Token;var back=Button("‹  返回"+CategoryTitle(hit.Type),()=>Show(hit.Type));back.HorizontalAlignment=HorizontalAlignment.Left;back.Margin=new(0,0,0,16);PageContent.Children.Add(back);
  var icon=new Image{Width=64,Height=64};var placeholder=Text("◇",35,Mint);placeholder.HorizontalAlignment=HorizontalAlignment.Center;placeholder.VerticalAlignment=VerticalAlignment.Center;var iconGrid=new Grid{Width=64,Height=64,Margin=new(0,0,20,0)};iconGrid.Children.Add(placeholder);iconGrid.Children.Add(icon);_ = LoadProjectIcon(hit.IconUrl,icon,placeholder,ct);
  var translation=ResourceChinese.Find(hit);var header=new Grid();header.ColumnDefinitions.Add(new(){Width=GridLength.Auto});header.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});header.Children.Add(iconGrid);var details=Column(Text(translation?.Chinese??hit.Title,25),Text(translation!=null?hit.Title:hit.Author,12,Mint),Text(translation?.Description??hit.Description,12,Muted),Text("↓ "+DownloadNumber(hit.Downloads)+" · "+hit.Source+" · "+hit.Loaders,11,Mint));Grid.SetColumn(details,1);header.Children.Add(details);
  var links=Row(Button("转到 "+hit.Source+" ↗",()=>Open(hit.Url)),Button("转到 MC 百科 ↗",()=>Open("https://search.mcmod.cn/s?key="+Uri.EscapeDataString(hit.Title))),Button("复制名称",()=>{Clipboard.SetText(hit.Title);Status("已复制项目名称");}));
  var downloadTarget=Selected;var target=Text(downloadTarget==null?"没有当前实例 · 下载时选择保存位置":"当前实例："+downloadTarget.Id+" · "+downloadTarget.Kind+" · 匹配文件直接安装，不匹配时选择保存位置",11,Muted);PageContent.Children.Add(Card(Column(header,links,target)));
  var tabs=new WrapPanel();PageContent.Children.Add(Card(tabs));var status=Text("正在读取项目的版本与加载器信息…",12,Muted);status.Margin=new(0,0,0,14);PageContent.Children.Add(status);var groups=new StackPanel();PageContent.Children.Add(groups);
  Task DownloadFile(ResourceFile file)
  {
   var instance=downloadTarget;
   if(ResourceDestinations.InstallDirectly(hit,file,instance))return Run("安装 "+hit.Title+" · "+file.Name,async t=>{var current=Minecraft.Scan(instance!.Root).FirstOrDefault(v=>v.Id==instance.Id);if(current==null||current.Minecraft!=instance.Minecraft||current.Loader!=instance.Loader)throw new IOException("目标实例已移除或改变，请返回资源列表重新选择游戏。");await resources.Download(hit,file,instance,settings,t);});
   var folder=ResourceDestinations.DefaultDirectory(hit.Type,instance);Directory.CreateDirectory(folder);
   var dialog=new SaveFileDialog{Title=instance!=null&&hit.Type!="modpack"?"文件与当前实例不匹配，请选择保存位置":"选择资源保存位置",InitialDirectory=folder,FileName=Path.GetFileName(file.Name),Filter=hit.Type=="mod"?"Mod 文件|*.jar|所有文件|*.*":hit.Type=="modpack"?"整合包|*.mrpack;*.zip|所有文件|*.*":"资源文件|*.zip|所有文件|*.*",AddExtension=true,OverwritePrompt=true};
   if(dialog.ShowDialog(this)!=true)return Task.CompletedTask;var destination=dialog.FileName;
   return Run("下载 "+hit.Title+" · "+Path.GetFileName(destination),t=>resources.SaveFile(file,destination,t));
  }
  async Task Load()
  {
   try
   {
    var files=await resources.Files(hit,"","",settings.CurseForgeKey,ct);ct.ThrowIfCancellationRequested();var all=ResourceDetails.Groups(files,hit.Source);string selected="全部";int limit=24;
    void Render()
    {
     groups.Children.Clear();var filtered=all.Where(g=>selected=="全部"||g.Family==selected).ToList();status.Text=$"共 {files.Count:N0} 个文件 · {filtered.Count} 个版本分组"+(hit.Source=="CurseForge"?" · 展示接口返回的最近 50 个文件":hit.Source=="GitHub Releases"?" · GitHub 不提供游戏版本与加载器校验":" · 展开分组选择具体文件");
     int i=0;foreach(var group in filtered.Take(limit))
     {
      var content=new StackPanel();bool built=false;var count=Text(group.Files.Count+" 个文件",12,Muted);var fold=Fold(group.Title,count,content);fold.Expanded+=(_,_)=>
      {
       if(built)return;built=true;int visible=25;
       void RenderFiles()
       {
        content.Children.Clear();foreach(var file in group.Files.Take(visible))
        {
         var title=Text(file.Metadata.S("name",file.Label),13);var sub=Text(file.Name+" · "+(file.Size/1048576.0).ToString("0.##")+" MB · "+string.Join(" / ",ResourceDetails.Games(file,hit.Source).TakeLast(5)),10,Muted);sub.Margin=new(0,5,0,0);
         var row=new Grid{Margin=new(0,9,0,9)};row.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});row.ColumnDefinitions.Add(new(){Width=new GridLength(140)});row.Children.Add(Column(title,sub));
         var direct=ResourceDestinations.InstallDirectly(hit,file,downloadTarget);var available=file.Url!="";var button=AsyncButton(!available?"作者未开放下载":direct?"安装到游戏":"下载文件…",()=>DownloadFile(file),available);button.IsEnabled=available;button.ToolTip=!available?"可前往项目主页下载":direct?"安装到 "+ResourceDestinations.DefaultDirectory(hit.Type,downloadTarget):"打开保存窗口，自行选择位置；默认："+ResourceDestinations.DefaultDirectory(hit.Type,downloadTarget);button.VerticalAlignment=VerticalAlignment.Center;button.Margin=new(15,0,0,0);Grid.SetColumn(button,1);row.Children.Add(button);content.Children.Add(row);
        }
        if(group.Files.Count>visible)content.Children.Add(Button("显示更多文件",()=>{visible+=25;RenderFiles();}));
       }
       RenderFiles();
      };var card=(Border)fold.Tag;Entrance(card,i++);groups.Children.Add(card);
     }
     if(filtered.Count>limit)groups.Children.Add(Button("显示更多版本分组",()=>{limit+=24;Render();}));if(files.Count==0)groups.Children.Add(Card(Text("此项目没有可下载的发行附件，可打开项目主页查看。",13,Muted)));
    }
    var families=all.Select(g=>g.Family).Distinct().ToList();foreach(var family in new[]{"全部"}.Concat(families))
    {
     var button=Button(family,()=>{});button.Margin=new(0,0,8,5);button.Padding=new(14,9,14,9);button.Background=family==selected?Mint:Brush("#273346");button.Foreground=family==selected?Brush("#122D25"):Brush("#DCE3EF");
     button.Click+=(_,_)=>{selected=family;limit=24;foreach(Button b in tabs.Children){bool active=b==button;b.Background=active?Mint:Brush("#273346");b.Foreground=active?Brush("#122D25"):Brush("#DCE3EF");}Render();};tabs.Children.Add(button);
    }
    Render();
   }catch(OperationCanceledException){}catch(Exception ex){if(!ct.IsCancellationRequested){status.Text="读取失败："+ex.Message;groups.Children.Add(Button("重试",()=>ResourceDetailPage(hit)));}}
  }
  _ = Load();
 }
}
