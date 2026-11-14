using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text.RegularExpressions;
using System.Text.Json.Nodes;

namespace LumaLauncher;
public record OptiRelease(string File,string Game,string Name,string Forge);
public record ShaderAvailability(bool Available,string Message);
public class Compatibility
{
 readonly Network net=new();List<OptiRelease>? opti;
 public static List<OptiRelease> ParseOptiFine(string html)
 {
  var list=new List<OptiRelease>();foreach(Match row in Regex.Matches(html,@"<tr\b[^>]*>.*?</tr>",RegexOptions.Singleline|RegexOptions.IgnoreCase))
  {
   var file=Regex.Match(row.Value,@"(?:[?&]|&amp;)f=((?:preview_)?OptiFine_[^\s""'<>?&]+\.jar)",RegexOptions.IgnoreCase);
   var forge=Regex.Match(row.Value,@"class=['""]colForge['""][^>]*>(.*?)</td>",RegexOptions.Singleline|RegexOptions.IgnoreCase);
   if(!file.Success||!forge.Success)continue;var name=WebUtility.HtmlDecode(file.Groups[1].Value);var game=Regex.Match(name,@"OptiFine_(.+?)_HD_").Groups[1].Value;if(game=="")continue;
   var supported=WebUtility.HtmlDecode(Regex.Replace(forge.Groups[1].Value,"<.*?>","")).Replace("Forge","").Trim();
   list.Add(new(name,game,name.Replace("preview_","").Replace("OptiFine_"+game+"_","").Replace(".jar","").Replace('_',' '),supported));
  }
  return list.DistinctBy(x=>x.File).ToList();
 }
 public async Task<List<OptiRelease>> OptiFine(string game,CancellationToken ct)
 {
  if(opti==null)
  {
   var path=Path.Combine(Settings.Data,"optifine-catalog.html");string html;
   try{using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);timeout.CancelAfter(TimeSpan.FromSeconds(25));html=await Network.Http.GetStringAsync("https://optifine.net/downloads",timeout.Token);var parsed=ParseOptiFine(html);if(parsed.Count==0)throw new IOException("官网未返回可识别的适配列表");Directory.CreateDirectory(Settings.Data);await File.WriteAllTextAsync(path,html,ct);opti=parsed;}
   catch when(!ct.IsCancellationRequested&&File.Exists(path)){html=await File.ReadAllTextAsync(path,ct);opti=ParseOptiFine(html);}
  }
  return opti.Where(x=>x.Game==game).ToList();
 }
 public static ShaderAvailability OptiCheck(OptiRelease release,string loader,string loaderVersion)
 {
  if(loader=="vanilla")return new(true,"可用于原版");
  if(loader!="forge")return new(false,"不支持 "+loader+"；请选择原版或官网标注的 Forge");
  if(release.Forge is "" or "N/A" or "-")return new(false,"此 OptiFine 版本未提供 Forge 支持");
  var selected=loaderVersion.Contains('-')?loaderVersion[(loaderVersion.IndexOf('-')+1)..]:loaderVersion;
  return selected==release.Forge?new(true,"官网标注兼容 Forge "+release.Forge):new(false,"官网标注 Forge "+release.Forge+"，当前版本未确认兼容");
 }
 public async Task<List<ResourceFile>> Iris(string game,string loader,CancellationToken ct)
 {
  if(loader is not ("fabric" or "quilt" or "neoforge"))return [];
  return await new Resources().Files(new("iris","Iris","","","mod","https://modrinth.com/mod/iris","Modrinth",0),game,loader,"",ct);
 }
 public async Task Validate(string game,string loader,string loaderVersion,string shader,string jar,string shaderVersion,CancellationToken ct)
 {
  Loaders.ValidateCombination(loader,shader,jar,game);
  if(shader=="optifine")
  {
   var fileName=Path.GetFileName(jar);if(fileName.EndsWith(".disabled",StringComparison.OrdinalIgnoreCase))fileName=fileName[..^9];var entry=(await OptiFine(game,ct)).FirstOrDefault(x=>x.File.Equals(fileName,StringComparison.OrdinalIgnoreCase))??throw new IOException("未在 OptiFine 官网列表识别到此安装包，暂不能确认适配关系。");
   var check=OptiCheck(entry,loader,loaderVersion);if(!check.Available)throw new IOException(check.Message);
  }
  if(shader=="iris")
  {
   var files=await Iris(game,loader,ct);if(files.Count==0||shaderVersion!=""&&!files.Any(f=>f.Id==shaderVersion))throw new IOException("Iris 没有匹配此 Minecraft / 加载器的文件，请重新选择。");
  }
 }
 public static string InstalledShaders(LocalVersion version,bool inspect=false)
 {
  var detected=new List<string>();try
  {
   var meta=Minecraft.Resolve(version.Root,version.Id);if(meta.ToJsonString().Contains("optifine",StringComparison.OrdinalIgnoreCase))detected.Add("OptiFine");
   var path=Path.Combine(version.GameDir,"mods");if(Directory.Exists(path))foreach(var file in Directory.EnumerateFiles(path,"*.jar"))
   {
    var name=Path.GetFileName(file);if(name.StartsWith("iris-",StringComparison.OrdinalIgnoreCase)){detected.Add("Iris");continue;}if(name.Contains("OptiFine_",StringComparison.OrdinalIgnoreCase)){detected.Add("OptiFine");continue;}
    if(inspect)try{using var zip=ZipFile.OpenRead(file);var mod=zip.GetEntry("fabric.mod.json");if(mod!=null&&mod.Length<1048576){using var reader=new StreamReader(mod.Open());if(JsonNode.Parse(reader.ReadToEnd()).S("id")=="iris")detected.Add("Iris");}foreach(var entryPath in new[]{"META-INF/mods.toml","META-INF/neoforge.mods.toml"}){var entry=zip.GetEntry(entryPath);if(entry==null||entry.Length>1048576)continue;using var reader=new StreamReader(entry.Open());var text=reader.ReadToEnd();if(Regex.IsMatch(text,@"(?m)^\s*modId\s*=\s*['""]optifine['""]",RegexOptions.IgnoreCase))detected.Add("OptiFine");if(Regex.IsMatch(text,@"(?m)^\s*modId\s*=\s*['""]iris['""]",RegexOptions.IgnoreCase))detected.Add("Iris");}}catch{}
   }
  }catch{}return string.Join(" / ",detected.Distinct());
 }
}
