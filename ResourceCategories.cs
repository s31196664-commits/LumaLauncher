using System.Text.Json.Nodes;

namespace LumaLauncher;
public record ResourceCategory(string Label,string Value,string Group)
{
 public override string ToString()=>Label;
}
public partial class Resources
{
 readonly System.Collections.Concurrent.ConcurrentDictionary<string,(DateTime Time,List<ResourceCategory> Categories)> categoryCache=new();
 static readonly Dictionary<string,string> CategoryNames=new()
 {
  ["worldgen"]="世界元素",["technology"]="科技",["game-mechanics"]="游戏机制",["transportation"]="运输",["storage"]="仓储",["magic"]="魔法",["adventure"]="冒险",["cursed"]="猎奇",["decoration"]="装饰",["mobs"]="生物",["utility"]="实用",["equipment"]="装备与工具",["optimization"]="性能优化",["library"]="支持库",["social"]="社交",["management"]="管理",["economy"]="经济",["food"]="食物",["minigame"]="小游戏",
  ["multiplayer"]="多人",["challenging"]="硬核",["combat"]="战斗",["quests"]="任务",["lightweight"]="轻量整合",["kitchen-sink"]="大型整合",
  ["vanilla-like"]="原版风",["realistic"]="写实风",["semi-realistic"]="半写实风",["fantasy"]="幻想风",["cartoon"]="卡通风",["simplistic"]="简洁",["themed"]="主题化",["tweaks"]="原版改良",["modded"]="兼容 Mod",
  ["entities"]="含实体",["audio"]="含声音",["fonts"]="含字体",["models"]="含模型",["locale"]="含语言",["gui"]="含 UI",["core-shaders"]="核心着色器",["blocks"]="含方块",["items"]="含物品",["environment"]="环境",["colored-lighting"]="彩色光照",["path-tracing"]="路径追踪",["pbr"]="PBR",["reflections"]="反射",["shadows"]="阴影",["bloom"]="泛光",["atmosphere"]="大气",["foliage"]="植被",
  ["potato"]="极低",["low"]="低",["medium"]="中",["high"]="高",["screenshot"]="极高 / 截图级",["8x-"]="8x 或更低",["512x+"]="512x 或更高"
 };
 static string CategoryLabel(string name)=>CategoryNames.TryGetValue(name,out var label)?label:name;
 static string CategoryGroup(string header)=>header switch{"categories"=>"风格 / 内容","features"=>"特性","resolutions"=>"分辨率","performance impact"=>"性能负荷",_=>header};
 static int CategoryOrder(string type,string header,string value)
 {
  if(header=="resolutions")return int.TryParse(new string(value.TakeWhile(char.IsDigit).ToArray()),out var resolution)?resolution:9999;
  var preferred=header=="performance impact"?new[]{"potato","low","medium","high","screenshot"}:type=="mod"?new[]{"worldgen","technology","game-mechanics","transportation","storage","magic","adventure","cursed","decoration","mobs","utility","equipment","optimization","library"}:type=="modpack"?new[]{"multiplayer","optimization","challenging","combat","quests","technology","magic","adventure","lightweight","kitchen-sink"}:new[]{"vanilla-like","fantasy","realistic","semi-realistic","cartoon","themed","simplistic","decoration","combat","utility","tweaks","cursed","entities","audio","fonts","models","locale","gui","core-shaders","modded","colored-lighting","path-tracing","pbr","reflections"};var index=Array.IndexOf(preferred,value);return index<0?999:index;
 }
 public async Task<List<ResourceCategory>> Categories(string type,string source,string key,CancellationToken ct)
 {
  if(source=="GitHub Releases")return [];
  var cacheKey=source=="CurseForge"?"cf:"+type:type;if(categoryCache.TryGetValue(cacheKey,out var cached)&&DateTime.UtcNow-cached.Time<TimeSpan.FromMinutes(10))return cached.Categories;
  List<ResourceCategory> result=[];
  if(source=="CurseForge")
  {
   if(key=="")return result;var node=await net.Json("https://api.curseforge.com/v1/categories?gameId=432&classId="+ClassId(type),ct,key);
   result=node.A("data").Where(x=>x.S("isClass")!="true").Select(x=>new ResourceCategory(CategoryNames.ContainsKey(x.S("slug"))?CategoryLabel(x.S("slug")):x.S("name"),"cf:"+x.S("id"),"内容分类")).ToList();
  }
  else
  {
   var node=await net.Json("https://api.modrinth.com/v2/tag/category",ct);
   result=node.AsArray().Where(x=>x!=null&&x.S("project_type")==type).OrderBy(x=>x.S("header") switch{"categories"=>0,"features"=>1,"performance impact"=>2,_=>3}).ThenBy(x=>CategoryOrder(type,x.S("header"),x.S("name"))).Select(x=>new ResourceCategory(CategoryLabel(x!.S("name")),x.S("name"),CategoryGroup(x.S("header")))).ToList();
  }
  ct.ThrowIfCancellationRequested();categoryCache[cacheKey]=(DateTime.UtcNow,result);return result;
 }
 static int ClassId(string type)=>type switch{"mod"=>6,"modpack"=>4471,"shader"=>6552,_=>12};
 async Task<string> CurseCategory(string type,string value,string key,CancellationToken ct)
 {
  if(value.StartsWith("cf:")&&int.TryParse(value[3..],out var id))return id.ToString();
  var node=await net.Json("https://api.curseforge.com/v1/categories?gameId=432&classId="+ClassId(type),ct,key);
  return node.A("data").FirstOrDefault(x=>x.S("slug")==value)?.S("id")??"";
 }
}
