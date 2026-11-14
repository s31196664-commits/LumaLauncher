using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Text.Json.Nodes;
using System.Collections.Concurrent;

namespace LumaLauncher;
public class Minecraft
{
 public readonly Network Net=new();
 public const string ManifestUrl="https://piston-meta.mojang.com/mc/game/version_manifest_v2.json";
 public async Task<JsonNode> Manifest(CancellationToken ct=default)
 {
  var cache=Path.Combine(Settings.Data,"manifest.json");
  try { JsonNode n;try{n=await Net.Json(ManifestUrl,ct);}catch when(!ct.IsCancellationRequested){n=await Net.Json("https://launchermeta.mojang.com/mc/game/version_manifest_v2.json",ct);} await File.WriteAllTextAsync(cache,n.ToJsonString(),ct); return n; }
  catch when(!ct.IsCancellationRequested&&File.Exists(cache)) { return JsonNode.Parse(await File.ReadAllTextAsync(cache,ct))!; }
 }
 public static List<LocalVersion> Scan(string root)=>Scan(root,null);
 public static List<LocalVersion> Scan(string root,ISet<string>? unavailable)
 {
  var list=new List<LocalVersion>(); if(!Directory.Exists(Path.Combine(root,"versions")))return list;
  foreach(var d in Directory.EnumerateDirectories(Path.Combine(root,"versions")))
  {
   var id=Path.GetFileName(d); var file=Path.Combine(d,id+".json"); if(!File.Exists(file)||File.Exists(Path.Combine(d,".installing")))continue;
   try { var n=JsonNode.Parse(File.ReadAllText(file))!;var resolved=Resolve(root,id);var text=resolved.ToJsonString(); string loader=text.Contains("fabric-loader")||text.Contains("fabricmc.loader")?"fabric":text.Contains("quilt-loader")?"quilt":text.Contains("neoforge")?"neoforge":text.Contains("minecraftforge")||text.Contains("forge-")?"forge":text.Contains("optifine",StringComparison.OrdinalIgnoreCase)?"optifine":"vanilla";
    var mc=resolved.S("lumaJar",n.S("clientVersion",n.S("inheritsFrom"))); if(mc=="")mc=n["patches"]?.AsArray().FirstOrDefault(x=>x.S("id")=="game")?.S("version")??"";
    if(mc=="")mc=n["arguments"]?["game"]?.AsArray().Select(x=>x?.ToString()??"").FirstOrDefault(x=>Regex.IsMatch(x,@"^(1\.\d+(\.\d+)?|2\d\.\d+(\.\d+)?)$"))??"";
    if(mc=="")mc=Regex.Match(id,@"^(1\.\d+(?:\.\d+)?|2\d\.\d+(?:\.\d+)?)").Value; else if(mc.StartsWith("fabric-")||mc.StartsWith("quilt-"))mc=Regex.Matches(mc,@"(?<![\d.])(1\.\d+(?:\.\d+)?|2\d\.\d+(?:\.\d+)?)(?![\d.])").LastOrDefault()?.Value??mc; if(mc=="")mc=id;
    list.Add(new(id,root,loader=="vanilla"?"原版":char.ToUpper(loader[0])+loader[1..],mc,loader));
   }catch(IOException){unavailable?.Add(id);}catch(UnauthorizedAccessException){unavailable?.Add(id);}catch{}
  }
  return list.OrderByDescending(x=>File.GetLastWriteTime(x.JsonPath)).ToList();
 }
 public static bool Allowed(JsonNode n)
 {
  if(n["rules"] is not JsonArray rules)return true; bool allowed=false;
  foreach(var r in rules.Where(x=>x!=null))
  {
   bool match=true;
   if(r!["os"] is JsonNode os) { if(os.S("name")!=""&&os.S("name")!="windows")match=false; if(os.S("arch")!=""&&os.S("arch")!="x86_64"&&os.S("arch")!="amd64")match=false; if(os.S("version")!=""&&!Regex.IsMatch(Environment.OSVersion.Version.ToString(),os.S("version")))match=false; }
   if(r["features"] is JsonObject features&&features.Any(x=>x.Value?.ToString().Equals("true",StringComparison.OrdinalIgnoreCase)==true))match=false;
   if(match)allowed=r.S("action")=="allow";
  }return allowed;
 }
 public static string MavenPath(string name)
 {
  var bits=name.Split(':'); if(bits.Length<3)throw new IOException("依赖坐标无效："+name); var ext="jar"; var ver=bits[2].Split('@'); if(ver.Length>1)ext=ver[1]; return bits[0].Replace('.','/')+"/"+bits[1]+"/"+ver[0]+"/"+bits[1]+"-"+ver[0]+(bits.Length>3?"-"+bits[3]:"")+"."+ext;
 }
 public static JsonNode Resolve(string root,string id,HashSet<string>? seen=null)
 {
  seen??=[]; if(!seen.Add(id)||seen.Count>12)throw new IOException("版本继承关系有循环");
  var n=JsonNode.Parse(File.ReadAllText(Network.SafePath(Path.Combine(root,"versions"),id+"/"+id+".json")))!; var parent=n.S("inheritsFrom"); if(parent=="")return n;
  var p=Resolve(root,parent,seen); var merged=p.DeepClone();
  foreach(var entry in n.AsObject()) { if(entry.Key=="libraries")continue; if(entry.Key=="arguments") { merged["arguments"]??=new JsonObject(); foreach(var arg in entry.Value!.AsObject()) { var arr=new JsonArray(); foreach(var x in p["arguments"].A(arg.Key))arr.Add(x.DeepClone()); foreach(var x in entry.Value.A(arg.Key))arr.Add(x.DeepClone()); merged["arguments"]![arg.Key]=arr; } } else merged[entry.Key]=entry.Value?.DeepClone(); }
  var libs=new Dictionary<string,JsonNode>(); foreach(var lib in p.A("libraries").Concat(n.A("libraries"))) { var parts=lib.S("name").Split(':'); var key=string.Join(':',parts.Take(2))+(parts.Length>3?":"+parts[3]:""); libs[key]=lib.DeepClone(); }
  merged["libraries"]=new JsonArray(libs.Values.ToArray()); merged["lumaJar"]=p.S("lumaJar",p.S("id")); return merged;
 }
 public async Task Install(string root,JsonNode entry,Transfer t)
 {
  var ct=t.Cancellation.Token; var id=entry.S("id"); var folder=Network.SafePath(Path.Combine(root,"versions"),id); Directory.CreateDirectory(folder); var marker=Path.Combine(folder,".installing");
  await File.WriteAllTextAsync(marker,"pending",ct); t.Detail="读取官方版本描述";
  var metadata=Path.Combine(folder,id+".json"); await Net.Download(entry.S("url"),metadata,entry.S("sha1"),ct:ct); var n=JsonNode.Parse(await File.ReadAllTextAsync(metadata,ct))!;
  await InstallFiles(root,n,t); File.Delete(marker);
 }
 public async Task InstallFiles(string root,JsonNode n,Transfer t)
 {
  var ct=t.Cancellation.Token; var jobs=new List<(string url,string path,string hash,long size)>();
  var client=n["downloads"]?["client"]; var id=n.S("lumaJar",n.S("id")); if(client!=null)jobs.Add((client.S("url"),Network.SafePath(Path.Combine(root,"versions"),id+"/"+id+".jar"),client.S("sha1"),long.TryParse(client.S("size"),out var cs)?cs:0));
  foreach(var lib in n.A("libraries").Where(Allowed))
  {
   var artifact=lib["downloads"]?["artifact"];
   if(artifact!=null){var path=Network.SafePath(Path.Combine(root,"libraries"),artifact.S("path",MavenPath(lib.S("name"))));if(artifact.S("url")==""){if(!Network.Verify(path,artifact.S("sha1")))throw new IOException("加载器生成文件缺失，请重新安装："+Path.GetFileName(path));}else jobs.Add((artifact.S("url"),path,artifact.S("sha1"),long.TryParse(artifact.S("size"),out var ls)?ls:0));}
   else if(lib["downloads"]==null) { var path=MavenPath(lib.S("name")); jobs.Add((lib.S("url","https://libraries.minecraft.net/").TrimEnd('/')+"/"+path,Network.SafePath(Path.Combine(root,"libraries"),path),"",0)); }
   var classifier=lib["natives"]?.S("windows").Replace("${arch}","64"); if(!string.IsNullOrEmpty(classifier)&&lib["downloads"]?["classifiers"]?[classifier] is JsonNode native)jobs.Add((native.S("url"),Network.SafePath(Path.Combine(root,"libraries"),native.S("path")),native.S("sha1"),native.I("size")));
  }
  if(n["assetIndex"] is JsonNode index)
  {
   t.Detail="读取资源索引"; var ip=Network.SafePath(Path.Combine(root,"assets","indexes"),index.S("id")+".json"); await Net.Download(index.S("url"),ip,index.S("sha1"),index.I("size"),ct);
   var data=JsonNode.Parse(await File.ReadAllTextAsync(ip,ct))!;
   foreach(var obj in (data["objects"] as JsonObject??new()).Select(x=>x.Value!).GroupBy(x=>x.S("hash")).Select(x=>x.First())) { var h=obj.S("hash"); if(h.Length!=40)throw new IOException("无效的资源哈希"); jobs.Add(("https://resources.download.minecraft.net/"+h[..2]+"/"+h,Path.Combine(root,"assets","objects",h[..2],h),h,obj.I("size"))); }
  }
  if(n["logging"]?["client"]?["file"] is JsonNode log)jobs.Add((log.S("url"),Network.SafePath(Path.Combine(root,"assets","log_configs"),log.S("id")),log.S("sha1"),log.I("size")));
  int done=0; t.Detail=$"准备校验 {jobs.Count} 个文件";
  await Parallel.ForEachAsync(jobs,new ParallelOptions{MaxDegreeOfParallelism=8,CancellationToken=ct},async(j,token)=> { await Net.Download(j.url,j.path,j.hash,j.size,token); var d=Interlocked.Increment(ref done); t.Percent=100.0*d/jobs.Count; t.Detail=$"游戏文件 {d:N0} / {jobs.Count:N0} · {Path.GetFileName(j.path)}"; });
  // Old asset layouts are materialized from verified object files.
  if(n["assetIndex"] is JsonNode ai)
  {
   var data=JsonNode.Parse(await File.ReadAllTextAsync(Path.Combine(root,"assets","indexes",ai.S("id")+".json"),ct))!;
   if(data.S("virtual")=="true"||data.S("map_to_resources")=="true") foreach(var obj in data["objects"]!.AsObject()) { ct.ThrowIfCancellationRequested(); var h=obj.Value.S("hash"); var dest=Network.SafePath(data.S("virtual")=="true"?Path.Combine(root,"assets","virtual",ai.S("id")):Path.Combine(root,"resources"),obj.Key); Directory.CreateDirectory(Path.GetDirectoryName(dest)!); File.Copy(Path.Combine(root,"assets","objects",h[..2],h),dest,true); }
  }
 }
 public async Task<string> Fabric(string root,string mc,Transfer t,string? pinned=null,string loader="fabric")
 {
  var host=loader=="quilt"?"https://meta.quiltmc.org/v3":"https://meta.fabricmc.net/v2";
  var versions=await Net.Json(host+"/versions/loader/"+Uri.EscapeDataString(mc),t.Cancellation.Token);
  var version=pinned??versions.AsArray().FirstOrDefault(x=>x?["loader"]?.S("stable")=="true")?["loader"]?.S("version")??versions.AsArray().FirstOrDefault()?["loader"]?.S("version");
  if(string.IsNullOrWhiteSpace(version))throw new IOException("此 Minecraft 版本尚无可用的 "+loader+" 加载器");
  var profile=await Net.Json(host+"/versions/loader/"+Uri.EscapeDataString(mc)+"/"+Uri.EscapeDataString(version)+"/profile/json",t.Cancellation.Token);
  var id=profile.S("id"); var p=Network.SafePath(Path.Combine(root,"versions"),id+"/"+id+".json"); Directory.CreateDirectory(Path.GetDirectoryName(p)!); var marker=Path.Combine(Path.GetDirectoryName(p)!,".installing"); File.WriteAllText(marker,"pending"); await File.WriteAllTextAsync(p,profile.ToJsonString(J.Pretty),t.Cancellation.Token); await InstallFiles(root,Resolve(root,id),t); File.Delete(marker); return id;
 }
 public static void ExtractZip(string archive,string target,Func<string,bool>? include=null)
 {
  using var zip=ZipFile.OpenRead(archive); long total=0; if(zip.Entries.Count>200000)throw new IOException("压缩包文件过多");
  foreach(var e in zip.Entries) { if(include!=null&&!include(e.FullName))continue; if(e.FullName.EndsWith('/'))continue; if((total+=e.Length)>8L*1024*1024*1024)throw new IOException("解压内容超过 8 GB 限制"); var dest=Network.SafePath(target,e.FullName); Directory.CreateDirectory(Path.GetDirectoryName(dest)!); e.ExtractToFile(dest,true); }
 }
 public async Task<string> Java(int major,Settings settings,Transfer t)
 {
  if(!string.IsNullOrWhiteSpace(settings.JavaPath)) { if(!File.Exists(settings.JavaPath))throw new IOException("所选 Java 已不在原位置，请在设置中重新检测或改用自动选择。"); return settings.JavaPath; }
  t.Detail="检测设备已有 Java "+major;var detected=await Task.Run(()=>JavaDiscovery.Choose(major,JavaDiscovery.Scan(ct:t.Cancellation.Token)),t.Cancellation.Token);if(detected!=null){t.Detail="使用设备已有 Java "+detected.Major;return detected.Path;}
  return await new JavaProvisioning().EnsureRuntime(major,Settings.Dependencies,t);
 }
 public async Task<Process> Launch(LocalVersion v,Settings s,Account? account,Transfer t)
 {
  if(!Regex.IsMatch(s.PlayerName,@"^[A-Za-z0-9_]{3,16}$")&&account==null)throw new IOException("离线名称需要 3–16 位英文字母、数字或下划线");
  var n=Resolve(v.Root,v.Id); var major=n["javaVersion"]?.I("majorVersion",8)??8;
  var java=await Java(major,s,t); await InstallFiles(v.Root,n,t); t.Detail="准备游戏语言与离线皮肤";
  GameDefaults.Initialize(v.GameDir,v.Minecraft,s.ChineseNewGames);
  try{GameDefaults.ApplySkin(v,n,s.OfflineSkin,account!=null,t.Cancellation.Token);}catch(Exception ex)when(ex is not OperationCanceledException){try{Directory.CreateDirectory(Settings.Logs);File.AppendAllText(Path.Combine(Settings.Logs,"launcher.log"),DateTime.Now+" Skin: "+ex.Message+"\n");}catch{}}
  t.Detail="准备启动参数";
  var natives=Path.Combine(v.GameDir,"luma-natives"); Directory.CreateDirectory(natives); var classpath=new List<string>();
  foreach(var lib in n.A("libraries").Where(Allowed))
  {
   var artifact=lib["downloads"]?["artifact"]; if(artifact!=null||lib["downloads"]==null) { var path=artifact?.S("path")??MavenPath(lib.S("name")); classpath.Add(Network.SafePath(Path.Combine(v.Root,"libraries"),path)); }
   var classifier=lib["natives"]?.S("windows").Replace("${arch}","64"); if(!string.IsNullOrEmpty(classifier)&&lib["downloads"]?["classifiers"]?[classifier] is JsonNode native)ExtractZip(Network.SafePath(Path.Combine(v.Root,"libraries"),native.S("path")),natives,x=>!x.StartsWith("META-INF/")&&!lib["extract"].A("exclude").Any(e=>x.StartsWith(e.ToString(),StringComparison.Ordinal)));
  }
  var jar=n.S("lumaJar",n.S("jar",v.Id)); classpath.Add(Network.SafePath(Path.Combine(v.Root,"versions"),jar+"/"+jar+".jar")); Directory.CreateDirectory(v.GameDir);
  var vars=new Dictionary<string,string>{["auth_player_name"]=account?.Name??s.PlayerName,["version_name"]=v.Id,["game_directory"]=v.GameDir,["assets_root"]=Path.Combine(v.Root,"assets"),["assets_index_name"]=n["assetIndex"]?.S("id")??n.S("assets"),["auth_uuid"]=account?.Uuid??Settings.OfflineUuid(s.PlayerName),["auth_access_token"]=account?.AccessToken??"0",["auth_session"]=account?.AccessToken??"0",["user_type"]=account==null?"legacy":"msa",["version_type"]=string.IsNullOrWhiteSpace(s.GameCustomInfo)?n.S("type","release"):s.GameCustomInfo.Trim(),["natives_directory"]=natives,["launcher_name"]="LumaLauncher",["launcher_version"]=Updates.CurrentVersion,["classpath"]=string.Join(';',classpath),["classpath_separator"]=";",["library_directory"]=Path.Combine(v.Root,"libraries"),["user_properties"]="{}",["clientid"]=s.ClientId,["auth_xuid"]=account?.Xuid??"",["resolution_width"]="1280",["resolution_height"]="720",["game_assets"]=Path.Combine(v.Root,"assets","virtual",n["assetIndex"]?.S("id")??"legacy")};
  string Expand(string a)=>Regex.Replace(a,@"\$\{([^}]+)\}",m=>vars.TryGetValue(m.Groups[1].Value,out var val)?val:m.Value);
  var psi=new ProcessStartInfo(java){WorkingDirectory=v.GameDir,UseShellExecute=false}; var args=new List<string>();
  if(n["arguments"]?["jvm"] is JsonArray jvm)args.AddRange(Arguments(jvm)); else args.AddRange(["-Djava.library.path=${natives_directory}","-cp","${classpath}"]);
  if(s.OptimizeMemory)MemoryBudget.OptimizeLauncher();var allocated=MemoryBudget.Allocation(s,v,MemoryBudget.Read());
  args.Add("-Xmx"+allocated+"M"); args.Add("-Dfile.encoding=UTF-8");
  if(n["logging"]?["client"] is JsonNode log)args.Add(log.S("argument").Replace("${path}",Network.SafePath(Path.Combine(v.Root,"assets","log_configs"),log["file"]!.S("id"))));
  args.Add(n.S("mainClass"));
  if(n["arguments"]?["game"] is JsonArray game)args.AddRange(Arguments(game)); else args.AddRange(Regex.Matches(n.S("minecraftArguments"),"\"[^\"]*\"|\\S+").Select(m=>m.Value.Trim('"')));
  GameWindowPreferences.Arguments(args,s);
  foreach(var a in args){var expanded=Expand(a);if(expanded.StartsWith("-DignoreList=",StringComparison.Ordinal))expanded+=","+jar+".jar";psi.ArgumentList.Add(expanded);}
  t.Cancellation.Token.ThrowIfCancellationRequested(); var process=Process.Start(psi)??throw new IOException("无法创建游戏进程");GameWindowPreferences.Apply(process,s);
  try{Directory.CreateDirectory(Settings.Logs);File.AppendAllText(Path.Combine(Settings.Logs,"launcher.log"),$"{DateTime.Now:O} Launch {v.Id}, Java {major}, pid {process.Id}, root {v.Root}\n");}catch{} return process;
 }
 public static IEnumerable<string> Arguments(JsonArray arr)
 {
  foreach(var a in arr) { if(a is JsonValue)yield return a.ToString(); else if(a!=null&&Allowed(a)) { if(a["value"] is JsonArray values)foreach(var val in values)yield return val!.ToString(); else if(a["value"]!=null)yield return a["value"]!.ToString(); } }
 }
}
