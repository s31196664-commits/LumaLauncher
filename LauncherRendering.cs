using System.Windows.Interop;
using System.Windows.Media;

namespace LumaLauncher;

internal static class LauncherRendering
{
 // Set before creating any launcher window. Keep normal WPF acceleration by
 // default; software rendering is an optional compatibility preference, with a
 // CPU/animation cost. It is not a guarantee against third-party FPS overlays.
 // This preference belongs only to this process and does not change Minecraft,
 // graphics drivers, registry settings, or overlay tools. Explicit command-line
 // switches override the saved preference; hardware wins if both are present.
 internal static void Apply(string[] args,bool compatibility=false)
 {
  bool hardware=args.Contains("--hardware-rendering",StringComparer.OrdinalIgnoreCase);
  bool software=args.Contains("--software-rendering",StringComparer.OrdinalIgnoreCase);
  RenderOptions.ProcessRenderMode=!hardware&&(software||compatibility)?RenderMode.SoftwareOnly:RenderMode.Default;
 }
}
