# 微光（Luma Launcher）

微光是 KK 制作的 Windows Minecraft 启动器，使用 C# 和 WPF。此仓库保存微光 3.3.0 的代码与原版下载。后续界面改版以 **KCL** 的名字在新仓库发布。

| 需要什么 | 下载 |
| --- | --- |
| 微光 3.3.0 原版 | [微光 v3.3.0 发布页](https://github.com/s31196664-commits/LumaLauncher/releases/tag/v3.3.0) |
| 微光 3.3.0 源码 | [源码 ZIP](https://github.com/s31196664-commits/LumaLauncher/archive/refs/tags/v3.3.0.zip) |
| 新版 KCL 启动器 | [KCL 便携版](https://github.com/s31196664-commits/KCL/releases/latest/download/KCL.zip) |
| 新版 KCL 源码与说明 | [源码 ZIP](https://github.com/s31196664-commits/KCL/releases/latest/download/KCL-source.zip) · [KCL 仓库](https://github.com/s31196664-commits/KCL) |

## 开始使用微光

1. 在发行页下载微光 3.3.0，把 EXE 解压到可写的独立目录。支持 Windows 10 / 11 x64，程序自带 .NET 运行时。
2. 第一次启动会在程序旁创建 WG 和 .minecraft。WG 保存设置、账号、Java、下载、日志和更新；.minecraft 保存 Java 游戏版本、存档与资源。
3. 下载新游戏：打开「下载资源 → 原版游戏」，选择 Minecraft 版本和加载器。已有游戏：在首页添加已有文件夹，再选择所需版本。
4. 首页选择「离线」或「正版」，填写玩家名称或完成浏览器登录，然后点击「启动游戏」。

## 功能说明

- **Java 游戏安装。** 从 Mojang 的版本源下载 Minecraft，支持正式版、快照等版本。可配置 Forge、NeoForge、Fabric、Quilt；可用的附加项取决于 Minecraft 版本与加载器。选择 Fabric 时可匹配对应的 Fabric API。
- **运行环境。** 启动器可以查找本机 Java，也可以准备所需版本；可调整内存、窗口模式与游戏进程优先级。
- **多个游戏目录。** 首页切换游戏目录和实例，也可编辑显示名、收藏或管理实例资源。添加的外部目录仍保留在原位置，不会自动搬进启动器。
- **模组与资源。** 从 Modrinth、CurseForge 和 GitHub 获取模组、整合包、资源包和光影。支持导入本地整合包、安装到指定实例，以及启用、停用或移除资源。
- **账号。** 可使用离线名称，或登录具备 Minecraft Java 权限的 Microsoft 账号。正版登录需要在设置中填写自己的应用 Client ID，并具备相应的 Minecraft API 权限。CurseForge 需要 API Key，GitHub Token 可选。Windows 加密的账号和密钥换电脑后可能要重新设置。
- **基岩入口。** 切换基岩模式后，可检测并打开已安装的 Minecraft for Windows 或 Preview，也能打开官方安装页、导入基岩资源。基岩客户端和登录由 Windows 与游戏管理，发行包不包含客户端。
- **个性化。** 可以设置背景、透明度和动效，也能查看下载任务和签名更新记录。

## 备份、目录管理与迁移

需要搬家时，先退出微光，再一起复制 EXE、WG 和 .minecraft。外部游戏目录与 Windows 基岩版数据要另外处理。可用「设置 → 打开启动器目录」或「查看日志」找到文件。

3.3.0 会清理已删除的自定义游戏目录记录；断开的网络目录会保留。原生便携 .minecraft 被移除后，启动器会在下次启动创建空目录。删除实例或游戏文件夹前先备份存档，重建目录不会恢复旧文件。

升级到 KCL 时，退出微光，再把 KCL.exe 放到原目录。仅有 WG 时，新版会将它迁移成 KCL，.minecraft 无需搬动。如果希望微光和 KCL 各自保留一套设置，请分别解压到不同位置。旧版内置更新地址改名后，请从本页链接手动下载 KCL。

## 源码构建和自检

在 Windows 安装 .NET 8 SDK 后：

```powershell
dotnet restore LumaLauncher.csproj
dotnet publish LumaLauncher.csproj -c Release -o artifacts
./artifacts/LumaLauncher.exe --self-test
```

生成的 LumaLauncher.exe 是 Windows x64 自包含单文件。在线源、下载完整性和本地功能自检会把报告写入 WG/logs/selftest-report.txt。单独维护更新源时，需要配置匹配的签名密钥和内嵌公钥；私钥不在仓库中。

## 反馈与许可

提交 [Issue](https://github.com/s31196664-commits/LumaLauncher/issues) 时，请注明启动器版本、Minecraft 版本、加载器、操作步骤和报错；日志中涉及个人路径、账号或凭据的内容先删去。

微光代码采用 [MIT 许可证](LICENSE)。布局参考 [PCL2](https://github.com/Meloong-Git/PCL)，代码独立实现。Minecraft 纹理和第三方资源的来源与授权见 [第三方说明](THIRD-PARTY-NOTICES.md)。
