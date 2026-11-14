using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace LumaLauncher;
public static class VersionCatalog
{
 public static readonly string[] Channels=["正式版","预览版","远古版本","愚人节版本"];
 static readonly HashSet<string> Fools=new(StringComparer.OrdinalIgnoreCase){"15w14a","1.RV-Pre1","3D Shareware v1.34","20w14infinite","22w13oneblockatatime","23w13a_or_b","24w14potato","25w14craftmine","26w14a"};
 public static int Channel(JsonNode entry)=>Fools.Contains(entry.S("id"))?3:entry.S("type").StartsWith("old_")?2:entry.S("type")=="snapshot"?1:0;
 public static string Family(string game){var m=Regex.Match(game,@"^(?:1\.\d+|2\d\.\d+)(?!\d)");return m.Success?m.Value:"快照 / 其他";}
}
