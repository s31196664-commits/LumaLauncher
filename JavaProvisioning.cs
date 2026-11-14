using System.Collections.Concurrent;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace LumaLauncher;

// Provisioning is deliberately independent of machine discovery: callers can request a
// runtime in an empty portable directory without executing any discovered binaries.
public sealed class JavaProvisioning
{
 const string RuntimeIndex="/v1/products/java-runtime/2ec0cc96c44e5a76b9c8b7c39df7210883d12871/all.json";
 static readonly ConcurrentDictionary<string,SemaphoreSlim> Gates=new(StringComparer.OrdinalIgnoreCase);
 readonly HttpClient http;
 public JavaProvisioning(HttpClient? http=null)=>this.http=http??Network.Http;

 public async Task<string> EnsureRuntime(int major,string dependencies,Transfer transfer)
 {
  if(major<8||major>99)throw new IOException("Java 主版本无效："+major);
  var ct=transfer.Cancellation.Token;ct.ThrowIfCancellationRequested();
  dependencies=Path.GetFullPath(dependencies);Directory.CreateDirectory(dependencies);
  if((File.GetAttributes(dependencies)&FileAttributes.ReparsePoint)!=0)throw new IOException("Java 依赖目录不能为链接目录");
  var target=Network.SafePath(dependencies,"java-"+major);var gate=Gates.GetOrAdd(target,_=>new(1,1));
  await gate.WaitAsync(ct);
  try
  {
   if(FindRuntime(target,major) is { } existing){transfer.Detail="使用已下载 Java "+major;return existing;}
   var errors=new List<string>();
   foreach(var provider in new[]{"Mojang","Azul jre","Azul jdk","Adoptium jre","Adoptium jdk"})
   {
    ct.ThrowIfCancellationRequested();
    var stage=Network.SafePath(dependencies,$".java-{major}-{Guid.NewGuid():N}.staging");
    Directory.CreateDirectory(stage);
    try
    {
     transfer.Detail=$"获取 Java {major} · {provider}";transfer.Percent=0;
     var receipt=provider=="Mojang"?await Mojang(major,stage,transfer):await Archive(major,provider,stage,transfer);
     ct.ThrowIfCancellationRequested();
     var java=FindRuntime(stage,major)??throw new IOException("下载包缺少完整的 Java "+major+" x64 运行环境");
     var relative=Path.GetRelativePath(stage,java);
     await File.WriteAllTextAsync(Path.Combine(stage,".luma-java.json"),receipt.ToJsonString(),ct);
     Publish(stage,target,ct);transfer.Percent=100;transfer.Detail=$"Java {major} 已就绪 · {provider}";
     return Path.Combine(target,relative);
    }
    catch(Exception ex) when(!ct.IsCancellationRequested&&Recoverable(ex)){errors.Add(provider+"："+ex.Message);}
    finally{if(Directory.Exists(stage))Directory.Delete(stage,true);}
   }
   throw new IOException($"Java {major} 自动下载失败，请重试或在设置中选择已安装的 Java。\n"+string.Join("\n",errors));
  }
  finally{gate.Release();}
 }

 static bool Recoverable(Exception ex)=>ex is HttpRequestException or IOException or JsonException or OperationCanceledException or InvalidOperationException or FormatException;
 static int Major(string version)=>int.TryParse(Regex.Match(version,@"^(?:1\.)?(\d+)").Groups[1].Value,out var major)?major:0;
 static string? FindRuntime(string folder,int major)
 {
  if(!Directory.Exists(folder)||(File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)return null;
  // Never follow directory links during automatic selection.
  var options=new EnumerationOptions{RecurseSubdirectories=true,AttributesToSkip=FileAttributes.ReparsePoint,IgnoreInaccessible=true};
  foreach(var path in Directory.EnumerateFiles(folder,"javaw.exe",options))
  {
   var runtime=JavaDiscovery.Inspect(path);if(runtime==null||JavaDiscovery.Choose(major,[runtime])==null)continue;
   var bin=Path.GetDirectoryName(path)!;
   if(File.Exists(Path.Combine(bin,"java.exe"))&&(File.Exists(Path.Combine(bin,"server","jvm.dll"))||File.Exists(Path.Combine(bin,"client","jvm.dll"))))return path;
  }
  return null;
 }

 async Task<JsonObject> Mojang(int major,string stage,Transfer transfer)
 {
  var ct=transfer.Cancellation.Token;JsonNode? index=null;Exception? error=null;
  foreach(var host in new[]{"piston-meta.mojang.com","launchermeta.mojang.com"})
  {
   try{index=await Json("https://"+host+RuntimeIndex,ct);break;}
   catch(Exception ex) when(!ct.IsCancellationRequested&&Recoverable(ex)){error=ex;}
  }
  if(index==null)throw new IOException("官方运行库索引读取失败",error);
  var platform=index["windows-x64"] as JsonObject??throw new IOException("官方索引不含 Windows x64");
  var candidates=platform.SelectMany(x=>(x.Value as JsonArray??[]).Where(x=>x!=null).Select(v=>(component:x.Key,node:v!)))
   .Where(x=>Major(x.node["version"].S("name"))==major)
   .OrderByDescending(x=>x.node["version"].S("released"),StringComparer.Ordinal).ToList();
  var selected=candidates.FirstOrDefault();if(selected.node==null)throw new IOException("官方运行库索引暂无 Java "+major);
  var manifest=selected.node["manifest"]??throw new IOException("官方运行库缺少清单");
  var manifestUrl=Trusted(manifest.S("url"),"Mojang");var manifestPath=Path.Combine(stage,".luma-runtime-manifest.json");
  await Download(manifestUrl,manifestPath,manifest.S("sha1"),"SHA1",Size(manifest),ct);
  var data=JsonNode.Parse(await File.ReadAllTextAsync(manifestPath,ct))??throw new IOException("官方运行库清单为空");
  var files=data["files"] as JsonObject??throw new IOException("官方运行库清单没有文件");
  if(files.Count>200000)throw new IOException("Java 运行库文件过多");
  long total=0;var jobs=new List<(string url,string path,string sha,long size)>();
  foreach(var item in files)
  {
   var path=Network.SafePath(stage,item.Key);var kind=item.Value.S("type");
   if(kind=="directory"){Directory.CreateDirectory(path);continue;}
   if(kind!="file")throw new IOException("Java 运行库包含不受支持的链接类型");
   var raw=item.Value?["downloads"]?["raw"]??throw new IOException("Java 文件缺少原始下载");
   var size=Size(raw);if(size<=0||(total+=size)>8L*1024*1024*1024)throw new IOException("Java 运行库文件大小无效");
   jobs.Add((Trusted(raw.S("url"),"Mojang"),path,raw.S("sha1"),size));
  }
  int done=0;
  await Parallel.ForEachAsync(jobs,new ParallelOptions{MaxDegreeOfParallelism=6,CancellationToken=ct},async(job,token)=>
  {
   await Download(job.url,job.path,job.sha,"SHA1",job.size,token);
   var count=Interlocked.Increment(ref done);transfer.Percent=100.0*count/jobs.Count;transfer.Detail=$"Java {major} · Mojang 文件 {count} / {jobs.Count}";
  });
  return new(){["provider"]="Mojang",["component"]=selected.component,["version"]=selected.node["version"].S("name"),["url"]=manifestUrl,["sha1"]=manifest.S("sha1"),["files"]=jobs.Count,["bytes"]=total};
 }

 async Task<JsonObject> Archive(int major,string provider,string stage,Transfer transfer)
 {
  var ct=transfer.Cancellation.Token;var type=provider.EndsWith("jre",StringComparison.Ordinal)?"jre":"jdk";JsonNode package;string url,hash;long size;
  if(provider.StartsWith("Azul",StringComparison.Ordinal))
  {
   var list=await Json($"https://api.azul.com/metadata/v1/zulu/packages/?java_version={major}&os=windows&arch=x64&archive_type=zip&java_package_type={type}&javafx_bundled=false&release_status=ga&availability_types=CA&latest=true&include_fields=sha256_hash&page_size=1",ct);
   package=(list as JsonArray)?.FirstOrDefault()??throw new IOException("Azul 没有匹配的 Java "+major);
   // Some Metadata API responses omit optional hashes; fetch authoritative details.
   if(package.S("sha256_hash")==""&&Guid.TryParse(package.S("package_uuid"),out var id))package=await Json("https://api.azul.com/metadata/v1/zulu/packages/"+id,ct);
   url=Trusted(package.S("download_url"),"Azul");hash=package.S("sha256_hash");size=Size(package);
  }
  else
  {
   var list=await Json($"https://api.adoptium.net/v3/assets/latest/{major}/hotspot?architecture=x64&image_type={type}&os=windows",ct);
   package=(list as JsonArray)?.FirstOrDefault()?["binary"]?["package"]??throw new IOException("Adoptium 没有匹配的 Java "+major);
   url=Trusted(package.S("link"),"Adoptium");hash=package.S("checksum");size=Size(package);
  }
  var archive=Path.Combine(stage,".luma-runtime.zip");
  await Download(url,archive,hash,"SHA256",size,ct,(done,total)=>transfer.Detail=$"Java {major} · {provider} · {done/1048576.0:F1} / {total/1048576.0:F1} MB");
  var archiveBytes=new FileInfo(archive).Length;
  transfer.Detail=$"解压 Java {major} · {provider}";await Extract(archive,stage,ct);File.Delete(archive);
  return new(){["provider"]=provider,["url"]=url,["sha256"]=hash,["archiveBytes"]=archiveBytes};
 }

 static long Size(JsonNode node)=>long.TryParse(node.S("size"),out var size)?size:0;
 static string Trusted(string url,string provider)
 {
  Network.Https(url);var uri=new Uri(url);
  var allowed=provider switch
  {
   "Mojang"=>uri.Host is "piston-meta.mojang.com" or "launchermeta.mojang.com" or "piston-data.mojang.com" or "launcher.mojang.com",
   "Azul"=>uri.Host is "cdn.azul.com" or "api.azul.com",
   "Adoptium"=>uri.Host=="github.com"&&uri.AbsolutePath.StartsWith("/adoptium/",StringComparison.Ordinal),
   _=>false
  };
  if(!allowed)throw new IOException("Java 下载地址不属于受信任的官方来源");return url;
 }

 async Task<JsonNode> Json(string url,CancellationToken ct)
 {
  for(int attempt=0;;attempt++)
  {
   try
   {
    using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);timeout.CancelAfter(TimeSpan.FromSeconds(35));
    using var response=await http.GetAsync(url,timeout.Token);response.EnsureSuccessStatusCode();
    if(response.RequestMessage?.RequestUri is {Scheme:not "https"})throw new IOException("Java 元数据重定向必须使用 HTTPS");
    return JsonNode.Parse(await response.Content.ReadAsStringAsync(timeout.Token))??throw new IOException("Java 来源返回空数据");
   }
   catch(Exception ex) when(!ct.IsCancellationRequested&&attempt<1&&Recoverable(ex)){await Task.Delay(300,ct);}
  }
 }

 async Task Download(string url,string path,string hash,string algorithm,long size,CancellationToken ct,Action<long,long>? progress=null)
 {
  var length=algorithm=="SHA256"?64:40;
  if(hash.Length!=length||!hash.All(Uri.IsHexDigit))throw new IOException("Java 来源缺少有效的 "+algorithm+" 校验值");
  Directory.CreateDirectory(Path.GetDirectoryName(path)!);
  for(int attempt=0;;attempt++)
  {
   var part=path+".part";
   try
   {
    using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);timeout.CancelAfter(TimeSpan.FromSeconds(35));
    using var response=await http.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,timeout.Token);response.EnsureSuccessStatusCode();
    if(response.RequestMessage?.RequestUri is {Scheme:not "https"})throw new IOException("Java 下载重定向必须使用 HTTPS");
    var total=response.Content.Headers.ContentLength??size;long done=0;
    await using(var input=await response.Content.ReadAsStreamAsync(timeout.Token))
    await using(var output=new FileStream(part,FileMode.Create,FileAccess.Write,FileShare.None,131072,true))
    {
     var buffer=new byte[131072];int read;long tick=0;
     while((read=await input.ReadAsync(buffer,timeout.Token))>0)
     {
      timeout.CancelAfter(TimeSpan.FromSeconds(35));await output.WriteAsync(buffer.AsMemory(0,read),ct);done+=read;
      if(done>8L*1024*1024*1024)throw new IOException("Java 下载超过大小限制");
      if(Environment.TickCount64-tick>150){progress?.Invoke(done,total);tick=Environment.TickCount64;}
     }
    }
    if(!Network.Verify(part,hash,algorithm,size)||total>0&&done!=total)throw new IOException("Java "+algorithm+" 或大小校验失败");
    ct.ThrowIfCancellationRequested();File.Move(part,path,true);progress?.Invoke(done,total);return;
   }
   catch(Exception ex) when(!ct.IsCancellationRequested&&attempt<1&&Recoverable(ex)){await Task.Delay(300,ct);}
   finally{if(File.Exists(part))File.Delete(part);}
  }
 }

 static async Task Extract(string archive,string stage,CancellationToken ct)
 {
  using var zip=ZipFile.OpenRead(archive);if(zip.Entries.Count>200000)throw new IOException("Java 压缩包文件过多");long total=0;
  foreach(var entry in zip.Entries)
  {
   ct.ThrowIfCancellationRequested();
   if((total+=entry.Length)>8L*1024*1024*1024||((entry.ExternalAttributes>>16)&0xf000)==0xa000)throw new IOException("Java 压缩包内容无效");
   var dest=Network.SafePath(stage,entry.FullName);if(entry.FullName.EndsWith('/')){Directory.CreateDirectory(dest);continue;}
   if(Path.GetFileName(dest).StartsWith(".luma-",StringComparison.OrdinalIgnoreCase))throw new IOException("Java 压缩包占用了保留的安装文件名");
   Directory.CreateDirectory(Path.GetDirectoryName(dest)!);await using var input=entry.Open();await using var output=new FileStream(dest,FileMode.CreateNew,FileAccess.Write,FileShare.None,131072,true);
   await input.CopyToAsync(output,ct);
  }
 }

 static void Publish(string stage,string target,CancellationToken ct)
 {
  ct.ThrowIfCancellationRequested();var previous=stage+".previous";var moved=false;var published=false;
  try
  {
   if(Directory.Exists(target)){if((File.GetAttributes(target)&FileAttributes.ReparsePoint)!=0)throw new IOException("Java 安装目标不能为链接目录");Directory.Move(target,previous);moved=true;}
   try{Directory.Move(stage,target);published=true;}catch{if(moved&&!Directory.Exists(target))Directory.Move(previous,target);throw;}
  }
  finally{if(published&&Directory.Exists(previous))Directory.Delete(previous,true);}
 }
}
