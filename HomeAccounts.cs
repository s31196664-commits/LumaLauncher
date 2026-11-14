using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.IO;
using Microsoft.Win32;

namespace LumaLauncher;
public partial class MainWindow
{
 record AccountChoice(string Uuid,string Label){public override string ToString()=>Label;}
 void RefreshHomeAccount()
 {
  updatingAccount=true;
  try
  {
   if(!HomeOfflineName.IsKeyboardFocusWithin)HomeOfflineName.Text=settings.PlayerName;
   var online=settings.UseMicrosoft;var account=online?Accounts.Load():null;
   HomeOnlineTab.Background=online?Brush("#8CE8C2"):Brush("#273246");HomeOnlineTab.Foreground=online?Brush("#16382D"):Brush("#A7B3C7");
   HomeOfflineTab.Background=!online?Brush("#8CE8C2"):Brush("#273246");HomeOfflineTab.Foreground=!online?Brush("#16382D"):Brush("#A7B3C7");
   HomeOnlinePanel.Visibility=online?Visibility.Visible:Visibility.Collapsed;HomeOfflinePanel.Visibility=online?Visibility.Collapsed:Visibility.Visible;
   bool unnamed=!online&&string.IsNullOrWhiteSpace(settings.PlayerName);bool anonymous=online&&account==null||unnamed;
   HomeAccountName.Text=online?(account?.Name??"未登录"):unnamed?"你好，冒险家":settings.PlayerName;
   HomeAccountInfo.Text=online?(account==null?"通过浏览器登录 Microsoft":"Microsoft · 正版账户"):unnamed?"先为旅程取一个名字":"UUID 默认皮肤 · "+Avatars.Label(Avatars.OfflineModel(settings.PlayerName,Selected?.Minecraft??""));
   HomeAvatar.Visibility=anonymous?Visibility.Collapsed:Visibility.Visible;HomeAnonymous.Visibility=anonymous?Visibility.Visible:Visibility.Collapsed;
   if(unnamed)OfflineNameHint.Text="输入你的名字，开启第一段旅程";
   HomeOnlineHint.Text=account==null?(settings.ClientId==""?"浏览器授权后自动读取头像。此启动器尚未配置登录应用。":"使用 Microsoft 账户登录 Minecraft Java 版，自动读取账户头像。"):"已保存此账户，启动时自动检查登录状态。";
   HomeLoginButton.Content=account==null?"登录":"重登";
   var choices=new List<AccountChoice>{new("","添加新账号")};choices.AddRange(Accounts.List().Select(x=>new AccountChoice(x.Uuid,x.Name)));HomeAccountPicker.ItemsSource=choices;HomeAccountPicker.SelectedItem=choices.FirstOrDefault(x=>x.Uuid==account?.Uuid)??choices[0];HomeAccountActions.Visibility=account==null?Visibility.Collapsed:Visibility.Visible;
   HomeLogoutButton.Visibility=account==null?Visibility.Collapsed:Visibility.Visible;HomeRefreshAvatar.Visibility=account==null?Visibility.Collapsed:Visibility.Visible;
   AccountBadge.Text=online?(account?.Name??"尚未登录")+" · 正版":unnamed?"等待创建离线档案":settings.PlayerName+" · 离线";
   var key=online?"msa|"+account?.Uuid+"|"+account?.SkinUrl:"offline|"+settings.PlayerName+"|"+Selected?.Minecraft;
   if(key!=avatarKey){avatarKey=key;_ = UpdateHomeAvatar(false);}
  }
  finally{updatingAccount=false;UpdateEditionUi();}
 }
 async Task UpdateHomeAvatar(bool force)
 {
  avatarCancel?.Cancel();avatarCancel=new CancellationTokenSource(TimeSpan.FromSeconds(35));var token=avatarCancel.Token;
  var online=settings.UseMicrosoft;var account=online?Accounts.Load():null;
  HomeAvatar.Source=online?Avatars.DefaultHead(account?.Name??settings.PlayerName):Avatars.OfflineHead(settings.PlayerName,Selected?.Minecraft??"");
  if(account==null)return;
  HomeAccountInfo.Text="正在读取正版头像…";
  try
  {
   if(account.Expires<=DateTime.UtcNow)account=await Accounts.Valid(settings.ClientId,token);
   var head=await Avatars.AccountHead(account,force,token);token.ThrowIfCancellationRequested();
   if(!settings.UseMicrosoft||Accounts.Load()?.Uuid!=account.Uuid)return;
   HomeAvatar.Source=head;HomeAccountInfo.Text="Microsoft · 正版账户";
  }
  catch(OperationCanceledException){if(!token.IsCancellationRequested)return;if(settings.UseMicrosoft&&avatarCancel?.Token==token)HomeAccountInfo.Text="头像读取超时，可点击刷新";}
  catch(Exception){if(settings.UseMicrosoft&&!token.IsCancellationRequested)HomeAccountInfo.Text="头像暂不可用，可点击刷新";}
 }
 void OfflineNameChanged(object sender,TextChangedEventArgs e)
 {
  if(updatingAccount||HomeAccountName==null||HomeAvatar==null||settings.UseMicrosoft)return;
  var name=HomeOfflineName.Text.Trim();nameSaveTimer.Stop();
  if(!Regex.IsMatch(name,@"^[A-Za-z0-9_]{3,16}$")){OfflineNameHint.Text=name==""?"输入你的名字，开启第一段旅程":"名称需为 3–16 位英文字母、数字或下划线";return;}
  HomeAnonymous.Visibility=Visibility.Collapsed;HomeAvatar.Visibility=Visibility.Visible;
  var game=Selected?.Minecraft??"";var model=Avatars.OfflineModel(name,game);HomeAccountName.Text=name;HomeAccountInfo.Text="UUID 默认皮肤 · "+Avatars.Label(model);HomeAvatar.Source=Avatars.OfflineHead(name,game);OfflineNameHint.Text="正在保存档案…";nameSaveTimer.Start();
 }
 bool CommitOfflineName(bool notify)
 {
  if(settings.UseMicrosoft)return true;var name=HomeOfflineName.Text.Trim();
  if(!Regex.IsMatch(name,@"^[A-Za-z0-9_]{3,16}$")){OfflineNameHint.Text=name==""?"请先输入你的玩家名称":"名称需为 3–16 位英文字母、数字或下划线";if(notify){Status(OfflineNameHint.Text);HomeOfflineName.Focus();Entrance(HomeOfflinePanel);}return false;}
  nameSaveTimer.Stop();settings.PlayerName=name;settings.Save();OfflineNameHint.Text="已保存 · 按 UUID 分配默认皮肤";AccountBadge.Text=name+" · 离线";HomeAccountName.Text=name;return true;
 }
 void OfflineNameKeyDown(object sender,KeyEventArgs e){if(e.Key==Key.Enter)CommitOfflineName(true);}
 void SaveOfflineClick(object sender,RoutedEventArgs e){if(CommitOfflineName(true))Status("离线档案已保存："+settings.PlayerName);}
 void HomeOnlineClick(object sender,RoutedEventArgs e){CommitOfflineName(false);nameSaveTimer.Stop();settings.UseMicrosoft=true;settings.Save();RefreshHomeAccount();}
 void HomeOfflineClick(object sender,RoutedEventArgs e){settings.UseMicrosoft=false;settings.Save();RefreshHomeAccount();}
 async void HomeLoginClick(object sender,RoutedEventArgs e)
 {
  HomeLoginButton.IsEnabled=false;try{await LoginDialog();}catch(Exception ex){Error(ex);}finally{HomeLoginButton.IsEnabled=true;RefreshHomeAccount();}
 }
 bool ConfigureLoginClient()
 {
  var dialog=new Window{Owner=this,Title="登录应用设置",Width=570,Height=310,WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,Background=Brush("#171F2D"),Foreground=Brush("#EEF2F8")};
  var input=new TextBox{Text=settings.ClientId,Margin=new(0,16,0,12)};var hint=Text("填写你自己的 Microsoft 公共客户端应用 Client ID，应用需获准访问 Minecraft API。此启动器不附带开发者 ID。",12,Muted);
  var content=Column(Text("首次登录：配置应用",22),hint,input,Row(Button("取消",()=>dialog.Close()),Button("保存并继续",()=>{if(!Guid.TryParse(input.Text.Trim(),out _)){hint.Text="Client ID 应为有效的 GUID，请检查后重试。";return;}settings.ClientId=input.Text.Trim();settings.Save();dialog.DialogResult=true;},true)));
  dialog.Content=new Border{Padding=new(25),Child=content};return dialog.ShowDialog()==true;
 }
 async void RefreshAvatarClick(object sender,RoutedEventArgs e)=>await UpdateHomeAvatar(true);
 void HomeAccountSelectionChanged(object sender,SelectionChangedEventArgs e)
 {
  if(updatingAccount||HomeAccountPicker.SelectedItem is not AccountChoice choice)return;
  try{avatarCancel?.Cancel();if(!Accounts.Switch(choice.Uuid))return;avatarKey="";RefreshHomeAccount();Status(choice.Uuid==""?"点击登录，在浏览器中添加新的正版账号":"已切换账号："+choice.Label);}catch(Exception ex){Error(ex);}
 }
 void HomeSwitchAccountClick(object sender,RoutedEventArgs e){HomeAccountPicker.Focus();HomeAccountPicker.IsDropDownOpen=true;}
 void HomePurchaseClick(object sender,RoutedEventArgs e)=>Open("https://www.minecraft.net/zh-hans/store/minecraft-java-bedrock-edition-pc");
 void HomeOfficialClick(object sender,RoutedEventArgs e)=>Open("https://www.minecraft.net/zh-hans");
 void AccountMenu(object sender,params (string Label,Action Action)[] actions)
 {
  if(sender is not Button button)return;var menu=new ContextMenu{Background=Brush("#202B3C"),Foreground=Brush("#EEF2F8"),BorderBrush=Brush("#46516A"),PlacementTarget=button,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom};
  foreach(var entry in actions){var item=new MenuItem{Header=entry.Label,Padding=new(12,9,12,9)};item.Click+=(_,_)=>{try{entry.Action();}catch(Exception ex){Error(ex);}};menu.Items.Add(item);}menu.IsOpen=true;
 }
 void HomeSkinMenuClick(object sender,RoutedEventArgs e)=>AccountMenu(sender,("修改皮肤 ↗",()=>Open("https://www.minecraft.net/zh-hans/msaprofile/mygames/editskin")),("刷新皮肤",()=>_ = UpdateHomeAvatar(true)),("保存皮肤文件",()=>_ = SaveAccountSkin()),("管理已有披风 ↗",()=>Open("https://www.minecraft.net/zh-hans/msaprofile/mygames/editskin")));
 void HomeProfileMenuClick(object sender,RoutedEventArgs e)=>AccountMenu(sender,("修改密码 ↗",()=>Open("https://account.microsoft.com/security")),("修改玩家名 ↗",()=>Open("https://www.minecraft.net/zh-hans/msaprofile")));
 async Task SaveAccountSkin()
 {
  try
  {
   var account=Accounts.Load();if(account==null)return;var dialog=new SaveFileDialog{Title="保存正版皮肤",Filter="PNG 皮肤|*.png",FileName=account.Name+".png"};if(dialog.ShowDialog(this)!=true)return;
   var path=dialog.FileName;using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(45));account=await Accounts.Valid(settings.ClientId,timeout.Token);account=await Accounts.UpdateSkin(account,timeout.Token);
   if(account.SkinUrl=="")throw new IOException("此账号没有自定义皮肤，可前往官网设置。");var source=await Avatars.SkinFile(account,timeout.Token);File.Copy(source,path,true);Status("皮肤已保存："+path);
  }
  catch(OperationCanceledException){Status("皮肤读取超时，请重试");}catch(Exception ex){Error(ex);}
 }
 void HomeLogoutClick(object sender,RoutedEventArgs e){avatarCancel?.Cancel();Accounts.Forget();avatarKey="";RefreshHomeAccount();Status("已退出正版账户，本地登录凭据已清除");}
}
