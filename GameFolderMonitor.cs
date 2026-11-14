using System.IO;
using System.Text;

namespace LumaLauncher;
// Poll on a worker thread: disconnected network roots never block WPF, and a
// metadata fingerprint avoids rescanning inheritance trees when only logs change.
public sealed class GameFolderMonitor : IDisposable
{
 readonly System.Threading.Timer timer;readonly string root;string? previous;List<LocalVersion> lastKnown;int busy,disposed;
 public string Root=>root;
 public event Action<List<LocalVersion>>? Changed;
 public GameFolderMonitor(string root,List<LocalVersion>? initial=null){this.root=Path.GetFullPath(root);lastKnown=initial??[];timer=new(_=>Poll(),null,1500,2000);}
 void Poll()
 {
  if(Volatile.Read(ref disposed)!=0||Interlocked.Exchange(ref busy,1)!=0)return;
  try
  {
   var versions=Path.Combine(root,"versions");var signature=new StringBuilder();
   if(Directory.Exists(versions))foreach(var folder in Directory.EnumerateDirectories(versions).Order(StringComparer.OrdinalIgnoreCase))
   {
    var id=Path.GetFileName(folder);var json=new FileInfo(Path.Combine(folder,id+".json"));signature.Append(id).Append('|');
    if(json.Exists)signature.Append(json.Length).Append(':').Append(json.LastWriteTimeUtc.Ticks);signature.Append(File.Exists(Path.Combine(folder,".installing"))?'!':';');
   }
   var current=signature.ToString();if(previous==current)return;var unavailable=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var snapshot=Minecraft.Scan(root,unavailable);if(Volatile.Read(ref disposed)!=0)return;
   // A locked descriptor is not a deleted game. Keep its last valid entry and
   // retry next poll even when unlocking does not change length or timestamp.
   snapshot.AddRange(lastKnown.Where(v=>unavailable.Contains(v.Id)&&!snapshot.Any(n=>n.Id.Equals(v.Id,StringComparison.OrdinalIgnoreCase))));
   previous=unavailable.Count==0?current:null;
   bool changed=!snapshot.Select(v=>(v.Id,v.Root,v.Kind,v.Minecraft,v.Loader)).SequenceEqual(lastKnown.Select(v=>(v.Id,v.Root,v.Kind,v.Minecraft,v.Loader)));lastKnown=snapshot;if(changed)Changed?.Invoke(snapshot);
  }
  catch(IOException){}catch(UnauthorizedAccessException){}
  finally{Volatile.Write(ref busy,0);}
 }
 public void Dispose(){if(Interlocked.Exchange(ref disposed,1)==0){timer.Dispose();Changed=null;}}
}
