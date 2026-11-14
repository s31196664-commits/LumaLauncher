param([Parameter(Mandatory=$true)][string]$OutputDirectory)
$ErrorActionPreference='Stop'
$history=@(Get-Content -LiteralPath (Join-Path $PSScriptRoot 'ReleaseHistory.json') -Raw -Encoding UTF8 | ConvertFrom-Json)
if($history.Count -eq 0){throw '更新历史为空'}
[IO.Directory]::CreateDirectory([IO.Path]::GetFullPath($OutputDirectory))|Out-Null
$latest=$history[0]
$text=[Collections.Generic.List[string]]::new()
$text.Add('微光启动器 历史更新日志')
$text.Add("更新至：$($latest.Version) 正式版 · $($latest.Date)")
$text.Add('最新版本在上，旧版本在下。相同版本的发布调整合并记载。')
$html=[Text.StringBuilder]::new()
[void]$html.Append('<!doctype html><html lang="zh-CN"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>微光启动器 历史更新日志</title><style>body{max-width:1000px;margin:48px auto;padding:0 24px;color:#263044;background:#f8f9fc;font:16px/1.85 system-ui,"Microsoft YaHei",sans-serif}h1{font-size:28px}h2{font-size:25px;margin:35px 0 15px;scroll-margin-top:20px}p{margin:8px 0;overflow-wrap:anywhere}.space{height:10px}hr{border:0;border-top:1px solid #ccd3df;margin:32px 0}nav{display:flex;flex-wrap:wrap;gap:12px}a{color:#22785c}html{scroll-behavior:smooth}@media(max-width:600px){body{margin:24px auto;padding:0 16px}}@media print{body{background:white;margin:0}nav{display:none}h2{break-after:avoid}}</style></head><body><h1>微光启动器 历史更新日志</h1>')
function Escape([string]$value){[Net.WebUtility]::HtmlEncode($value)}
[void]$html.Append('<p>'+ (Escape $text[1])+'</p><p>'+(Escape $text[2])+'</p><nav aria-label="版本索引">')
foreach($release in $history){[void]$html.Append('<a href="#v'+(Escape $release.Version)+'">'+(Escape $release.Version)+'</a>')}
[void]$html.Append('</nav><div class="space"></div>')
for($index=0;$index -lt $history.Count;$index++){
 $release=$history[$index]
 if($index -gt 0){$text.Add('');$text.Add('——');[void]$html.Append('<div class="space"></div><hr><div class="space"></div>')}
 $kind=if([Version]$release.Version -ge [Version]'1.0.0'){'正式版'}else{'开发预览'}
 $text.Add('');$text.Add("微光启动器 $($release.Version)版本");$text.Add("发布日期：$($release.Date)；$kind。");$text.Add('')
 [void]$html.Append('<section><h2 id="v'+(Escape $release.Version)+'">微光启动器 '+(Escape $release.Version)+'版本</h2><p>发布日期：'+(Escape $release.Date)+'；'+$kind+'。</p><div class="space"></div>')
 for($number=0;$number -lt $release.Changes.Count;$number++){
  $line="$($number+1). $($release.Changes[$number])";$text.Add($line);[void]$html.Append('<p>'+(Escape $line)+'</p>')
 }
 [void]$html.Append('</section>')
}
$note='微光支持 Java / 基岩双模式。运行文件保存在 WG，Java 游戏保存在 .minecraft；基岩客户端与数据由 Windows 管理。Java 浏览器正版登录需要有效的 Minecraft 应用 Client ID，基岩版在游戏内登录。发行文件不包含源码。'
$text.Add('');$text.Add($note);[void]$html.Append('<hr><p>'+(Escape $note)+'</p></body></html>')
$utf8=[Text.UTF8Encoding]::new($false)
[IO.File]::WriteAllText((Join-Path $OutputDirectory '历史更新日志.html'),$html.ToString(),$utf8)
[IO.File]::WriteAllText((Join-Path $OutputDirectory '历史更新日志.txt'),($text -join "`r`n")+"`r`n",$utf8)
$current=@("微光启动器 $($latest.Version) 更新日志","发布日期：$($latest.Date)",'')
for($i=0;$i -lt $latest.Changes.Count;$i++){$current+="$($i+1). $($latest.Changes[$i])"}
$current+=@('',$note)
[IO.File]::WriteAllText((Join-Path $OutputDirectory '更新日志.txt'),($current -join "`r`n")+"`r`n",$utf8)
Write-Output "已生成 HTML/TXT 历史和当前更新日志：$OutputDirectory"
