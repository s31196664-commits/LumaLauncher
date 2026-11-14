using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace LumaLauncher;
public static class VersionIcons
{
 static readonly Dictionary<string,ImageSource> cache=new();
 public static string ChannelKey(int channel)=>channel switch{1=>"snapshot",2=>"ancient",3=>"april",_=>"release"};
 public static string Key(LocalVersion v)
 {
  if(v.Loader!="vanilla")return v.Loader;
  try{return ChannelKey(VersionCatalog.Channel(JsonNode.Parse(File.ReadAllText(v.JsonPath))!));}catch{return "release";}
 }
 public static Image Create(string key,double size=40)=>new(){Source=Get(key),Width=size,Height=size,Stretch=Stretch.Uniform,VerticalAlignment=VerticalAlignment.Center};
 static BitmapSource Texture(string name)
 {
  var image=new BitmapImage(new Uri("pack://application:,,,/LumaLauncher;component/Assets/"+name+".png"));
  BitmapSource result=image.PixelHeight>16&&name.StartsWith("block_")?new CroppedBitmap(image,new Int32Rect(0,0,16,16)):image;
  result.Freeze();return result;
 }
 public static ImageSource Get(string key)
 {
  if(cache.TryGetValue(key,out var old))return old;
  if(key=="launcher")return cache[key]=LauncherArt.Chicken();
  if(key is "fabric" or "neoforge")return cache[key]=Texture("loader_"+key);
  var drawing=new DrawingGroup();RenderOptions.SetBitmapScalingMode(drawing,BitmapScalingMode.NearestNeighbor);
  using(var dc=drawing.Open())
  {
   // Fix bounds so a small anvil aligns with the full-sized game cubes.
   dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,64,64));
   if(key=="forge")
   {
    Box(dc,3,3,0,13,13,4,"anvil","anvil");Box(dc,6,5,4,10,11,11,"anvil","anvil");Box(dc,5,0,11,11,16,16,"anvil_top","anvil");
   }
   else if(key is "quilt" or "optifine" or "iris")
   {
    var color=key=="quilt"?Color.FromRgb(178,137,224):key=="iris"?Color.FromRgb(153,220,233):Color.FromRgb(237,132,122);
    dc.DrawRoundedRectangle(new SolidColorBrush(color),null,new Rect(9,9,46,46),12,12);
    var text=new FormattedText(key=="quilt"?"Q":key=="iris"?"I":"O",System.Globalization.CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI Semibold"),30,Brushes.White,1);
    dc.DrawText(text,new Point((64-text.Width)/2,10));
   }
   else
   {
    string side=key=="smooth-stone"?"smooth_stone":key=="snapshot"?"command_block_front":key=="ancient"?"bedrock":key=="april"?"gold_block":"grass_block_side";
    string top=key=="snapshot"?"command_block_back":key is "release"?"grass_block_top":side;
    Box(dc,0,0,0,16,16,16,top,side,key=="release");
   }
  }
  drawing.Freeze();var result=new DrawingImage(drawing);result.Freeze();return cache[key]=result;
 }
 static Point Project(double x,double z,double y)=>new(32+(x-z)*1.7,47+(x+z-16)*.85-y*1.65);
 static void Box(DrawingContext dc,double x0,double z0,double y0,double x1,double z1,double y1,string top,string side,bool grass=false)
 {
  Face(dc,Project(x0,z0,y1),Project(x1,z0,y1),Project(x0,z1,y1),top,1,grass);
  Face(dc,Project(x0,z1,y1),Project(x1,z1,y1),Project(x0,z1,y0),side,.78);
  Face(dc,Project(x1,z1,y1),Project(x1,z0,y1),Project(x1,z1,y0),side,.56);
 }
 static void Face(DrawingContext dc,Point origin,Point across,Point down,string name,double shade,bool tint=false)
 {
  var matrix=new Matrix((across.X-origin.X)/16,(across.Y-origin.Y)/16,(down.X-origin.X)/16,(down.Y-origin.Y)/16,origin.X,origin.Y);
  dc.PushTransform(new MatrixTransform(matrix));dc.DrawImage(Texture("block_"+name),new Rect(0,0,16,16));
  if(tint)dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(140,72,139,38)),null,new Rect(0,0,16,16));
  if(shade<1)dc.DrawRectangle(new SolidColorBrush(Color.FromArgb((byte)((1-shade)*255),0,0,0)),null,new Rect(0,0,16,16));dc.Pop();
 }
}
