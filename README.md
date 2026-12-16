# CP33 购票助手

面向 **Windows 10 / 11 x64** 的桌面工具，可同时打开 ALLCPP 和哔哩哔哩会员购，分别登录、检查购票人、预选场次与票档，并在开票时提醒你。每个渠道独立运行，一个窗口等待验证时，另一个可以继续监测。

**第一次使用建议先点「离线演练」。** 演练只使用本地模拟页面。正式购票时，验证码、订单核对、提交和支付均由本人在官方页面完成。若活动仅限 App，请使用官方 App。

![CP33 购票助手主界面，含两个独立渠道、开票倒计时和选票偏好](docs/preview.png)

[部署](#部署) · [使用](#使用) · [调试](#调试) · [常见问题](#常见问题) · [详细操作说明](docs/使用说明.md)

## 部署

### 直接运行便携版

已有 `CP33-Windows-x64.zip` 时，完整解压后进入 `CP33` 文件夹，双击 `CP33.exe`。请保留同目录的四个 DLL 和 `Licenses` 文件夹。便携版无需安装 Visual Studio 或启动后台服务。

运行环境需要 [.NET Framework 4.8](https://dotnet.microsoft.com/download/dotnet-framework/net48) 和 [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/)。如果主窗口能打开但网页窗口初始化失败，请先检查 WebView2 Runtime。

### 从源码构建

本仓库提供源代码。首次构建请准备 64 位 Windows PowerShell、Visual Studio 2022 或其 Build Tools，安装 **.NET 桌面开发** 和 **.NET Framework 4.8 Targeting Pack**。脚本从 Visual Studio 安装目录查找 Roslyn 编译器。

在含有 `README.md` 和 `src` 的仓库根目录打开 PowerShell，执行以下命令。

```powershell
$root = (Get-Location).Path
$packages = Join-Path $root 'artifacts\packages'
$release = Join-Path $root 'artifacts\release'

.\src\build.ps1 -OutDir $release -Packages $packages
Copy-Item -LiteralPath '.\docs\使用说明.md' -Destination $release -Force
Start-Process -FilePath (Join-Path $release 'CP33.exe')
```

首次构建会从 NuGet 下载 `Microsoft.Web.WebView2 1.0.4402.50` 和 `QRCoder 1.7.0` 并校验 SHA-256。之后可复用 `artifacts\packages` 中的缓存。分发时保留整个 `artifacts\release` 目录及其中的许可证文件。

## 使用

### 从预登录到开票

| 顺序 | 操作 | 检查结果 |
| --- | --- | --- |
| 1 | 启用两个渠道，点「离线演练」 | 约 8 秒后两个模拟窗口出现购票入口。可测试字符、滑块、点选和其他验证提醒 |
| 2 | 关闭演练窗口，点「同时预登录」 | 分别在官网选择扫码或短信登录。仅使用平台当前提供的登录方式 |
| 3 | 确认两个活动页 | ALLCPP 已绑定 [CP33 活动 7454](https://www.allcpp.cn/allcpp/event/event.do?event=7454)。会员购需自行绑定本届详情页 |
| 4 | 打开官方预填名单，点「检查购票人」 | 优先使用本次已选人数。每个启用自动选票的渠道至少需要 1 人 |
| 5 | 点「选票偏好」旁的「编辑」 | 分别设置票档关键词，选择场次。B 站张数留空即可跟随核对人数 |
| 6 | 按[主办方公告](https://weibo.com/comicup)填写北京时间，点「启动定时任务」 | 主窗口显示任务已启动。也可点「立即监测」直接开始 |
| 7 | 收到提醒后回到原窗口 | 确认日期、票档、数量、购票人和总价，仅在一个渠道提交订单并付款 |

**绑定会员购**时，点「查找 CP33」，在[会员购](https://show.bilibili.com/platform/home.html)搜索并打开对应活动，核对展名和日期后点「设为目标」。也可点「设置链接」，粘贴 `show.bilibili.com` 的活动详情链接或数字项目 ID。留空只会打开搜索入口。换项目后需重新检查购票人。

**预选票种**可以在开票前完成。若详情页已显示可识别的票种，编辑窗口会列出候选项，包含尚未开售的票档。若只看到示例，请按平台公布的名称填写。保存偏好不会锁票。B 站若已核对 2 位购票人，张数可留空或填 2。指定张数与人数不符、人数为零或无法核对网页数量控件时，程序会停止自动操作。

### 定时、监测与人工介入

- **开票前**，定时任务按本机时钟换算为北京时间（UTC+8），提前 60 秒打开活动页。请保持程序运行、电脑唤醒。只保存时间不会启动任务。
- **开票时**，若预先打开的详情页仍明确显示未开售，程序可刷新一次。默认观察网页自身变化。启用「缺票时每 60 秒刷新」后，仅在识别到缺票时按间隔刷新。每轮监测最长 30 分钟。
- **发现入口**，已设置偏好时会尝试预选唯一匹配的场次和票档。只有勾选「自动进入选票页」才会尝试点击每个渠道明确且唯一的购票入口，每轮每渠道最多一次。
- **出现验证**，在原窗口完成字符输入、滑块或图片点选，再点「已处理，重新检查」。无法分类时点「申请人工介入」，通过主窗口的「验证与人工介入」查看待处理窗口。提示只在本机显示。
- **接管或停止**，手动操作监测中的普通活动页会停止该渠道的自动操作。「停止任务」保留已打开的网页。遇到排队、限流或 App 限制时，按平台提示继续。

## 调试

### 先定位问题

在主窗口点「运行记录」查看最近 250 条状态。退出程序后记录清空。排查时先记下渠道、时间、最后一条状态及复现步骤，再运行离线测试。分享截图前请遮住二维码、手机号、购票人和订单信息。

| 现象 | 优先检查 |
| --- | --- |
| PowerShell 拒绝运行 `build.ps1` | 确认脚本来源，使用允许执行该脚本的开发环境。若只需运行程序，可直接使用便携版 |
| 找不到 `csc.exe` 或提示缺少 targeting pack | 确认装有 Visual Studio 的 .NET 桌面生成工具和 4.8 目标包。只安装运行时无法编译 |
| 提示 `Unexpected package hash` | 停止使用该缓存，改用新的 `-Packages` 目录从 NuGet 重新下载，保留哈希校验 |
| 网页空白、加载超时、提示平台繁忙 | 检查 WebView2、网络和官网状态。遇到平台限制时暂缓重试，必要时转到官方 App |
| 显示「仅搜索」或「无法确认 CP33 标题」 | 重新绑定本届详情页，确认未跳回首页、登录页或其他活动 |
| 登录成功但无法识别人数 | 打开已选名单所在页面后重查。仅 App 可见时，核对同账号的本次名单并使用「本人核对」 |
| 开票时间到了但未触发 | 检查是否启动、是否休眠以及本机时钟。首次触发已晚于目标超过 2 分钟时会跳过，可点「立即监测」 |

### 构建并运行离线测试

以下命令从仓库根目录执行。使用独立测试目录，避免读入日常登录资料。测试需要有图形桌面的 Windows 环境。

```powershell
$root = (Get-Location).Path
$packages = Join-Path $root 'artifacts\packages'
$testBin = Join-Path $root 'artifacts\testbin'
$testDir = Join-Path $root ("artifacts\simulate-" + [guid]::NewGuid().ToString('N'))

.\src\build.ps1 -Tests -OutDir $testBin -Packages $packages
& (Join-Path $testBin 'Tests.exe') $testDir simulate
if ($LASTEXITCODE -ne 0) { throw '离线测试失败，请查看第一条 FAILED 或异常信息。' }
```

当前版本的离线测试通过时，末尾显示 `PASS 70`。覆盖链接校验、倒计时、双窗口并发、验证暂停与恢复、人数和张数一致性、停止任务等场景。可在 `$testDir` 查看 `preview.png` 和 `qr.png`。

### 可选的联网检查

接着在同一个 PowerShell 窗口运行以下命令。它会访问两个平台的公开登录入口和活动入口，无需输入账号或验证码。

```powershell
$publicDir = Join-Path $root ("artifacts\public-" + [guid]::NewGuid().ToString('N'))
& (Join-Path $testBin 'Tests.exe') $publicDir public
if ($LASTEXITCODE -ne 0) { throw '联网检查未完成，请查看异常信息。' }
```

除末尾的 `PASS` 外，**逐行检查四个窗口的 `loaded=True` 和 `host`**。测试会检查窗口数量和资料目录隔离，即使个别站点加载失败，也可能通过这些断言。`mode signals` 表示页面上识别到的登录选项。上述测试均未验证真实账户、库存、锁票或成交。

### 修改源码时从哪里开始

| 需要排查的行为 | 文件 |
| --- | --- |
| 站点链接、定时触发、刷新条件 | [Core.cs](src/Core.cs)、[Runner.cs](src/Runner.cs) |
| 登录窗口、登录方式、人数检查 | [Pane.cs](src/Pane.cs)、[Login.js](src/Login.js)、[Account.js](src/Account.js)、[Preflight.cs](src/Preflight.cs) |
| 票档与数量、验证提醒 | [Watch.js](src/Watch.js)、[Challenge.js](src/Challenge.js)、[Attention.cs](src/Attention.cs) |
| 主窗口、渠道卡片、设置对话框 | [Main.xaml](src/Main.xaml)、[Card.xaml](src/Card.xaml)、[SettingsDialogs.cs](src/SettingsDialogs.cs) |
| 构建与测试 | [build.ps1](src/build.ps1)、[Tests.cs](src/Tests.cs) |

JavaScript 和 XAML 在编译时嵌入程序。修改后请重新构建测试版，运行 `simulate`，再构建正式版。

## 常见问题

### 下次打开还要重新登录吗？

两个平台使用独立的 WebView2 浏览器资料，同一平台的登录窗和活动窗共享会话。平台允许保留登录且会话未过期时可以复用。登录失效后需要重新验证。公共电脑上使用完毕，请在各登录窗口点「清除登录」。

### 为什么 ALLCPP 没显示扫码登录？

登录方式由官网提供。公开页检查时，B 站显示扫码和短信入口，ALLCPP 显示手机验证码表单，未识别到扫码登录。若官网暂未提供某种方式，请使用页面上可见的其他选项。

### 「手机打开」能同步电脑登录状态吗？

不能。二维码只包含公开活动网址，会员购已绑定时使用 H5 详情链接。手机端需单独登录。遇到仅限 App 的活动，请在对应的官方 App 内搜索 CP33。

### 联系人列表有三人，这次只买两张，怎么设置？

先在平台为本次活动选中两人，再点「检查购票人」。主界面确认显示 2 人后，将 B 站张数留空或填 2。若网页未显示本次选择，请先在官方 App 核实名单。不要只改张数而忽略名单。

### 验证提示没有弹出，或者一直不消失怎么办？

纯图片或跨域验证框可能无法识别。点「申请人工介入」，在原网页完成验证后重新检查。若提示仍未消失，点「我来操作，停止自动处理」，手动继续。程序不会代答验证码。

### 设置和登录资料保存在哪里？哪些文件不应提交？

| 本机位置 | 内容 |
| --- | --- |
| `%LOCALAPPDATA%\CP33Desk\plan.json` | 开票时间、开关、公开活动链接、票种偏好及指定张数 |
| `%LOCALAPPDATA%\CP33Desk\Profiles` | 各平台浏览器会话和站点数据 |
| `%LOCALAPPDATA%\CP33Desk\Practice` | 离线演练用的浏览器资料 |
| 仓库的 `artifacts\` | 本地构建产物、包缓存和测试浏览器资料 |

购票人数及运行记录只在本次进程内保留。每次重启、切换账号或调整名单后重新检查。请勿上传本机浏览器资料、配置、未脱敏日志或测试目录。

### 能保证抢到票吗？

不能。票量、平台排队、网络状况和网页结构都可能影响结果。这个项目是独立的桌面辅助工具，实际购买资格和结果以官方平台为准。

### 碎碎念
我永远喜欢GPT大人，做题龙太厉害啦
