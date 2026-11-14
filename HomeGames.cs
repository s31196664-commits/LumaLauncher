using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace LumaLauncher;
public partial class MainWindow
{
 bool updatingGameSelection;string managementSection="overview";
 record RootChoice(string Path,string Label){public override string ToString()=>Label;}
 InstancePreferences Preferences(LocalVersion v)
 {
  settings.Profiles??=new();var root=Path.GetFullPath(v.Root).TrimEnd('\\','/');var rootKey=root.Equals(Path.GetFullPath(Path.Combine(Settings.Base,".minecraft")),StringComparison.OrdinalIgnoreCase)?"PORTABLE":root.ToUpperInvariant();var key=rootKey+"|"+v.Id;if(!settings.Profiles.TryGetValue(key,out var prefs))settings.Profiles[key]=prefs=new();return prefs;
 }
 IEnumerable<string> AllGameRootPaths()=>new[]{".minecraft"}.Concat(settings.ExtraRoots).Append(settings.GameRoot).GroupBy(GameRootDeletion.FullPath,StringComparer.OrdinalIgnoreCase).Select(g=>g.First());
 List<RootChoice> RootChoices()=>AllGameRootPaths().Where(r=>!missingGameRoots.Contains(GameRootDeletion.FullPath(r))).Select(r=>new RootChoice(r,r==".minecraft"?".minecraft · 便携游戏目录":r.Length>38?"…\\"+Path.GetFileName(Path.GetDirectoryName(r))+"\\"+Path.GetFileName(r):r)).ToList();
 void HomeRootChanged(object sender,SelectionChangedEventArgs e)
 {
  if(updatingGameSelection||HomeRoots.SelectedItem is not RootChoice root)return;rootRegistrationRevision++;settings.GameRoot=root.Path;settings.SelectedVersion="";RefreshVersions();settings.Save();Status("已切换游戏文件夹");
 }
 void ManageGameClick(object sender,RoutedEventArgs e)=>ManagePage();
 void ManageContentClick(object sender,RoutedEventArgs e)=>ManagePage(((Button)sender).Tag.ToString()!);
 async void HomeImportPackClick(object sender,RoutedEventArgs e){try{await ImportPackDialog();}catch(Exception ex){Error(ex);}}
 void HomeAddRootClick(object sender,RoutedEventArgs e){try{AddRoot();}catch(Exception ex){Error(ex);}}
 void AddRoot()
 {
  var dialog=new OpenFolderDialog{Title="选择已有 .minecraft 或游戏版本文件夹"};if(dialog.ShowDialog(this)!=true)return;var root=LocalContent.FindGameRoot(dialog.FolderName);rootRegistrationRevision++;missingGameRoots.Remove(GameRootDeletion.FullPath(root));if(!settings.ExtraRoots.Contains(root,StringComparer.OrdinalIgnoreCase))settings.ExtraRoots.Add(root);settings.GameRoot=root;settings.SelectedVersion="";RefreshVersions();settings.Save();Show("home");Status("已添加游戏文件夹："+root);
 }
 void ManagePage(string section="overview"){managementSection=section;Show("manage");}
 void BuildManagement()
 {
  var back=Button("‹ 返回",()=>Show("home"));var heading=Text("游戏管理",23);heading.VerticalAlignment=VerticalAlignment.Center;var top=Row(back,heading);top.Margin=new(0,0,0,10);PageContent.Children.Add(top);
  var v=Selected;if(v==null){Note("这个文件夹还没有游戏版本","可以下载新游戏、导入已有整合包，或添加已有的游戏文件夹。");return;}
  var tabs=Row();tabs.Margin=new(0,0,0,12);foreach(var (section,title) in new[]{("overview","概览"),("mod","Mod 管理"),("resourcepack","资源包管理"),("shader","光影管理")}){var button=Button(title,()=>ManagePage(section),managementSection==section);button.Margin=new(0,0,8,0);tabs.Children.Add(button);}PageContent.Children.Add(tabs);
  if(managementSection!="overview"){BuildContentManager(v,managementSection);return;}
  var prefs=Preferences(v);var instanceTitle=Text(v.ToString(),22);var shader=Compatibility.InstalledShaders(v);PageContent.Children.Add(Card(Column(instanceTitle,Text("Minecraft "+v.Minecraft+" · "+v.Kind+(shader!=""?" · "+shader:"")+" · "+v.Id,12,Muted))));
  var name=new TextBox{Text=prefs.Name,ToolTip="显示名称；留空使用原目录名"};var description=new TextBox{Text=prefs.Description,AcceptsReturn=true,MinHeight=65,TextWrapping=TextWrapping.Wrap};var favorite=new CheckBox{Content="加入收藏（在版本选择中优先显示）",IsChecked=prefs.Favorite};var form=new StackPanel();Field(form,"显示名称",name,"只修改微光中的显示名称，保留游戏目录和版本继承关系。");Field(form,"版本描述",description);form.Children.Add(favorite);form.Children.Add(Row(Button("保存个性设置",()=>{prefs.Name=name.Text.Trim();prefs.Description=description.Text.Trim();prefs.Favorite=favorite.IsChecked==true;settings.Save();RefreshVersions();Show("manage");Status("版本设置已保存");},true)));PageContent.Children.Add(Card(Column(Text("个性化",17),form)));
  void Folder(string child){var path=child==""?v.GameDir:Network.SafePath(v.GameDir,child);Directory.CreateDirectory(path);Open(path);}
  PageContent.Children.Add(Card(Column(Text("快捷方式",17),Row(Button("版本文件夹",()=>Folder("")),Button("存档文件夹",()=>Folder("saves")),Button("Mod 文件夹",()=>Folder("mods")),Button("截图文件夹",()=>Folder("screenshots")),Button("日志文件夹",()=>Folder("logs"))))));
  var delete=AsyncButton("彻底删除版本文件",()=>DeleteVersion(v));delete.Background=Brush("#A63845");delete.Foreground=Brush("#FFF4F4");delete.ToolTip="永久删除此版本文件夹及其中的存档和模组，不保留备份";
  PageContent.Children.Add(Card(Column(Text("高级管理",17),Row(delete,AsyncButton("校验 / 补全游戏文件",()=>Run("校验 "+v.Id,t=>mc.InstallFiles(v.Root,Minecraft.Resolve(v.Root,v.Id),t))),Button("打开备份文件夹",()=>Folder(".luma-backup")),Button("移除版本（保留备份）",()=>{if(GameActive(v))throw new IOException("请先取消启动或退出此版本的游戏，再移除版本。");if(MessageBox.Show(this,"将 "+v.Id+" 移出版本列表。请先退出游戏；文件与存档会保留在游戏根目录 .luma-backup 中。继续？","移除版本",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;var backup=LocalContent.ArchiveVersion(v);RefreshVersions();settings.Save();Show("manage");Status("已保留备份："+backup);})))));
 }
}
