using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace LumaLauncher;
public partial class MainWindow
{
 readonly BedrockCatalog bedrockCatalog=new();List<BedrockApp> bedrockApps=[];bool detectingBedrock;
 bool IsBedrock=>settings.Edition=="bedrock";
 void EditionClick(object sender,RoutedEventArgs e)
 {
  settings.Edition=IsBedrock?"java":"bedrock";settings.Save();UpdateEditionUi();
  if(page=="home"||DownloadCategory(page)||page is "install" or "resource-detail" or "bedrock-release" or "bedrock-resource")Show(page is "install" or "resource-detail" or "bedrock-release" or "bedrock-resource"?lastDownload:page);
  if(!IsBedrock&&manifest==null)_=LoadManifest();
  Status(IsBedrock?"已切换至基岩版 · 下载任务与设置共用":"已切换至 Java 版 · 已保留原有游戏选择");
 }
 void UpdateEditionUi()
 {
  EditionCaption.Text=IsBedrock?"MINECRAFT BEDROCK EDITION":"MINECRAFT JAVA EDITION";
  EditionSwitch.Content=IsBedrock?"BEDROCK  ⇄":"JAVA  ⇄";EditionSwitch.ToolTip=IsBedrock?"切换为 Java 版":"切换为基岩版";
  NavRelease.Content=IsBedrock?"基岩版本":"原版游戏";NavMod.Content=IsBedrock?"附加包":"模组";NavModpack.Content=IsBedrock?"地图 / 模板":"整合包";NavResourcepack.Content=IsBedrock?"材质 / 资源包":"资源包";NavShader.Content=IsBedrock?"光影 / PBR":"光影包";
  AccountBadge.Text=IsBedrock?"Xbox 账号在游戏内登录":settings.UseMicrosoft?(Accounts.Load()?.Name??"尚未登录")+" · 正版":string.IsNullOrWhiteSpace(settings.PlayerName)?"等待创建离线档案":settings.PlayerName+" · 离线";
 }
 string BedrockCategory(string type)=>type switch{"mod"=>"附加包","modpack"=>"地图与模板","shader"=>"光影与 PBR",_=>"材质与资源包"};
 async Task DetectBedrock()
 {
  if(detectingBedrock)return;detectingBedrock=true;
  try{bedrockApps=await Bedrock.Detect();Status(bedrockApps.Count==0?"尚未检测到已安装的基岩版，可通过 Microsoft Store 安装":"已找到 "+bedrockApps.Count+" 个基岩客户端");}
  catch(Exception ex){Status(ex.Message);}
  finally{detectingBedrock=false;if(IsBedrock&&page=="home")BedrockHome();}
 }
 void BedrockHome()
 {
  PageContent.Children.Clear();Heading("同一个微光，另一片世界。","基岩版 · 与好友相遇，继续你的冒险。");
  var intro=Column(Text("MINECRAFT",12,Mint),Text("BEDROCK EDITION",30),Text("正式版与 Preview 独立识别，使用游戏内的 Microsoft / Xbox 账号。",12,Muted));
  PageContent.Children.Add(Card(intro));
  var choices=new ComboBox{ItemsSource=bedrockApps,MinWidth=240};choices.SelectedItem=bedrockApps.FirstOrDefault(x=>x.AppId==settings.BedrockAppId)??bedrockApps.FirstOrDefault();
  choices.SelectionChanged+=(_,_)=>{if(choices.SelectedItem is BedrockApp app){settings.BedrockAppId=app.AppId;settings.Save();}};
  var main=Column(Text("当前游戏",18),Text(detectingBedrock?"正在检测设备上的正式版与预览版…":bedrockApps.Count==0?"尚未安装基岩版":"已检测到的 Windows 基岩客户端",12,Muted));
  if(bedrockApps.Count>0)main.Children.Add(choices);
  var launch=Button(bedrockApps.Count>0?"▶  启动基岩版":"↓  安装基岩版",()=>{if(choices.SelectedItem is BedrockApp app){Bedrock.Launch(app);Status("已请求 Windows 打开 "+app.Name+"，游戏内完成账号登录。");}else Open(Bedrock.StableStore);},true);launch.Padding=new(26,15,26,15);
  main.Children.Add(Row(launch,AsyncButton(detectingBedrock?"正在检测…":"重新检测",DetectBedrock),Button("安装 Preview",()=>Open(Bedrock.PreviewStore))));
  main.Children.Add(Text("安装与更新由 Microsoft Store / Xbox 管理。已安装的游戏通过系统入口启动。",11,Muted));PageContent.Children.Add(Card(main));
  PageContent.Children.Add(Card(Column(Text("管理你的内容",18),Row(Button("导入附加包 / 地图",ImportBedrockDialog),Button("打开游戏数据",()=>{var paths=Bedrock.DataFolders();if(paths.Count==0)throw new IOException("还没有找到基岩游戏数据，请安装游戏并至少打开一次。");Open(paths[0]);}),Button("下载资源",()=>Show("mod")),Button("浏览下载文件",()=>{var folder=Path.Combine(Settings.Storage,"bedrock","downloads");Directory.CreateDirectory(folder);Open(folder);})),Text("支持 .mcpack、.mcaddon、.mcworld 和 .mctemplate。导入后可在游戏内的资源或世界设置中启用。",12,Muted))));
  if(!detectingBedrock&&bedrockApps.Count==0)_=DetectBedrockOnce();
 }
 bool bedrockDetected;
 async Task DetectBedrockOnce(){if(bedrockDetected)return;bedrockDetected=true;await DetectBedrock();}
 void ImportBedrockDialog()
 {
  var dialog=new OpenFileDialog{Title="导入基岩资源",Filter="基岩资源|*.mcpack;*.mcaddon;*.mcworld;*.mctemplate",Multiselect=false};if(dialog.ShowDialog(this)!=true)return;Bedrock.Import(dialog.FileName);Status("已请求游戏导入资源，请在游戏中查看结果。");
 }
 void BedrockVersions()
 {
  Heading("基岩版本","从 Mojang 官方获取更新记录，正式版与 Preview 使用各自的安装入口。");
  var list=new StackPanel();var filter=new TextBox{ToolTip="搜索版本号或更新标题"};bool preview=false;List<BedrockRelease> releases=[];
  void Render()
  {
   list.Children.Clear();if(preview)
   {list.Children.Add(Card(Column(Text("Minecraft Preview",23),Text("独立安装的预览客户端，可体验开发中的功能。最新可用版本由 Microsoft Store 提供。",12,Muted),Row(Button("安装 / 更新 Preview",()=>Open(Bedrock.PreviewStore),true),Button("Preview 官方说明",()=>Open("https://www.minecraft.net/en-us/article/minecraft-preview"))))));return;}
   var matches=releases.Where(x=>filter.Text.Trim()==""||(x.Version+" "+x.Title).Contains(filter.Text.Trim(),StringComparison.OrdinalIgnoreCase)).ToList();
   foreach(var release in matches)
   {
    var title=Column(Text(release.Version,19),Text(release.Title+" · "+release.Date,11,Muted));var row=new Grid();row.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});row.Children.Add(title);var details=Button("更新内容 ›",()=>BedrockReleaseDetails(release));Grid.SetColumn(details,1);row.Children.Add(details);list.Children.Add(Card(row));
   }
   if(releases.Count>0&&matches.Count==0)list.Children.Add(Card(Text("没有匹配的更新记录。",12,Muted)));
  }
  PageContent.Children.Add(Card(Column(Row(Button("正式版",()=>{preview=false;Render();},true),Button("预览版",()=>{preview=true;Render();}),Button("安装 / 更新正式版",()=>Open(Bedrock.StableStore)),Button("导入已有资源",ImportBedrockDialog)),Text("官方渠道安装当前最新版；下面的历史条目用于查看更新内容。",11,Muted),filter)));
  var status=Text("正在获取官方基岩版本记录…",12,Muted);PageContent.Children.Add(status);status.Margin=new(0,0,0,15);PageContent.Children.Add(list);searchCancel=new();var ct=searchCancel.Token;filter.TextChanged+=(_,_)=>Render();
  async Task Load(){try{releases=await bedrockCatalog.Releases(ct);ct.ThrowIfCancellationRequested();status.Text="Mojang 官方 · "+releases.Count+" 条版本记录";Render();}catch(OperationCanceledException){}catch(Exception ex){if(!ct.IsCancellationRequested)status.Text="版本记录暂不可用："+ex.Message;}}
  _=Load();
 }
 void BedrockReleaseDetails(BedrockRelease release)
 {
  Show("bedrock-release");PageContent.Children.Add(Button("‹  返回基岩版本",()=>Show("release")));Heading(release.Version,release.Title+" · "+release.Date);
  PageContent.Children.Add(Card(Column(Text("通过官方渠道安装",18),Text("此页展示历史更新内容。Microsoft Store 将安装或更新到当前可用正式版。",12,Muted),Row(Button("安装 / 更新最新正式版",()=>Open(Bedrock.StableStore),true),Button("安装 Preview",()=>Open(Bedrock.PreviewStore))))));
  var text=Text("正在加载官方更新内容…",13,Muted);PageContent.Children.Add(Card(text));searchCancel=new();var ct=searchCancel.Token;
  async Task Load(){try{var notes=await bedrockCatalog.Notes(release,ct);ct.ThrowIfCancellationRequested();text.Text=notes.Length>40000?notes[..40000]+"…":notes;}catch(OperationCanceledException){}catch{if(!ct.IsCancellationRequested)text.Text=release.Summary==""?"更新内容暂不可用，请稍后重试。":release.Summary;}}_=Load();
 }
 void BedrockResources(string type)
 {
  Heading(BedrockCategory(type),"仅浏览基岩来源。下载文件后，可交给游戏导入。");
  var query=new TextBox{MinWidth=230};var source=new ComboBox{ItemsSource=new[]{"GitHub Releases","CurseForge"},SelectedIndex=0,MinWidth=190};
  var list=new StackPanel();var pager=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Center};var info=Text("正在获取基岩资源…",12,Muted);int current=0;
  async Task Search(int target)
  {
   searchCancel?.Cancel();searchCancel=new();var ct=searchCancel.Token;list.Children.Clear();pager.Children.Clear();info.Text="正在获取基岩资源…";
   try
   {
    var result=await bedrockCatalog.Search(type,query.Text.Trim(),source.SelectedItem?.ToString()??"GitHub Releases",settings.CurseForgeKey,target,ct);ct.ThrowIfCancellationRequested();current=target;
    info.Text=result.Notice==""?"按下载量排序 · "+result.Total+" 个项目":result.Notice;
    foreach(var hit in result.Hits)
    {
     var icon=new Image{Width=46,Height=46};var placeholder=Text("◇",28,Mint);var frame=new Grid{Width=50,Height=50,Margin=new(0,0,15,0)};frame.Children.Add(placeholder);frame.Children.Add(icon);_=LoadProjectIcon(hit.IconUrl,icon,placeholder,ct);
     var body=Column(Text(hit.Title,17),Text(hit.Description,11,Muted),Text((hit.Source=="GitHub Releases"?"★ ":"↓ ")+DownloadNumber(hit.Downloads)+" · "+hit.Source,11,Mint));var row=new Grid();row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});row.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});row.Children.Add(frame);Grid.SetColumn(body,1);row.Children.Add(body);var select=Button("查看文件 ›",()=>BedrockResourceDetails(hit,type));select.Margin=new(12,0,0,0);Grid.SetColumn(select,2);row.Children.Add(select);list.Children.Add(Card(row));
    }
    if(result.Hits.Count==0)list.Children.Add(Card(Text("没有匹配项目，可调整关键词或打开资源站浏览。",12,Muted)));
    var prev=AsyncButton("‹ 上一页",()=>Search(current-1));prev.IsEnabled=current>0;var next=AsyncButton("下一页 ›",()=>Search(current+1));next.IsEnabled=(current+1)*10<result.Total;pager.Children.Add(prev);pager.Children.Add(Text("第 "+(current+1)+" 页",12,Muted));pager.Children.Add(next);
   }catch(OperationCanceledException){}catch(Exception ex){if(!ct.IsCancellationRequested)info.Text=ex.Message;}
  }
  var filters=Column(Text("名称",12,Muted),query,Text("来源",12,Muted),source,Row(AsyncButton("搜索",()=>Search(0),true),Button("CurseForge 基岩站 ↗",()=>Open("https://www.curseforge.com/minecraft-bedrock")),Button("MCPEDL ↗",()=>Open("https://mcpedl.com/")),Button("导入本地资源",ImportBedrockDialog)));
  PageContent.Children.Add(Card(filters));PageContent.Children.Add(info);info.Margin=new(0,0,0,16);PageContent.Children.Add(list);PageContent.Children.Add(pager);source.SelectionChanged+=async(_,_)=>await Search(0);query.KeyDown+=async(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter)await Search(0);};_=Search(0);
 }
 void BedrockResourceDetails(ProjectHit hit,string type)
 {
  Show("bedrock-resource");PageContent.Children.Add(Button("‹  返回"+BedrockCategory(type),()=>Show(type)));Heading(hit.Title,hit.Description);
  PageContent.Children.Add(Card(Column(Text(hit.Source+" · "+hit.Author,13,Mint),Row(Button("项目主页 ↗",()=>Open(hit.Url)),Button("复制名称",()=>Clipboard.SetText(hit.Title))),Text("请在项目说明中确认支持的基岩游戏版本。ZIP 可保存；基岩格式可交给游戏导入。",12,Muted))));
  var status=Text("正在读取发行附件…",12,Muted);PageContent.Children.Add(status);var list=new StackPanel();PageContent.Children.Add(list);searchCancel=new();var ct=searchCancel.Token;
  Task Download(ResourceFile file,bool import)
  {
   string path;var folder=Path.Combine(Settings.Storage,"bedrock","downloads");Directory.CreateDirectory(folder);
   if(import)path=Network.SafePath(folder,Path.GetFileName(file.Name));else{var dialog=new SaveFileDialog{Title="保存基岩资源",InitialDirectory=folder,FileName=Path.GetFileName(file.Name),Filter="基岩资源|*.mcpack;*.mcaddon;*.mcworld;*.mctemplate;*.zip|所有文件|*.*"};if(dialog.ShowDialog(this)!=true)return Task.CompletedTask;path=dialog.FileName;}
   return Run("基岩资源 · "+hit.Title+" · "+file.Name,async t=>{await resources.SaveFile(file,path,t);if(import)Bedrock.ValidatePack(path);},()=>{if(import){Bedrock.Import(path);Status("已请求游戏导入，请在游戏内查看结果。");}});
  }
  async Task Load()
  {
   try
   {
    var files=(await resources.Files(hit,"","",settings.CurseForgeKey,ct)).Where(x=>BedrockCatalog.AllowedFile(x.Name)).Take(60).ToList();ct.ThrowIfCancellationRequested();status.Text=files.Count==0?"此项目暂无可下载的基岩发行附件，可前往项目主页查看。":"找到 "+files.Count+" 个基岩附件";
    foreach(var file in files){var download=AsyncButton("保存文件",()=>Download(file,false));var import=AsyncButton("下载并导入",()=>Download(file,true),true);download.IsEnabled=file.Url!="";import.IsEnabled=file.Url!=""&&Bedrock.Importable(file.Name);list.Children.Add(Card(Column(Text(file.Name,15),Text(file.Label+" · "+(file.Size/1048576.0).ToString("0.##")+" MB",11,Muted),Row(import,download))));}
   }catch(OperationCanceledException){}catch(Exception ex){if(!ct.IsCancellationRequested)status.Text=ex.Message;}
  }_=Load();
 }
}
