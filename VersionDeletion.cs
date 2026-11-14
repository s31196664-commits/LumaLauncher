using System.IO;
using System.Text.Json.Nodes;

namespace LumaLauncher;
public static class VersionDeletion
{
 static void NoLinks(string path)
 {
  for(var current=new DirectoryInfo(Path.GetFullPath(path));current!=null;current=current.Parent)
   if(current.Exists&&(current.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("版本目录包含链接，请先检查真实游戏目录。");
 }
 public static string Validate(LocalVersion version)
 {
  if(string.IsNullOrWhiteSpace(version.Id)||version.Id is "." or ".."||version.Id.IndexOfAny(new[]{'/','\\',':'})>=0||Path.IsPathRooted(version.Id))throw new IOException("版本标识不安全，未删除文件。");
  var versions=Path.GetFullPath(Path.Combine(version.Root,"versions"));var target=Network.SafePath(versions,version.Id);NoLinks(target);
  if(!Directory.Exists(target)||!Path.GetFullPath(version.GameDir).Equals(target,StringComparison.OrdinalIgnoreCase))throw new IOException("所选版本目录不存在或已改变。");
  foreach(var folder in Directory.EnumerateDirectories(versions))
  {
   if(Path.GetFullPath(folder).Equals(target,StringComparison.OrdinalIgnoreCase))continue;var id=Path.GetFileName(folder);var json=Path.Combine(folder,id+".json");if(!File.Exists(json))continue;NoLinks(folder);if((File.GetAttributes(json)&FileAttributes.ReparsePoint)!=0)throw new IOException("其他版本描述包含链接，暂不能确认依赖关系："+id);
   try
   {
    var data=JsonNode.Parse(File.ReadAllText(json));
    bool References(string key)
    {
     var reference=data.S(key);if(reference=="")return false;var extension=key=="inheritsFrom"?".json":".jar";
     // Match the exact path construction used by Resolve/Launch, including
     // valid ./Parent and Parent/../Parent metadata aliases.
     var source=Network.SafePath(versions,reference+"/"+reference+extension);return source.StartsWith(target.TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
    }
    if(new[]{"inheritsFrom","jar","lumaJar"}.Any(References))throw new IOException("其他版本依赖此版本："+id+"，请先处理依赖版本。");
   }
   catch(System.Text.Json.JsonException ex){throw new IOException("其他版本的描述暂时不可读，未删除："+id,ex);}
  }
  return target;
 }
 public static void Delete(LocalVersion version)
 {
  DeleteTree(Validate(version));
 }
 internal static void DeleteTree(string target)
 {
  var files=new List<string>();var directories=new List<string>();var pending=new Stack<string>();pending.Push(target);
  // Inspect the complete tree before the first deletion. Never traverse a
  // junction/symlink into another game, a shared folder or a user's own data.
  while(pending.TryPop(out var folder))
  {
   NoLinks(folder);directories.Add(folder);
   foreach(var entry in Directory.EnumerateFileSystemEntries(folder))
   {
    var attrs=File.GetAttributes(entry);if((attrs&FileAttributes.ReparsePoint)!=0)throw new IOException("版本中包含链接，未执行彻底删除："+Path.GetFileName(entry));
    if((attrs&FileAttributes.Directory)!=0)pending.Push(entry);else files.Add(entry);
   }
  }
  foreach(var file in files){NoLinks(Path.GetDirectoryName(file)!);var attrs=File.GetAttributes(file);if((attrs&FileAttributes.ReparsePoint)!=0)throw new IOException("文件已变为链接，已停止删除。");if((attrs&FileAttributes.ReadOnly)!=0)File.SetAttributes(file,attrs&~FileAttributes.ReadOnly);File.Delete(file);}
  foreach(var folder in directories.OrderByDescending(p=>p.Length)){NoLinks(folder);Directory.Delete(folder,false);}
 }
}
