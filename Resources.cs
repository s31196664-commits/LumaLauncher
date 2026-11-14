using System.IO;
using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace LumaLauncher;
public partial class Resources
{
 readonly Network net=new(); readonly Minecraft mc=new();
 readonly System.Collections.Concurrent.ConcurrentDictionary<string,(DateTime time,ResourcePage page)> searchCache=new();
 public static string FilterValue(string value)=>value.Trim() is "" or "全部"?"":value.Trim();
 public async Task<List<ProjectHit>> Search(string query,string type,string source,string key,string game,string loader,int offset,CancellationToken ct)
  =>(await FetchSource(query,type,source,key,FilterValue(game),FilterValue(loader).ToLowerInvariant(),offset,20,ct)).Hits;
 public async Task<ResourcePage> SearchPage(string query,string type,string source,string key,string game,string loader,int page,int size,CancellationToken ct,string category="")
 {
  game=FilterValue(game);loader=FilterValue(loader).ToLowerInvariant();page=Math.Max(0,page);size=Math.Clamp(size,1,20);
  if(source!="全部")return await FetchSource(query,type,source,key,game,loader,page*size,size,ct,category);
  var sources=new List<string>{"Modrinth"};if(!string.IsNullOrWhiteSpace(key))sources.Add("CurseForge");var warnings=new List<string>();
  if(sources.Count==1)warnings.Add("CurseForge 未配置 Key，全部来源当前使用 Modrinth");
  var pages=await Task.WhenAll(sources.Select(async src=>
  {
   try{var hits=new List<ProjectHit>();int total=0;string notice="";for(int offset=0;offset<(page+1)*size;offset+=20){var response=await FetchSource(query,type,src,key,game,loader,offset,20,ct,category);total=response.Total;notice=response.Notice;hits.AddRange(response.Hits);if(response.Hits.Count<20)break;}return new ResourcePage(hits,total,notice);}
   catch(Exception ex)when(ex is not OperationCanceledException){return new ResourcePage([],0,src+" 暂不可用");}
  }));
  ct.ThrowIfCancellationRequested();warnings.AddRange(pages.Where(p=>p.Notice!="").Select(p=>p.Notice));
  if(pages.All(p=>p.Hits.Count==0)&&pages.Any(p=>p.Notice!=""))throw new IOException(string.Join(" · ",warnings));
  return new(pages.SelectMany(p=>p.Hits).OrderByDescending(p=>p.Downloads).ThenBy(p=>p.Source).ThenBy(p=>p.Id).Skip(page*size).Take(size).ToList(),pages.Sum(p=>p.Total),string.Join(" · ",warnings));
 }
 async Task<ResourcePage> FetchSource(string query,string type,string source,string key,string game,string loader,int offset,int limit,CancellationToken ct,string category="")
 {
  if(type=="mod"&&source!="GitHub Releases")query=ResourceChinese.SearchQuery(query);
  var cacheKey=string.Join('|',query,type,source,game,loader,category,offset,limit,Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(key))));
  if(searchCache.TryGetValue(cacheKey,out var cached)&&DateTime.UtcNow-cached.time<TimeSpan.FromMinutes(5))return cached.page;
  ResourcePage result;
  if(source=="GitHub Releases")
  {
   if(offset>0)return new([],1);var repo=query.Trim();if(!System.Text.RegularExpressions.Regex.IsMatch(repo,@"^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$"))throw new IOException("GitHub Releases 请填写 作者/仓库，例如 CaffeineMC/sodium。");
   var n=await net.Json("https://api.github.com/repos/"+repo,ct);result=new([new(repo,n.S("full_name"),n.S("description"),n["owner"]!.S("login"),type,n.S("html_url"),source,n.I("stargazers_count"),n["owner"]!.S("avatar_url"))],1,"GitHub 不提供版本 / 加载器筛选与依赖解析");
  }
  else if(source=="CurseForge")
  {
   if(string.IsNullOrWhiteSpace(key))throw new IOException("CurseForge 需要在设置中填写 API Key。");
   var cls=type switch{"mod"=>6,"modpack"=>4471,"shader"=>6552,_=>12};var url=$"https://api.curseforge.com/v1/mods/search?gameId=432&classId={cls}&pageSize={limit}&index={offset}&sortField=6&sortOrder=desc&searchFilter="+Uri.EscapeDataString(query);
   if(game!="")url+="&gameVersion="+Uri.EscapeDataString(game);int loaderId=loader switch{"forge"=>1,"fabric"=>4,"quilt"=>5,"neoforge"=>6,_=>0};if(loader!=""&&loaderId==0)return new([],0,"该来源不提供所选加载器的筛选");if(loaderId>0)url+="&modLoaderType="+loaderId;
   if(category!=""){var categoryId=await CurseCategory(type,category,key,ct);if(categoryId=="")return new([],0,"CurseForge 没有所选类型的对应分类，未混入未筛选结果");url+="&categoryId="+categoryId;}
   var n=await net.Json(url,ct,key);result=new(n.A("data").Select(p=>new ProjectHit(p.S("id"),p.S("name"),p.S("summary"),string.Join(", ",p.A("authors").Select(x=>x.S("name"))),type,p["links"]?.S("websiteUrl")??"https://www.curseforge.com/minecraft",source,long.TryParse(p.S("downloadCount"),out var d)?d:0,p["logo"]?.S("thumbnailUrl",p["logo"].S("url"))??"",string.Join(" / ",p.A("latestFilesIndexes").Select(x=>x.S("gameVersion")).Distinct().Take(3)),loader)).ToList(),n["pagination"]?.I("totalCount")??0);
  }
  else
  {
   var facets=new List<string[]>{new[]{"project_type:"+type}};if(game!="")facets.Add(["versions:"+game]);if(loader!="")facets.Add(["categories:"+loader]);
   if(category!="")facets.Add(["categories:"+category]);
   var n=await net.Json("https://api.modrinth.com/v2/search?limit="+limit+"&offset="+offset+"&index=downloads&query="+Uri.EscapeDataString(query)+"&facets="+Uri.EscapeDataString(JsonSerializer.Serialize(facets)),ct);
   result=new(n.A("hits").Select(p=>new ProjectHit(p.S("project_id"),p.S("title"),p.S("description"),p.S("author"),type,"https://modrinth.com/"+type+"/"+p.S("slug"),"Modrinth",long.TryParse(p.S("downloads"),out var d)?d:0,p.S("icon_url"),string.Join(" / ",p.A("versions").Select(x=>x.ToString()).Where(x=>System.Text.RegularExpressions.Regex.IsMatch(x,@"^(1\.\d+(\.\d+)?|2\d\.\d+(\.\d+)?)$")).TakeLast(3)),string.Join(" / ",p.A("categories").Select(x=>x.ToString()).Intersect(new[]{"fabric","forge","neoforge","quilt","iris","optifine"})))).ToList(),n.I("total_hits"));
  }
  ct.ThrowIfCancellationRequested();if(searchCache.Count>256)searchCache.Clear();searchCache[cacheKey]=(DateTime.UtcNow,result);return result;
 }
 public async Task<List<ResourceFile>> Files(ProjectHit p,string game,string loader,string key,CancellationToken ct)
 {
  if(p.Source=="GitHub Releases")
  {
   var releases=await net.Json("https://api.github.com/repos/"+p.Id+"/releases?per_page=30",ct);
   return releases.AsArray().Where(r=>r!=null&&r.S("draft")!="true").SelectMany(r=>r!.A("assets").Where(a=>p.Type.StartsWith("bedrock-")?BedrockCatalog.AllowedFile(a.S("name")):p.Type=="mod"?a.S("name").EndsWith(".jar",StringComparison.OrdinalIgnoreCase):p.Type=="modpack"?a.S("name").EndsWith(".mrpack",StringComparison.OrdinalIgnoreCase)||a.S("name").EndsWith(".zip",StringComparison.OrdinalIgnoreCase):a.S("name").EndsWith(".zip",StringComparison.OrdinalIgnoreCase)).Select(a=>new ResourceFile(a.S("id"),a.S("name"),a.S("browser_download_url"),a.S("digest").StartsWith("sha256:")?a.S("digest")[7..]:"",long.TryParse(a.S("size"),out var l)?l:0,r.S("tag_name")+" · "+a.S("name"),a,"SHA256"))).ToList();
  }
  if(p.Source=="CurseForge")
  {
   var url="https://api.curseforge.com/v1/mods/"+p.Id+"/files?pageSize=50"; if(game!="")url+="&gameVersion="+Uri.EscapeDataString(game); if(p.Type=="mod"&&loader!=""&&loader!="vanilla")url+="&modLoaderType="+(loader switch{"forge"=>1,"fabric"=>4,"quilt"=>5,"neoforge"=>6,_=>0});
   var data=await net.Json(url,ct,key); return data.A("data").Where(x=>x.S("isAvailable")!="false").Select(x=>new ResourceFile(x.S("id"),x.S("fileName"),x.S("downloadUrl"),x.A("hashes").FirstOrDefault(h=>h.I("algo")==1)?.S("value")??"",long.TryParse(x.S("fileLength"),out var l)?l:0,x.S("displayName")+" · "+string.Join(" / ",x.A("gameVersions").Take(5).Select(z=>z.ToString())),x)).ToList();
  }
  var mr="https://api.modrinth.com/v2/project/"+Uri.EscapeDataString(p.Id)+"/version"; var queries=new List<string>(); if(game!="")queries.Add("game_versions="+Uri.EscapeDataString(JsonSerializer.Serialize(new[]{game}))); if(p.Type=="mod"&&loader!=""&&loader!="vanilla")queries.Add("loaders="+Uri.EscapeDataString(JsonSerializer.Serialize(new[]{loader}))); if(queries.Count>0)mr+="?"+string.Join('&',queries);
  var n=await net.Json(mr,ct); return n.AsArray().Where(x=>x!=null).SelectMany(x=>x!.A("files").Where(f=>f.S("primary")=="true"||x.A("files").Count()==1).Take(1).Select(f=>new ResourceFile(x.S("id"),f.S("filename"),f.S("url"),f["hashes"]?.S("sha1")??"",long.TryParse(f.S("size"),out var l)?l:0,x.S("name")+" · "+string.Join(" / ",x.A("game_versions").Take(5).Select(z=>z.ToString())),x))).ToList();
 }
 public async Task Download(ProjectHit p,ResourceFile f,LocalVersion? target,Settings settings,Transfer t)
 {
  if(p.Type=="modpack") { var path=Network.SafePath(Settings.Downloads,f.Name); var url=f.Url; if(url=="")throw new IOException("作者未开放第三方下载，请打开项目页面下载。"); await net.Download(url,path,f.Sha1,f.Size,t.Cancellation.Token,(a,b)=>{t.Percent=b>0?100.0*a/b:0;t.Detail=$"{a/1048576.0:F1} / {b/1048576.0:F1} MB";},f.HashAlgorithm); t.Detail=f.Name.EndsWith(".mrpack",StringComparison.OrdinalIgnoreCase)?"已保存整合包，可使用“导入 .mrpack”安装":"已保存 ZIP 整合包，可由其他整合包工具安装"; return; }
  if(target==null)throw new IOException("请先在首页选择要安装资源的版本");
  if(!ResourceDetails.Matches(f,p,target))throw new IOException("此文件不匹配当前游戏版本或加载器，请使用“下载文件”选择保存位置。");
  var folder=p.Type switch{"mod"=>"mods","shader"=>"shaderpacks",_=>"resourcepacks"}; var dest=Network.SafePath(Path.Combine(target.GameDir,folder),f.Name);
  if(p.Type=="mod"&&target.Loader=="vanilla")throw new IOException("当前是原版游戏。请先安装 Fabric，或选择已有的模组版本。");
  var files=new List<(ResourceFile file,string path)>();
  if(p.Source=="Modrinth"&&p.Type=="mod")await Dependencies(f,target,files,new HashSet<string>(),t.Cancellation.Token);
  if(p.Source=="CurseForge"&&p.Type=="mod")await CurseDependencies(f,target,settings.CurseForgeKey,files,new HashSet<string>(),t.Cancellation.Token);
  files.Add((f,dest)); int done=0;
  foreach(var job in files.DistinctBy(x=>x.path)) { if(job.file.Url=="")throw new IOException("作者未开放第三方下载："+job.file.Name+"。请在项目页面下载。"); t.Cancellation.Token.ThrowIfCancellationRequested(); await net.Download(job.file.Url,job.path,job.file.Sha1,job.file.Size,t.Cancellation.Token,(a,b)=>t.Detail=job.file.Name+" · "+(a/1048576.0).ToString("F1")+" MB",job.file.HashAlgorithm); t.Percent=100.0*++done/files.Count; } t.Detail="安装到 "+Path.Combine(target.GameDir,folder);
 }
 public async Task SaveFile(ResourceFile file,string destination,Transfer transfer)
 {
  if(file.Url=="")throw new IOException("作者未开放第三方下载，请打开项目主页下载。");
  await net.Download(file.Url,Path.GetFullPath(destination),file.Sha1,file.Size,transfer.Cancellation.Token,(a,b)=>{transfer.Percent=b>0?100.0*a/b:0;transfer.Detail=$"{a/1048576.0:F1} / {b/1048576.0:F1} MB";},file.HashAlgorithm);
  transfer.Detail="已保存："+Path.GetFullPath(destination);
 }
 async Task Dependencies(ResourceFile f,LocalVersion target,List<(ResourceFile file,string path)> result,HashSet<string> seen,CancellationToken ct)
 {
  if(!seen.Add(f.Id))return; if(seen.Count>100)throw new IOException("依赖数量超过限制");
  foreach(var dep in f.Metadata.A("dependencies").Where(x=>x.S("dependency_type")=="required"))
  {
   ResourceFile? file=null;
   if(dep.S("version_id")!="") { var n=await net.Json("https://api.modrinth.com/v2/version/"+Uri.EscapeDataString(dep.S("version_id")),ct); var d=n.A("files").OrderByDescending(x=>x.S("primary")=="true").First(); file=new(n.S("id"),d.S("filename"),d.S("url"),d["hashes"]!.S("sha1"),d.I("size"),n.S("name"),n); }
   else if(dep.S("project_id")!="")file=(await Files(new(dep.S("project_id"),"","","","mod","","Modrinth",0),target.Minecraft,target.Loader,"",ct)).FirstOrDefault();
   if(file==null)throw new IOException("无法解析必需依赖，请查看项目依赖说明："+dep.ToJsonString());
   await Dependencies(file,target,result,seen,ct); result.Add((file,Network.SafePath(Path.Combine(target.GameDir,"mods"),file.Name)));
  }
 }
 async Task CurseDependencies(ResourceFile f,LocalVersion target,string key,List<(ResourceFile file,string path)> result,HashSet<string> seen,CancellationToken ct)
 {
  if(!seen.Add(f.Id))return; if(seen.Count>100)throw new IOException("依赖数量超过限制");
  foreach(var dep in f.Metadata.A("dependencies").Where(x=>x.I("relationType")==3))
  {
   var child=(await Files(new(dep.S("modId"),"","","","mod","","CurseForge",0),target.Minecraft,target.Loader,key,ct)).FirstOrDefault()??throw new IOException("没有找到匹配当前版本的 CurseForge 必需依赖");
   await CurseDependencies(child,target,key,result,seen,ct); result.Add((child,Network.SafePath(Path.Combine(target.GameDir,"mods"),child.Name)));
  }
 }
 public async Task<string> ImportPack(string path,Settings settings,Transfer t)
 {
  using var zip=ZipFile.OpenRead(path); var index=zip.GetEntry("modrinth.index.json")??throw new IOException("不是有效的 .mrpack 整合包"); using var stream=index.Open(); var n=await JsonNode.ParseAsync(stream,cancellationToken:t.Cancellation.Token)??throw new IOException("整合包索引为空");
  if(n.S("game")!="minecraft"||n.I("formatVersion")!=1)throw new IOException("不支持此整合包格式");
  var deps=n["dependencies"]??throw new IOException("缺少整合包依赖"); if(deps.S("forge")!=""||deps.S("neoforge")!="")throw new IOException("此版自动导入支持原版、Fabric、Quilt 整合包。Forge / NeoForge 整合包可由其他工具安装后添加目录。");
  var mcver=deps.S("minecraft"); var manifest=await mc.Manifest(t.Cancellation.Token); var entry=manifest.A("versions").FirstOrDefault(x=>x.S("id")==mcver)??throw new IOException("官方版本不存在："+mcver);
  await mc.Install(settings.Root,entry,t); string baseId=mcver; if(deps.S("fabric-loader")!="")baseId=await mc.Fabric(settings.Root,mcver,t,deps.S("fabric-loader")); if(deps.S("quilt-loader")!="")baseId=await mc.Fabric(settings.Root,mcver,t,deps.S("quilt-loader"),"quilt");
  var safeName=string.Concat(n.S("name","Modpack").Select(c=>Path.GetInvalidFileNameChars().Contains(c)?'_':c)); safeName=safeName[..Math.Min(60,safeName.Length)]; var id=safeName+"-"+Guid.NewGuid().ToString("N")[..6]; var dir=Network.SafePath(Path.Combine(settings.Root,"versions"),id); Directory.CreateDirectory(dir); await File.WriteAllTextAsync(Path.Combine(dir,".installing"),"pending",t.Cancellation.Token);
  var profile=new JsonObject{["id"]=id,["inheritsFrom"]=baseId,["type"]="release"}; await File.WriteAllTextAsync(Path.Combine(dir,id+".json"),profile.ToJsonString(J.Pretty),t.Cancellation.Token);
  var files=n.A("files").Where(x=>x["env"]?.S("client")!="unsupported").ToList(); int done=0;
  foreach(var f in files)
  {
   var dest=Network.SafePath(dir,f.S("path")); if(f.S("path").EndsWith(".json",StringComparison.OrdinalIgnoreCase)&&Path.GetDirectoryName(dest)==dir)throw new IOException("整合包不可覆盖启动描述");
   Exception? last=null; bool ok=false; var urls=f.A("downloads").ToList(); if(urls.Count==0)throw new IOException("整合包文件缺少下载地址："+f.S("path")); var hash=f["hashes"]?.S("sha512")??""; var algorithm="SHA512"; if(hash==""){hash=f["hashes"]?.S("sha1")??"";algorithm="SHA1";} if(hash=="")throw new IOException("整合包文件缺少校验值");
   foreach(var url in urls)try { await net.Download(url.ToString(),dest,hash,f.I("fileSize"),t.Cancellation.Token,algorithm:algorithm); ok=true;break; }catch(Exception ex)when(ex is not OperationCanceledException){last=ex;}
   if(!ok)throw new IOException("整合包文件下载失败："+f.S("path"),last); t.Detail="整合包 · "+f.S("path"); t.Percent=100.0*++done/files.Count;
  }
  long unpacked=0; foreach(var e in zip.Entries)
  {
   var prefix=e.FullName.StartsWith("overrides/",StringComparison.Ordinal)?"overrides/":e.FullName.StartsWith("client-overrides/",StringComparison.Ordinal)?"client-overrides/":""; if(prefix==""||e.FullName.EndsWith('/'))continue;
   if((unpacked+=e.Length)>4L*1024*1024*1024)throw new IOException("整合包覆盖文件过大"); var dest=Network.SafePath(dir,e.FullName[prefix.Length..]); if(Path.GetDirectoryName(dest)==dir&&Path.GetExtension(dest)==".json")throw new IOException("整合包不可覆盖启动描述"); Directory.CreateDirectory(Path.GetDirectoryName(dest)!); e.ExtractToFile(dest,true);
  }
  File.Delete(Path.Combine(dir,".installing")); return id;
 }
}
