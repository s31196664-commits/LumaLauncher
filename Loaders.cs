using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Text.Json.Nodes;
using System.Xml.Linq;

namespace LumaLauncher;
public class Loaders
{
 readonly Minecraft mc=new();readonly Resources resources=new();
 readonly Dictionary<string,List<string>> cache=new();
 public static string NeoPrefix(string game)
 {
  var p=game.Split('.');if(p[0]=="1"&&p.Length>=2)return p[1]+"."+(p.Length>2?p[2]:"0")+".";
  return game+(p.Length==2?".0.":".");
 }
 public async Task<List<string>> Versions(string game,string loader,CancellationToken ct)
 {
  if(loader=="vanilla")return ["原版"];var key=game+"|"+loader;if(cache.TryGetValue(key,out var old))return old;
  List<string> result;
  if(loader is "fabric" or "quilt")
  {
   var host=loader=="fabric"?"https://meta.fabricmc.net/v2":"https://meta.quiltmc.org/v3";var data=await mc.Net.Json(host+"/versions/loader/"+Uri.EscapeDataString(game),ct);
   result=data.AsArray().Where(x=>x!=null).OrderByDescending(x=>x?["loader"]?.S("stable")=="true").ThenByDescending(x=>Version.TryParse(x?["loader"]?.S("version").Split('-')[0],out var parsed)?parsed:new Version(0,0)).ThenByDescending(x=>x?["loader"]?.I("build")??0).Select(x=>x!["loader"]!.S("version")).Distinct().ToList();
  }
  else
  {
   var url=loader=="forge"?"https://maven.minecraftforge.net/net/minecraftforge/forge/maven-metadata.xml":"https://maven.neoforged.net/releases/net/neoforged/neoforge/maven-metadata.xml";
   using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);timeout.CancelAfter(TimeSpan.FromSeconds(30));var xml=XDocument.Parse(await Network.Http.GetStringAsync(url,timeout.Token));
   var prefix=loader=="forge"?game+"-":NeoPrefix(game);
   result=xml.Descendants("version").Select(v=>v.Value).Where(v=>v.StartsWith(prefix,StringComparison.Ordinal)).OrderByDescending(v=>Version.TryParse((loader=="forge"?v[(game.Length+1)..]:v).Split('-')[0],out var parsed)?parsed:new Version(0,0)).ThenBy(v=>v.Contains("beta")).ToList();
  }
  ct.ThrowIfCancellationRequested();cache[key]=result;return result;
 }
 public async Task<List<ResourceFile>> FabricApiVersions(string game,CancellationToken ct)
 {
  var files=await resources.Files(new("fabric-api","Fabric API","","","mod","https://modrinth.com/mod/fabric-api","Modrinth",0),game,"fabric","",ct);
  return files.Where(f=>ResourceDetails.Games(f,"Modrinth").Contains(game)&&ResourceDetails.Loaders(f,"Modrinth").Contains("fabric")).OrderByDescending(f=>DateTimeOffset.TryParse(f.Metadata.S("date_published"),out var date)?date:DateTimeOffset.MinValue).ToList();
 }
 public async Task<string> Install(JsonNode entry,string root,string loader,string version,string shader,string optifineJar,Settings settings,Transfer task,string shaderVersion="",string? fabricApiVersion=null)
 {
  var existing=Directory.Exists(Path.Combine(root,"versions"))?Directory.GetDirectories(Path.Combine(root,"versions")).Select(Path.GetFileName).ToHashSet(StringComparer.OrdinalIgnoreCase):new HashSet<string?>(StringComparer.OrdinalIgnoreCase);
  var game=entry.S("id");ResourceFile? api=null;
  if(loader=="fabric"&&fabricApiVersion!="")
  {
   task.Detail="确认 Fabric API 适配版本";var choices=await FabricApiVersions(game,task.Cancellation.Token);
   api=choices.FirstOrDefault(f=>fabricApiVersion==null||f.Id==fabricApiVersion)??throw new IOException("没有找到所选 Fabric API 版本，请返回安装页面重新读取或取消 API 选配。");
  }
  await new Compatibility().Validate(game,loader,version,shader,optifineJar,shaderVersion,task.Cancellation.Token);await mc.Install(root,entry,task);var id=game;
  if(loader is "fabric" or "quilt")id=await mc.Fabric(root,game,task,version,loader);
  else if(loader is "forge" or "neoforge")id=await Forge(root,game,loader,version,settings,task);
  if(shader=="optifine"&&loader=="vanilla")id=await Optifine(root,game,optifineJar,settings,task);
  var canonical=VersionIdentity.Name(game,loader,version);if(loader=="vanilla"&&shader=="optifine")canonical=VersionIdentity.Name(game,"optifine",id.StartsWith(game+"-")?id[(game.Length+1)..].Replace("OptiFine_",""):id);
  id=VersionIdentity.Adopt(root,id,canonical,existing.Contains(id),task.Cancellation.Token);
  var target=InstallationTarget(root,id,game,loader,shader);
  var completionMarker=Path.Combine(Path.GetDirectoryName(target.JsonPath)!,".installing");File.WriteAllText(completionMarker,"finishing optional components");
  if(api!=null)
  {
   task.Detail="安装 Fabric API "+api.Metadata.S("version_number",api.Name);
   await resources.Download(new("fabric-api","Fabric API","","","mod","https://modrinth.com/mod/fabric-api","Modrinth",0),api,target,settings,task);
   BackupOlderMods("fabric-api",target,api.Name);
  }
  var present=shader!=""?Compatibility.InstalledShaders(target,true):"";if(shader=="iris"&&present.Contains("OptiFine")||shader=="optifine"&&present.Contains("Iris"))throw new IOException("该实例已安装另一种光影加载器，请先移除后再安装，避免 Iris 与 OptiFine 冲突。");
  if(shader=="iris")await LatestMod("iris",target,settings,task,shaderVersion);
  if(shader=="optifine"&&loader=="forge")
  {
   var dest=Network.SafePath(Path.Combine(target.GameDir,"mods"),Path.GetFileName(optifineJar));Directory.CreateDirectory(Path.GetDirectoryName(dest)!);File.Copy(optifineJar,dest,true);
  }
  GameDefaults.Initialize(target.GameDir,target.Minecraft,settings.ChineseNewGames);task.Cancellation.Token.ThrowIfCancellationRequested();File.Delete(completionMarker);return id;
 }
 // Core installers have finished their file checks at this point. Resolve this
 // exact owned profile even when an interrupted optional step left its marker;
 // public discovery continues hiding it until all optional components finish.
 internal static LocalVersion InstallationTarget(string root,string id,string game,string loader,string shader)
 {
  _=Minecraft.Resolve(root,id);var actual=loader=="vanilla"&&shader=="optifine"?"optifine":loader;
  return new(id,root,actual=="vanilla"?"原版":char.ToUpper(actual[0])+actual[1..],game,actual);
 }
 public static void ValidateCombination(string loader,string shader,string jar,string game)
 {
  if(shader=="iris"&&loader is not ("fabric" or "quilt" or "neoforge"))throw new IOException("Iris 需要 Fabric、Quilt 或有对应 Iris 版本的 NeoForge。");
  if(shader=="optifine")
  {
   if(loader is not ("vanilla" or "forge"))throw new IOException("OptiFine 仅支持原版或兼容的 Forge，不能与 Fabric / Quilt / NeoForge 混装。");
   var name=Path.GetFileName(jar);if(name.StartsWith("preview_",StringComparison.OrdinalIgnoreCase))name=name[8..];if(!File.Exists(jar)||!name.StartsWith("OptiFine_"+game+"_",StringComparison.OrdinalIgnoreCase))throw new IOException("请选择对应 Minecraft "+game+" 的官方 OptiFine 安装包。");
   using var zip=ZipFile.OpenRead(jar);if(zip.GetEntry("optifine/Installer.class")==null)throw new IOException("选择的文件不是 OptiFine 安装包。");
  }
 }
 public async Task LatestMod(string project,LocalVersion target,Settings settings,Transfer task,string pinned="")
 {
  task.Detail="获取匹配版本的最新 "+project;
  var hit=new ProjectHit(project,project,"","","mod","https://modrinth.com/mod/"+project,"Modrinth",0);
  var files=await resources.Files(hit,target.Minecraft,target.Loader,"",task.Cancellation.Token);var latest=files.Where(f=>pinned==""||f.Id==pinned).OrderByDescending(f=>f.Metadata.S("date_published")).FirstOrDefault()??throw new IOException("此游戏版本和加载器没有可用的 "+project+"，请更换安装组合。");
  await resources.Download(hit,latest,target,settings,task);
  BackupOlderMods(project,target,latest.Name);
 }
 static void BackupOlderMods(string project,LocalVersion target,string installedName)
 {
  var mods=Path.Combine(target.GameDir,"mods");foreach(var old in Directory.EnumerateFiles(mods,project+"-*.jar"))if(Path.GetFileName(old)!=installedName)
  {
   var backup=Path.Combine(target.GameDir,".luma-backup",DateTime.Now.ToString("yyyyMMdd-HHmmss"));Directory.CreateDirectory(backup);File.Move(old,Path.Combine(backup,Path.GetFileName(old)),true);
  }
 }
 async Task<string> Forge(string root,string game,string loader,string version,Settings settings,Transfer task)
 {
  var baseUrl=loader=="forge"?"https://maven.minecraftforge.net/net/minecraftforge/forge/":"https://maven.neoforged.net/releases/net/neoforged/neoforge/";
  var artifact=loader=="forge"?"forge":"neoforge";var url=baseUrl+Uri.EscapeDataString(version)+"/"+artifact+"-"+Uri.EscapeDataString(version)+"-installer.jar";
  var jar=Path.Combine(Settings.Downloads,artifact+"-"+version+"-installer.jar");task.Detail="下载官方 "+artifact+" 安装器";
  var sha=(await Network.Http.GetStringAsync(url+".sha1",task.Cancellation.Token)).Trim().Split(' ','\t','\n')[0];if(!System.Text.RegularExpressions.Regex.IsMatch(sha,"^[a-fA-F0-9]{40}$"))throw new IOException("官方安装器校验文件无效");await mc.Net.Download(url,jar,sha,ct:task.Cancellation.Token);
  string id;using(var zip=ZipFile.OpenRead(jar)){var entry=zip.GetEntry("version.json");if(entry==null)throw new IOException("此旧版安装器不支持自动安装，请选择较新的加载器版本");using var s=entry.Open();var n=await JsonNode.ParseAsync(s,cancellationToken:task.Cancellation.Token);id=n!.S("id");}
  var gameJson=Minecraft.Resolve(root,game);var java=await mc.Java(Math.Max(8,gameJson["javaVersion"]?.I("majorVersion",8)??8),settings,task);
  var profiles=Path.Combine(root,"launcher_profiles.json");if(!File.Exists(profiles))await File.WriteAllTextAsync(profiles,"{\"profiles\":{}}",task.Cancellation.Token);
  await RunJava(java,["-Djava.awt.headless=true","-jar",jar,"--installClient",root],root,artifact+"-"+version,task);
  var profile=Network.SafePath(Path.Combine(root,"versions"),id+"/"+id+".json");if(!File.Exists(profile))throw new IOException("安装器没有生成客户端版本描述，请查看日志。");
  await mc.InstallFiles(root,Minecraft.Resolve(root,id),task);return id;
 }
 async Task<string> Optifine(string root,string game,string jar,Settings settings,Transfer task)
 {
  var helper=Path.Combine(Settings.Dependencies,"optifine-helper");Directory.CreateDirectory(helper);var path=Path.Combine(helper,"LumaOptifineInstall.class");
  using(var resource=Assembly.GetExecutingAssembly().GetManifestResourceStream("LumaLauncher.Installers.LumaOptifineInstall.class")??throw new IOException("OptiFine 安装辅助文件缺失"))await using(var output=File.Create(path))await resource.CopyToAsync(output,task.Cancellation.Token);
  var meta=Minecraft.Resolve(root,game);var java=await mc.Java(Math.Max(8,meta["javaVersion"]?.I("majorVersion",8)??8),settings,task);
  var profiles=Path.Combine(root,"launcher_profiles.json");if(!File.Exists(profiles))File.WriteAllText(profiles,"{\"profiles\":{}}");
  await RunJava(java,["-Djava.awt.headless=true","-cp",helper+Path.PathSeparator+jar,"LumaOptifineInstall",root],root,"optifine-"+game,task);
  return Minecraft.Scan(root).FirstOrDefault(v=>v.Minecraft==game&&v.Loader=="optifine")?.Id??throw new IOException("OptiFine 安装后未发现版本描述，请查看日志");
 }
 async Task RunJava(string java,IEnumerable<string> args,string cwd,string label,Transfer task)
 {
  var console=Path.Combine(Path.GetDirectoryName(java)!,"java.exe");if(!File.Exists(console))console=java;
  var psi=new ProcessStartInfo(console){WorkingDirectory=cwd,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};foreach(var a in args)psi.ArgumentList.Add(a);
  using var p=Process.Start(psi)??throw new IOException("无法运行加载器安装器");var log=new StringBuilder();var gate=new object();
  void Line(string? line){if(line==null)return;lock(gate){log.AppendLine(line);}task.Detail=line.Length>180?line[..180]:line;}
  p.OutputDataReceived+=(_,e)=>Line(e.Data);p.ErrorDataReceived+=(_,e)=>Line(e.Data);p.BeginOutputReadLine();p.BeginErrorReadLine();
  try{await p.WaitForExitAsync(task.Cancellation.Token);p.WaitForExit();if(p.ExitCode!=0)throw new IOException("加载器安装失败（退出码 "+p.ExitCode+"），详情见 logs/"+label+".log");}
  catch(OperationCanceledException){try{p.Kill(true);await p.WaitForExitAsync();}catch{}throw;}
  finally{Directory.CreateDirectory(Settings.Logs);lock(gate){File.WriteAllText(Path.Combine(Settings.Logs,label+".log"),log.ToString());}}
 }
}
