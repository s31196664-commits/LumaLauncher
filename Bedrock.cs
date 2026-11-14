using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace LumaLauncher;
public record BedrockApp(string Name,string AppId,string Version,bool Preview)
{
 public override string ToString()=>Name+(Version==""?"":" · "+Version);
}
public static class Bedrock
{
 public const string StableStore="ms-windows-store://pdp/?ProductId=9NBLGGH2JHXJ";
 public const string PreviewStore="ms-windows-store://pdp/?ProductId=9P5X4QVLC2XR";
 public static async Task<List<BedrockApp>> Detect(CancellationToken ct=default)
 {
  const string script="[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false); $ErrorActionPreference='Stop'; $packages=@(Get-AppxPackage '*Minecraft*' | Where-Object {$_.Name -notmatch 'Launcher|Dungeons|Education|Legends'}); $apps=@(Get-StartApps | Where-Object {$_.AppID -match 'Minecraft' -and $_.Name -notmatch 'Launcher|Dungeons|Education|Legends|启动器'}); $result=@(foreach($app in $apps){$package=$packages|Where-Object {$app.AppID.StartsWith($_.PackageFamilyName+'!')}|Select-Object -First 1; [pscustomobject]@{Name=$app.Name;AppId=$app.AppID;Version=if($package){$package.Version.ToString()}else{''};Preview=($app.Name+' '+$app.AppID -match 'Preview|Beta|预览|测试')}}); ConvertTo-Json -InputObject $result -Compress";
  var start=new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),@"WindowsPowerShell\v1.0\powershell.exe")){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8};
  start.ArgumentList.Add("-NoProfile");start.ArgumentList.Add("-NonInteractive");start.ArgumentList.Add("-EncodedCommand");start.ArgumentList.Add(Convert.ToBase64String(Encoding.Unicode.GetBytes(script)));
  using var process=Process.Start(start)??throw new IOException("无法读取系统已安装游戏列表。");using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);timeout.CancelAfter(TimeSpan.FromSeconds(25));
  var output=process.StandardOutput.ReadToEndAsync(ct);var error=process.StandardError.ReadToEndAsync(ct);
  try{await process.WaitForExitAsync(timeout.Token);}catch{try{process.Kill(true);}catch{}throw;}
  var json=await output;var details=await error;if(process.ExitCode!=0)throw new IOException("系统游戏检测暂不可用，请稍后重试。"+(details==""?"":" 可在开始菜单确认基岩版已安装。"));
  return (JsonSerializer.Deserialize<List<BedrockApp>>(json)??[]).Where(x=>ValidAppId(x.AppId)).DistinctBy(x=>x.AppId).OrderBy(x=>x.Preview).ToList();
 }
 public static bool ValidAppId(string id)=>Regex.IsMatch(id,@"^[A-Za-z0-9._!{} -]{1,256}$")&&id.Contains("Minecraft",StringComparison.OrdinalIgnoreCase);
 public static void Launch(BedrockApp app)
 {
  if(!ValidAppId(app.AppId))throw new IOException("系统返回的游戏标识无效，请重新检测。");
  var start=new ProcessStartInfo("explorer.exe"){UseShellExecute=true};start.ArgumentList.Add("shell:AppsFolder\\"+app.AppId);Process.Start(start);
 }
 public static List<string> DataFolders()
 {
  var result=new List<string>();var roaming=Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);var local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
  foreach(var edition in new[]{"Minecraft Bedrock","Minecraft Bedrock Preview"})
  {
   var users=Path.Combine(roaming,edition,"Users");if(!Directory.Exists(users))continue;
   foreach(var user in Directory.EnumerateDirectories(users)){var path=Path.Combine(user,"games","com.mojang");if(Directory.Exists(path))result.Add(path);}
  }
  foreach(var family in new[]{"Microsoft.MinecraftUWP_8wekyb3d8bbwe","Microsoft.MinecraftWindowsBeta_8wekyb3d8bbwe"})
  {var path=Path.Combine(local,"Packages",family,"LocalState","games","com.mojang");if(Directory.Exists(path))result.Add(path);}
  return result.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
 }
 public static bool Importable(string path)=>Path.GetExtension(path).ToLowerInvariant() is ".mcpack" or ".mcaddon" or ".mcworld" or ".mctemplate";
 public static void ValidatePack(string path)
 {
  if(!Importable(path))throw new IOException("请选择 .mcpack、.mcaddon、.mcworld 或 .mctemplate 文件。");
  using var zip=ZipFile.OpenRead(path);if(zip.Entries.Count==0||zip.Entries.Count>100000)throw new IOException("基岩资源包内容为空或文件数量异常。");
  long size=0;foreach(var entry in zip.Entries){if((size+=entry.Length)>8L*1024*1024*1024)throw new IOException("资源解包大小超过 8 GB。请确认文件来源。");Network.SafePath(Path.GetDirectoryName(Path.GetFullPath(path))!,entry.FullName.Replace('/',Path.DirectorySeparatorChar));}
  if(!zip.Entries.Any(x=>x.FullName.EndsWith("manifest.json",StringComparison.OrdinalIgnoreCase)||x.FullName.EndsWith("level.dat",StringComparison.OrdinalIgnoreCase)||Importable(x.FullName)))throw new IOException("文件没有基岩资源清单或地图数据，请确认下载的是基岩版资源。");
 }
 public static void Import(string path){ValidatePack(path);Process.Start(new ProcessStartInfo(Path.GetFullPath(path)){UseShellExecute=true});}
}
