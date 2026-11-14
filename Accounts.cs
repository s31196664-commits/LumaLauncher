using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace LumaLauncher;
public record Account(string Name,string Uuid,string AccessToken,string RefreshToken,DateTime Expires,string Xuid,string SkinUrl="",string ClientId="");
public class Accounts
{
 const string Endpoint="https://login.microsoftonline.com/consumers/oauth2/v2.0/";
 const string Scope="XboxLive.signin offline_access";
 static readonly AccountStore Store=new(Path.Combine(Settings.Data,"accounts.bin"),Path.Combine(Settings.Data,"account.bin"));
 public static Account? Load(){try{return Store.Current();}catch{return null;}}
 public static IReadOnlyList<Account> List(){try{return Store.List();}catch{return [];}}
 public static bool Switch(string uuid)=>Store.Select(uuid);
 public static void Save(Account a)=>Store.Put(a);
 public static void Forget()=>Store.RemoveCurrent();
 static async Task<JsonNode> Post(string url,object body,CancellationToken ct)
 {
  using var content=new StringContent(JsonSerializer.Serialize(body),Encoding.UTF8,"application/json"); using var res=await Network.Http.PostAsync(url,content,ct); var n=JsonNode.Parse(await res.Content.ReadAsStringAsync(ct)); if(!res.IsSuccessStatusCode)throw new IOException("账户服务拒绝请求（"+(int)res.StatusCode+"）。请确认应用获准访问 Minecraft，以及此账户拥有 Java 版。"); return n!;
 }
 static async Task<Account> Exchange(JsonNode token,string clientId,CancellationToken ct,bool activate=true,string expectedUuid="")
 {
  var xbox=await Post("https://user.auth.xboxlive.com/user/authenticate",new{Properties=new{AuthMethod="RPS",SiteName="user.auth.xboxlive.com",RpsTicket="d="+token.S("access_token")},RelyingParty="http://auth.xboxlive.com",TokenType="JWT"},ct);
  var xsts=await Post("https://xsts.auth.xboxlive.com/xsts/authorize",new{Properties=new{SandboxId="RETAIL",UserTokens=new[]{xbox.S("Token")}},RelyingParty="rp://api.minecraftservices.com/",TokenType="JWT"},ct);
  var claim=xsts["DisplayClaims"]?["xui"]?[0]; var mc=await Post("https://api.minecraftservices.com/authentication/login_with_xbox",new{identityToken="XBL3.0 x="+claim.S("uhs")+";"+xsts.S("Token")},ct);
  using var request=new HttpRequestMessage(HttpMethod.Get,"https://api.minecraftservices.com/minecraft/profile"); request.Headers.Authorization=new("Bearer",mc.S("access_token")); using var response=await Network.Http.SendAsync(request,ct);
  if(!response.IsSuccessStatusCode)throw new IOException("无法读取 Minecraft 档案。请确认账户拥有 Java 版，并已创建游戏名称。");
  var profile=JsonNode.Parse(await response.Content.ReadAsStringAsync(ct))!; var a=new Account(profile.S("name"),profile.S("id"),mc.S("access_token"),token.S("refresh_token"),DateTime.UtcNow.AddSeconds(mc.I("expires_in",3600)-120),claim.S("xid"),ProfileSkin(profile),clientId);ct.ThrowIfCancellationRequested();if(expectedUuid!=""&&a.Uuid!=expectedUuid)throw new IOException("账户刷新返回了不同的玩家档案，请重新登录。");Store.Put(a,activate);return a;
 }
 public static string ProfileSkin(JsonNode profile)=>profile.A("skins").FirstOrDefault(x=>x.S("state")=="ACTIVE")?.S("url")??"";
 public static async Task<Account> UpdateSkin(Account a,CancellationToken ct)
 {
  using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);timeout.CancelAfter(TimeSpan.FromSeconds(18));
  using var req=new HttpRequestMessage(HttpMethod.Get,"https://api.minecraftservices.com/minecraft/profile");req.Headers.Authorization=new("Bearer",a.AccessToken);
  using var res=await Network.Http.SendAsync(req,timeout.Token);if(!res.IsSuccessStatusCode)throw new IOException("无法读取正版账户头像，请重新登录后重试");
  var profile=JsonNode.Parse(await res.Content.ReadAsStringAsync(timeout.Token))!;var updated=a with{Name=profile.S("name",a.Name),SkinUrl=ProfileSkin(profile)};
  // Do not restore credentials if the user logged out while the request was in flight.
  ct.ThrowIfCancellationRequested();Store.UpdateProfile(updated);return updated;
 }
 public static async Task<Account> Login(string clientId,Action<string,string> showCode,CancellationToken ct)
 {
  if(!Guid.TryParse(clientId,out _))throw new IOException("请先在设置中填写你自己的 Microsoft 应用 Client ID（支持个人账户、公共客户端和 Minecraft API 访问）。");
  using var r=await Network.Http.PostAsync(Endpoint+"devicecode",new FormUrlEncodedContent(new Dictionary<string,string>{{"client_id",clientId},{"scope",Scope}}),ct); if(!r.IsSuccessStatusCode)throw new IOException("Microsoft 未接受此 Client ID，请检查应用注册及公共客户端设置。");
  var device=JsonNode.Parse(await r.Content.ReadAsStringAsync(ct))!; showCode(device.S("user_code"),device.S("verification_uri")); var end=DateTime.UtcNow.AddSeconds(device.I("expires_in",900)); int interval=Math.Max(5,device.I("interval",5));
  while(DateTime.UtcNow<end)
  {
   await Task.Delay(interval*1000,ct); using var res=await Network.Http.PostAsync(Endpoint+"token",new FormUrlEncodedContent(new Dictionary<string,string>{{"grant_type","urn:ietf:params:oauth:grant-type:device_code"},{"client_id",clientId},{"device_code",device.S("device_code")}}),ct); var token=JsonNode.Parse(await res.Content.ReadAsStringAsync(ct))!;
   if(res.IsSuccessStatusCode)return await Exchange(token,clientId,ct); if(token.S("error")=="authorization_pending")continue; if(token.S("error")=="slow_down"){interval+=5;continue;} throw new IOException("Microsoft 登录未完成："+token.S("error"));
  }throw new IOException("登录验证码已过期，请重试。");
 }
 public static async Task<Account> Valid(string clientId,CancellationToken ct)
 {
  var a=Load()??throw new IOException("请先登录 Microsoft 账户"); if(a.Expires>DateTime.UtcNow)return a;clientId=a.ClientId!=""?a.ClientId:clientId;
  using var res=await Network.Http.PostAsync(Endpoint+"token",new FormUrlEncodedContent(new Dictionary<string,string>{{"grant_type","refresh_token"},{"client_id",clientId},{"refresh_token",a.RefreshToken},{"scope",Scope}}),ct); if(!res.IsSuccessStatusCode)throw new IOException("登录已失效，请重新登录 Microsoft 账户");var token=JsonNode.Parse(await res.Content.ReadAsStringAsync(ct))!;if(token.S("refresh_token")=="")token["refresh_token"]=a.RefreshToken;return await Exchange(token,clientId,ct,false,a.Uuid);
 }
}
