using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace LumaLauncher;
public static class LauncherArt
{
 static ImageSource? chicken;
 public static ImageSource Chicken()
 {
  if(chicken!=null)return chicken;
  var image=new BitmapImage(new Uri("pack://application:,,,/LumaLauncher;component/Assets/launcher_chicken.png"));
  image.Freeze();return chicken=image;
 }
}
