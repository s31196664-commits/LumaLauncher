using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace LumaLauncher;
public static class GameRootDeletion
{
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern uint GetLongPathName(string shortPath,StringBuilder longPath,uint capacity);
 public static string FullPath(string path)=>Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.IsPathRooted(path)?path:Path.Combine(Settings.Base,path)));
 public static bool Within(string path,string root)
 {
  var value=FullPath(path);var boundary=FullPath(root);return value.Equals(boundary,StringComparison.OrdinalIgnoreCase)||value.StartsWith(boundary.TrimEnd('\\','/')+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
 }
 public static string Validate(string root,IEnumerable<string> registered)
 {
  if(string.IsNullOrWhiteSpace(root))throw new IOException("未选择游戏文件夹。");
  if(root.StartsWith(@"\\?\",StringComparison.Ordinal)||root.StartsWith(@"\\.\",StringComparison.Ordinal)||root.Split('\\','/').Any(p=>p is not ("." or "..")&&(p.EndsWith(' ')||p.EndsWith('.'))))throw new IOException("目录使用特殊路径别名，请通过添加已有文件夹重新选择真实目录。");
  var target=FullPath(root);
  if(!registered.Any(p=>FullPath(p).Equals(target,StringComparison.OrdinalIgnoreCase)))throw new IOException("此文件夹尚未添加到微光，未删除文件。");
  var drive=Path.GetPathRoot(Path.GetFullPath(root))!;
  var profile=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
  var special=new[]{profile,Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),Path.Combine(profile,"Downloads"),Path.Combine(profile,"OneDrive")};
  var system=new[]{Environment.GetFolderPath(Environment.SpecialFolder.Windows),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData)};
  if(target.Equals(drive,StringComparison.OrdinalIgnoreCase)||Within(Settings.Base,target)||Within(target,Settings.Storage)||special.Where(p=>p!="").Any(p=>Within(p,target))||system.Where(p=>p!="").Any(p=>Within(target,p)||Within(p,target)))throw new IOException("此路径是系统、个人资料或启动器目录，不能作为游戏文件夹彻底删除。");
  if(target.StartsWith(@"\\?\",StringComparison.Ordinal)||target.StartsWith(@"\\.\",StringComparison.Ordinal)||target.Split('\\','/').Any(p=>p.EndsWith(' ')||p.EndsWith('.')))throw new IOException("目录使用特殊路径别名，请通过添加已有文件夹重新选择真实目录。");
  var longPath=new StringBuilder(32768);var length=GetLongPathName(target,longPath,(uint)longPath.Capacity);
  if(length>0&&(length>=longPath.Capacity||!FullPath(longPath.ToString()).Equals(target,StringComparison.OrdinalIgnoreCase)))throw new IOException("目录使用短路径别名，请通过添加已有文件夹重新选择真实目录。");
  for(var current=new DirectoryInfo(target);current!=null;current=current.Parent)
   if(current.Exists&&(current.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("游戏文件夹或其父目录包含链接，请先检查真实路径。");
  if(!Directory.Exists(target))throw new IOException("游戏文件夹不存在或已被移动，未删除文件。");
  if(!Directory.Exists(Path.Combine(target,"versions"))&&!Path.GetFileName(target).Equals(".minecraft",StringComparison.OrdinalIgnoreCase)&&Directory.EnumerateFileSystemEntries(target).Any())throw new IOException("此文件夹未识别为游戏根目录，未删除文件。");
  return target;
 }
 public static void Delete(string root,IEnumerable<string> registered)=>VersionDeletion.DeleteTree(Validate(root,registered));
}
