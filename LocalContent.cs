using System.IO;
using System.IO.Compression;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace LumaLauncher;
public record LocalItem(string Path,string Name,string Version,string Description,string Id,string Loaders,bool Enabled,bool Directory,byte[]? Icon=null);
public static class LocalContent
{
 public static string Folder(string type)=>type switch{"mod"=>"mods","shader"=>"shaderpacks",_=>"resourcepacks"};
 public static string FindGameRoot(string selected)
 {
  var folder=Path.GetFullPath(selected);if(System.IO.Directory.Exists(Path.Combine(folder,"versions")))return folder;
  if(System.IO.Directory.Exists(Path.Combine(folder,".minecraft","versions")))return Path.Combine(folder,".minecraft");
  if(System.IO.Directory.Exists(Path.Combine(folder,"mc","versions")))return Path.Combine(folder,"mc");
  if(File.Exists(Path.Combine(folder,Path.GetFileName(folder)+".json"))&&string.Equals(Path.GetFileName(Path.GetDirectoryName(folder)),"versions",StringComparison.OrdinalIgnoreCase))return Path.GetDirectoryName(Path.GetDirectoryName(folder))!;
  throw new IOException("未找到 versions 目录，请选择游戏根目录或其中的版本文件夹。");
 }
 static string Plain(JsonNode? n)=>n==null?"":n is JsonArray a?string.Join("",a.Select(Plain)):n is JsonObject? n.S("text")+Plain(n["extra"]):n.ToString();
 static string Toml(string text,string key){var m=Regex.Match(text,@"(?m)^\s*"+Regex.Escape(key)+"\\s*=\\s*[\"']([^\"'\\r\\n]*)[\"']");return m.Success?m.Groups[1].Value:"";}
 static byte[]? ReadIcon(ZipArchive zip,string path)
 {
  if(path=="")return null;var entry=zip.GetEntry(path.TrimStart('/'));if(entry==null||entry.Length>1048576)return null;using var input=entry.Open();using var output=new MemoryStream();input.CopyTo(output);return output.ToArray();
 }
 static JsonNode? ReadJson(ZipArchive zip,string path){var e=zip.GetEntry(path);if(e==null||e.Length>1048576)return null;using var reader=new StreamReader(e.Open());return JsonNode.Parse(reader.ReadToEnd());}
 public static LocalItem Read(string path,string type)
 {
  bool directory=System.IO.Directory.Exists(path),enabled=!path.EndsWith(".disabled",StringComparison.OrdinalIgnoreCase);var fileName=Path.GetFileName(path);var title=fileName.EndsWith(".disabled",StringComparison.OrdinalIgnoreCase)?fileName[..^9]:fileName;var item=new LocalItem(path,title,"","",title,"",enabled,directory);
  try
  {
   if(directory)
   {
    var metadata=System.IO.Path.Combine(path,"pack.mcmeta");var description=File.Exists(metadata)&&new FileInfo(metadata).Length<1048576?Plain(JsonNode.Parse(File.ReadAllText(metadata))?["pack"]?["description"]):"文件夹资源";var png=System.IO.Path.Combine(path,"pack.png");return item with{Description=description,Icon=File.Exists(png)&&new FileInfo(png).Length<1048576?File.ReadAllBytes(png):null};
   }
   using var zip=ZipFile.OpenRead(path);
   if(type!="mod")return item with{Description=Plain(ReadJson(zip,"pack.mcmeta")?["pack"]?["description"]),Icon=ReadIcon(zip,"pack.png")};
   var fabric=ReadJson(zip,"fabric.mod.json");var quilt=ReadJson(zip,"quilt.mod.json")?["quilt_loader"];var forgeEntry=zip.GetEntry("META-INF/mods.toml");var neoEntry=zip.GetEntry("META-INF/neoforge.mods.toml");var loaders=new List<string>();if(fabric!=null)loaders.Add("fabric");if(quilt!=null)loaders.Add("quilt");if(forgeEntry!=null)loaders.Add("forge");if(neoEntry!=null)loaders.Add("neoforge");
   if(fabric!=null)
   {
    string icon=fabric["icon"] is JsonObject map?map.LastOrDefault().Value?.ToString()??"":fabric.S("icon");return item with{Name=fabric.S("name",fabric.S("id",title)),Version=fabric.S("version"),Description=Plain(fabric["description"]),Id=fabric.S("id"),Loaders=string.Join(" / ",loaders),Icon=ReadIcon(zip,icon)};
   }
   if(quilt!=null){var meta=quilt["metadata"];return item with{Name=meta.S("name",quilt.S("id",title)),Version=quilt.S("version"),Description=Plain(meta?["description"]),Id=quilt.S("id"),Loaders=string.Join(" / ",loaders),Icon=ReadIcon(zip,meta.S("icon"))};}
   var entry=neoEntry??forgeEntry;if(entry!=null&&entry.Length<1048576)
   {
    using var reader=new StreamReader(entry.Open());var text=reader.ReadToEnd();var version=Toml(text,"version");if(version.Contains("${")){var manifest=zip.GetEntry("META-INF/MANIFEST.MF");if(manifest!=null&&manifest.Length<1048576){using var mr=new StreamReader(manifest.Open());version=Regex.Match(mr.ReadToEnd(),@"(?m)^Implementation-Version:\s*(.*)").Groups[1].Value.Trim();}}
    return item with{Name=Toml(text,"displayName") is {Length:>0} name?name:title,Version=version,Description=Toml(text,"description"),Id=Toml(text,"modId"),Loaders=string.Join(" / ",loaders),Icon=ReadIcon(zip,Toml(text,"logoFile"))};
   }
   if(zip.GetEntry("optifine/Installer.class")!=null)return item with{Name="OptiFine",Id="optifine",Loaders="forge",Description="OptiFine 安装包"};
  }catch{}return item;
 }
 public static List<LocalItem> Scan(LocalVersion version,string type,CancellationToken ct=default)
 {
  var root=Path.Combine(version.GameDir,Folder(type));if(!System.IO.Directory.Exists(root))return [];var list=new List<LocalItem>();foreach(var path in System.IO.Directory.EnumerateFileSystemEntries(root))
  {
   ct.ThrowIfCancellationRequested();if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)continue;var name=path.EndsWith(".disabled",StringComparison.OrdinalIgnoreCase)?path[..^9]:path;bool directory=System.IO.Directory.Exists(path);if(type=="mod"?(directory||!name.EndsWith(".jar",StringComparison.OrdinalIgnoreCase)):(!directory&&!name.EndsWith(".zip",StringComparison.OrdinalIgnoreCase)))continue;list.Add(Read(path,type));
  }
  return list.OrderBy(x=>x.Name,StringComparer.OrdinalIgnoreCase).ToList();
 }
 public static bool Fits(LocalItem item,LocalVersion target)
 {
  if(target.Loader is "vanilla" or "optifine")return false;if(item.Loaders=="")return true;return item.Loaders.Split(" / ").Contains(target.Loader)||target.Loader=="quilt"&&item.Loaders.Contains("fabric");
 }
 static void CheckSource(LocalVersion version,string type,string path)
 {
  var root=Path.GetFullPath(Path.Combine(version.GameDir,Folder(type)));if(!Path.GetDirectoryName(Path.GetFullPath(path))!.Equals(root,StringComparison.OrdinalIgnoreCase))throw new IOException("文件不属于当前实例的资源目录");Network.SafePath(root,Path.GetFileName(path));if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("不操作链接文件或文件夹");
 }
 public static string Archive(LocalVersion version,string type,LocalItem item)
 {
  CheckSource(version,type,item.Path);var relative=".luma-backup/"+Folder(type)+"/"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N")[..6]+"/"+Path.GetFileName(item.Path);var target=Network.SafePath(version.GameDir,relative);System.IO.Directory.CreateDirectory(Path.GetDirectoryName(target)!);if(item.Directory)System.IO.Directory.Move(item.Path,target);else File.Move(item.Path,target);return target;
 }
 public static void SetEnabled(LocalVersion version,string type,LocalItem item,bool enabled)
 {
  CheckSource(version,type,item.Path);if(item.Enabled==enabled)return;var target=enabled?item.Path[..^9]:item.Path+".disabled";if(File.Exists(target)||System.IO.Directory.Exists(target))throw new IOException("目标文件已存在，未覆盖："+Path.GetFileName(target));if(item.Directory)System.IO.Directory.Move(item.Path,target);else File.Move(item.Path,target);
 }
 public static string Import(LocalVersion version,string type,string source,CancellationToken ct=default)
 {
  var extension=Path.GetExtension(source);if(!extension.Equals(type=="mod"?".jar":".zip",StringComparison.OrdinalIgnoreCase))throw new IOException("文件格式不匹配");using(var archive=ZipFile.OpenRead(source)){if(archive.Entries.Count==0)throw new IOException("压缩包为空");}
  var root=Path.Combine(version.GameDir,Folder(type));System.IO.Directory.CreateDirectory(root);var target=Network.SafePath(root,Path.GetFileName(source));if(File.Exists(target)||System.IO.Directory.Exists(target))throw new IOException("已存在同名文件，未覆盖："+Path.GetFileName(source));var partial=target+"."+Guid.NewGuid().ToString("N")+".part";try{using(var input=File.OpenRead(source))using(var output=File.Create(partial)){var buffer=new byte[131072];int n;while((n=input.Read(buffer))>0){ct.ThrowIfCancellationRequested();output.Write(buffer,0,n);}}ct.ThrowIfCancellationRequested();File.Move(partial,target);return target;}finally{if(File.Exists(partial))File.Delete(partial);}
 }
 public static string ArchiveVersion(LocalVersion version)
 {
  var root=Path.Combine(version.Root,"versions");var expected=Network.SafePath(root,version.Id);if(!Path.GetFullPath(expected).Equals(Path.GetFullPath(version.GameDir),StringComparison.OrdinalIgnoreCase)||(File.GetAttributes(expected)&FileAttributes.ReparsePoint)!=0)throw new IOException("版本目录不安全");
  foreach(var dir in System.IO.Directory.EnumerateDirectories(root))
  {
   var id=Path.GetFileName(dir);var file=Path.Combine(dir,id+".json");if(id==version.Id||!File.Exists(file))continue;var json=JsonNode.Parse(File.ReadAllText(file));if(json.S("inheritsFrom")==version.Id)throw new IOException("其他版本依赖此版本："+id+"，请保留它。");
  }
  var backup=Network.SafePath(version.Root,".luma-backup/versions/"+version.Id+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N")[..6]);System.IO.Directory.CreateDirectory(Path.GetDirectoryName(backup)!);System.IO.Directory.Move(expected,backup);return backup;
 }
 public static string LoaderVersion(LocalVersion version)
 {
  var json=Minecraft.Resolve(version.Root,version.Id);var group=version.Loader=="neoforge"?"net.neoforged:neoforge:":version.Loader=="forge"?"net.minecraftforge:forge:":version.Loader=="fabric"?"net.fabricmc:fabric-loader:":"org.quiltmc:quilt-loader:";return json.A("libraries").Select(l=>l.S("name")).FirstOrDefault(n=>n.StartsWith(group,StringComparison.Ordinal))?.Split(':')[2]??"";
 }
}
