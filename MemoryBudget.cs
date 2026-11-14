using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace LumaLauncher;
public record MemorySnapshot(long TotalMb,long AvailableMb)
{
 public long UsedMb=>Math.Max(0,TotalMb-AvailableMb);
}
public static class MemoryBudget
{
 [StructLayout(LayoutKind.Sequential)] struct MemoryStatus { public uint Length,Load;public ulong TotalPhysical,AvailablePhysical,TotalPage,AvailablePage,TotalVirtual,AvailableVirtual,AvailableExtended; }
 [DllImport("kernel32.dll",SetLastError=true)] static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
 [DllImport("psapi.dll")] static extern bool EmptyWorkingSet(IntPtr process);
 public static MemorySnapshot Read()
 {
  var s=new MemoryStatus{Length=(uint)Marshal.SizeOf<MemoryStatus>()};if(GlobalMemoryStatusEx(ref s))return new((long)(s.TotalPhysical/1048576),(long)(s.AvailablePhysical/1048576));
  var total=Math.Max(2048,GC.GetGCMemoryInfo().TotalAvailableMemoryBytes/1048576);return new(total,total/2);
 }
 public static int Maximum(MemorySnapshot s)=>(int)Math.Clamp((s.TotalMb-1024)/256*256,512,65536);
 public static int Manual(int requested,MemorySnapshot s)=>Math.Clamp(requested,512,Maximum(s));
 public static int Recommend(MemorySnapshot s,bool modded,int mods)
 {
  var desired=(modded?5120:4096)+Math.Min(8,mods/50)*1024;
  var reserve=Math.Max(1024,s.TotalMb*15/100);var affordable=Math.Max(512,(s.AvailableMb-reserve)/256*256);
  return (int)Math.Clamp(Math.Min(desired,affordable),512,Maximum(s));
 }
 public static int Allocation(Settings settings,LocalVersion? version,MemorySnapshot snapshot)
 {
  int mods=0;try{if(version!=null&&Directory.Exists(Path.Combine(version.GameDir,"mods")))mods=Directory.EnumerateFiles(Path.Combine(version.GameDir,"mods"),"*.jar").Count();}catch{}
  return settings.AutoMemory?Recommend(snapshot,version?.Loader is "forge" or "neoforge" or "fabric" or "quilt",mods):Manual(settings.MemoryMb,snapshot);
 }
 public static void OptimizeLauncher(){GC.Collect();GC.WaitForPendingFinalizers();using var process=Process.GetCurrentProcess();EmptyWorkingSet(process.Handle);}
}
