using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace LumaLauncher;
public static class GameDefaults
{
 public const string SkinPack="Luma_Default_Skin_7f12.zip";
 public static string Language(string game)
 {
  if(Version.TryParse(game,out var v)&&v.Major==1&&v.Minor<=10)return "zh_CN";
  return "zh_cn";
 }
 public static void Initialize(string gameDir,string game,bool chinese=true)
 {
  var path=Path.Combine(gameDir,"options.txt");if(File.Exists(path))return;
  Directory.CreateDirectory(gameDir);
  try{using var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.Read);using var writer=new StreamWriter(stream,new UTF8Encoding(false));if(chinese)writer.WriteLine("lang:"+Language(game));writer.WriteLine("onboardAccessibility:false");}
  catch(IOException)when(File.Exists(path)){}
 }
 // Restore vanilla UUID selection. Retain old archives as recoverable files,
 // and disable only this launcher's override, never another resource pack.
 public static void ApplySkin(LocalVersion instance,JsonNode resolved,string choice,bool online,CancellationToken ct)
 {
  var options=Path.Combine(instance.GameDir,"options.txt");if(!File.Exists(options))return;
  var lines=File.ReadAllLines(options).ToList();var setting=lines.LastOrDefault(x=>x.StartsWith("resourcePacks:",StringComparison.Ordinal));if(setting==null)return;
  var packs=JsonSerializer.Deserialize<List<string>>(setting[14..])??[];
  if(packs.RemoveAll(x=>x=="file/"+SkinPack||x==SkinPack)==0)return;
  ct.ThrowIfCancellationRequested();lines.RemoveAll(x=>x.StartsWith("resourcePacks:",StringComparison.Ordinal));lines.Add("resourcePacks:"+JsonSerializer.Serialize(packs));
  var temporary=options+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{File.WriteAllLines(temporary,lines,new UTF8Encoding(false));ct.ThrowIfCancellationRequested();File.Move(temporary,options,true);}finally{if(File.Exists(temporary))File.Delete(temporary);}
 }
}
