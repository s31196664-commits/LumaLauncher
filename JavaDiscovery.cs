using System.IO;
using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace LumaLauncher;
public record JavaRuntime(string Path,int Major,string Version,string Vendor,string Architecture)
{
 public override string ToString()=>Major==0?"已保存的 Java · "+Path:$"Java {Major} · {Vendor} · {Architecture} · {Version}";
}
public static class JavaDiscovery
{
 static readonly object gate=new();static List<JavaRuntime>? cached;static DateTime scanned;
 // Unpublished/rollback directories belong to provisioning, never to automatic
 // discovery. Keep Inspect unrestricted so provisioning can validate its stage.
 internal static bool IsAutomaticCandidate(string path)
 {
  try{return !Regex.IsMatch(System.IO.Path.GetFullPath(path),@"(?:^|[\\/])\.java-\d+-[0-9a-f]{32}\.staging(?:\.previous)?(?:[\\/]|$)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);}
  catch{return false;}
 }
 public static JavaRuntime? Inspect(string executable)
 {
  try
  {
   executable=System.IO.Path.GetFullPath(executable);if(!File.Exists(executable))return null;
   var home=Directory.GetParent(System.IO.Path.GetDirectoryName(executable)!)!.FullName;var release=System.IO.Path.Combine(home,"release");
   var values=File.Exists(release)?File.ReadAllLines(release).Where(x=>x.Contains('=')).Select(x=>x.Split('=',2)).ToDictionary(x=>x[0],x=>x[1].Trim('"'),StringComparer.OrdinalIgnoreCase):new Dictionary<string,string>();
   string Value(string key,string fallback="")=>values.GetValueOrDefault(key,fallback);
   var metadata=FileVersionInfo.GetVersionInfo(executable);
   var version=Value("JAVA_VERSION",metadata.ProductVersion??metadata.FileVersion??"");var match=Regex.Match(version,@"^(?:1\.)?(\d+)");int major=match.Success?int.Parse(match.Groups[1].Value):0;
   // Mojang's Windows runtimes may ship release files containing only JAVA_VERSION
   // and MODULES. Read the executable header instead of excluding a working Java.
   var architecture=Value("OS_ARCH");if(architecture=="")architecture=PeArchitecture(executable);
   architecture=architecture.ToLowerInvariant();var vendor=Value("IMPLEMENTOR",metadata.CompanyName??"Java");
   return new(executable,major,version,vendor,architecture);
  }catch{return null;}
 }
 static string PeArchitecture(string path)
 {
  try
  {
   using var input=File.OpenRead(path);using var reader=new BinaryReader(input);
   if(input.Length<64||reader.ReadUInt16()!=0x5a4d)return "未知架构";
   input.Position=0x3c;var offset=reader.ReadInt32();if(offset<64||offset>input.Length-6)return "未知架构";
   input.Position=offset;if(reader.ReadUInt32()!=0x00004550)return "未知架构";
   return reader.ReadUInt16() switch{0x8664=>"amd64",0x014c=>"x86",0xaa64=>"aarch64",_=>"未知架构"};
  }catch(IOException){return "未知架构";}
 }
 static Version RuntimeVersion(string value)
 {
  var core=value.Split('+','-')[0];var numbers=Regex.Matches(core,@"\d+").Select(x=>int.TryParse(x.Value,out var n)?n:0).ToList();if(numbers.Count>1&&numbers[0]==1)numbers.RemoveAt(0);while(numbers.Count<4)numbers.Add(0);return new Version(numbers[0],numbers[1],numbers[2],numbers[3]);
 }
 public static JavaRuntime? Choose(int major,IEnumerable<JavaRuntime> runtimes)=>runtimes.Where(x=>x.Major==major&&x.Architecture is "amd64" or "x86_64" or "x64").OrderByDescending(x=>RuntimeVersion(x.Version)).FirstOrDefault();
 public static List<JavaRuntime> Scan(bool refresh=false,CancellationToken ct=default)
 {
  lock(gate){if(!refresh&&cached!=null&&DateTime.UtcNow-scanned<TimeSpan.FromMinutes(2))return [..cached];}
  var candidates=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var roots=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  void Add(string? value)
  {
   if(string.IsNullOrWhiteSpace(value))return;
   try{value=Environment.ExpandEnvironmentVariables(value.Trim('"'));if(!IsAutomaticCandidate(value))return;if(File.Exists(value))candidates.Add(System.IO.Path.GetFullPath(value));else roots.Add(System.IO.Path.GetFullPath(value));}catch{}
  }
  Add(Environment.GetEnvironmentVariable("JAVA_HOME"));Add(Environment.GetEnvironmentVariable("JDK_HOME"));Add(Settings.Dependencies);
  foreach(var entry in (Environment.GetEnvironmentVariable("PATH")??"").Split(';'))if(!string.IsNullOrWhiteSpace(entry)){try{var p=System.IO.Path.Combine(entry.Trim('"'),"java.exe");if(File.Exists(p))Add(p);}catch{}}
  foreach(var program in new[]{Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)})
   foreach(var vendor in new[]{"Java","Eclipse Adoptium","AdoptOpenJDK","Microsoft","Amazon Corretto","BellSoft","Zulu","Semeru","SapMachine"})Add(System.IO.Path.Combine(program,vendor));
  Add(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),".minecraft","runtime"));
  Add(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","Eclipse Adoptium"));
  foreach(var hive in new[]{RegistryHive.LocalMachine,RegistryHive.CurrentUser})foreach(var view in new[]{RegistryView.Registry64,RegistryView.Registry32})
  {
   try
   {
    using var registry=RegistryKey.OpenBaseKey(hive,view);
    foreach(var vendor in new[]{@"SOFTWARE\JavaSoft",@"SOFTWARE\Eclipse Adoptium",@"SOFTWARE\AdoptOpenJDK",@"SOFTWARE\Microsoft\JDK",@"SOFTWARE\Azul Systems"})
    {using var key=registry.OpenSubKey(vendor);if(key!=null)ReadRegistry(key,0);}
   }catch{}
  }
  void ReadRegistry(RegistryKey key,int depth)
  {
   ct.ThrowIfCancellationRequested();foreach(var name in new[]{"JavaHome","Path","InstallationPath"})Add(key.GetValue(name) as string);
   if(depth>=4)return;foreach(var name in key.GetSubKeyNames().Take(64)){try{using var child=key.OpenSubKey(name);if(child!=null)ReadRegistry(child,depth+1);}catch(System.Security.SecurityException){}catch(UnauthorizedAccessException){}}
  }
  int visited=0;
  void Visit(string folder,int depth)
  {
   ct.ThrowIfCancellationRequested();if(!IsAutomaticCandidate(folder)||++visited>2500)return;
   try
   {
    if(!Directory.Exists(folder)||(File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)return;
    foreach(var name in new[]{"javaw.exe","java.exe"})foreach(var bin in new[]{folder,System.IO.Path.Combine(folder,"bin")}){var executable=System.IO.Path.Combine(bin,name);if(File.Exists(executable))candidates.Add(executable);}
    if(depth>=4)return;foreach(var child in Directory.EnumerateDirectories(folder).Take(120))Visit(child,depth+1);
   }catch(UnauthorizedAccessException){}catch(IOException){}
  }
  foreach(var root in roots)Visit(root,0);
  var result=candidates.Where(IsAutomaticCandidate).Select(Inspect).Where(x=>x is {Major:>0}).Select(x=>x!).GroupBy(x=>System.IO.Path.GetDirectoryName(x.Path),StringComparer.OrdinalIgnoreCase).Select(g=>g.OrderByDescending(x=>System.IO.Path.GetFileName(x.Path).Equals("javaw.exe",StringComparison.OrdinalIgnoreCase)).First()).OrderByDescending(x=>x.Major).ThenBy(x=>x.Path).ToList();
  lock(gate){cached=result;scanned=DateTime.UtcNow;}return [..result];
 }
}
