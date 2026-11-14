param(
 [Parameter(Mandatory=$true)][string]$ReleaseDirectory,
 [Parameter(Mandatory=$true)][string]$SigningKey,
 [Parameter(Mandatory=$true)][string]$Destination,
 [Parameter(Mandatory=$true)][string]$PublicDirectory,
 [string]$BackupDirectory=(Join-Path (Split-Path $PSScriptRoot -Parent) ('publication-backups\'+(Get-Date -Format 'yyyyMMdd-HHmmss')+'-'+[Guid]::NewGuid().ToString('N')))
)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$releaseRoot=(Resolve-Path -LiteralPath $ReleaseDirectory).Path
$exe=Join-Path $releaseRoot '微光启动器.exe'
$metadata=[System.Diagnostics.FileVersionInfo]::GetVersionInfo($exe)
if($metadata.ProductName -ne 'LumaLauncher'){throw '发布文件不是微光启动器'}
$version=([Version]$metadata.FileVersion).ToString(3)
$buildMatch=[regex]::Match($metadata.ProductVersion,'\+(\d{10})(?:\D|$)')
if(!$buildMatch.Success){throw '发布文件缺少构建编号'}
$build=[long]$buildMatch.Groups[1].Value
$history=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'ReleaseHistory.json') -Raw -Encoding UTF8 | ConvertFrom-Json
if($history[0].Version -ne $version){throw '更新历史首条版本与 EXE 版本不一致'}
$releaseNames=@('微光启动器.exe','微光启动器-便携版.zip','历史更新日志.html','历史更新日志.txt','更新日志.txt','使用说明.md','Microsoft登录应用申请说明.md','SHA256.txt')
$publicNames=@('微光启动器.exe','历史更新日志.html','历史更新日志.txt')
$unexpected=@(Get-ChildItem -LiteralPath $releaseRoot -Force|Where-Object {$_.PSIsContainer -or $_.Name -notin $releaseNames})
if($unexpected.Count -gt 0){throw '发布目录只能包含安装包、说明和更新日志，禁止上传源码或私钥。'}
foreach($name in ($publicNames+@('更新日志.txt'))){if(!(Test-Path -LiteralPath (Join-Path $releaseRoot $name) -PathType Leaf)){throw "缺少发布文件：$name"}}
function Full-Path([string]$path){[IO.Path]::GetFullPath($path).TrimEnd('\','/')}
function Is-Within([string]$path,[string]$root){$value=Full-Path $path;$boundary=Full-Path $root;return $value.Equals($boundary,[StringComparison]::OrdinalIgnoreCase) -or $value.StartsWith($boundary+'\',[StringComparison]::OrdinalIgnoreCase)}
$Destination=Full-Path $Destination;$PublicDirectory=Full-Path $PublicDirectory;$BackupDirectory=Full-Path $BackupDirectory
if((Is-Within $Destination $PublicDirectory) -or (Is-Within $PublicDirectory $Destination)){throw '下载展示目录与更新源目录必须分开且不能相互包含'}
foreach($root in @($Destination,$PublicDirectory)){
 if((Is-Within $root $releaseRoot) -or (Is-Within $releaseRoot $root) -or (Is-Within $BackupDirectory $root) -or (Is-Within $root $BackupDirectory)){throw '发布、备份与本地发行目录不能相互包含'}
 if(Test-Path -LiteralPath $root){
  if((Get-Item -LiteralPath $root -Force).Attributes -band [IO.FileAttributes]::ReparsePoint){throw "发布根目录不能为链接：$root"}
  if(@(Get-ChildItem -LiteralPath $root -Recurse -Force|Where-Object {$_.Attributes -band [IO.FileAttributes]::ReparsePoint}).Count -gt 0){throw "发布目录中存在链接，请先检查：$root"}
 }
}
$rsa=[System.Security.Cryptography.RSA]::Create()
try {
 $rsa.ImportFromPem([System.IO.File]::ReadAllText((Resolve-Path -LiteralPath $SigningKey).Path))
 $expected=[System.Security.Cryptography.RSA]::Create()
 try {
  $expected.ImportFromPem([System.IO.File]::ReadAllText((Join-Path $PSScriptRoot 'UpdatePublicKey.pem')))
  if($expected.ExportSubjectPublicKeyInfoPem() -ne $rsa.ExportSubjectPublicKeyInfoPem()){throw '签名私钥与启动器内嵌公钥不匹配'}
 } finally {$expected.Dispose()}
 $manifest=[ordered]@{Schema=1;Version=$version;Build=$build;ReleasedAt=[DateTimeOffset]::Now.ToString('O');Package="releases/$version/$build/微光启动器.exe";Sha256=(Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash;Size=(Get-Item -LiteralPath $exe).Length;History=@($history)}
 $payload=[System.Text.Encoding]::UTF8.GetBytes(($manifest|ConvertTo-Json -Depth 12 -Compress))
 $signature=$rsa.SignData($payload,[System.Security.Cryptography.HashAlgorithmName]::SHA256,[System.Security.Cryptography.RSASignaturePadding]::Pkcs1)
 $envelope=[ordered]@{Payload=[Convert]::ToBase64String($payload);Signature=[Convert]::ToBase64String($signature)}|ConvertTo-Json
} finally {$rsa.Dispose()}
function Copy-Verified([string]$source,[string]$target) {
 [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))|Out-Null
 $temporary=$target+'.publishing-'+[Guid]::NewGuid().ToString('N')
 try {
  Copy-Item -LiteralPath $source -Destination $temporary
  if((Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash -ne (Get-FileHash -LiteralPath $temporary -Algorithm SHA256).Hash){throw "同步校验失败：$source"}
  Move-Item -LiteralPath $temporary -Destination $target -Force
 } finally {if(Test-Path -LiteralPath $temporary){Remove-Item -LiteralPath $temporary -Force}}
}
# 旧文件只在本机留存可恢复备份，共享目录不再堆积历次发行资料。
$snapshot=[Collections.Generic.List[object]]::new()
foreach($entry in @(@{Name='update-source';Root=$Destination},@{Name='public-download';Root=$PublicDirectory})){
 if(!(Test-Path -LiteralPath $entry.Root)){continue}
 foreach($file in Get-ChildItem -LiteralPath $entry.Root -Recurse -Force -File){
  if(!(Is-Within $file.FullName $entry.Root)){throw "备份路径越界：$($file.FullName)"}
  $relative=[IO.Path]::GetRelativePath($entry.Root,$file.FullName)
  $backup=Join-Path (Join-Path $BackupDirectory $entry.Name) $relative
  Copy-Verified $file.FullName $backup
  $snapshot.Add([pscustomobject]@{Root=$entry.Root;Relative=$relative;Sha256=(Get-FileHash -LiteralPath $backup -Algorithm SHA256).Hash})
 }
 Write-Output "已校验备份：$($entry.Name)"
}
[IO.Directory]::CreateDirectory($BackupDirectory)|Out-Null
[IO.File]::WriteAllText((Join-Path $BackupDirectory 'snapshot.json'),(ConvertTo-Json -InputObject @($snapshot.ToArray()) -Depth 5),[Text.UTF8Encoding]::new($false))
[IO.Directory]::CreateDirectory($Destination)|Out-Null
[IO.Directory]::CreateDirectory($PublicDirectory)|Out-Null
$packageRelative="releases\$version\$build\微光启动器.exe"
$packageTarget=Join-Path $Destination $packageRelative
if(Test-Path -LiteralPath $packageTarget){
 if((Get-FileHash -LiteralPath $packageTarget -Algorithm SHA256).Hash -ne $manifest.Sha256){throw '同一版本与构建编号的更新包已存在且内容不同，必须使用新构建编号'}
} else {Copy-Verified $exe $packageTarget}
Copy-Verified (Join-Path $releaseRoot '更新日志.txt') (Join-Path $Destination '更新日志.txt')
foreach($name in $publicNames){Copy-Verified (Join-Path $releaseRoot $name) (Join-Path $PublicDirectory $name)}
$feed=Join-Path $Destination 'update.json'
$pending=$feed+'.publishing-'+[Guid]::NewGuid().ToString('N')
try {[System.IO.File]::WriteAllText($pending,$envelope,[System.Text.UTF8Encoding]::new($false));Move-Item -LiteralPath $pending -Destination $feed -Force}
finally {if(Test-Path -LiteralPath $pending){Remove-Item -LiteralPath $pending -Force}}
# 清单切换成功后再清理旧文件；删除前再次核对绝对路径及备份哈希。
foreach($entry in @(@{Root=$Destination;Keep=@('update.json','更新日志.txt',$packageRelative)},@{Root=$PublicDirectory;Keep=$publicNames})){
 foreach($file in Get-ChildItem -LiteralPath $entry.Root -Recurse -Force -File){
  $relative=[IO.Path]::GetRelativePath($entry.Root,$file.FullName)
  if($relative -in $entry.Keep){continue}
  if(!(Is-Within $file.FullName $entry.Root)){throw "清理路径越界：$($file.FullName)"}
  $saved=@($snapshot|Where-Object {$_.Root -eq $entry.Root -and $_.Relative -eq $relative})
  if($saved.Count -ne 1 -or (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash -ne $saved[0].Sha256){throw "文件在发布期间发生变化，已保留：$($file.FullName)"}
  Remove-Item -LiteralPath $file.FullName -Force
 }
 foreach($folder in Get-ChildItem -LiteralPath $entry.Root -Recurse -Force -Directory|Sort-Object {$_.FullName.Length} -Descending){
  if(!(Is-Within $folder.FullName $entry.Root)){throw "目录路径越界：$($folder.FullName)"}
  if(@(Get-ChildItem -LiteralPath $folder.FullName -Force).Count -eq 0){Remove-Item -LiteralPath $folder.FullName -Force}
 }
}
Write-Output "已发布微光 $version：$Destination"
Write-Output "启动器及 HTML/TXT 历史：$PublicDirectory"
Write-Output "已移除文件的本地校验备份：$BackupDirectory"
