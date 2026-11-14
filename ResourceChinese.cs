namespace LumaLauncher;
public static class ResourceChinese
{
 public record Entry(string Slug,string Chinese,string Original,string Description,string Tags);
 // Curated project identities, rather than automatic translation of arbitrary names.
 static readonly Entry[] entries=
 [
  new("sodium","钠","Sodium","改进游戏渲染性能，让方块世界运行得更流畅。","性能优化"),
  new("iris","Iris 光影","Iris Shaders","为兼容的模组环境提供光影支持，搭配光影包使用。","光影 · 渲染"),
  new("entityculling","实体渲染机制优化","Entity Culling","跳过被方块遮挡的实体渲染，减少无效绘制。","性能优化"),
  new("cloth-config","Cloth 配置 API","Cloth Config API","供其他模组创建配置界面的基础组件。","前置库"),
  new("fabric-api","Fabric API","Fabric API","许多 Fabric 模组依赖的基础接口集合。","前置库"),
  new("lithium","锂","Lithium","优化游戏逻辑、实体与方块更新等计算。","性能优化"),
  new("ferrite-core","铁氧体磁芯","FerriteCore","减少游戏模型与方块状态等数据的内存占用。","内存优化"),
  new("modernfix","现代化修复","ModernFix","改善加载速度、内存使用与部分兼容性问题。","性能优化 · 修复"),
  new("modmenu","模组菜单","Mod Menu","在游戏中查看模组列表，打开支持的配置界面。","界面 · 实用"),
  new("jei","JEI 物品管理器","Just Enough Items","查询物品、合成配方与用途，方便探索模组内容。","物品管理 · 配方"),
  new("rei","REI 物品管理器","Roughly Enough Items","提供物品列表、配方查询与物品用途索引。","物品管理 · 配方"),
  new("emi","EMI 物品管理器","EMI","查看配方与材料用途，规划合成所需资源。","物品管理 · 配方"),
  new("architectury-api","架构 API","Architectury API","为跨加载器模组提供共享接口。","前置库"),
  new("sodium-extra","钠 · 附加","Sodium Extra","为钠增加更多画面、动画和性能相关设置。","渲染 · 设置"),
  new("reeses-sodium-options","钠 · 视频设置","Reese's Sodium Options","重新整理钠的视频设置，方便查找画面选项。","界面 · 设置"),
  new("immediatelyfast","即时渲染优化","ImmediatelyFast","优化界面、文本和部分即时渲染的绘制开销。","性能优化"),
  new("krypton","氪","Krypton","优化游戏网络处理，适用于支持的游戏版本。","网络优化"),
  new("starlight","星光","Starlight","为支持的游戏版本提供替代的光照计算实现。","光照 · 性能优化"),
  new("noisium","噪声优化","Noisium","减少世界生成过程中部分噪声计算的开销。","世界生成 · 优化"),
  new("c2me-fabric","多线程区块引擎","Concurrent Chunk Management Engine","改进区块生成、加载与存储流程中的并行处理。","区块 · 性能优化"),
  new("badoptimizations","优化补丁","BadOptimizations","减少客户端不必要的计算与更新。","性能优化"),
  new("dynamic-fps","动态帧率","Dynamic FPS","在窗口处于后台时减少资源消耗。","性能优化 · 后台"),
  new("moreculling","更多渲染剔除","More Culling","跳过部分不可见表面，减少渲染负担。","渲染 · 优化"),
  new("betterf3","更好的 F3","BetterF3","让调试信息更有条理，并提供显示配置。","界面 · 信息"),
  new("appleskin","苹果皮","AppleSkin","显示饱和度与食物恢复信息，辅助管理饥饿值。","食物 · 界面"),
  new("jade","玉","Jade","指向方块或实体时，显示名称和相关信息。","信息 · 实用"),
  new("wthit","这是什么","WTHIT","查看准星指向方块与实体的相关信息。","信息 · 实用"),
  new("skin-layers-3d","3D 皮肤层","3D Skin Layers","将玩家皮肤的外层显示为立体细节。","装饰 · 皮肤"),
  new("entity-model-features","实体模型特性","Entity Model Features","为支持的资源包提供自定义实体模型功能。","资源包支持"),
  new("entitytexturefeatures","实体纹理特性","Entity Texture Features","为支持的资源包提供额外实体纹理功能。","资源包支持"),
  new("continuity","连续纹理","Continuity","为兼容资源包提供连接纹理等视觉效果。","资源包支持 · 装饰"),
  new("indium","铟","Indium","为需要它的旧版钠环境补充 Fabric 渲染接口支持。","渲染 · 兼容"),
  new("lambdynamiclights","Lamb 动态光源","LambDynamicLights","让手持的发光物品照亮附近环境。","光照 · 装饰"),
  new("lambdynamiclights-v4","Lamb 动态光源","LambDynamicLights","让手持的发光物品照亮附近环境。","光照 · 装饰"),
  new("xaeros-minimap","Xaero 的小地图","Xaero's Minimap","在屏幕中显示小地图，支持导航和路径点。","地图 · 导航"),
  new("xaeros-world-map","Xaero 的世界地图","Xaero's World Map","记录探索过的世界，并在全屏地图中查看。","地图 · 探索"),
  new("journeymap","旅行地图","JourneyMap","记录世界探索进度，提供地图和路径点功能。","地图 · 导航"),
  new("waystones","传送石碑","Waystones","在世界中建立石碑传送点，方便往返探索。","传送 · 探索"),
  new("mouse-tweaks","鼠标手势","Mouse Tweaks","改进物品栏中的拖动、滚轮与批量操作。","物品栏 · 实用"),
  new("inventory-profiles-next","一键背包整理","Inventory Profiles Next","整理物品栏并配置物品移动与补充规则。","物品栏 · 实用"),
  new("shulkerboxtooltip","潜影盒预览","ShulkerBoxTooltip","无需放置潜影盒即可预览其中物品。","物品栏 · 信息"),
  new("zoomify","缩放镜头","Zoomify","提供可调节的视角缩放与平滑过渡。","镜头 · 实用"),
  new("not-enough-animations","更多动画","Not Enough Animations","为第三人称角色补充动作与持物动画。","动画 · 装饰"),
  new("better-advancements","更好的进度","Better Advancements","改善进度界面的布局与查看体验。","界面 · 进度"),
  new("advancementinfo","进度信息","AdvancementInfo","在进度界面中提供更清晰的完成条件。","界面 · 进度"),
  new("create","机械动力","Create","用齿轮、传动与机械装置搭建自动化系统。","科技 · 自动化"),
  new("ae2","应用能源 2","Applied Energistics 2","建立网络化物品存储与自动合成系统。","科技 · 存储"),
  new("mekanism","通用机械","Mekanism","扩展机器、能源与资源加工系统。","科技 · 自动化"),
  new("farmers-delight","农夫乐事","Farmer's Delight","扩展食材、烹饪工具与乡村生活内容。","农业 · 食物"),
  new("sophisticated-backpacks","精妙背包","Sophisticated Backpacks","提供可升级、可配置功能的便携背包。","背包 · 存储"),
  new("yacl","另一个配置库","YetAnotherConfigLib","供模组创建配置界面的基础库。","前置库"),
  new("yet-another-config-lib","另一个配置库","YetAnotherConfigLib","供模组创建配置界面的基础库。","前置库"),
  new("balm","Balm 通用库","Balm","为相关模组提供共享接口与基础组件。","前置库"),
  new("fabric-language-kotlin","Fabric Kotlin 语言支持","Fabric Language Kotlin","为使用 Kotlin 编写的 Fabric 模组提供运行支持。","前置库"),
  new("cloth-config-api","Cloth 配置 API","Cloth Config API","供其他模组创建配置界面的基础组件。","前置库")
 ];
 static string Normalize(string value)=>new(value.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
 static readonly Dictionary<string,Entry> bySlug=entries.ToDictionary(x=>Normalize(x.Slug),StringComparer.Ordinal);
 static readonly Dictionary<string,Entry> byTitle=entries.DistinctBy(x=>Normalize(x.Original)).ToDictionary(x=>Normalize(x.Original),StringComparer.Ordinal);
 public static Entry? Find(string title,string identity="")
 {
  if(bySlug.TryGetValue(Normalize(identity),out var entry))return entry;
  return byTitle.GetValueOrDefault(Normalize(title));
 }
 public static Entry? Find(ProjectHit hit)
 {
  if(hit.Type!="mod")return null;
  var slug=Uri.TryCreate(hit.Url,UriKind.Absolute,out var uri)&&(uri.Host is "modrinth.com" or "curseforge.com" or "www.curseforge.com")?Uri.UnescapeDataString(uri.AbsolutePath.TrimEnd('/').Split('/').Last()):"";
  return Find(hit.Title,slug);
 }
 public static string SearchQuery(string query)=>entries.FirstOrDefault(x=>x.Chinese.Equals(query.Trim(),StringComparison.OrdinalIgnoreCase))?.Original??query;
 public static string Name(string title,string identity="")=>Find(title,identity) is {} entry&&entry.Chinese!=title?entry.Chinese+" ｜ "+title:title;
}
