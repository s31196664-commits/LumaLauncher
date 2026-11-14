using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace LumaLauncher;
public static class ReleaseChecks
{
 public static void Run(Action<bool,string> check,string temp)
 {
  check(new Settings().UpdateDirectory==Settings.DefaultUpdateDirectory&&Settings.MigrateUpdateDirectory(Settings.LegacyUpdateDirectory)==Settings.DefaultUpdateDirectory&&Settings.MigrateUpdateDirectory(" "+Settings.LegacyUpdateDirectory.Replace('\\','/')+"/ ")==Settings.DefaultUpdateDirectory,"New installations and saved legacy default update paths use the releases share");
  var custom=Settings.LegacyUpdateDirectory+"-mirror";
  check(Settings.MigrateUpdateDirectory(custom)==custom&&Settings.MigrateUpdateDirectory(@"D:\MyUpdates")==@"D:\MyUpdates","Update source migration preserves custom directories, including similar names");
  var defaults=Path.Combine(temp,"fresh-defaults");GameDefaults.Initialize(defaults,"1.21.1");
  check(File.ReadAllLines(Path.Combine(defaults,"options.txt")).Contains("lang:zh_cn")&&File.ReadAllLines(Path.Combine(defaults,"options.txt")).Contains("onboardAccessibility:false")&&GameDefaults.Language("1.7.10")=="zh_CN","Fresh instances start in Simplified Chinese, skip accessibility onboarding and use legacy language casing where required");
  var preferences="lang:en_us\nresourcePacks:[\"vanilla\",\"file/custom.zip\"]\nfov:85\n";File.WriteAllText(Path.Combine(defaults,"options.txt"),preferences);GameDefaults.Initialize(defaults,"1.21.1");
  check(File.ReadAllText(Path.Combine(defaults,"options.txt"))==preferences,"Existing language, resource packs and other game preferences remain unchanged");
  var skinRoot=Path.Combine(temp,"skin-root");var skinDir=Path.Combine(skinRoot,"versions","skin-test");Directory.CreateDirectory(skinDir);File.WriteAllText(Path.Combine(skinDir,"options.txt"),preferences);
  using(var archive=System.IO.Compression.ZipFile.Open(Path.Combine(skinDir,"skin-test.jar"),System.IO.Compression.ZipArchiveMode.Create)){using var writer=new StreamWriter(archive.CreateEntry("version.json").Open());writer.Write("{\"pack_version\":{\"resource\":34}}");}
  var skinVersion=new LocalVersion("skin-test",skinRoot,"原版","1.21.1","vanilla");var resolvedSkin=JsonNode.Parse("{\"id\":\"skin-test\"}")!;var uuidBefore=Settings.OfflineUuid("SkinPlayer");GameDefaults.ApplySkin(skinVersion,resolvedSkin,"Sunny",false,default);
  var enabledPreferences=File.ReadAllText(Path.Combine(skinDir,"options.txt"));
  check(enabledPreferences==preferences&&!File.Exists(Path.Combine(skinDir,"resourcepacks",GameDefaults.SkinPack))&&Settings.OfflineUuid("SkinPlayer")==uuidBefore,"Legacy manual skin preference no longer generates an override or changes user packs, settings and UUID");
  File.WriteAllText(Path.Combine(skinDir,"options.txt"),preferences.Replace("file/custom.zip","file/custom.zip\",\"file/"+GameDefaults.SkinPack));
  GameDefaults.ApplySkin(skinVersion,resolvedSkin,"Sunny",true,default);var afterOnline=File.ReadAllText(Path.Combine(skinDir,"options.txt"));
  check(!afterOnline.Contains("file/"+GameDefaults.SkinPack)&&afterOnline.Contains("file/custom.zip"),"Switching to Microsoft login disables only the launcher skin pack");
  GameDefaults.ApplySkin(skinVersion,resolvedSkin,"Alex",false,default);GameDefaults.ApplySkin(skinVersion,resolvedSkin,"auto",false,default);
  check(!File.ReadAllText(Path.Combine(skinDir,"options.txt")).Contains("file/"+GameDefaults.SkinPack),"Automatic skin selection restores vanilla behavior without changing saved identity");
  check(Avatars.OfflineModel("Player0")=="Efe"&&Avatars.OfflineSlim("Player0")&&Avatars.OfflineModel("Player1")=="Alex"&&!Avatars.OfflineSlim("Player1")&&Avatars.OfflineModel("SkinPlayer")=="Zuri","Native default skin table uses Java signed UUID hash with floor modulo and the correct arm model");
  check(Avatars.OfflineModel("Player1","1.7.10")=="Steve"&&Avatars.OfflineModel("Player1","1.18.2")=="Alex"&&!Avatars.OfflineSlim("Player1","1.7.10"),"Old game versions retain their original Steve/Alex default-skin rules");
  check(VersionIdentity.Name("1.21.1","vanilla","")=="1.21.1"&&VersionIdentity.Name("1.21.1","forge","1.21.1-52.1.0")=="1.21.1-forge-52.1.0"&&VersionIdentity.Name("1.21.1","fabric","0.19.5")=="1.21.1-fabric-0.19.5"&&VersionIdentity.Name("1.21.1","neoforge","21.1.218")=="1.21.1-neoforge-21.1.218","Vanilla and loader instance IDs use Minecraft-loader-version without a duplicated Minecraft prefix");
  var root=Path.Combine(temp,"identity");var source=Path.Combine(root,"versions","fabric-loader-fixture");Directory.CreateDirectory(Path.Combine(source,"saves"));File.WriteAllText(Path.Combine(source,"saves","keep.txt"),"preserved");
  var original="{\"id\":\"fabric-loader-fixture\",\"inheritsFrom\":\"1.21.1\",\"libraries\":[]}";File.WriteAllText(Path.Combine(source,"fabric-loader-fixture.json"),original);
  var target=VersionIdentity.Name("1.21.1","fabric","0.19.5");var destination=Path.Combine(root,"versions",target);Directory.CreateDirectory(Path.Combine(destination,"mods"));File.WriteAllText(Path.Combine(destination,"mods","keep.jar"),"preserved");
  VersionIdentity.Adopt(root,"fabric-loader-fixture",target,true,default);
  var adopted=JsonNode.Parse(File.ReadAllText(Path.Combine(destination,target+".json")))!;
  check(adopted.S("id")==target&&adopted.S("inheritsFrom")=="1.21.1"&&File.ReadAllText(Path.Combine(source,"fabric-loader-fixture.json"))==original&&File.Exists(Path.Combine(source,"saves","keep.txt"))&&File.Exists(Path.Combine(destination,"mods","keep.jar")),"Canonical installation preserves existing external profiles, saves, destination mods and inheritance");
  var fresh=Path.Combine(root,"versions","installer-created");Directory.CreateDirectory(fresh);File.WriteAllText(Path.Combine(fresh,"installer-created.json"),"{\"id\":\"installer-created\",\"jar\":\"installer-created\"}");File.WriteAllText(Path.Combine(fresh,"installer-created.jar"),"jar fixture");
  VersionIdentity.Adopt(root,"installer-created","1.21.1-optifine-I6",false,default);
  var final=Path.Combine(root,"versions","1.21.1-optifine-I6");check(!Directory.Exists(fresh)&&File.Exists(Path.Combine(final,"1.21.1-optifine-I6.jar"))&&JsonNode.Parse(File.ReadAllText(Path.Combine(final,"1.21.1-optifine-I6.json")))!.S("jar")=="1.21.1-optifine-I6","Installer-created profile and owned JAR adopt the new ID without leaving a duplicate version");
  var images=new List<string>();
  foreach(var key in new[]{"release","snapshot","ancient","april","forge","fabric","neoforge","quilt","optifine","iris","launcher"})
  {
   var image=VersionIcons.Get(key);var visual=new DrawingVisual();using(var dc=visual.RenderOpen())dc.DrawImage(image,new System.Windows.Rect(0,0,64,64));var bitmap=new RenderTargetBitmap(64,64,96,96,PixelFormats.Pbgra32);bitmap.Render(visual);var pixels=new byte[64*64*4];bitmap.CopyPixels(pixels,256,0);images.Add(Convert.ToHexString(SHA256.HashData(pixels)));
   check(image.IsFrozen&&pixels.Where((_,i)=>i%4==3).Any(x=>x>0),"Offline game/loader icon renders: "+key);
  }
  check(images.Distinct().Count()==images.Count,"Release, snapshot, ancient, April Fools and loader icons are visually distinct");
  using var keyPair=RSA.Create(2048);var publicKey=keyPair.ExportSubjectPublicKeyInfoPem();var manifest=new ReleaseManifest(1,"1.0.1","2026-10-21","releases/1.0.1/Luma.exe",new string('a',64),10000,[new("1.0.1","2026-10-21",["Test update"])]);
  string Signed(ReleaseManifest value)
  {
   var payload=JsonSerializer.SerializeToUtf8Bytes(value);return JsonSerializer.Serialize(new SignedRelease(Convert.ToBase64String(payload),Convert.ToBase64String(keyPair.SignData(payload,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1))));
  }
  var signed=Signed(manifest);check(Updates.VerifyEnvelope(signed,publicKey).Version=="1.0.1"&&Updates.VersionNumber("1.10.0")>Updates.VersionNumber("1.9.9"),"Signed release history verifies and versions compare numerically");
  var envelope=JsonSerializer.Deserialize<SignedRelease>(signed)!;var tampered=JsonSerializer.Serialize(envelope with{Payload=Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(manifest with{Version="9.9.9"}))});
  bool rejected=false;try{Updates.VerifyEnvelope(tampered,publicKey);}catch(CryptographicException){rejected=true;}catch(IOException){rejected=true;}
  check(rejected,"Changing a signed update version or payload invalidates its signature");
  rejected=false;try{Updates.VerifyEnvelope(Signed(manifest with{Package="../outside.exe"}),publicKey);}catch(IOException){rejected=true;}check(rejected,"Even a signed update cannot escape its release directory");
  rejected=false;try{Updates.VerifyEnvelope(signed);}catch(IOException){rejected=true;}check(rejected,"Release signed by an unrelated key is not trusted by the embedded updater");
  var corrupt=Path.Combine(temp,"corrupt-update.exe");File.WriteAllText(corrupt,"corrupted update");rejected=false;try{Updates.VerifyPackage(corrupt,manifest);}catch(IOException){rejected=true;}check(rejected,"Corrupt or truncated update binary is rejected before replacing the installed EXE");
 }
}
