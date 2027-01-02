# FocusLock

一款离线运行的 Windows 专注计时器。学习时如果习惯性打开 QQ、微信或其他受限应用，FocusLock 会在窗口原位显示锁定页，提醒你还剩多少专注时间，并尝试最小化该窗口。应用进程会继续运行。

[下载 Windows x64 免安装版](https://github.com/alienskr/FocusLock/releases/latest) · [使用说明](docs/guide-zh.txt) · [反馈问题](https://github.com/alienskr/FocusLock/issues)

![专注台，可选方案、时长、锁定模式和限制清单](docs/dashboard.png)

## 开始使用

1. 在 Release 的 **Assets** 中下载 `FocusLock-<版本号>-win-x64.zip`。解压后双击 `FocusLock.exe`。GitHub 自动生成的 Source code 压缩包只包含源码。
2. 点击「预览锁定动画」查看遮挡效果，或使用「15 秒试跑」熟悉计时流程。试跑不会拦截实际窗口。
3. 在「限制清单」里选择应用。预设项按文件名匹配，手动添加的应用按完整路径匹配。可以为学习、编程、阅读分别设置清单。
4. 选择时长和模式，点击「开始专注」。建议第一次先试 1 分钟。

启动时会播放 1 秒的六边形解锁动画。单击或按 Esc 可跳过。从托盘返回时不会重播。关闭 Windows 动画效果后会直接显示专注台。启动动画不会解除已有的应用限制。

需要 **Windows 10 或 11 x64**、.NET Framework 4.8 和系统自带的 SQLite。程序以普通用户权限运行，无需注册。当前下载包未做代码签名。可在 PowerShell 中计算下载文件的 SHA-256，与同名 `.sha256` 文件中的值核对。

```powershell
Get-FileHash .\FocusLock-0.1.8-win-x64.zip -Algorithm SHA256
```

### 检查更新

打开「设置 → 检查更新」，也可以右键单击托盘图标，选择「检查更新」。有新正式版时，点击「下载新版 ZIP」用默认浏览器下载。请在本轮专注结束后从托盘退出旧版，解压并启动新版。设置和记录保存在程序目录之外，升级时会保留。

程序不会自动检查更新、替换文件或重启。网络不可用时可以重试或打开 [GitHub 发布页](https://github.com/alienskr/FocusLock/releases/latest)。

## 桌面悬浮窗

在「设置 → 样式自定义」里切换「待启动」和「计时中」预览。选择一款后点「应用并显示」，即可在其他窗口上方单击启动当前专注方案。默认隐藏。

![悬浮窗的三种样式](docs/float-styles.png)

| 样式 | 使用方式 |
| --- | --- |
| A 快捷条 | 常驻显示方案名和时间，底部显示进度 |
| B 计时盘 | 在圆盘中心看倒计时，外圈显示进度 |
| C 贴边签 | 拖至屏幕左侧或右侧吸附，悬停展开详情 |

拖动可调整位置，右键隐藏。再次显示会恢复上次的样式和位置。计时中单击悬浮窗可返回专注台。也可以从托盘菜单直接切换样式，当前专注和拦截会继续运行。

## 切换到受限应用时

![以 QQ 为例的锁定页预览](docs/lock.png)

点击右上角的 **×** 只会关闭锁定页，计时与限制继续生效。点击「返回专注」或按 Esc 可回到专注台。

| 模式 | 如何临时访问或提前结束 |
| --- | --- |
| 温和 | 等待 15 秒后可放行当前窗口一次，切走再打开会重新拦截 |
| 标准 | 填写提前结束的原因，等待 60 秒后确认 |
| 严格 | 点击「紧急解锁」并输入“解锁” |

专注期间关闭主窗口会收至系统托盘。双击托盘图标可返回，右键菜单可以退出。升级之前请先从托盘退出旧版。

## 数据与限制

方案、应用路径、专注记录和提前结束原因保存在本机 `%LOCALAPPDATA%\FocusLock\FocusLock.sqlite3`。可从设置中打开数据目录。程序不读取聊天内容。专注、拦截和历史记录均可离线使用。只有手动检查更新时程序才会联系 GitHub，查询公开的正式版信息。请求包含 FocusLock 版本号，不会上传应用清单或专注记录。

FocusLock 用于帮助自己减少分心。它只处理进入前台的普通桌面窗口，检测与遮挡之间可能短暂露出内容。后台窗口、通知、任务栏缩略图和其他显示器上的内容仍可能可见。高权限窗口和特殊弹窗可能无法拦截。请勿依赖它保护隐私或管控设备访问。

## 从源码构建

桌面版使用 C#、WPF 和 Win32 前台窗口事件，通过 `winsqlite3.dll` 存储记录。界面、字体和图形资源均嵌入 EXE，无需 WebView2、Node.js 或 NuGet。构建脚本使用 64 位 .NET Framework 自带的 C# 编译器。

在 Windows 上从仓库根目录运行 PowerShell 命令。

```powershell
# 构建 windows\FocusLock.exe
.\desktop\build.ps1

# 按 app.manifest 中的版本构建并生成 ZIP 和 SHA-256 校验文件
.\desktop\package.ps1
```

### 集成测试

在可交互的 Windows 桌面运行。测试使用独立数据库，并会短暂打开测试窗口来验证前台拦截、最小化和放行。运行时请避免切换窗口。结果和界面截图保存在 `desktop\obj\test`。

```powershell
.\desktop\build.ps1 -Tests
Start-Process .\desktop\obj\test\FocusLock.exe -Wait
Get-Content .\desktop\obj\test\results.txt -Encoding UTF8
```

## 许可

FocusLock 桌面版代码采用 [MIT 许可](LICENSE)。嵌入的 Saira 字体（600、800 字重）沿用 [SIL Open Font License 1.1](desktop/assets/Saira-OFL.txt)。第三方应用名称和图标用于识别相应程序，相关权利归各自权利人。
