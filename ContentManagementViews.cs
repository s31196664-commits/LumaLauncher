using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace LumaLauncher;
public partial class MainWindow
{
 async Task ValidateLocalMod(LocalVersion version,LocalItem item)
 {
  if(!LocalContent.Fits(item,version))throw new IOException("模组加载器与当前游戏不匹配："+item.Name+"（"+item.Loaders+"）");var existing=Compatibility.InstalledShaders(version,true);
  if(item.Id=="iris"&&existing.Contains("OptiFine")||item.Id=="optifine"&&existing.Contains("Iris"))throw new IOException("Iris 与 OptiFine 不能同时启用，请先禁用另一种光影加载器。");
  if(item.Id=="optifine")await compatibility.Validate(version.Minecraft,version.Loader,LocalContent.LoaderVersion(version),"optifine",item.Path,"",CancellationToken.None);
 }
 void BuildContentManager(LocalVersion version,string type)
 {
  searchCancel=new();var ct=searchCancel.Token;var title=type=="mod"?"Mod":type=="shader"?"光影":"资源包";var folder=Path.Combine(version.GameDir,LocalContent.Folder(type));
  var search=new TextBox{ToolTip="搜索名称 / 描述 / 标识 / 文件名",MinWidth=300};var filter=new ComboBox{ItemsSource=new[]{"全部","已启用","已禁用"},SelectedIndex=0,Width=130};var searchRow=Row(Text("搜索 "+title,12,Muted),search,filter);searchRow.Margin=new(0);foreach(FrameworkElement child in searchRow.Children){child.Margin=new(0,0,10,0);child.VerticalAlignment=VerticalAlignment.Center;}var searchCard=Card(searchRow);searchCard.Padding=new(14);PageContent.Children.Add(searchCard);var list=new StackPanel();var info=Text("正在读取本地资源…",12,Muted);var chosen=new HashSet<LocalItem>();List<LocalItem> items=[];int visible=80;
  void Folder(){Directory.CreateDirectory(folder);Open(folder);}
  async Task Import()
  {
   var dialog=new OpenFileDialog{Title="从文件安装 "+title,Filter=type=="mod"?"Mod 文件|*.jar":"资源压缩包|*.zip",Multiselect=true};if(dialog.ShowDialog(this)!=true)return;var files=dialog.FileNames;
   await Run("导入 "+title+" · "+version.Id,async t=>{int done=0;foreach(var file in files){t.Cancellation.Token.ThrowIfCancellationRequested();if(type=="mod")await ValidateLocalMod(version,LocalContent.Read(file,type));LocalContent.Import(version,type,file,t.Cancellation.Token);t.Detail=Path.GetFileName(file);t.Percent=100.0*++done/files.Length;}},()=>{if(page=="manage")ManagePage(type);},download:false);
  }
  async Task Toggle(IEnumerable<LocalItem> selection,bool enabled)
  {
   var selected=selection.ToList();if(selected.Count==0)return;await Run((enabled?"启用":"禁用")+title+" · "+version.Id,async t=>{foreach(var item in selected){t.Cancellation.Token.ThrowIfCancellationRequested();if(enabled&&type=="mod")await ValidateLocalMod(version,item);LocalContent.SetEnabled(version,type,item,enabled);t.Detail=item.Name;}},()=>{if(page=="manage")ManagePage(type);},download:false);
  }
  async Task Archive(IEnumerable<LocalItem> selection)
  {
   var selected=selection.ToList();if(selected.Count==0)return;if(MessageBox.Show(this,"将选中的 "+selected.Count+" 个"+title+"移至该实例的 .luma-backup 文件夹，保留文件备份。继续？","移出资源",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
   await Run("移出 "+title+" · "+version.Id,t=>{foreach(var item in selected){t.Cancellation.Token.ThrowIfCancellationRequested();LocalContent.Archive(version,type,item);t.Detail=item.Name;}return Task.CompletedTask;},()=>{if(page=="manage")ManagePage(type);},download:false);
  }
  IEnumerable<LocalItem> Filtered()=>items.Where(item=>(filter.SelectedIndex==0||filter.SelectedIndex==1&&item.Enabled||filter.SelectedIndex==2&&!item.Enabled)&&(ResourceChinese.Name(item.Name,item.Id)+" "+item.Description+" "+item.Id+" "+Path.GetFileName(item.Path)).Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase));
  void Render()
  {
   list.Children.Clear();var filtered=Filtered().ToList();info.Text=$"全部 {items.Count} · 已启用 {items.Count(x=>x.Enabled)} · 已禁用 {items.Count(x=>!x.Enabled)} · 已选 {chosen.Count}";int index=0;
   foreach(var item in filtered.Take(visible))
   {
    var check=new CheckBox{IsChecked=chosen.Contains(item),VerticalAlignment=VerticalAlignment.Center,Margin=new(0,0,11,0),ToolTip="选择此文件"};check.Click+=(_,_)=>{if(check.IsChecked==true)chosen.Add(item);else chosen.Remove(item);info.Text=$"全部 {items.Count} · 已启用 {items.Count(x=>x.Enabled)} · 已禁用 {items.Count(x=>!x.Enabled)} · 已选 {chosen.Count}";};
    var picture=new Grid{Width=42,Height=42,Margin=new(0,0,13,0)};var placeholder=Text(type=="mod"?"◇":type=="shader"?"☼":"▧",24,Mint);placeholder.VerticalAlignment=VerticalAlignment.Center;placeholder.HorizontalAlignment=HorizontalAlignment.Center;picture.Children.Add(placeholder);
    if(item.Icon!=null)try{using var stream=new MemoryStream(item.Icon);var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.DecodePixelWidth=64;bitmap.StreamSource=stream;bitmap.EndInit();bitmap.Freeze();picture.Children.Add(new Image{Source=bitmap,Stretch=Stretch.Uniform});placeholder.Visibility=Visibility.Collapsed;}catch{}
    var translated=type=="mod"?ResourceChinese.Find(item.Name,item.Id):null;var name=Text((translated!=null?ResourceChinese.Name(item.Name,item.Id):item.Name)+(item.Version!=""?"   ·   "+item.Version:"")+(item.Enabled?"":"   ·   已禁用"),14,item.Enabled?null:Muted);name.TextTrimming=TextTrimming.CharacterEllipsis;name.TextWrapping=TextWrapping.NoWrap;var desc=Text(translated?.Description??(item.Description==""?Path.GetFileName(item.Path):item.Description),11,Muted);desc.ToolTip=item.Description;desc.TextWrapping=TextWrapping.NoWrap;desc.TextTrimming=TextTrimming.CharacterEllipsis;var detail=Text((item.Loaders!=""?item.Loaders+" · ":"")+Path.GetFileName(item.Path),10,Muted);detail.TextWrapping=TextWrapping.NoWrap;detail.TextTrimming=TextTrimming.CharacterEllipsis;
    var row=new Grid();foreach(var width in new[]{GridLength.Auto,GridLength.Auto,new GridLength(1,GridUnitType.Star),new GridLength(80),new GridLength(70)})row.ColumnDefinitions.Add(new(){Width=width});row.Children.Add(check);Grid.SetColumn(picture,1);row.Children.Add(picture);var texts=Column(name,desc,detail);Grid.SetColumn(texts,2);row.Children.Add(texts);var toggle=AsyncButton(item.Enabled?"禁用":"启用",()=>Toggle(new[]{item},!item.Enabled));toggle.Padding=new(10,8,10,8);toggle.Margin=new(8,0,0,0);toggle.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(toggle,3);row.Children.Add(toggle);var archive=AsyncButton("移出",()=>Archive(new[]{item}));archive.Padding=new(10,8,10,8);archive.Margin=new(8,0,0,0);archive.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(archive,4);row.Children.Add(archive);var card=Card(row);card.Padding=new(14,12,14,12);card.Margin=new(0,0,0,7);Entrance(card,index++);list.Children.Add(card);
   }
   if(filtered.Count==0)list.Children.Add(Card(Text("暂无匹配的本地"+title+"，可从文件安装或下载新的资源。",13,Muted)));if(filtered.Count>visible)list.Children.Add(Button("显示更多",()=>{visible+=80;Render();}));
  }
  var tools=Row(Button("打开文件夹",Folder),AsyncButton("从文件安装",Import),Button("下载新"+title,()=>Show(type)),Button("全选 / 清空",()=>{var filtered=Filtered().ToList();if(filtered.All(chosen.Contains))chosen.Clear();else foreach(var item in filtered)chosen.Add(item);Render();}),AsyncButton("启用所选",()=>Toggle(chosen,true)),AsyncButton("禁用所选",()=>Toggle(chosen,false)),AsyncButton("移出所选",()=>Archive(chosen)),Button("刷新",()=>ManagePage(type)));tools.Margin=new(0);foreach(Button button in tools.Children){button.Padding=new(12,10,12,10);button.Margin=new(0,0,7,4);}var toolsCard=Card(tools);toolsCard.Padding=new(14,14,7,10);PageContent.Children.Add(toolsCard);PageContent.Children.Add(info);info.Margin=new(0,0,0,12);PageContent.Children.Add(list);
  search.TextChanged+=(_,_)=>{visible=80;Render();};filter.SelectionChanged+=(_,_)=>{visible=80;Render();};
  async Task Load(){try{items=await Task.Run(()=>LocalContent.Scan(version,type,ct),ct);ct.ThrowIfCancellationRequested();Render();}catch(OperationCanceledException){}catch(Exception ex){if(!ct.IsCancellationRequested)info.Text="读取失败："+ex.Message;}}_ = Load();
 }
}
