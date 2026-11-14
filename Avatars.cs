using System.IO;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace LumaLauncher;
public static class Avatars
{
 public static readonly string[] Defaults=["Steve","Alex","Ari","Efe","Kai","Makena","Noor","Sunny","Zuri"];
 static readonly string[] NativeDefaults=["Alex","Ari","Efe","Kai","Makena","Noor","Steve","Sunny","Zuri"];
 static int UuidHash(string name)
 {
  var uuid=Settings.OfflineUuid(name);uint hash=0;
  for(int i=0;i<32;i+=8)hash^=uint.Parse(uuid.AsSpan(i,8),NumberStyles.HexNumber,CultureInfo.InvariantCulture);
  return unchecked((int)hash);
 }
 static int NativeIndex(string name){var remainder=UuidHash(name)%18;return remainder<0?remainder+18:remainder;}
 public static string OfflineModel(string name,string game="")
 {
  if(Version.TryParse(game,out var version)&&version.Major==1&&version<new Version(1,19,3))return version.Minor<8||((UuidHash(name)&1)==0)?"Steve":"Alex";
  return NativeDefaults[NativeIndex(name)%9];
 }
 public static bool OfflineSlim(string name,string game="")=>Version.TryParse(game,out var version)&&version.Major==1&&version<new Version(1,19,3)?version.Minor>=8&&(UuidHash(name)&1)!=0:NativeIndex(name)<9;
 public static BitmapSource OfflineHead(string name,string game="")=>Head(DefaultSkin(name,OfflineModel(name,game),OfflineSlim(name,game)));
 public static string ChosenModel(string name,string choice="auto")=>Defaults.FirstOrDefault(x=>x.Equals(choice,StringComparison.OrdinalIgnoreCase))??OfflineModel(name);
 public static string Label(string name)=>name=="Steve"?"史蒂夫 Steve":name=="Alex"?"艾利克斯 Alex":name;
 public static BitmapSource DefaultSkin(string name,string choice="auto",bool slim=false)
 {
  var image=new BitmapImage(new Uri("pack://application:,,,/LumaLauncher;component/Assets/"+(slim?"slim_":"")+ChosenModel(name,choice).ToLowerInvariant()+".png"));image.Freeze();return image;
 }
 public static BitmapSource DefaultHead(string name,string choice="auto")=>Head(DefaultSkin(name,choice));
 public static BitmapSource Head(BitmapSource skin)
 {
  if(skin.PixelWidth<64||skin.PixelWidth%64!=0||skin.PixelWidth>4096||skin.PixelHeight<skin.PixelWidth/2)throw new IOException("皮肤图片尺寸无效");
  int scale=skin.PixelWidth/64;
  var converted=new FormatConvertedBitmap(skin,PixelFormats.Pbgra32,null,0);int stride=converted.PixelWidth*4;
  var source=new byte[stride*converted.PixelHeight];converted.CopyPixels(source,stride,0);var pixels=new byte[128*128*4];
  for(int y=0;y<128;y++)for(int x=0;x<128;x++)
  {
   int sx=x*8*scale/128,sy=y*8*scale/128;int b=(8*scale+sy)*stride+(8*scale+sx)*4,o=(8*scale+sy)*stride+(40*scale+sx)*4,d=(y*128+x)*4;
   for(int c=0;c<4;c++)pixels[d+c]=(byte)Math.Min(255,source[o+c]+(source[b+c]*(255-source[o+3])+127)/255);
  }
  var result=BitmapSource.Create(128,128,96,96,PixelFormats.Pbgra32,null,pixels,128*4);result.Freeze();return result;
 }
 public static string TextureUrl(string raw)
 {
  if(!Uri.TryCreate(raw,UriKind.Absolute,out var uri)||uri.Host!="textures.minecraft.net"||!System.Text.RegularExpressions.Regex.IsMatch(uri.AbsolutePath,@"^/texture/[0-9a-fA-F]{32,128}$")||!(uri.Scheme=="http"||uri.Scheme=="https"))throw new IOException("账户皮肤地址不是官方材质地址");
  return "https://textures.minecraft.net"+uri.AbsolutePath;
 }
 public static async Task<BitmapSource> AccountHead(Account account,bool refresh,CancellationToken ct)
 {
  if(string.IsNullOrWhiteSpace(account.SkinUrl)||refresh)account=await Accounts.UpdateSkin(account,ct);
  if(string.IsNullOrWhiteSpace(account.SkinUrl))return DefaultHead(account.Name);
  var cache=await SkinFile(account,ct);
  using var f=File.OpenRead(cache);var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.StreamSource=f;image.EndInit();image.Freeze();return Head(image);
 }
 public static async Task<string> SkinFile(Account account,CancellationToken ct)
 {
  var url=TextureUrl(account.SkinUrl);var hash=new Uri(url).Segments.Last();var cache=Path.Combine(Settings.Data,"avatars",hash+".png");
  await new Network().Download(url,cache,ct:ct);
  var info=new FileInfo(cache);if(info.Length>4*1024*1024)throw new IOException("皮肤文件过大");
  return cache;
 }
}
