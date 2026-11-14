using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Data;
using System.Windows.Documents;
using Microsoft.Win32;

namespace LumaLauncher;
public partial class MainWindow
{
 readonly Loaders loaders=new();
 record BrowseState(string Query,string Game,string Source,string Loader,int Page,string Category="");
 readonly Dictionary<string,BrowseState> browseStates=new();
 void Entrance(FrameworkElement element,int index=0)
 {
  if(!settings.Animations||!SystemParameters.ClientAreaAnimation)return;var group=new TransformGroup();group.Children.Add(new ScaleTransform(1,1));var translate=new TranslateTransform();group.Children.Add(translate);element.RenderTransform=group;element.RenderTransformOrigin=new(.5,.5);
  var delay=TimeSpan.FromMilliseconds(Math.Min(Math.Max(index,0)*23,180));element.Opacity=0;element.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(260)){BeginTime=delay});translate.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(10,0,TimeSpan.FromMilliseconds(340)){BeginTime=delay,EasingFunction=new QuarticEase{EasingMode=EasingMode.EaseOut}});
 }
 void HoverRow(Border row)
 {
  row.Cursor=Cursors.Hand;row.RenderTransformOrigin=new(.5,.5);row.BorderBrush=Brush("#293649");row.BorderThickness=new(1);
  row.MouseEnter+=(_,_)=>{row.BorderBrush=Brush("#527C70");if(settings.Animations&&row.RenderTransform is TransformGroup group&&group.Children[0] is ScaleTransform scale){scale.BeginAnimation(ScaleTransform.ScaleXProperty,new DoubleAnimation(1.004,TimeSpan.FromMilliseconds(170)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});scale.BeginAnimation(ScaleTransform.ScaleYProperty,new DoubleAnimation(1.012,TimeSpan.FromMilliseconds(170)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});}};
  row.MouseLeave+=(_,_)=>{row.BorderBrush=Brush("#293649");if(settings.Animations&&row.RenderTransform is TransformGroup group&&group.Children[0] is ScaleTransform scale){scale.BeginAnimation(ScaleTransform.ScaleXProperty,new DoubleAnimation(1,TimeSpan.FromMilliseconds(220)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});scale.BeginAnimation(ScaleTransform.ScaleYProperty,new DoubleAnimation(1,TimeSpan.FromMilliseconds(220)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});}};
 }
 static string DownloadNumber(long n)=>n>=100000000?(n/100000000.0).ToString("0.##")+" 亿":n>=10000?(n/10000.0).ToString("0.##")+" 万":n.ToString("N0");
 void ResourcesPage(string type)
 {
  Heading(CategoryTitle(type),type=="mod"?"发现下一份灵感。热门模组、中文名称和简介，一起找到适合你的玩法。":"发现下一份灵感。按下载量推荐，筛选适合你的游戏资源。");
  browseStates.TryGetValue(type,out var previous);var query=new TextBox{Text=previous?.Query??"",MinWidth=200};var game=new TextBox{Text=previous?.Game??"全部",MinWidth=200};var source=new ComboBox{ItemsSource=new[]{"全部","Modrinth","CurseForge","GitHub Releases"},SelectedIndex=0,MinWidth=170};var loader=new ComboBox{ItemsSource=new[]{"全部","Forge","Fabric","NeoForge","Quilt"},SelectedIndex=0,MinWidth=170};if(previous!=null){source.SelectedItem=previous.Source;if(type=="mod"&&loader.Items.Contains(previous.Loader))loader.SelectedItem=previous.Loader;}
  game.GotKeyboardFocus+=(_,_)=>{if(game.Text=="全部")game.SelectAll();};
  var allCategory=new ResourceCategory("全部","","不限");var category=new ComboBox{ItemsSource=new[]{allCategory},SelectedIndex=0,MinWidth=170};var versionLoader=new Grid();versionLoader.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});versionLoader.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});game.MinWidth=loader.MinWidth=0;game.Margin=new(0,0,type=="mod"?10:0,0);Grid.SetColumn(loader,1);versionLoader.Children.Add(game);if(type=="mod")versionLoader.Children.Add(loader);else Grid.SetColumnSpan(game,2);loader.ToolTip="模组加载器，与右侧的内容类型分别筛选";
  var groupText=new FrameworkElementFactory(typeof(TextBlock));groupText.SetBinding(TextBlock.TextProperty,new Binding("Name"));groupText.SetValue(TextBlock.ForegroundProperty,Muted);groupText.SetValue(TextBlock.FontSizeProperty,10.0);groupText.SetValue(TextBlock.MarginProperty,new Thickness(12,9,0,4));category.GroupStyle.Add(new GroupStyle{HeaderTemplate=new DataTemplate{VisualTree=groupText}});
  var filters=new Grid{Margin=new(0,0,0,10)};foreach(var width in new[]{new GridLength(76),new GridLength(1,GridUnitType.Star),new GridLength(24),new GridLength(48),new GridLength(220)})filters.ColumnDefinitions.Add(new(){Width=width});filters.RowDefinitions.Add(new(){Height=new GridLength(48)});filters.RowDefinitions.Add(new(){Height=new GridLength(48)});
  void FilterCell(UIElement element,int row,int col){Grid.SetRow(element,row);Grid.SetColumn(element,col);if(element is FrameworkElement control)control.VerticalAlignment=VerticalAlignment.Center;filters.Children.Add(element);}
  game.ToolTip="输入任意游戏版本，例如 1.20.1；填写全部或留空时不限制版本。";FilterCell(Text("名称",12,Muted),0,0);FilterCell(query,0,1);FilterCell(Text(type=="mod"?"版本 / 加载器":"游戏版本",11,Muted),1,0);FilterCell(versionLoader,1,1);FilterCell(Text("来源",12,Muted),0,3);FilterCell(source,0,4);FilterCell(Text("类型",12,Muted),1,3);FilterCell(category,1,4);
  var results=new StackPanel();var pager=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Center,Margin=new(0,16,0,18)};var message=Text("正在加载热门资源…",11,Muted);var progress=new ProgressBar{IsIndeterminate=true,Height=3,Margin=new(0,0,0,12)};int current=0;const int size=12;bool resetting=false,loadingCategories=false;string activeQuery="",activeGame="",activeSource="全部",activeLoader="",activeCategory="";Border? filterCard=null;int categoryRevision=0;
  async Task<bool> LoadCategories(string preferred="")
  {
   int revision=++categoryRevision;loadingCategories=true;category.IsEnabled=false;category.ItemsSource=new[]{allCategory};category.SelectedIndex=0;
   try
   {
    using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(20));var choices=await resources.Categories(type,source.SelectedItem?.ToString()??"全部",settings.CurseForgeKey,timeout.Token);
    if(revision!=categoryRevision||filterCard==null||!PageContent.Children.Contains(filterCard))return false;
    var items=new[]{allCategory}.Concat(choices).ToList();var view=CollectionViewSource.GetDefaultView(items);view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(ResourceCategory.Group)));category.ItemsSource=view;category.SelectedItem=items.FirstOrDefault(x=>x.Value==preferred)??allCategory;category.ToolTip=source.SelectedIndex==3?"GitHub 不提供内容类型筛选":"分类由资源站实时提供";return true;
   }
   catch(Exception){if(revision==categoryRevision)category.ToolTip="分类列表暂不可用，可重新选择来源重试；"+(type=="mod"?"名称、版本和加载器":"名称和版本")+"筛选仍可使用。";return revision==categoryRevision&&filterCard!=null&&PageContent.Children.Contains(filterCard);}
   finally{if(revision==categoryRevision){loadingCategories=false;category.IsEnabled=true;}}
  }
  async Task Search(int target,bool apply)
  {
   if(apply){activeQuery=query.Text.Trim();activeGame=LumaLauncher.Resources.FilterValue(game.Text);activeSource=source.SelectedItem?.ToString()??"全部";activeLoader=type!="mod"?"":LumaLauncher.Resources.FilterValue(loader.SelectedItem?.ToString()??"").ToLowerInvariant();activeCategory=(category.SelectedItem as ResourceCategory)?.Value??"";}
   searchCancel?.Cancel();searchCancel=new();var token=searchCancel.Token;results.Children.Clear();pager.Children.Clear();progress.Visibility=Visibility.Visible;message.Text="正在加载…";
   try
   {
    var data=await resources.SearchPage(activeQuery,type,activeSource,settings.CurseForgeKey,activeGame,activeLoader,target,size,token,activeCategory);token.ThrowIfCancellationRequested();current=target;browseStates[type]=new(activeQuery,activeGame==""?"全部":activeGame,activeSource,loader.SelectedItem?.ToString()??"全部",current,activeCategory);
    message.Text=$"共 {data.Total:N0} 个结果 · 按下载量排序 · "+(Selected==null?"无实例，下载时选择保存位置":"安装目标："+Selected.Id)+(data.Notice!=""?" · "+data.Notice:"");
    int index=0;foreach(var hit in data.Hits)
    {
     var row=new Grid();row.ColumnDefinitions.Add(new(){Width=new GridLength(62)});row.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});row.ColumnDefinitions.Add(new(){Width=new GridLength(82)});
     var icon=new Image{Width=48,Height=48,Stretch=Stretch.Uniform};var placeholder=new TextBlock{Text=hit.Title.Length>0?hit.Title[..1]:"◇",FontSize=22,Foreground=Mint,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};var iconGrid=new Grid();iconGrid.Children.Add(placeholder);iconGrid.Children.Add(icon);row.Children.Add(new Border{Width=48,Height=48,Background=Brush("#2B3A44"),CornerRadius=new(9),ClipToBounds=true,Child=iconGrid,HorizontalAlignment=HorizontalAlignment.Left});_ = LoadProjectIcon(hit.IconUrl,icon,placeholder,token);
     var translation=ResourceChinese.Find(hit);var title=Text(translation?.Chinese??hit.Title,15);title.FontWeight=FontWeights.SemiBold;
     if(translation!=null&&translation.Chinese!=hit.Title)title.Inlines.Add(new Run("  ｜  "+hit.Title){Foreground=Muted,FontSize=11,FontWeight=FontWeights.Normal});
     title.ToolTip=hit.Title;title.TextWrapping=TextWrapping.NoWrap;title.TextTrimming=TextTrimming.CharacterEllipsis;var desc=Text(translation?.Description??hit.Description,11,Muted);desc.ToolTip=hit.Description;desc.TextWrapping=TextWrapping.NoWrap;desc.TextTrimming=TextTrimming.CharacterEllipsis;desc.Margin=new(0,6,0,6);
     var meta=Text((translation!=null?translation.Tags+"  ·  ":"")+(hit.Loaders!=""?hit.Loaders+" · ":"")+(hit.Versions!=""?hit.Versions+" · ":"")+"↓ "+DownloadNumber(hit.Downloads)+(hit.Source=="GitHub Releases"?" stars":"")+" · "+hit.Source,10,Brush("#8BADA2"));meta.TextWrapping=TextWrapping.NoWrap;meta.TextTrimming=TextTrimming.CharacterEllipsis;var texts=Column(title,desc,meta);Grid.SetColumn(texts,1);row.Children.Add(texts);
     var button=AsyncButton("选择 ›",()=>SelectFile(hit));button.Padding=new(8,9,8,9);button.Margin=new(10,0,0,0);button.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(button,2);row.Children.Add(button);
     var card=Card(row);card.Padding=new(16,16,16,16);card.Margin=new(0,0,0,9);HoverRow(card);card.MouseLeftButtonUp+=async(s,e)=>{if(button.IsMouseOver)return;try{await SelectFile(hit);}catch(Exception ex){Error(ex);}};Entrance(card,index++);results.Children.Add(card);
    }
    if(data.Hits.Count==0)results.Children.Add(Card(Text("没有匹配的项目，请调整筛选或重置条件。",13,Muted)));
    var prev=AsyncButton("‹ 上一页",()=>Search(Math.Max(0,current-1),false));prev.IsEnabled=current>0;var next=AsyncButton("下一页 ›",()=>Search(current+1,false));next.IsEnabled=(current+1)*size<data.Total&&data.Hits.Count>0;pager.Children.Add(prev);var label=Text($"第 {current+1} / {Math.Max(1,(int)Math.Ceiling(data.Total/(double)size))} 页",12,Muted);label.Margin=new(18,12,18,0);pager.Children.Add(label);pager.Children.Add(next);OtherPage.ScrollToTop();
   }
   catch(OperationCanceledException){}catch(Exception ex){if(!token.IsCancellationRequested){message.Text=ex.Message;results.Children.Add(AsyncButton("重试",()=>Search(target,false)));}}
   finally{if(!token.IsCancellationRequested)progress.Visibility=Visibility.Collapsed;}
  }
  var controls=Row(AsyncButton("搜索",()=>Search(0,true),true),AsyncButton("重置条件",async()=>{resetting=true;query.Text="";game.Text="全部";source.SelectedIndex=0;loader.SelectedIndex=0;resetting=false;if(await LoadCategories())await Search(0,true);}));if(type=="modpack")controls.Children.Add(AsyncButton("安装已有整合包",ImportPackDialog));
  filterCard=Card(Column(filters,controls));PageContent.Children.Add(filterCard);PageContent.Children.Add(message);message.Margin=new(0,0,0,10);PageContent.Children.Add(progress);PageContent.Children.Add(results);PageContent.Children.Add(pager);
  query.KeyDown+=async(_,e)=>{if(e.Key==Key.Enter)await Search(0,true);};game.KeyDown+=async(_,e)=>{if(e.Key==Key.Enter)await Search(0,true);};source.SelectionChanged+=async(_,_)=>{if(!resetting){searchCancel?.Cancel();if(await LoadCategories()&&source.SelectedIndex!=3)await Search(0,true);}};loader.SelectionChanged+=async(_,_)=>{if(!resetting&&source.SelectedIndex!=3)await Search(0,true);};category.SelectionChanged+=async(_,_)=>{if(!resetting&&!loadingCategories&&source.SelectedIndex!=3)await Search(0,true);};async Task Initialize(){if(await LoadCategories(previous?.Category??""))await Search(previous?.Page??0,true);}_ = Initialize();
 }
 readonly SemaphoreSlim iconGate=new(4,4);
 async Task LoadProjectIcon(string url,Image image,TextBlock placeholder,CancellationToken ct)
 {
  if(string.IsNullOrWhiteSpace(url))return;try
  {
   Network.Https(url);await iconGate.WaitAsync(ct);byte[] bytes;
   try{var hash=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(url)));var path=Path.Combine(Settings.Data,"icons",hash+".img");if(File.Exists(path))bytes=await File.ReadAllBytesAsync(path,ct);else{using var response=await Network.Http.GetAsync(url,System.Net.Http.HttpCompletionOption.ResponseHeadersRead,ct);response.EnsureSuccessStatusCode();if(response.Content.Headers.ContentLength>2097152)return;await using var stream=await response.Content.ReadAsStreamAsync(ct);using var memory=new MemoryStream();var buffer=new byte[16384];int n;while((n=await stream.ReadAsync(buffer,ct))>0){if(memory.Length+n>2097152)return;memory.Write(buffer,0,n);}bytes=memory.ToArray();Directory.CreateDirectory(Path.GetDirectoryName(path)!);var temporary=path+"."+Guid.NewGuid().ToString("N")+".part";try{await File.WriteAllBytesAsync(temporary,bytes,ct);File.Move(temporary,path,true);}finally{if(File.Exists(temporary))File.Delete(temporary);}}}
   finally{iconGate.Release();}
   ct.ThrowIfCancellationRequested();using var input=new MemoryStream(bytes);var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.DecodePixelWidth=64;bitmap.StreamSource=input;bitmap.EndInit();bitmap.Freeze();image.Source=bitmap;placeholder.Visibility=Visibility.Collapsed;if(settings.Animations)image.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(220)));
  }catch{}
 }
 void TasksPage()
 {
  Heading("下载任务","删除进行中的任务会先取消下载；已完成的游戏和资源文件会保留。");
  var downloadTasks=transfers.Where(t=>t.IsDownload).ToList();if(downloadTasks.Count==0){Note("暂时没有下载任务","安装游戏、下载资源和手动文件补全，会显示在这里。");return;}
  foreach(var task in downloadTasks)
  {
   var status=Text("",12,Mint);status.SetBinding(TextBlock.TextProperty,new Binding("Status"){Source=task});var detail=Text("",11,Muted);detail.Margin=new(0,10,0,10);detail.SetBinding(TextBlock.TextProperty,new Binding("Detail"){Source=task});var bar=new ProgressBar{Minimum=0,Maximum=100,Margin=new(0,6,0,9)};bar.SetBinding(ProgressBar.ValueProperty,new Binding("Percent"){Source=task});
   var content=Column(Text(task.Name,17),status,detail,bar,Row(Button("取消",()=>{if(task.Status is "进行中" or "等待中")task.Cancellation.Cancel();}),Button("删除任务",()=>{task.Delete();transfers.Remove(task);Show("tasks");})));var card=Card(content);Entrance(card);PageContent.Children.Add(card);
  }
  PageContent.Children.Add(Button("删除已结束任务",()=>{foreach(var t in transfers.Where(t=>t.Status is "已完成" or "失败" or "已取消").ToList()){t.Delete();transfers.Remove(t);}Show("tasks");}));
 }
}
