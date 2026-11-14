using System.IO;
using System.Text.Json.Nodes;

namespace LumaLauncher;
public static class VersionIdentity
{
 public static string Name(string game,string loader,string version)
 {
  if(loader=="vanilla")return game;
  if(version.StartsWith(game+"-",StringComparison.OrdinalIgnoreCase))version=version[(game.Length+1)..];
  return game+"-"+loader.ToLowerInvariant()+"-"+version;
 }
 // Only metadata and the profile JAR are adopted. Existing saves and mods in
 // other launchers' profiles are never renamed, copied or removed.
 public static string Adopt(string root,string sourceId,string targetId,bool sourceExisted,CancellationToken ct)
 {
  if(sourceId==targetId)return sourceId;
  var versions=Path.Combine(root,"versions");var source=Network.SafePath(versions,sourceId);var target=Network.SafePath(versions,targetId);
  ct.ThrowIfCancellationRequested();var n=JsonNode.Parse(File.ReadAllText(Path.Combine(source,sourceId+".json")))!;
  n["id"]=targetId;if(n.S("jar")==sourceId)n["jar"]=targetId;
  Directory.CreateDirectory(target);var marker=Path.Combine(target,".installing");File.WriteAllText(marker,"pending");
  var sourceJar=Path.Combine(source,sourceId+".jar");var targetJar=Path.Combine(target,targetId+".jar");
  if(File.Exists(sourceJar)){File.Copy(sourceJar,targetJar+".tmp",true);ct.ThrowIfCancellationRequested();File.Move(targetJar+".tmp",targetJar,true);}
  var json=Path.Combine(target,targetId+".json");File.WriteAllText(json+".tmp",n.ToJsonString(J.Pretty));ct.ThrowIfCancellationRequested();File.Move(json+".tmp",json,true);File.Delete(marker);
  if(!sourceExisted)
  {
   // Installer-created artifacts only; preserve anything unexpected or added
   // concurrently rather than recursively deleting an instance directory.
   foreach(var path in new[]{Path.Combine(source,sourceId+".json"),sourceJar})if(File.Exists(path))File.Delete(path);
   if(!Directory.EnumerateFileSystemEntries(source).Any())Directory.Delete(source);
  }
  return targetId;
 }
}
