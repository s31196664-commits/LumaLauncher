using System.Diagnostics;
using System.IO;
using System.Windows.Media.Imaging;

namespace LumaLauncher;
public static class SessionChecks
{
 static Process Sleeper()
 {
  var info=new ProcessStartInfo("powershell.exe"){UseShellExecute=false,CreateNoWindow=true};
  foreach(var argument in new[]{"-NoProfile","-NonInteractive","-Command","Start-Sleep -Seconds 30"})info.ArgumentList.Add(argument);
  return Process.Start(info)!;
 }
 public static async Task Run(Action<bool,string> check,string temp)
 {
  var cancelled=new GameSession();var preparing=cancelled.StartAsync(async t=>{await Task.Delay(30000,t.Cancellation.Token);return Sleeper();});
  cancelled.Cancel();await preparing.WaitAsync(TimeSpan.FromSeconds(5));
  check(cancelled.State==GameState.Cancelled&&!cancelled.Active,"Cancel during preparation completes without starting a game");
  using var unrelated=Sleeper();Process? owned=null;
  try
  {
   var spawned=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);var session=new GameSession();
   var launching=session.StartAsync(async _=>{owned=Sleeper();spawned.SetResult();await Task.Delay(250);return owned;});
   await spawned.Task.WaitAsync(TimeSpan.FromSeconds(5));session.Cancel();await launching.WaitAsync(TimeSpan.FromSeconds(8));
   bool terminated;try{terminated=owned!.HasExited;}catch(InvalidOperationException){terminated=true;}
   check(terminated&&session.State==GameState.Cancelled&&!unrelated.HasExited,"Cancellation racing with process creation terminates only the owned game process");
  }
  finally{try{if(owned!=null&&!owned.HasExited)owned.Kill(true);}catch(InvalidOperationException){}if(!unrelated.HasExited)unrelated.Kill(true);await unrelated.WaitForExitAsync();}
  var failure=new GameSession();await failure.StartAsync(_=>throw new IOException("fixture startup failed"));
  check(failure.State==GameState.Failed&&!failure.Active&&failure.Message.Contains("fixture startup failed"),"Failed startup releases the instance and retains a readable error");
  var earlyExit=new GameSession();await earlyExit.StartAsync(async _=>
  {
   var info=new ProcessStartInfo("cmd.exe"){UseShellExecute=false,CreateNoWindow=true};info.ArgumentList.Add("/c");info.ArgumentList.Add("exit 7");
   var p=Process.Start(info)!;await p.WaitForExitAsync();return p;
  });
  check(earlyExit.State==GameState.Failed&&earlyExit.Message.Contains("7"),"Game exiting before its window opens is a launch failure, not a successful launch");

  var original=Path.Combine(temp,"original.png");var bitmap=Avatars.DefaultHead("Steve");
  using(var stream=File.Create(original)){var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));encoder.Save(stream);}
  var portable=Path.Combine(temp,"portable-original");var relative=BackgroundStore.Import(original,portable);File.Delete(original);
  var moved=Path.Combine(temp,"portable-moved");Directory.Move(portable,moved);
  var image=BackgroundStore.Load(relative,moved);
  check(!Path.IsPathRooted(relative)&&image?.PixelWidth==bitmap.PixelWidth&&image.IsFrozen,"Imported background survives deleting its source and moving the entire portable directory");
  using(var unlocked=File.Open(BackgroundStore.Resolve(relative,moved)!,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){}
  check(BackgroundStore.Transparency(-20)==0&&BackgroundStore.Transparency(120)==100&&BackgroundStore.Transparency(double.NaN)==35,"Background decoding releases file locks and transparency handles invalid bounds");
  check(BackgroundStore.Resolve("../outside.png",moved)==null&&BackgroundStore.Resolve(Path.Combine(temp,"personal.png"),moved)==null,"Background reset cannot remove absolute paths or files outside its managed background folder");
  var bad=Path.Combine(temp,"invalid.png");File.WriteAllText(bad,"not an image");bool rejected=false;
  try{BackgroundStore.Import(bad,moved);}catch{rejected=true;}
  check(rejected&&BackgroundStore.Load(relative,moved)!=null,"Invalid background import preserves the existing valid portable image");
  BackgroundStore.Remove(relative,moved);check(BackgroundStore.Load(relative,moved)==null,"Reset removes the managed background and gracefully falls back to the default");
 }
}
