using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;

namespace LumaLauncher;
public partial class MainWindow
{
 int versionChannel;string versionSearch="";
 readonly Compatibility compatibility=new();
 void DownloadPage(bool snapshots)
 {
  if(snapshots)versionChannel=1;Heading("原版游戏","选择游戏版本，再展开加载器卡片完成选配。");
  var search=new TextBox{Text=versionSearch,ToolTip="输入版本号"};var filter=new ComboBox{Width=180,ItemsSource=VersionCatalog.Channels,SelectedIndex=versionChannel,HorizontalAlignment=HorizontalAlignment.Right};var form=new Grid();foreach(var width in new[]{new GridLength(60),new GridLength(1,GridUnitType.Star),new GridLength(24),new GridLength(180)})form.ColumnDefinitions.Add(new(){Width=width});var label=Text("版本号",12,Muted);label.VerticalAlignment=VerticalAlignment.Center;form.Children.Add(label);Grid.SetColumn(search,1);form.Children.Add(search);Grid.SetColumn(filter,3);form.Children.Add(filter);PageContent.Children.Add(Card(form));var list=new StackPanel();PageContent.Children.Add(list);int limit=35;
  void Populate()
  {
   list.Children.Clear();if(manifest==null){list.Children.Add(Text("正在读取官方版本列表…",13,Muted));return;}
   var entries=manifest.A("versions").Where(x=>VersionCatalog.Channel(x)==versionChannel&&x.S("id").Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)).ToList();int index=0;
   foreach(var entry in entries.Take(limit))
   {
    var row=new Grid();row.ColumnDefinitions.Add(new(){Width=new GridLength(62)});row.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});row.Children.Add(VersionIcons.Create(VersionIcons.ChannelKey(versionChannel),46));
    var title=Text(entry.S("id"),18);var sub=Text(VersionCatalog.Channels[versionChannel]+" · "+entry.S("releaseTime").Split('T')[0],11,Muted);sub.Margin=new(0,6,0,0);var details=Column(title,sub);Grid.SetColumn(details,1);row.Children.Add(details);var action=Text("配置安装   ›",12,Mint);action.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(action,2);row.Children.Add(action);var card=Card(row);card.Padding=new(18,14,18,14);card.Margin=new(0,0,0,9);Entrance(card,index++);HoverRow(card);card.MouseLeftButtonUp+=(_,_)=>InstallPage(entry,false);list.Children.Add(card);
   }
   if(entries.Count>limit)list.Children.Add(Button("显示更多版本",()=>{limit+=35;Populate();}));if(entries.Count==0)list.Children.Add(Text("没有匹配的版本",13,Muted));
  }
  filter.SelectionChanged+=(_,_)=>{versionChannel=filter.SelectedIndex;limit=35;Populate();};search.TextChanged+=(_,_)=>{versionSearch=search.Text;limit=35;Populate();};Populate();
 }
 void InstallPage(JsonNode entry,bool snapshots)
 {
  Show("install");var originRevision=navigationRevision;searchCancel=new();var ct=searchCancel.Token;var game=entry.S("id");
  var header=new Grid();header.ColumnDefinitions.Add(new(){Width=GridLength.Auto});header.ColumnDefinitions.Add(new(){Width=GridLength.Auto});header.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});var back=Button("‹",()=>Show("release"));back.FontSize=24;back.Padding=new(13,5,13,5);back.Margin=new(0,0,16,0);header.Children.Add(back);var badge=VersionIcons.Create(VersionIcons.ChannelKey(VersionCatalog.Channel(entry)),42);badge.Margin=new(0,0,18,0);Grid.SetColumn(badge,1);header.Children.Add(badge);var name=new TextBox{Text=game,IsReadOnly=true,FontSize=18,ToolTip="当前选择的 Minecraft 版本"};Grid.SetColumn(name,2);header.Children.Add(name);PageContent.Children.Add(Card(header));
  var selected=Text("原版游戏 · 可按需添加模组与光影加载器",12,Muted);selected.Margin=new(0,5,0,18);PageContent.Children.Add(selected);
  var versions=new Dictionary<string,List<string>>();var statuses=new Dictionary<string,TextBlock>();var folds=new Dictionary<string,Expander>();var bodies=new Dictionary<string,StackPanel>();var cancels=new Dictionary<string,Button>();var failed=new HashSet<string>();bool irisFailed=false,optiFailed=false;
  string kind="vanilla",loaderVersion="",shader="",shaderVersion="",optiJar="";List<OptiRelease>? optis=null;List<ResourceFile> iris=[];CancellationTokenSource? shaderCts=null;bool installing=false;Button? install=null;
  List<ResourceFile> apis=[];string apiVersion="";bool apiLoaded=false,apiFailed=false,apiSuppressed=false;
  var apiStatus=Text("需要安装 Fabric",12,Muted);var apiBody=new StackPanel();var apiFold=Fold("Fabric API",apiStatus,new ScrollViewer{Content=apiBody,MaxHeight=280});apiFold.IsEnabled=false;
  var irisStatus=Text("请先选择 Fabric / Quilt / NeoForge",12,Muted);var optiStatus=Text("正在识别官网适配信息…",12,Muted);var irisBody=new StackPanel();var optiBody=new StackPanel();var irisFold=Fold("Iris",irisStatus,irisBody);var optiFold=Fold("OptiFine",optiStatus,optiBody);var summary=Text("",12,Mint);
  void Selection()
  {
   foreach(var key in statuses.Keys)
   {
    bool chosen=kind==key,blocked=kind!="vanilla"&&!chosen;bool hasVersions=versions.TryGetValue(key,out var data)&&data.Count>0;
    statuses[key].Text=chosen?"已选择 "+loaderVersion:blocked?"不可安装 · 与 "+(kind=="neoforge"?"NeoForge":char.ToUpper(kind[0])+kind[1..])+" 互斥":failed.Contains(key)?"读取失败 · 点击展开重试":versions.ContainsKey(key)?hasVersions?"可以添加 · "+data!.Count+" 个版本":"无适配版本":"正在读取官方版本…";
    folds[key].IsEnabled=!blocked&&(chosen||hasVersions||failed.Contains(key));if(blocked)folds[key].IsExpanded=false;if(cancels.TryGetValue(key,out var cancel))cancel.Visibility=chosen?Visibility.Visible:Visibility.Collapsed;
   }
   var optiOptions=optis?.Count(o=>Compatibility.OptiCheck(o,kind,loaderVersion).Available)??0;
   optiFold.IsEnabled=shader!="iris"&&(shader=="optifine"||optiOptions>0||optiFailed);irisFold.IsEnabled=shader!="optifine"&&(shader=="iris"||iris.Count>0||irisFailed);
   if(shader=="optifine"){optiStatus.Text="已选择 "+Path.GetFileNameWithoutExtension(optiJar);irisStatus.Text="不可安装 · 与 OptiFine 互斥";irisFold.IsExpanded=false;}
   else if(shader=="iris"){irisStatus.Text="已选择 "+(iris.FirstOrDefault(f=>f.Id==shaderVersion)?.Metadata.S("version_number")??"Iris");optiStatus.Text="不可安装 · 与 Iris 互斥";optiFold.IsExpanded=false;}
   else{if(optiFailed)optiStatus.Text="适配信息暂不可用 · 展开重试";if(irisFailed)irisStatus.Text="适配信息暂不可用 · 展开重试";}
   if(cancels.TryGetValue("optifine",out var optiCancel))optiCancel.Visibility=shader=="optifine"?Visibility.Visible:Visibility.Collapsed;if(cancels.TryGetValue("iris",out var irisCancel))irisCancel.Visibility=shader=="iris"?Visibility.Visible:Visibility.Collapsed;
   if(kind!="fabric"){apiVersion="";apiSuppressed=false;apiFold.IsExpanded=false;}
   else if(!apiSuppressed&&apiVersion==""&&apis.Count>0)apiVersion=apis[0].Id;
   var chosenApi=apis.FirstOrDefault(f=>f.Id==apiVersion);
   apiFold.IsEnabled=kind=="fabric"&&(apis.Count>0||apiFailed);
   apiStatus.Text=kind!="fabric"?"需要安装 Fabric":apiFailed?"读取失败 · 展开重试":!apiLoaded?"正在读取匹配的 API 版本…":chosenApi!=null?"已选择 "+chosenApi.Metadata.S("version_number",chosenApi.Name):apis.Count==0?"无适配版本 · 将仅安装 Fabric":"未选择 · 可以添加";
   if(cancels.TryGetValue("fabric-api",out var apiCancel))apiCancel.Visibility=chosenApi!=null&&kind=="fabric"?Visibility.Visible:Visibility.Collapsed;
   name.Text=VersionIdentity.Name(game,kind,loaderVersion);badge.Source=VersionIcons.Get(kind=="vanilla"?VersionIcons.ChannelKey(VersionCatalog.Channel(entry)):kind);
   selected.Text=(kind=="vanilla"?"原版游戏":kind+" "+loaderVersion)+(chosenApi!=null&&kind=="fabric"?"  +  Fabric API "+chosenApi.Metadata.S("version_number",chosenApi.Name):"")+(shader!=""?"  +  "+(shader=="iris"?"Iris":"OptiFine"):"");
   var valid=(shader!="optifine"||optiJar!="")&&!(kind=="fabric"&&!apiSuppressed&&(!apiLoaded||apiFailed));if(install!=null)install.IsEnabled=!installing&&valid;summary.Text="安装位置："+settings.Root;
  }
  async Task UpdateShaders(bool reset=true)
  {
   shaderCts?.Cancel();shaderCts=CancellationTokenSource.CreateLinkedTokenSource(ct);var token=shaderCts.Token;if(reset){shader="";shaderVersion="";optiJar="";}iris=[];irisFailed=false;irisBody.Children.Clear();optiBody.Children.Clear();Selection();
   irisFold.IsExpanded=false;optiFold.IsExpanded=false;var localKind=kind;var localVersion=loaderVersion;
   var options=optis?.Where(o=>Compatibility.OptiCheck(o,localKind,localVersion).Available).ToList();optiFold.IsEnabled=options?.Count>0;
   if(optiFailed)optiBody.Children.Add(AsyncButton("重新读取官网适配信息",LoadOpti));
   optiStatus.Text=optis==null?"正在识别官网适配信息…":options!.Count>0?"可以添加 · "+options.Count+" 个官网适配版本":localKind=="forge"?"当前 Forge 无官网确认的兼容版本":"无适配版本";
   if(options?.Count>0)
   {
    optiBody.Children.Add(Text("从官网取得对应安装包，导入后自动核对游戏版本与 Forge 适配。",11,Muted));optiBody.Children.Add(Row(Button("官网获取 ↗",()=>Open("https://optifine.net/downloads"))));
    foreach(var option in options)
    {
     var button=Button(option.Name+" · "+(option.Forge is "N/A" or ""?"仅原版":"Forge "+option.Forge)+"   导入…",()=>
     {
      var dialog=new OpenFileDialog{Filter="OptiFine 安装包|"+option.File,Title="选择 "+option.File};if(dialog.ShowDialog(this)!=true)return;
      Loaders.ValidateCombination(localKind,"optifine",dialog.FileName,game);var found=optis!.FirstOrDefault(o=>o.File.Equals(Path.GetFileName(dialog.FileName),StringComparison.OrdinalIgnoreCase))??throw new IOException("此文件未在官网适配列表中识别到。");var check=Compatibility.OptiCheck(found,kind,loaderVersion);if(!check.Available)throw new IOException(check.Message);
      shader="optifine";shaderVersion="";optiJar=dialog.FileName;optiStatus.Text="已选择 "+found.Name;irisStatus.Text=iris.Count>0?"可以添加 · "+iris.Count+" 个版本":"无适配版本";optiFold.IsExpanded=false;Selection();
     });button.HorizontalAlignment=HorizontalAlignment.Left;button.Margin=new(0,5,0,5);optiBody.Children.Add(button);
    }
   }
   irisStatus.Text=localKind is "fabric" or "quilt" or "neoforge"?"正在查询匹配文件…":"需先选择 Fabric / Quilt / NeoForge";Selection();
   try
   {
    var available=await compatibility.Iris(game,localKind,token);token.ThrowIfCancellationRequested();iris=available;irisFold.IsEnabled=iris.Count>0;irisStatus.Text=shader=="iris"?"已选择 Iris":iris.Count>0?"可以添加 · "+iris.Count+" 个适配版本":localKind is "fabric" or "quilt" or "neoforge"?"此游戏 / 加载器没有适配版本":"需先选择 Fabric / Quilt / NeoForge";
    foreach(var file in iris.OrderByDescending(f=>f.Metadata.S("date_published")))
    {
     var button=Button(file.Metadata.S("version_number",file.Label),()=>{shader="iris";shaderVersion=file.Id;optiJar="";irisStatus.Text="已选择 "+file.Metadata.S("version_number",file.Name);optiStatus.Text=options?.Count>0?"可以添加 · "+options.Count+" 个官网适配版本":"无适配版本";irisFold.IsExpanded=false;Selection();});button.HorizontalAlignment=HorizontalAlignment.Left;button.Margin=new(0,5,0,5);irisBody.Children.Add(button);
    }
    Selection();
   }catch(OperationCanceledException){}catch(Exception ex){if(!token.IsCancellationRequested){irisFailed=true;irisBody.Children.Add(Text(ex.Message,11,Muted));irisBody.Children.Add(AsyncButton("重试",()=>UpdateShaders(false)));Selection();}}
  }
  foreach(var (key,title) in new[]{("forge","Forge"),("neoforge","NeoForge"),("fabric","Fabric"),("quilt","Quilt")})
  {
   var status=Text("正在读取官方版本…",12,Muted);var body=new StackPanel();var fold=Fold(title,status,new ScrollViewer{Content=body,MaxHeight=280});statuses[key]=status;bodies[key]=body;folds[key]=fold;cancels[key]=FoldCancel(fold,title,async()=>{fold.IsExpanded=false;kind="vanilla";loaderVersion="";await UpdateShaders();});AddFold(fold);
  }
  AddFold(apiFold);cancels["fabric-api"]=FoldCancel(apiFold,"Fabric API",()=>{apiVersion="";apiSuppressed=true;apiFold.IsExpanded=false;Selection();return Task.CompletedTask;});
  AddFold(optiFold);AddFold(irisFold);
  cancels["optifine"]=FoldCancel(optiFold,"OptiFine",()=>UpdateShaders());cancels["iris"]=FoldCancel(irisFold,"Iris",()=>UpdateShaders());
  install=AsyncButton("↓   开始下载",async()=>
  {
   installing=true;Selection();try
   {
    var root=settings.Root;var selectedKind=kind;var selectedLoader=loaderVersion;var selectedShader=shader;var selectedJar=optiJar;var selectedShaderVersion=shaderVersion;var snapshot=new Settings{GameRoot=root,JavaPath=settings.JavaPath,MemoryMb=settings.MemoryMb,AutoMemory=settings.AutoMemory,ChineseNewGames=settings.ChineseNewGames};string? id=null;
    var selectedApi=apiVersion;
    await QueueVersionInstall("安装 "+game+" · "+selectedKind,async t=>id=await loaders.Install(entry,root,selectedKind,selectedLoader,selectedShader,selectedJar,snapshot,t,selectedShaderVersion,selectedApi),()=>{if(settings.Root==root)settings.SelectedVersion=id??"";settings.Save();RefreshVersions();},originRevision);
   }finally{installing=false;Selection();}
  },true);install.FontSize=16;install.Padding=new(32,15,32,15);install.HorizontalAlignment=HorizontalAlignment.Center;install.Effect=new System.Windows.Media.Effects.DropShadowEffect{Color=System.Windows.Media.Color.FromRgb(37,103,80),BlurRadius=25,ShadowDepth=3,Opacity=.35};PageContent.Children.Add(summary);PageContent.Margin=new(0,0,0,90);InstallFooter.Children.Add(install);InstallFooter.Visibility=Visibility.Visible;Selection();
  async Task LoadVersions(string key)
  {
   try
   {
    failed.Remove(key);var data=await loaders.Versions(game,key,ct);ct.ThrowIfCancellationRequested();versions[key]=data;folds[key].IsEnabled=data.Count>0;int visible=30;
    void Build()
    {
     var body=bodies[key];body.Children.Clear();
     Button Choice(string value,bool recommended)
     {
      var button=AsyncButton("",async()=>{if(kind!="vanilla"&&kind!=key)return;kind=key;loaderVersion=value;apiSuppressed=false;apiVersion="";foreach(var fold in folds.Values)fold.IsExpanded=false;Selection();await UpdateShaders();Build();});var row=new Grid();row.ColumnDefinitions.Add(new(){Width=new GridLength(46)});row.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});var glyph=VersionIcons.Create(key,30);glyph.VerticalAlignment=VerticalAlignment.Center;row.Children.Add(glyph);var details=Column(Text(key=="forge"&&value.StartsWith(game+"-")?value[(game.Length+1)..]:value,14),Text(recommended?"推荐版本 · 官方源":"官方版本 · "+key,10,Muted));Grid.SetColumn(details,1);row.Children.Add(details);if(kind==key&&loaderVersion==value){var selected=Text("已选择  ✓",11,Mint);selected.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(selected,2);row.Children.Add(selected);}button.Content=row;button.HorizontalContentAlignment=HorizontalAlignment.Stretch;button.Background=Brush(recommended?"#243B38":"#1B2231");button.Padding=new(12,10,12,10);button.Margin=new(0,3,0,3);return button;
     }
     if(data.Count>0){body.Children.Add(Choice(data[0],true));var label=Text("全部版本（"+data.Count+"）",12,Muted);label.Margin=new(12,15,0,7);body.Children.Add(label);}
     foreach(var version in data.Take(visible))
     {
      body.Children.Add(Choice(version,false));
     }
     if(data.Count>visible)body.Children.Add(Button("显示更多版本",()=>{visible+=30;Build();}));
    }
    Build();Selection();
   }catch(OperationCanceledException){}catch(Exception ex){if(!ct.IsCancellationRequested){failed.Add(key);bodies[key].Children.Clear();bodies[key].Children.Add(AsyncButton("重试",()=>LoadVersions(key)));bodies[key].Children.Add(Text(ex.Message,11,Muted));Selection();}}
  }
  async Task LoadOpti()
  {
   try{optiFailed=false;optis=await compatibility.OptiFine(game,ct);ct.ThrowIfCancellationRequested();await UpdateShaders(false);}catch(OperationCanceledException){}catch(Exception ex){if(!ct.IsCancellationRequested){optiFailed=true;optiBody.Children.Clear();optiBody.Children.Add(Text(ex.Message,11,Muted));optiBody.Children.Add(AsyncButton("重试",LoadOpti));Selection();}}
  }
  async Task LoadApi()
  {
   apiFailed=false;apiLoaded=false;Selection();
   try
   {
    apis=await loaders.FabricApiVersions(game,ct);ct.ThrowIfCancellationRequested();apiLoaded=true;apiBody.Children.Clear();
    apiBody.Children.Add(Text("匹配 Minecraft "+game+" · 最新版本默认选中，可展开换版或用 × 取消。",11,Muted));int visible=30;
    void BuildApi()
    {
     while(apiBody.Children.Count>1)apiBody.Children.RemoveAt(1);
     foreach(var file in apis.Take(visible))
     {
      var button=Button(file.Metadata.S("version_number",file.Name)+(file==apis[0]?" · 最新版":""),()=>{apiVersion=file.Id;apiSuppressed=false;apiFold.IsExpanded=false;Selection();BuildApi();});button.HorizontalContentAlignment=HorizontalAlignment.Left;button.Padding=new(12,10,12,10);button.Margin=new(0,3,0,3);button.ToolTip=file.Name;apiBody.Children.Add(button);
     }
     if(apis.Count>visible)apiBody.Children.Add(Button("显示更多版本",()=>{visible+=30;BuildApi();}));
    }
    BuildApi();Selection();
   }
   catch(OperationCanceledException){}
   catch(Exception ex){if(!ct.IsCancellationRequested){apiFailed=true;apiBody.Children.Clear();apiBody.Children.Add(Text("API 版本读取失败："+ex.Message,11,Muted));apiBody.Children.Add(AsyncButton("重新读取 Fabric API",LoadApi));apiBody.Children.Add(Button("仅安装 Fabric，跳过 API",()=>{apiSuppressed=true;apiVersion="";apiFold.IsExpanded=false;Selection();}));Selection();}}
  }
  foreach(var key in statuses.Keys)_=LoadVersions(key);_ = UpdateShaders();_ = LoadOpti();_=LoadApi();
 }
}
