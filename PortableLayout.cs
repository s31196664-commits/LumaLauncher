using System.IO;

namespace LumaLauncher;
public static class PortableLayout
{
 public static string Storage(string root)=>Path.Combine(root,"WG");
 public static string Data(string root)=>Path.Combine(Storage(root),"data");
 public static string Updates(string root)=>Path.Combine(Storage(root),"updates");
 public static void Initialize(string root)
 {
  root=Path.GetFullPath(root);Directory.CreateDirectory(Storage(root));
  foreach(var name in new[]{"data","dependencies","downloads","logs"})MoveTree(root,name,Path.Combine("WG",name));
  MoveTree(root,"mc",".minecraft");
  MoveTree(root,Path.Combine("WG","data","updates"),Path.Combine("WG","updates"));
  Directory.CreateDirectory(Data(root));Directory.CreateDirectory(Path.Combine(root,".minecraft"));
  var crash=Path.Combine(root,"crash.log");if(File.Exists(crash)){Directory.CreateDirectory(Path.Combine(Storage(root),"logs"));File.Move(crash,Path.Combine(Storage(root),"logs","legacy-crash-"+Guid.NewGuid().ToString("N")+".log"));}
 }
 static void MoveTree(string root,string sourceRelative,string targetRelative)
 {
  var source=Network.SafePath(root,sourceRelative);var target=Network.SafePath(root,targetRelative);
  if(!Directory.Exists(source))return;
  if((File.GetAttributes(source)&FileAttributes.ReparsePoint)!=0)throw new IOException("旧便携目录是链接，请先手动整理："+sourceRelative);
  Directory.CreateDirectory(Path.GetDirectoryName(target)!);
  if(!Directory.Exists(target)){Directory.Move(source,target);return;}
  Merge(source,target,Path.Combine(Storage(root),"migration-backup",sourceRelative),sourceRelative.Equals("mc",StringComparison.OrdinalIgnoreCase));
 }
 static void Merge(string source,string target,string backup,bool preserveWorlds)
 {
  Directory.CreateDirectory(target);
  foreach(var file in Directory.EnumerateFiles(source))
  {
   var destination=Path.Combine(target,Path.GetFileName(file));
   if(File.Exists(destination)){Directory.CreateDirectory(backup);destination=Path.Combine(backup,Path.GetFileName(file)+"."+Guid.NewGuid().ToString("N")+".bak");}
   File.Move(file,destination);
  }
  foreach(var child in Directory.EnumerateDirectories(source))
  {
   if((File.GetAttributes(child)&FileAttributes.ReparsePoint)!=0)throw new IOException("旧便携目录包含链接，请手动整理后重试。");
   var destination=Path.Combine(target,Path.GetFileName(child));
   if(preserveWorlds&&Path.GetFileName(source).Equals("saves",StringComparison.OrdinalIgnoreCase)&&Directory.Exists(destination))
   {
    // Worlds are indivisible: never merge region files from two worlds with the same name.
    Directory.CreateDirectory(backup);Directory.Move(child,Path.Combine(backup,Path.GetFileName(child)+"."+Guid.NewGuid().ToString("N")+".bak"));continue;
   }
   Merge(child,destination,Path.Combine(backup,Path.GetFileName(child)),preserveWorlds);
  }
  Directory.Delete(source);
 }
 public static void Rebase(Settings settings,string root)
 {
  string ConvertPath(string value)
  {
   if(string.IsNullOrWhiteSpace(value))return value;
   bool absolute=Path.IsPathRooted(value);string relative=absolute?Path.GetRelativePath(root,value):value;
   var normalized=relative.Replace('/',Path.DirectorySeparatorChar).TrimEnd(Path.DirectorySeparatorChar);
   foreach(var pair in new[]{("mc",".minecraft"),("data",Path.Combine("WG","data")),("dependencies",Path.Combine("WG","dependencies")),("downloads",Path.Combine("WG","downloads")),("logs",Path.Combine("WG","logs"))})
    if(normalized.Equals(pair.Item1,StringComparison.OrdinalIgnoreCase)||normalized.StartsWith(pair.Item1+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
    {var mapped=pair.Item2+normalized[pair.Item1.Length..];return absolute?Path.Combine(root,mapped):mapped;}
   return value;
  }
  settings.GameRoot=ConvertPath(settings.GameRoot);settings.JavaPath=ConvertPath(settings.JavaPath);settings.BackgroundImage=ConvertPath(settings.BackgroundImage);
  settings.ExtraRoots=settings.ExtraRoots.Select(ConvertPath).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
  foreach(var item in settings.Profiles.ToList())if(item.Key.Contains('|'))
  {
   var parts=item.Key.Split('|',2);var updated=ConvertPath(parts[0])+"|"+parts[1];if(updated!=item.Key){if(!settings.Profiles.ContainsKey(updated))settings.Profiles[updated]=item.Value;settings.Profiles.Remove(item.Key);}
  }
 }
}
