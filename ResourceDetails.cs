using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace LumaLauncher;
public record ResourceGroup(string Loader,string Family,bool Preview,List<ResourceFile> Files)
{
 public string Title=>(Loader switch{""=>"通用","neoforge"=>"NeoForge","optifine"=>"OptiFine",_=>char.ToUpper(Loader[0])+Loader[1..]})+" "+Family+(Preview?" 预览版":"");
}
public static class ResourceDetails
{
 public static string[] Games(ResourceFile file,string source)=>source=="Modrinth"?file.Metadata.A("game_versions").Select(x=>x.ToString()).ToArray():source=="CurseForge"?file.Metadata.A("gameVersions").Select(x=>x.ToString()).Where(x=>Regex.IsMatch(x,@"^(1\.|2\d\.|\d{2}w|[ab]\d)")).ToArray():[];
 public static string[] Loaders(ResourceFile file,string source)=>source=="Modrinth"?file.Metadata.A("loaders").Select(x=>x.ToString().ToLowerInvariant()).ToArray():source=="CurseForge"?file.Metadata.A("gameVersions").Select(x=>x.ToString().ToLowerInvariant()).Intersect(new[]{"forge","fabric","neoforge","quilt","iris","optifine"}).ToArray():[];
 public static bool Preview(ResourceFile file,string source)=>source=="Modrinth"?file.Metadata.S("version_type")!="release":source=="CurseForge"?file.Metadata.I("releaseType",1)!=1:file.Metadata.S("prerelease")=="true";
 public static List<ResourceGroup> Groups(IEnumerable<ResourceFile> files,string source)
 {
  var groups=new Dictionary<(string loader,string family,bool preview),List<ResourceFile>>();foreach(var file in files)
  {
   var games=Games(file,source);var families=games.Select(VersionCatalog.Family).Distinct().ToArray();if(families.Length==0)families=["其他"];
   var loaders=Loaders(file,source);if(loaders.Length==0)loaders=[""];
   foreach(var family in families)foreach(var loader in loaders){var key=(loader,family,Preview(file,source));if(!groups.TryGetValue(key,out var list))groups[key]=list=[];if(!list.Any(x=>x.Id==file.Id))list.Add(file);}
  }
  return groups.Select(g=>new ResourceGroup(g.Key.loader,g.Key.family,g.Key.preview,g.Value)).OrderByDescending(g=>Version.TryParse(g.Family,out var v)?v:new Version(0,0)).ThenBy(g=>g.Preview).ThenBy(g=>g.Loader).ToList();
 }
 public static bool Matches(ResourceFile file,ProjectHit hit,LocalVersion? target)
 {
  if(hit.Type=="modpack")return true;if(target==null)return false;
  if(hit.Type=="mod"&&target.Loader is "vanilla" or "optifine")return false;
  if(hit.Source=="GitHub Releases")return true;var games=Games(file,hit.Source);if(games.Length>0&&!games.Contains(target.Minecraft))return false;
  var loaders=Loaders(file,hit.Source);return hit.Type!="mod"||loaders.Length==0||loaders.Contains(target.Loader);
 }
}
