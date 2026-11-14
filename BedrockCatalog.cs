using System.IO;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace LumaLauncher;
public record BedrockRelease(string Version,string Title,string Date,string ContentPath,string Summary);
public sealed class BedrockCatalog
{
 public const string Manifest="https://launchercontent.mojang.com/v2/bedrockPatchNotes.json";
 readonly Network net=new();readonly Dictionary<string,(DateTime Time,ResourcePage Page)> cache=new();
 public async Task<List<BedrockRelease>> Releases(CancellationToken ct)
 {
  var path=Path.Combine(Settings.Data,"bedrock-versions.json");JsonNode json;
  try{json=await net.Json(Manifest,ct);Directory.CreateDirectory(Settings.Data);await File.WriteAllTextAsync(path,json.ToJsonString(),ct);}
  catch when(!ct.IsCancellationRequested&&File.Exists(path)){json=JsonNode.Parse(await File.ReadAllTextAsync(path,ct))!;}
  return json.A("entries").Where(x=>x.S("version")!="").Select(x=>new BedrockRelease(x.S("version"),x.S("title"),x.S("date"),x.S("contentPath"),x.S("shortText"))).DistinctBy(x=>x.Version).OrderByDescending(x=>x.Date,StringComparer.Ordinal).ToList();
 }
 public async Task<string> Notes(BedrockRelease release,CancellationToken ct)
 {
  if(!Regex.IsMatch(release.ContentPath,@"^bedrockPatchNotes/[A-Za-z0-9_-]+\.json$"))return release.Summary;
  var json=await net.Json("https://launchercontent.mojang.com/v2/"+release.ContentPath,ct);
  return System.Net.WebUtility.HtmlDecode(Regex.Replace(json.S("body",release.Summary),"<[^>]+>"," ")).Trim();
 }
 public static bool AllowedFile(string name)=>Bedrock.Importable(name)||Path.GetExtension(name).Equals(".zip",StringComparison.OrdinalIgnoreCase);
 public async Task<ResourcePage> Search(string type,string query,string source,string key,int page,CancellationToken ct)
 {
  const int size=10;var cacheKey=type+"|"+query+"|"+source+"|"+page+"|"+(key!="");if(cache.TryGetValue(cacheKey,out var saved)&&DateTime.UtcNow-saved.Time<TimeSpan.FromMinutes(5))return saved.Page;
  ResourcePage result;
  if(source=="CurseForge")
  {
   if(string.IsNullOrWhiteSpace(key))throw new IOException("请先在设置 → 账户与下载中配置 CurseForge API Key，或选择 GitHub 开源资源。也可前往 CurseForge 基岩站浏览。");
   int gameId=0;
   for(int index=0;index<400&&gameId==0;index+=50){var games=await net.Json("https://api.curseforge.com/v1/games?pageSize=50&index="+index,ct,key);gameId=games.A("data").FirstOrDefault(x=>x.S("slug")=="minecraft-bedrock")?.I("id")??0;if(games.A("data").Count()<50)break;}
   if(gameId==0)throw new IOException("此 API Key 未返回 Minecraft Bedrock 游戏目录，请前往 CurseForge 基岩站或使用 GitHub 来源。");
   var classes=await net.Json("https://api.curseforge.com/v1/categories?gameId="+gameId+"&classesOnly=true",ct,key);string[] slugs=type switch{"mod"=>["addons","add-ons"],"modpack"=>["maps","worlds"],_=>["texture-packs","resource-packs"]};
   var category=classes.A("data").FirstOrDefault(x=>slugs.Contains(x.S("slug")));if(category==null)throw new IOException("此来源尚未返回所选基岩资源分类，可打开网站浏览。");
   var search=query==""&&type=="shader"?"shader":query;var data=await net.Json($"https://api.curseforge.com/v1/mods/search?gameId={gameId}&classId={category.I("id")}&sortField=6&sortOrder=desc&pageSize={size}&index={page*size}&searchFilter="+Uri.EscapeDataString(search),ct,key);
   result=new(data.A("data").Select(p=>new ProjectHit(p.S("id"),p.S("name"),p.S("summary"),string.Join(", ",p.A("authors").Select(x=>x.S("name"))),"bedrock-"+type,p["links"]?.S("websiteUrl")??"https://www.curseforge.com/minecraft-bedrock",source,long.TryParse(p.S("downloadCount"),out var count)?count:0,p["logo"]?.S("thumbnailUrl")??"")).ToList(),data["pagination"]?.I("totalCount")??0);
  }
  else
  {
   var term=type switch{"mod"=>"addon","modpack"=>"map","shader"=>"shader",_=>"texture pack"};var q=query==""?"minecraft bedrock "+term:"minecraft bedrock "+query;
   var data=await net.Json("https://api.github.com/search/repositories?sort=stars&order=desc&per_page="+size+"&page="+(page+1)+"&q="+Uri.EscapeDataString(q),ct);
   result=new(data.A("items").Select(p=>new ProjectHit(p.S("full_name"),p.S("name"),p.S("description"),p["owner"]?.S("login")??"","bedrock-"+type,p.S("html_url"),"GitHub Releases",p.I("stargazers_count"),p["owner"]?.S("avatar_url")??"")).ToList(),Math.Min(1000,data.I("total_count")),"GitHub 按收藏数排序，下载附件仅显示基岩包和 ZIP；请在项目说明中确认支持的游戏版本。");
  }
  cache[cacheKey]=(DateTime.UtcNow,result);return result;
 }
}
