# 微光 · Luma Launcher

Windows 平台的 Minecraft 启动器，使用 C# 和 WPF 编写，由 KK 制作。当前版本为 3.3.0。

界面布局参考 PCL2，代码独立实现，不是 PCL2 的分支或官方版本。

## 使用

从 [Releases](https://github.com/s31196664-commits/LumaLauncher/releases) 下载启动器，放到一个可写的独立文件夹中运行。支持 Windows 10 / 11 x64。

启动器会在旁边创建两个目录：

| 目录 | 内容 |
| --- | --- |
| `WG` | 设置、账号、Java、缓存、日志和更新备份 |
| `.minecraft` | Java 版游戏、存档、模组和资源 |

可以添加已有游戏目录。删除自定义目录后，列表会同步清理；原生便携目录 `.minecraft` 删除后会在下次启动时重新创建。

## 功能

- 下载 Mojang 官方 Java 版游戏，选择 Forge、NeoForge、Fabric 或 Quilt
- 自动查找 Java；缺少匹配版本时下载运行环境
- 选择 Fabric 后，自动选择对应游戏版本的 Fabric API
- 从 Modrinth、CurseForge 和 GitHub 获取模组、整合包、资源包及光影
- 管理多个游戏目录和版本，安装、启停或移除本地资源
- 调整内存、游戏窗口、背景图片和透明度，检查并安装启动器更新

Microsoft 登录需要在设置中填写自己的应用 Client ID，且应用需要具备相应的 Minecraft API 访问权限。CurseForge 下载源需要 API Key。离线档案的默认皮肤由游戏按 UUID 分配。

基岩版入口用于检测、启动设备上已有的 Minecraft for Windows，并打开官方安装入口；仓库不包含基岩客户端。

## 编译

在 Windows 上安装 .NET 8 SDK，进入仓库目录执行：

```powershell
dotnet build LumaLauncher.csproj -c Release
dotnet publish LumaLauncher.csproj -c Release -o artifacts
```

`artifacts/LumaLauncher.exe` 是自包含单文件程序。项目固定使用 Windows Desktop Runtime 8.0.32，发布时会下载所需依赖。

运行内置自检：

```powershell
.\artifacts\LumaLauncher.exe --self-test
```

报告保存在程序旁的 `WG/logs/selftest-report.txt`。部分检查需要联网。

`ReleaseHistory.json` 保存版本记录，`GenerateHistory.ps1` 生成 HTML 和 TXT 更新日志。更新包需要签名，发布私钥不在仓库中；维护自己的更新源时，需要自行配置签名密钥和客户端公钥。

## 反馈

在 [Issues](https://github.com/s31196664-commits/LumaLauncher/issues) 中说明操作步骤、游戏版本、加载器版本和报错。附日志前请删去账号令牌等个人信息，不要上传 `WG/data`。

## 许可

代码采用 [MIT License](LICENSE)。Minecraft 纹理、角色皮肤、图标及第三方加载器标识不属于 MIT 授权范围，来源见 [第三方说明](THIRD-PARTY-NOTICES.md)。
