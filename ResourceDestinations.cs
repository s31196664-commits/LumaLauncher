using System.IO;

namespace LumaLauncher;
public static class ResourceDestinations
{
 public static string Folder(string type,bool standalone=false)=>type switch{"mod"=>standalone?"mod":"mods","shader"=>"shaderpacks","modpack"=>"modpacks",_=>"resourcepacks"};
 public static string DefaultDirectory(string type,LocalVersion? instance=null)=>instance!=null&&type!="modpack"?Path.Combine(instance.GameDir,Folder(type)):Path.Combine(Settings.Base,".minecraft",Folder(type,true));
 public static bool InstallDirectly(ProjectHit project,ResourceFile file,LocalVersion? instance)=>project.Type!="modpack"&&instance!=null&&ResourceDetails.Matches(file,project,instance);
}
