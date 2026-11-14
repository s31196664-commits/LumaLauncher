using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace LumaLauncher;
public static class J
{
 public static string S(this JsonNode? n,string key,string fallback="") => n?[key]?.ToString() ?? fallback;
 public static int I(this JsonNode? n,string key,int fallback=0) => int.TryParse(n.S(key),out var v)?v:fallback;
 public static IEnumerable<JsonNode> A(this JsonNode? n,string key) => (n?[key] as JsonArray)?.Where(x=>x!=null).Select(x=>x!) ?? [];
 public static readonly JsonSerializerOptions Pretty=new(){WriteIndented=true};
}
public class Settings
{
 public string GameRoot {get;set;}=".minecraft";
 public List<string> ExtraRoots {get;set;}=[];
 public string SelectedVersion {get;set;}="";
 public string PlayerName {get;set;}="";
 public string OfflineSkin {get;set;}="auto";
 public bool ChineseNewGames {get;set;}=true;
 public const string DefaultUpdateDirectory="http://8.137.216.136:10004/%E4%BA%91%E7%9B%98/%E6%9D%82%E9%A1%B9/%E5%BE%AE%E5%85%89releases";
 public const string LegacyUpdateDirectory=@"\\192.168.10.103\资源盘\云盘\游戏\我的世界启动器\微光启动器";
 public string UpdateDirectory {get;set;}=DefaultUpdateDirectory;
 public static string MigrateUpdateDirectory(string? directory)
 {
  if(string.IsNullOrWhiteSpace(directory))return DefaultUpdateDirectory;
  var normalized=directory.Trim().Replace('/','\\').TrimEnd('\\');
  return normalized.Equals(LegacyUpdateDirectory,StringComparison.OrdinalIgnoreCase)||normalized.Equals(@"\\192.168.10.103\资源盘\云盘\杂项\微光releases",StringComparison.OrdinalIgnoreCase)?DefaultUpdateDirectory:directory;
 }
 public bool CheckUpdatesOnStartup {get;set;}=true;
 public int MemoryMb {get;set;}=4096;
 public bool AutoMemory {get;set;}=true;
 public bool OptimizeMemory {get;set;}=false;
 public bool SoftwareRendering {get;set;}=false;
 public Dictionary<string,InstancePreferences> Profiles {get;set;}=new();
 public string JavaPath {get;set;}="";
 public string Edition {get;set;}="java";
 public string BedrockAppId {get;set;}="";
 public string GamePriority {get;set;}="normal";
 public string GameWindowMode {get;set;}="default";
 public int GameWindowWidth {get;set;}=1280;
 public int GameWindowHeight {get;set;}=720;
 public string GameWindowTitle {get;set;}="";
 public string GameCustomInfo {get;set;}="";
 public string ClientId {get;set;}="";
 public string CurseForgeKeyEncrypted {get;set;}="";
 public string GitHubTokenEncrypted {get;set;}="";
 [System.Text.Json.Serialization.JsonIgnore]
 public string GitHubToken {get{try{return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(GitHubTokenEncrypted),null,DataProtectionScope.CurrentUser));}catch{return "";}}set{GitHubTokenEncrypted=value==""?"":Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(value),null,DataProtectionScope.CurrentUser));}}
 [System.Text.Json.Serialization.JsonIgnore]
 public string CurseForgeKey {get{try{return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(CurseForgeKeyEncrypted),null,DataProtectionScope.CurrentUser));}catch{return "";}}set{CurseForgeKeyEncrypted=value==""?"":Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(value),null,DataProtectionScope.CurrentUser));}}
 public string BackgroundImage {get;set;}="";
 public double BackgroundTransparency {get;set;}=35;
 public bool Animations {get;set;}=true;
 public bool UseMicrosoft {get;set;}=false;
 public static string Base => AppContext.BaseDirectory;
 public static string Storage => PortableLayout.Storage(Base);
 public static string Data => PortableLayout.Data(Base);
 public static string Logs => Path.Combine(Storage,"logs");
 public static string Dependencies => Path.Combine(Storage,"dependencies");
 public static string Downloads => Path.Combine(Storage,"downloads");
 public static Settings Load()
 {
  PortableLayout.Initialize(Base);
  Settings s; try { var json=File.ReadAllText(Path.Combine(Data,"settings.json"));s=JsonSerializer.Deserialize<Settings>(json)??new();if(JsonNode.Parse(json)?["AutoMemory"]==null)s.AutoMemory=false; } catch { s=new(); }
  if(Directory.Exists(@"E:\PCL2\.minecraft")&&!s.ExtraRoots.Contains(@"E:\PCL2\.minecraft"))s.ExtraRoots.Add(@"E:\PCL2\.minecraft");
  var before=JsonSerializer.Serialize(s);PortableLayout.Rebase(s,Base);s.UpdateDirectory=MigrateUpdateDirectory(s.UpdateDirectory);s.OfflineSkin="auto";
  if(before!=JsonSerializer.Serialize(s))s.Save();
  Network.GitHubToken=s.GitHubToken;return s;
 }
 [System.Text.Json.Serialization.JsonIgnore]
 public string Root => Path.GetFullPath(Path.IsPathRooted(GameRoot)?GameRoot:Path.Combine(Base,GameRoot));
 public void Save()
 {
  Directory.CreateDirectory(Data); var path=Path.Combine(Data,"settings.json"); File.WriteAllText(path+".tmp",JsonSerializer.Serialize(this,J.Pretty)); File.Move(path+".tmp",path,true);Network.GitHubToken=GitHubToken;
 }
 public static string OfflineUuid(string name) { var b=MD5.HashData(Encoding.UTF8.GetBytes("OfflinePlayer:"+name)); b[6]=(byte)((b[6]&0x0f)|0x30); b[8]=(byte)((b[8]&0x3f)|0x80); return Convert.ToHexString(b).ToLowerInvariant(); }
}
public class InstancePreferences
{
 public string Name {get;set;}="";
 public string Description {get;set;}="";
 public bool Favorite {get;set;}
}
public record LocalVersion(string Id,string Root,string Kind,string Minecraft,string Loader,string DisplayName="")
{
 [System.Text.Json.Serialization.JsonIgnore]
 public System.Windows.Media.ImageSource Icon=>VersionIcons.Get(VersionIcons.Key(this));
 public string JsonPath=>Path.Combine(Root,"versions",Id,Id+".json");
 public string GameDir=>Path.Combine(Root,"versions",Id);
 public override string ToString()=>DisplayName==""?Id:DisplayName;
}
public record ProjectHit(string Id,string Title,string Description,string Author,string Type,string Url,string Source,long Downloads,string IconUrl="",string Versions="",string Loaders="");
public record ResourcePage(List<ProjectHit> Hits,int Total,string Notice="");
public record ResourceFile(string Id,string Name,string Url,string Sha1,long Size,string Label,JsonNode? Metadata=null,string HashAlgorithm="SHA1")
{
 public override string ToString()=>Label;
}
public class Transfer : INotifyPropertyChanged
{
 string _status="等待中",_detail=""; double _percent;
 public string Name {get;init;}="";
 public bool IsDownload {get;init;}=true;
 public string Status {get=>_status;set{_status=value;Changed();}}
 public string Detail {get=>_detail;set{_detail=value;Changed();}}
 public double Percent {get=>_percent;set{_percent=value;Changed();}}
 public CancellationTokenSource Cancellation {get;}=new();
 public bool Removed {get;private set;}
 public void Delete(){Removed=true;Changed(nameof(Removed));Cancellation.Cancel();}
 public event PropertyChangedEventHandler? PropertyChanged;
 void Changed([CallerMemberName]string? name=null)=>PropertyChanged?.Invoke(this,new(name));
}
