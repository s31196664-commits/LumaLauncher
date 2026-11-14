using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace LumaLauncher;
public record ReleaseNote(string Version,string Date,string[] Changes);
public record ReleaseManifest(int Schema,string Version,string ReleasedAt,string Package,string Sha256,long Size,ReleaseNote[] History,long Build=0);
public record SignedRelease(string Payload,string Signature);
public record UpdateOffer(string Directory,ReleaseManifest Manifest,string Envelope);
public record UpdatePlan(string Target,string Package,string Envelope,int ParentId,long ParentStartTicks,string OriginalSha256);

public static class Updates
{
 public static readonly JsonSerializerOptions Json=new(){PropertyNameCaseInsensitive=true,WriteIndented=true};
 public static string CurrentVersion=>typeof(Updates).Assembly.GetName().Version?.ToString(3)??"1.0.0";
 public static long CurrentBuild=>ParseBuild(typeof(Updates).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion??"");
 static long ParseBuild(string text)=>long.TryParse(Regex.Match(text,@"\+(\d{10})(?:\D|$)").Groups[1].Value,out var build)?build:0;
 public static bool IsNewer(ReleaseManifest release)=>IsNewer(release,CurrentVersion,CurrentBuild);
 public static bool IsNewer(ReleaseManifest release,string version,long build)=>VersionNumber(release.Version)>VersionNumber(version)||VersionNumber(release.Version)==VersionNumber(version)&&release.Build>build;
 public static Version VersionNumber(string text)
 {
  if(!Regex.IsMatch(text,@"^\d+\.\d+\.\d+$")||!Version.TryParse(text,out var v))throw new IOException("更新版本号无效");return v;
 }
 static string PublicKey()
 {
  using var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("LumaLauncher.UpdatePublicKey.pem")??throw new IOException("更新公钥缺失");using var reader=new StreamReader(stream);return reader.ReadToEnd();
 }
 static bool IsRemote(string value,out Uri baseUri)
 {
  if(Uri.TryCreate(value.TrimEnd('/'),UriKind.Absolute,out baseUri!)&&(baseUri.Scheme==Uri.UriSchemeHttp||baseUri.Scheme==Uri.UriSchemeHttps)&&!baseUri.IsLoopback)return true;
  baseUri=null!;return false;
 }
 static string RemotePath(Uri directory,string relative)
 {
  var path=Uri.UnescapeDataString(directory.AbsolutePath).TrimEnd('/');
  var pieces=path.Split('/',StringSplitOptions.RemoveEmptyEntries).ToList();
  if(pieces.Count>0&&pieces[0].Equals("云盘",StringComparison.OrdinalIgnoreCase))pieces.RemoveAt(0);
  foreach(var item in relative.Replace('\\','/').Split('/',StringSplitOptions.RemoveEmptyEntries))pieces.Add(item);
  return "/"+string.Join('/',pieces);
 }
 static async Task<string> ResolveRemoteFile(string directory,string relative,CancellationToken ct)
 {
  if(!IsRemote(directory,out var root))throw new IOException("更新源地址无效");
  if(!Uri.UnescapeDataString(root.AbsolutePath).StartsWith("/云盘/",StringComparison.Ordinal))return root.GetLeftPart(UriPartial.Path).TrimEnd('/')+"/"+string.Join('/',relative.Replace('\\','/').Split('/').Select(Uri.EscapeDataString));
  var endpoint=new Uri(root.GetLeftPart(UriPartial.Authority)+"/api/fs/get");
  var payload=JsonSerializer.Serialize(new{path=RemotePath(root,relative),password=""});
  using var content=new StringContent(payload,Encoding.UTF8,"application/json");
  using var request=new HttpRequestMessage(HttpMethod.Post,endpoint){Content=content};using var response=await UpdateHttp.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,ct);response.EnsureSuccessStatusCode();
  await using var body=await response.Content.ReadAsStreamAsync(ct);var json=JsonNode.Parse(await ReadLimited(body,ct));
  if(json?.I("code")!=200)throw new IOException("更新源没有公开文件下载权限");
  var raw=json["data"]?.S("raw_url");
  if(string.IsNullOrWhiteSpace(raw)||!Uri.TryCreate(raw,UriKind.Absolute,out var uri)||uri.Host!=root.Host||uri.Port!=root.Port||(uri.Scheme!=root.Scheme&&!(root.Scheme=="http"&&uri.Scheme=="https")))throw new IOException("更新源返回的直链不受信任");
  return raw;
 }
 static async Task<(Stream Stream,long Length)> OpenRemote(string directory,string relative,CancellationToken ct)
 {
  var raw=await ResolveRemoteFile(directory,relative,ct);var response=await UpdateHttp.GetAsync(raw,HttpCompletionOption.ResponseHeadersRead,ct);
  try{response.EnsureSuccessStatusCode();var stream=await response.Content.ReadAsStreamAsync(ct);return (new ResponseStream(stream,response),response.Content.Headers.ContentLength??0);}catch{response.Dispose();throw;}
 }
 static readonly HttpClient UpdateHttp=new(new SocketsHttpHandler{AllowAutoRedirect=false,ConnectTimeout=TimeSpan.FromSeconds(12)}){Timeout=TimeSpan.FromMinutes(8)};
 static async Task<string> ReadLimited(Stream input,CancellationToken ct)
 {
  using var bytes=new MemoryStream();var buffer=new byte[16384];int count;while((count=await input.ReadAsync(buffer,ct))>0){if(bytes.Length+count>1024*1024)throw new IOException("更新清单过大");bytes.Write(buffer,0,count);}return Encoding.UTF8.GetString(bytes.ToArray());
 }
 sealed class ResponseStream(Stream inner,HttpResponseMessage response):Stream
 {
  protected override void Dispose(bool disposing){if(disposing){inner.Dispose();response.Dispose();}base.Dispose(disposing);} public override bool CanRead=>inner.CanRead;public override bool CanSeek=>false;public override bool CanWrite=>false;public override long Length=>inner.Length;public override long Position{get=>inner.Position;set=>throw new NotSupportedException();}public override void Flush()=>inner.Flush();public override int Read(byte[] b,int o,int c)=>inner.Read(b,o,c);public override long Seek(long o,SeekOrigin w)=>throw new NotSupportedException();public override void SetLength(long v)=>throw new NotSupportedException();public override void Write(byte[] b,int o,int c)=>throw new NotSupportedException();public override ValueTask<int> ReadAsync(Memory<byte> b,CancellationToken ct=default)=>inner.ReadAsync(b,ct);
 }
 public static ReleaseManifest VerifyEnvelope(string envelope,string? publicKey=null)
 {
  if(Encoding.UTF8.GetByteCount(envelope)>1024*1024)throw new IOException("更新清单过大");
  var signed=JsonSerializer.Deserialize<SignedRelease>(envelope,Json)??throw new IOException("更新清单为空");
  try
  {
   var payload=Convert.FromBase64String(signed.Payload);var signature=Convert.FromBase64String(signed.Signature);using var rsa=RSA.Create();rsa.ImportFromPem(publicKey??PublicKey());
   if(!rsa.VerifyData(payload,signature,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1))throw new IOException("更新签名不匹配，已停止更新");
   var release=JsonSerializer.Deserialize<ReleaseManifest>(payload,Json)??throw new IOException("更新内容为空");Validate(release);return release;
  }
  catch(FormatException){throw new IOException("更新清单编码无效");}
 }
 static void Validate(ReleaseManifest release)
 {
  VersionNumber(release.Version);
  if(release.Schema!=1||release.Size<1024||release.Size>300L*1024*1024||release.Build<0||release.Build>999999999999||!Regex.IsMatch(release.Sha256??"",@"^[a-fA-F0-9]{64}$"))throw new IOException("更新文件信息无效");
  // A signed release may only name a relative file within its update directory.
  Network.SafePath(Path.Combine(Path.GetTempPath(),"luma-feed-check"),release.Package);
  if(!release.Package.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))throw new IOException("更新文件不是 EXE");
  if(release.History==null||release.History.Length>200||release.History.Any(x=>x.Changes==null||x.Changes.Length>100))throw new IOException("更新历史无效");
  foreach(var note in release.History)VersionNumber(note.Version);
 }
 public static async Task<UpdateOffer> Check(string directory,CancellationToken ct)
 {
  if(string.IsNullOrWhiteSpace(directory))throw new IOException("请先设置更新目录");
  return await Task.Run(async()=>
  {
   if(IsRemote(directory,out _))
   {
    var (stream,length)=await OpenRemote(directory,"update.json",ct);using(stream){if(length>1024*1024)throw new IOException("更新清单过大");var text=await ReadLimited(stream,ct);return new UpdateOffer(directory.TrimEnd('/'),VerifyEnvelope(text),text);}
   }
   var root=Path.GetFullPath(directory);var path=Path.Combine(root,"update.json");
   if(new FileInfo(path).Length>1024*1024)throw new IOException("更新清单过大");
   var localText=await File.ReadAllTextAsync(path,ct);return new UpdateOffer(root,VerifyEnvelope(localText),localText);
  },ct).WaitAsync(TimeSpan.FromSeconds(15),ct);
 }
 public static void VerifyPackage(string path,ReleaseManifest release)
 {
  if(!Network.Verify(path,release.Sha256,"SHA256",release.Size))throw new IOException("更新文件的大小或 SHA-256 校验失败");
  var version=FileVersionInfo.GetVersionInfo(path);
  if(version.ProductName!="LumaLauncher"||!Version.TryParse(version.FileVersion,out var parsed)||new Version(parsed.Major,parsed.Minor,parsed.Build)!=VersionNumber(release.Version))throw new IOException("更新文件的产品或版本信息不匹配");
  if(release.Build>0&&ParseBuild(version.ProductVersion??"")!=release.Build)throw new IOException("更新文件的构建编号不匹配");
 }
 public static async Task<string> Stage(UpdateOffer offer,string root,Action<double,string> progress,CancellationToken ct)
 {
  var release=VerifyEnvelope(offer.Envelope);
  if(release!=offer.Manifest&&JsonSerializer.Serialize(release)!=JsonSerializer.Serialize(offer.Manifest))throw new IOException("更新清单发生变化");
  var folder=Network.SafePath(Path.Combine(PortableLayout.Updates(root),"packages"),release.Version+"-"+release.Build+"-"+release.Sha256[..12]);var target=Path.Combine(folder,"LumaUpdate.exe");
  return await Task.Run(async()=>
  {
   Directory.CreateDirectory(folder);
   if(File.Exists(target)){try{VerifyPackage(target,release);progress(100,"已复用通过校验的更新文件");return target;}catch(IOException){}}
   var part=target+"."+Guid.NewGuid().ToString("N")+".part";
   try
   {
    Stream input;long sourceLength;
    if(IsRemote(offer.Directory,out _)){var remote=await OpenRemote(offer.Directory,release.Package,ct);input=remote.Stream;sourceLength=remote.Length;}
    else {var source=Network.SafePath(offer.Directory,release.Package);input=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read,131072,true);sourceLength=input.Length;}
    await using(input)
    {
     if(sourceLength>0&&sourceLength!=release.Size)throw new IOException("更新源文件大小不符，请等待发布完成后重试");
     await using var output=new FileStream(part,FileMode.CreateNew,FileAccess.Write,FileShare.None,131072,true);
     byte[] buffer=new byte[131072];long total=0;int count;
     while((count=await input.ReadAsync(buffer,ct))>0){if((total+=count)>release.Size)throw new IOException("更新文件超过声明大小");await output.WriteAsync(buffer.AsMemory(0,count),ct);progress(total*100.0/release.Size,$"下载更新 · {total/1048576.0:0.0} / {release.Size/1048576.0:0.0} MB");}
    }
    ct.ThrowIfCancellationRequested();VerifyPackage(part,release);File.Move(part,target,true);progress(100,"更新文件校验通过");return target;
   }
   finally{if(File.Exists(part))File.Delete(part);}
  },ct).WaitAsync(TimeSpan.FromMinutes(8),ct);
 }
 public static string Prepare(UpdateOffer offer,string staged,string target,Process parent)
 {
  var release=VerifyEnvelope(offer.Envelope);VerifyPackage(staged,release);
  var root=Path.GetDirectoryName(Path.GetFullPath(target))!;
  var expected=Network.SafePath(PortableLayout.Updates(root),Path.GetRelativePath(PortableLayout.Updates(root),staged));
  if(!expected.Equals(Path.GetFullPath(staged),StringComparison.OrdinalIgnoreCase))throw new IOException("更新暂存路径无效");
  using var stream=File.OpenRead(target);var plan=new UpdatePlan(Path.GetFullPath(target),expected,offer.Envelope,parent.Id,parent.StartTime.ToUniversalTime().Ticks,Convert.ToHexString(SHA256.HashData(stream)));
  var path=Path.Combine(Path.GetDirectoryName(staged)!,"update-plan.json");File.WriteAllText(path,JsonSerializer.Serialize(plan,Json));return path;
 }
 public static void StartHelper(string staged,string plan)
 {
  var start=new ProcessStartInfo(staged){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Path.GetDirectoryName(staged)!};start.ArgumentList.Add("--apply-update");start.ArgumentList.Add(plan);
  using var process=Process.Start(start)??throw new IOException("无法启动更新助手");
 }
 public static async Task<int> Apply(string planPath)
 {
  string? root=null,backup=null;UpdatePlan? plan=null;bool replaced=false;
  try
  {
   plan=JsonSerializer.Deserialize<UpdatePlan>(await File.ReadAllTextAsync(planPath),Json)??throw new IOException("更新计划无效");
   root=Path.GetDirectoryName(Path.GetFullPath(plan.Target))!;
   var managed=PortableLayout.Updates(root);var legacy=Path.Combine(root,"data","updates");
   var planRoot=Path.GetFullPath(planPath).StartsWith(Path.GetFullPath(legacy)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)?legacy:managed;
   string Inside(string path)=>Network.SafePath(planRoot,Path.GetRelativePath(planRoot,Path.GetFullPath(path)));
   Inside(planPath);Inside(plan.Package);
   if(!Path.GetFullPath(plan.Package).Equals(Environment.ProcessPath,StringComparison.OrdinalIgnoreCase)||!Path.GetDirectoryName(planPath)!.Equals(Path.GetDirectoryName(plan.Package),StringComparison.OrdinalIgnoreCase))throw new IOException("更新助手位置不匹配");
   var release=VerifyEnvelope(plan.Envelope);VerifyPackage(plan.Package,release);
   if(FileVersionInfo.GetVersionInfo(plan.Target).ProductName!="LumaLauncher")throw new IOException("目标不是微光启动器");
   try
   {
    using var parent=Process.GetProcessById(plan.ParentId);
    if(!parent.HasExited&&parent.StartTime.ToUniversalTime().Ticks==plan.ParentStartTicks)
    {
     if(!string.Equals(parent.MainModule?.FileName,plan.Target,StringComparison.OrdinalIgnoreCase))throw new IOException("启动器进程与更新目标不匹配");
     await parent.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(45));
    }
   }
   catch(ArgumentException){} // Parent has already exited; never act on a reused PID.
   catch(InvalidOperationException){} // Parent exited while its identity was being read.
   if(!Network.Verify(plan.Target,plan.OriginalSha256,"SHA256"))throw new IOException("启动器在更新期间已被其他操作修改");
   var oldMetadata=FileVersionInfo.GetVersionInfo(plan.Target);var oldVersion=oldMetadata.FileVersion??"old";
   if(Version.TryParse(oldVersion,out var old)&&!IsNewer(release,new Version(old.Major,old.Minor,old.Build).ToString(3),ParseBuild(oldMetadata.ProductVersion??"")))throw new IOException("无需替换相同或更新的版本");
   Directory.CreateDirectory(Path.Combine(managed,"backups"));backup=Path.Combine(managed,"backups",oldVersion+"-"+Guid.NewGuid().ToString("N")+".exe");File.Copy(plan.Target,backup);
   var replacement=Path.Combine(root,".luma-update-"+Guid.NewGuid().ToString("N")+".exe");
   try
   {
    File.Copy(plan.Package,replacement);VerifyPackage(replacement,release);
    for(int attempt=0;;attempt++)try{File.Move(replacement,plan.Target,true);replaced=true;break;}catch(IOException)when(attempt<19){await Task.Delay(500);}
   }
   finally{if(File.Exists(replacement))File.Delete(replacement);}
   File.WriteAllText(Path.Combine(managed,"last-result.json"),JsonSerializer.Serialize(new{Success=true,Version=release.Version,Message="已更新至 "+release.Version,Backup=backup,Time=DateTimeOffset.UtcNow},Json));
   var restart=new ProcessStartInfo(plan.Target){WorkingDirectory=root,UseShellExecute=false};restart.ArgumentList.Add("--updated");restart.ArgumentList.Add(release.Version);using var child=Process.Start(restart)??throw new IOException("更新完成，但无法重新打开微光");return 0;
  }
  catch(Exception ex)
  {
   if(replaced&&backup!=null&&plan!=null)try{File.Copy(backup,plan.Target,true);}catch{}
   if(root!=null)try{Directory.CreateDirectory(PortableLayout.Updates(root));File.WriteAllText(Path.Combine(PortableLayout.Updates(root),"last-result.json"),JsonSerializer.Serialize(new{Success=false,Message="更新未完成，请稍后重试。",Backup=backup,Time=DateTimeOffset.UtcNow},Json));}catch{}
   System.Windows.MessageBox.Show("更新未完成："+ex.Message+"\n原来的配置与游戏文件未修改。可重新打开原启动器，稍后重试。","微光更新");return 1;
  }
 }
}
