using System.Diagnostics;
using System.IO;

namespace LumaLauncher;

public enum GameState { Preparing, Running, Closing, Exited, Cancelled, Failed }

// A session owns only the process returned by this particular launch attempt.
// It never discovers or terminates games by name or by a stored PID.
public sealed class GameSession
{
 readonly object gate=new();
 Process? process;
 int state=(int)GameState.Preparing;
 bool cancelRequested;
 int started;
 public Transfer Progress {get;}=new(){Name="启动游戏",Detail="正在检查账户与启动环境"};
 public GameState State=>(GameState)Volatile.Read(ref state);
 public bool Active=>State is GameState.Preparing or GameState.Running or GameState.Closing;
 public string Message {get;private set;}="";
 public int? ExitCode {get;private set;}
 public bool CanForceClose {get;private set;}
 public Task Completion {get;private set;}=Task.CompletedTask;
 public Task Startup {get;private set;}=Task.CompletedTask;

 public Task StartAsync(Func<Transfer,Task<Process>> prepare)
 {
  if(Interlocked.Exchange(ref started,1)!=0)throw new InvalidOperationException("启动会话不能重复使用");
  return Startup=StartCoreAsync(prepare);
 }
 async Task StartCoreAsync(Func<Transfer,Task<Process>> prepare)
 {
  try
  {
   var p=await Task.Run(()=>prepare(Progress)).ConfigureAwait(false);
   lock(gate)process=p;
   var waiting=Stopwatch.StartNew();
   while(true)
   {
    Progress.Cancellation.Token.ThrowIfCancellationRequested();
    p.Refresh();
    if(p.HasExited)throw new IOException("游戏在打开窗口前退出，退出码 "+p.ExitCode+"。请查看此版本的 logs / crash-reports。");
    if(p.MainWindowHandle!=IntPtr.Zero)break;
    Progress.Detail=waiting.Elapsed.TotalSeconds<120?"等待游戏窗口 · "+(int)waiting.Elapsed.TotalSeconds+" 秒":"游戏仍在加载，可取消启动后查看游戏日志";
    await Task.Delay(200,Progress.Cancellation.Token).ConfigureAwait(false);
   }
   lock(gate)
   {
    Progress.Cancellation.Token.ThrowIfCancellationRequested();
    Message="游戏窗口已打开";Progress.Percent=100;
    Volatile.Write(ref state,(int)GameState.Running);
    Completion=ObserveExit(p);
   }
  }
  catch(Exception ex)
  {
   // Also covers cancellation immediately after Process.Start returned.
   Process? p;lock(gate)p=process;
   if(p!=null)
   {
    try{if(!p.HasExited)p.Kill(true);await p.WaitForExitAsync().ConfigureAwait(false);}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
    finally{lock(gate){if(process==p)process=null;}p.Dispose();}
   }
   lock(gate)
   {
    bool cancelled=cancelRequested||Progress.Cancellation.IsCancellationRequested;
    Message=cancelled?"启动已取消，已校验的文件会保留":ex.Message;
    Volatile.Write(ref state,(int)(cancelled?GameState.Cancelled:GameState.Failed));
   }
  }
 }

 public bool Cancel()
 {
  lock(gate)
  {
   if(State!=GameState.Preparing||cancelRequested)return false;
   cancelRequested=true;Progress.Detail="正在取消启动…";Progress.Cancellation.Cancel();return true;
  }
 }

 async Task ObserveExit(Process p)
 {
  try
  {
   await p.WaitForExitAsync().ConfigureAwait(false);
   lock(gate){ExitCode=p.ExitCode;Message="游戏已退出 · 退出码 "+ExitCode;Volatile.Write(ref state,(int)GameState.Exited);}
  }
  catch(Exception ex){lock(gate){Message="读取游戏状态失败："+ex.Message;Volatile.Write(ref state,(int)GameState.Failed);}}
  finally{lock(gate){if(process==p)process=null;}p.Dispose();}
 }

 public async Task CloseAsync()
 {
  Task exit;
  lock(gate)
  {
   if(State!=GameState.Running||process==null)return;
   try
   {
    if(process.HasExited)return;
    Volatile.Write(ref state,(int)GameState.Closing);Message="正在请求游戏保存并退出…";
    if(CanForceClose)process.Kill(true);
    else if(!process.CloseMainWindow())
    {
     CanForceClose=true;Message="游戏没有响应关闭请求。再次点击可强制关闭，未保存的进度可能丢失。";
     Volatile.Write(ref state,(int)GameState.Running);return;
    }
    exit=Completion;
   }
   catch(InvalidOperationException){return;}
   catch(Exception ex){Message="关闭失败："+ex.Message;Volatile.Write(ref state,(int)GameState.Running);return;}
  }
  try{await exit.WaitAsync(TimeSpan.FromSeconds(15)).ConfigureAwait(false);}
  catch(TimeoutException)
  {
   lock(gate)if(State==GameState.Closing){CanForceClose=true;Message="游戏仍在保存或退出。可继续等待；强制关闭可能丢失未保存的进度。";Volatile.Write(ref state,(int)GameState.Running);}
  }
 }
}
