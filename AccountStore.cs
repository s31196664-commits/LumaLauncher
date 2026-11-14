using System.IO;
using System.Security.Cryptography;
using System.Text.Json;

namespace LumaLauncher;
// The vault is encrypted for the current Windows user. Refreshing an old session
// may update that account, but must never switch accounts or undo a logout.
public sealed class AccountStore(string path,string? legacyPath=null)
{
 readonly object gate=new();
 public record Vault(string Active,List<Account> Items);
 Vault Read()
 {
  if(File.Exists(path))return JsonSerializer.Deserialize<Vault>(ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser))??throw new IOException("账户文件无法读取，请保留 data 目录后重试。");
  if(legacyPath!=null&&File.Exists(legacyPath))
  {
   var old=JsonSerializer.Deserialize<Account>(ProtectedData.Unprotect(File.ReadAllBytes(legacyPath),null,DataProtectionScope.CurrentUser));
   if(old!=null){var migrated=new Vault(old.Uuid,[old]);Write(migrated);File.Delete(legacyPath);return migrated;}
  }
  return new("",[]);
 }
 void Write(Vault value)
 {
  Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);var temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{File.WriteAllBytes(temporary,ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(value),null,DataProtectionScope.CurrentUser));File.Move(temporary,path,true);}finally{if(File.Exists(temporary))File.Delete(temporary);}
 }
 public IReadOnlyList<Account> List(){lock(gate)return Read().Items.ToList();}
 public Account? Current(){lock(gate){var vault=Read();return vault.Items.FirstOrDefault(x=>x.Uuid==vault.Active);}}
 public void Put(Account account,bool activate=true)
 {
  lock(gate){var vault=Read();int index=vault.Items.FindIndex(x=>x.Uuid==account.Uuid);if(!activate&&index<0)return;if(index>=0)vault.Items[index]=account;else vault.Items.Add(account);Write(vault with{Active=activate?account.Uuid:vault.Active});}
 }
 public bool Select(string uuid){lock(gate){var vault=Read();if(uuid!=""&&!vault.Items.Any(x=>x.Uuid==uuid))return false;Write(vault with{Active=uuid});return true;}}
 public void UpdateProfile(Account profile)
 {
  lock(gate){var vault=Read();int index=vault.Items.FindIndex(x=>x.Uuid==profile.Uuid);if(index<0)return;vault.Items[index]=vault.Items[index] with{Name=profile.Name,SkinUrl=profile.SkinUrl};Write(vault);}
 }
 public void RemoveCurrent(){lock(gate){var vault=Read();vault.Items.RemoveAll(x=>x.Uuid==vault.Active);Write(vault with{Active=""});}}
}
