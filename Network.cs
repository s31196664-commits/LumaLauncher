using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json.Nodes;

namespace LumaLauncher;
public class Network
{
 public static readonly HttpClient Http=Create();
 public static string GitHubToken="";
 static HttpClient Create() { var c=new HttpClient(new SocketsHttpHandler{AutomaticDecompression=DecompressionMethods.All,ConnectTimeout=TimeSpan.FromSeconds(15),PooledConnectionLifetime=TimeSpan.FromMinutes(3),MaxConnectionsPerServer=12}){Timeout=TimeSpan.FromMinutes(12)}; c.DefaultRequestHeaders.UserAgent.ParseAdd("LumaLauncher/"+Updates.CurrentVersion+" (personal-desktop-launcher)"); return c; }
 public async Task<JsonNode> Json(string url,CancellationToken ct=default,string? key=null)
 {
  for(int attempt=0;;attempt++)
  {
   try { using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);timeout.CancelAfter(TimeSpan.FromSeconds(35));using var req=new HttpRequestMessage(HttpMethod.Get,url); if(!string.IsNullOrWhiteSpace(key))req.Headers.Add("x-api-key",key);if(new Uri(url).Host=="api.github.com"&&!string.IsNullOrWhiteSpace(GitHubToken))req.Headers.Authorization=new("Bearer",GitHubToken);
    using var res=await Http.SendAsync(req,timeout.Token); res.EnsureSuccessStatusCode(); return JsonNode.Parse(await res.Content.ReadAsStringAsync(timeout.Token))??throw new IOException("服务器返回了空数据"); }
   catch(Exception ex) when(!ct.IsCancellationRequested&&attempt<1&&(ex is HttpRequestException||ex is OperationCanceledException)){await Task.Delay(500,ct);}
  }
 }
 public static void Https(string url) { if(!Uri.TryCreate(url,UriKind.Absolute,out var u)||u.Scheme!="https"||u.IsLoopback)throw new IOException("下载地址必须为公共 HTTPS 地址"); }
 public static string SafePath(string root,string relative)
 {
  if(string.IsNullOrWhiteSpace(relative)||relative.Contains(':')||Path.IsPathRooted(relative))throw new IOException("文件路径不安全");
  var prefix=Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
  var p=Path.GetFullPath(Path.Combine(root,relative.Replace('/',Path.DirectorySeparatorChar)));
  if(!p.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))throw new IOException("文件路径超出目标目录");
  var parent=Path.GetDirectoryName(p); while(parent!=null&&parent.Length>=prefix.Length) { if(Directory.Exists(parent)&&(File.GetAttributes(parent)&FileAttributes.ReparsePoint)!=0)throw new IOException("不能写入链接目录"); parent=Path.GetDirectoryName(parent); }
  return p;
 }
 public static bool Verify(string path,string hash,string algorithm="SHA1",long size=0)
 {
  if(!File.Exists(path)||(size>0&&new FileInfo(path).Length!=size))return false;
  if(string.IsNullOrWhiteSpace(hash))return true;
  using var f=File.OpenRead(path); var actual=algorithm switch{"SHA512"=>SHA512.HashData(f),"SHA256"=>SHA256.HashData(f),_=>SHA1.HashData(f)}; return Convert.ToHexString(actual).Equals(hash,StringComparison.OrdinalIgnoreCase);
 }
 public async Task Download(string url,string dest,string hash="",long size=0,CancellationToken ct=default,Action<long,long>? progress=null,string algorithm="SHA1")
 {
  Https(url); if(Verify(dest,hash,algorithm,size))return;
  Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
  for(int attempt=0;;attempt++)
  {
   var part=dest+"."+Guid.NewGuid().ToString("N")+".part";
   try
   {
    using var response=await Http.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,ct); response.EnsureSuccessStatusCode();
    var total=response.Content.Headers.ContentLength??size; long current=0; var tick=Environment.TickCount64;
    await using(var input=await response.Content.ReadAsStreamAsync(ct)) await using(var output=new FileStream(part,FileMode.CreateNew,FileAccess.Write,FileShare.None,131072,true))
    { var buffer=new byte[131072]; int n; while((n=await input.ReadAsync(buffer,ct))>0) { await output.WriteAsync(buffer.AsMemory(0,n),ct); current+=n; if(Environment.TickCount64-tick>120) {progress?.Invoke(current,total);tick=Environment.TickCount64;} } }
    if(!Verify(part,hash,algorithm,size))throw new IOException("文件校验失败："+Path.GetFileName(dest));
    ct.ThrowIfCancellationRequested(); File.Move(part,dest,true); progress?.Invoke(current,total); return;
   }
   catch(Exception ex) when(ex is not OperationCanceledException && attempt<2) { await Task.Delay(800*(attempt+1),ct); }
   finally { if(File.Exists(part))File.Delete(part); }
  }
 }
}
