using System.Diagnostics;
using System.IO;
using System.IO.Compression;

namespace LumaLauncher;
public static class EditionChecks
{
 public static async Task Run(Action<bool,string> check,string temp)
 {
  var java=Path.Combine(temp,"java-fixture","bin","javaw.exe");Directory.CreateDirectory(Path.GetDirectoryName(java)!);File.WriteAllText(java,"metadata fixture, never executed");File.WriteAllText(Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(java))!,"release"),"JAVA_VERSION=\"1.8.0_402\"\nIMPLEMENTOR=\"Eclipse Adoptium\"\nOS_ARCH=\"amd64\"");var inspected=JavaDiscovery.Inspect(java);
  check(inspected is {Major:8,Architecture:"amd64"}&&inspected.Vendor=="Eclipse Adoptium","Java discovery reads standard runtime metadata without executing candidate binaries");
  var runtimes=new[]{new JavaRuntime("x86-java",17,"17.0.30","Test","x86"),new JavaRuntime("old-java",17,"17.0.9","Test","amd64"),new JavaRuntime("new-java",17,"17.0.10","Test","amd64"),new JavaRuntime("new-major",21,"21.0.10","Test","amd64")};
  check(JavaDiscovery.Choose(17,runtimes)?.Path=="new-java"&&JavaDiscovery.Choose(8,runtimes)==null,"Automatic Java selection requires the requested major and 64-bit architecture and compares patch versions numerically");
  var args=new List<string>{"-Xmx2048M","net.minecraft.client.main.Main","--username","KeepName","--width","1280","--height","720","--fullscreen","--accessToken","fixture"};GameWindowPreferences.Arguments(args,new(){GameWindowMode="custom",GameWindowWidth=1600,GameWindowHeight=900});
  check(args.Count(x=>x=="--width")==1&&args[args.IndexOf("--width")+1]=="1600"&&args[args.IndexOf("--height")+1]=="900"&&!args.Contains("--fullscreen")&&args.Contains("KeepName")&&args.Contains("-Xmx2048M")&&args.Contains("fixture"),"Custom dimensions replace only window arguments and preserve identity and JVM arguments");
  GameWindowPreferences.Arguments(args,new(){GameWindowMode="fullscreen"});check(args.Contains("--fullscreen")&&!args.Contains("--width")&&!args.Contains("--height")&&GameWindowPreferences.Size(new(){GameWindowWidth=-1,GameWindowHeight=99999})==(640,4320),"Fullscreen removes competing dimensions and custom sizes stay within supported bounds");
  check(GameWindowPreferences.Priority("high")==ProcessPriorityClass.High&&GameWindowPreferences.Priority("low")==ProcessPriorityClass.BelowNormal&&GameWindowPreferences.Priority("normal")==ProcessPriorityClass.Normal&&new Settings().JavaPath==""&&new Settings().Edition=="java","Default settings retain Java mode, automatic Java and balanced priority");
  check(Bedrock.ValidAppId("Microsoft.MinecraftUWP_8wekyb3d8bbwe!App")&&!Bedrock.ValidAppId("Microsoft.Minecraft;evil.exe")&&!Bedrock.ValidAppId("Another.App!Game")&&Bedrock.Importable("addon.mcaddon")&&!Bedrock.Importable("java-mod.jar"),"Bedrock activation accepts only validated Minecraft identifiers and imports only Bedrock formats");
  var good=Path.Combine(temp,"valid.mcpack");using(var zip=ZipFile.Open(good,ZipArchiveMode.Create)){using var writer=new StreamWriter(zip.CreateEntry("manifest.json").Open());writer.Write("{\"format_version\":2}");}Bedrock.ValidatePack(good);check(true,"Bedrock pack validation accepts a valid archive before handing it to the game");
  var bad=Path.Combine(temp,"unsafe.mcpack");using(var zip=ZipFile.Open(bad,ZipArchiveMode.Create)){zip.CreateEntry("../outside.txt");zip.CreateEntry("manifest.json");}bool rejected=false;try{Bedrock.ValidatePack(bad);}catch(IOException){rejected=true;}check(rejected&&!File.Exists(Path.Combine(temp,"outside.txt")),"Bedrock resource validation rejects archive traversal without extracting files");
  using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(60));var catalog=new BedrockCatalog();var releases=await catalog.Releases(timeout.Token);check(releases.Count>20&&releases.All(x=>x.Version!="")&&releases.Select(x=>x.Version).Distinct().Count()==releases.Count,"Official Bedrock v2 feed supplies a separate, deduplicated release history");
  var notes=await catalog.Notes(releases[0],timeout.Token);check(notes.Length>30,"Official Bedrock release details resolve from the selected content path");
  rejected=false;try{await catalog.Search("mod","","CurseForge","",0,timeout.Token);}catch(IOException){rejected=true;}check(rejected,"Bedrock CurseForge requires an explicit key rather than silently querying Java projects");
  var apps=await Bedrock.Detect(timeout.Token);check(apps.All(x=>Bedrock.ValidAppId(x.AppId)),"Actual Windows package/start-menu discovery returns valid installed Bedrock apps or an empty list");
 }
}
