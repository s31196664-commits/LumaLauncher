using System.IO;
using System.Windows.Media.Imaging;

namespace LumaLauncher;
public static class BackgroundStore
{
 public static double Transparency(double value)=>double.IsFinite(value)?Math.Clamp(value,0,100):35;
 public static string? Resolve(string relative,string root)
 {
  if(string.IsNullOrWhiteSpace(relative)||Path.IsPathRooted(relative))return null;
  var path=Path.GetFullPath(Path.Combine(root,relative));
  var folder=Path.GetFullPath(Path.Combine(root,"WG","data","backgrounds"))+Path.DirectorySeparatorChar;
  return path.StartsWith(folder,StringComparison.OrdinalIgnoreCase)&&Path.GetExtension(path).Equals(".png",StringComparison.OrdinalIgnoreCase)?path:null;
 }
 public static BitmapSource Decode(Stream stream)
 {
  var decoder=BitmapDecoder.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.OnDemand);
  var frame=decoder.Frames[0];
  if(frame.PixelWidth<1||frame.PixelHeight<1||(long)frame.PixelWidth*frame.PixelHeight>40000000)throw new IOException("请选择不超过 4000 万像素的背景图片。");
  stream.Position=0;
  var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;
  if(frame.PixelWidth>2560)image.DecodePixelWidth=2560;
  else if(frame.PixelHeight>2560)image.DecodePixelHeight=2560;
  image.StreamSource=stream;image.EndInit();image.Freeze();return image;
 }
 public static string Import(string source,string root)
 {
  var info=new FileInfo(source);if(info.Length>50L*1024*1024)throw new IOException("请选择小于 50 MB 的背景图片。");
  using var stream=File.OpenRead(source);var image=Decode(stream);
  var relative=Path.Combine("WG","data","backgrounds",Guid.NewGuid().ToString("N")+".png");var path=Resolve(relative,root)!;
  Directory.CreateDirectory(Path.GetDirectoryName(path)!);
  try
  {
   var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));
   using(var output=File.Create(path+".tmp"))encoder.Save(output);
   File.Move(path+".tmp",path);return relative;
  }
  finally{if(File.Exists(path+".tmp"))File.Delete(path+".tmp");}
 }
 public static BitmapSource? Load(string relative,string root)
 {
  try{var path=Resolve(relative,root);if(path==null||!File.Exists(path))return null;using var stream=File.OpenRead(path);return Decode(stream);}catch{return null;}
 }
 public static void Remove(string relative,string root)
 {
  var path=Resolve(relative,root);if(path!=null&&File.Exists(path))File.Delete(path);
 }
}
