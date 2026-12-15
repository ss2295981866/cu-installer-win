# CU Installer（未知伤亡管理器）· Windows 版

> **下载**：[Releases · 最新版](https://github.com/ss2295981866/cu-installer-win/releases/latest)（当前 v1.5.1）
> **模组索引**：[rblh.cn/cu/mods.json](https://rblh.cn/cu/mods.json)　·　**运行 Wiki**：[wiki.rblh.cn](https://wiki.rblh.cn/)

《Casualties Unknown》的 Windows 安装与模组管理工具：选目录 → 一键装 BepInEx → 在线找模组 → 开玩。
**不含游戏本体**，不收集数据。

觉得好用？可以请作者喝杯咖啡：[爱发电 · 若白令狐](https://afdian.com/a/rblh2295981866)

界面框架参考 [Plain Craft Launcher (PCL)](https://github.com/Meloong-Git/PCL) 的页面框架与交互范式，
代码为本项目自行实现，未包含 PCL 源码。

![主页](docs/screenshots/home.png)
![在线模组](docs/screenshots/online.png)
![运行日志](docs/screenshots/log.png)

---

## 系统要求

- Windows 10 / 11（64 位）
- .NET Framework 4.7.1 或更高（Win10 1809+ 自带，不用装）
- 运行时需要管理员权限（写 BepInEx 与游戏目录）；UAC 点「否」也能用，只是可能写不进受保护目录

## 数据与隐私

完整说明见 [docs/隐私与联网说明.md](docs/隐私与联网说明.md)。要点：

- 不注册、不登录、**无遥测**，不收集任何使用数据
- 设置、日志、下载缓存、存档备份都在 `%LOCALAPPDATA%\CUInstaller\`，整个目录删掉即恢复初始状态
- 只连功能相关域名：rblh.cn（社区索引）、gamebanana.com、github.com 及其下载域名、gh-proxy.com/ghfast.top（镜像）、nexusmods.com（仅当你自己填了 API Key）
- 日志是本地纯文本，可能含你的用户名/路径，外发前自己看一眼

| **注入检查** | 新增「注入检查」页 + 「注入记录」插件：游戏启动自动记录所有被 BepInEx 加载的模组，写进 `BepInEx\InjectReport.txt`，一眼看出模组有没有生效 |

## 已知问题
- **别放在网络盘/映射盘运行**：Windows 会把这类位置的进程当成「来自网络」，导致装模组时写入被拒绝（访问被拒绝）。请放到本地磁盘

1. **未做代码签名**，首次运行 SmartScreen 会提示「未知发布者」→「更多信息」→「仍要运行」；个别杀软可能误报，见 [docs/误报说明.md](docs/误报说明.md)
2. 管理员运行时从资源管理器**拖文件可能被系统拦截**（Windows 完整性级别限制）→ 用「导入模组」
3. Nexus 源要自己申请 API Key，免费账号看不到直链（Nexus 官方限制）
4. 7z / rar 解压依赖系统已装的解压程序
5. 没有自动更新检查，新版本手动下载替换

## 打包

发行包只放玩家需要的东西（程序、BepInEx、LICENSE、NOTICE、使用说明、校验文件），
开发文档一律不进包：

    powershell -File tools\package.ps1

清单在 [tools/package.ps1](tools/package.ps1) 里，改它就能调整发行内容。

## 发布相关文档

| 文档 | 用途 |
|---|---|
| [RELEASE-NOTES-1.5.1.md](RELEASE-NOTES-1.5.1.md) | 1.5.1 发布说明（适配游戏 1.1.0 多存档位、新物品） |
| [RELEASE-NOTES-1.5.md](RELEASE-NOTES-1.5.md) | 1.5 发布说明（存档可视化与修改、空洞清除、单档备份） |
| [RELEASE-NOTES-1.4.md](RELEASE-NOTES-1.4.md) | 1.4 发布说明（安装逻辑重写、注入检查、Nexus 网页下载修复） |
| [RELEASE-NOTES-1.3.md](RELEASE-NOTES-1.3.md) | 1.3 发布说明（Nexus 免 Key、翻译、安装布局） |
| [RELEASE-NOTES-1.2.md](RELEASE-NOTES-1.2.md) | 对外发布说明（功能 / 系统要求 / 已知问题 / 卸载） |
| [docs/发布检查清单.md](docs/发布检查清单.md) | 公开发布前的逐项核对 |
| [docs/隐私与联网说明.md](docs/隐私与联网说明.md) | 写了哪些目录、连哪些域名 |
| [docs/download.html](docs/download.html) | 可直接放到站点的静态下载页 |
| [docs/开源与合规说明.md](docs/开源与合规说明.md) | 开源前逐项核对：MIT / LGPL / 商标 / 接口 / 模组版权 |
| [NOTICE.md](NOTICE.md) | 名称与图标声明、第三方组件、LGPL 合规、免责声明 |
| [CONTRIBUTING.md](CONTRIBUTING.md) / [SECURITY.md](SECURITY.md) | 贡献指南 / 安全策略与报告方式 |
| [docs/社区索引协议.md](docs/社区索引协议.md) | 索引 JSON 格式（给站长/投稿用） |

---

## 这是什么 / 不是什么

**是**：帮玩家把游戏目录、BepInEx、模组、语言包、存档、日志管起来的小工具。默认值合理，按钮少，出错给中文人话。

**不是**：不是启动器，不含游戏本体，不提供游戏下载源，不需要账号，没有服务端。

---

## 快速开始（玩家）

1. 解压游戏（本工具不会替你乱放文件），把 `CUInstaller.exe` 和 `bepinex.zip` 放到同一个文件夹
2. 打开 `CUInstaller.exe`，在「主页」选游戏根目录（能直接看到 `CasualtiesUnknown.exe` 的那一层）
3. 点「一键安装 BepInEx」→ 完成
4. 想装模组：去「在线模组」直接下载安装，或者把模组丢进 `BepInEx\plugins`

看不懂报错？打开「运行日志」，一键导出 txt 发给作者，里面有中文翻译。

---

## 功能

| 页面 | 能做什么 |
|---|---|
| 主页 | 识别游戏目录、一键安装/更新 BepInEx（5.4.23.6）、状态概览 |
| 模组 | 扫描 `plugins`、搜索、单个/全部启用禁用（改名不删文件）、导入、定位、**把 zip/7z/rar/dll/文件夹直接拖进来就装** |
| 在线模组 | **GameBanana 免账号直连下载并自动安装**；Nexus Mods 需 API Key（免费账号受官方限制只能跳网页） |
| 语言包 | 列出 `CasualtiesUnknown_Data\Lang\*.json`、导入前校验 JSON 并统计条目数、删除 |
| 存档 | 打包 `slots` + `save.sv` 为 `yyyyMMdd_HHmmss.zip`、备注、恢复、导出、删除 |
| 运行日志 | 解析 `LogOutput.log`、中文翻译、合并连续重复、只看错误/折叠缺翻译、原文↔翻译、导出 |
| 设置 | 浅色/深色/跟随系统、目录一览、NOTICE 与第三方许可证、清空设置 |

## 在线模组（v1.4：四个来源，Nexus 免 Key、支持模组翻译）

| 来源 | 需要账号 | 说明 |
|---|---|---|
| **GameBanana** | 不需要 | 目前这个游戏 7 个模组，支持分页/站内搜索，直连下载 |
| **GitHub** | 不需要 | 122 个仓库，读 Release 资产（zip/7z/rar/dll）；直连不通时自动走镜像 |
| **Nexus Mods** | 需要免费 API Key | 上百个模组；免费账号不能 API 直连下载（官方限制），Premium 才行 |
| **社区索引（自建站）** | 不需要 | 站长维护的 JSON 清单，谁都能投稿；支持 `sha256` 校验与镜像 |

社区索引相关文档：

- 协议：[docs/社区索引协议.md](docs/社区索引协议.md)（含示例、投稿接口 PHP 代码、安全清单）
- 给网站开发 AI 的提示词：[docs/给网站AI的需求.md](docs/给网站AI的需求.md)
- 防 DDoS（不误伤版）：[docs/防DDoS方案.md](docs/防DDoS方案.md)
- 示例索引：[docs/example-index.json](docs/example-index.json)

## 在线模组（v1.1 起的说明）

游戏主页是两个站点：

- **GameBanana**（默认）：<https://gamebanana.com/games/24260> —— 公开接口，**不需要账号**，点「下载并安装」直接下包、解压、装进 `BepInEx\plugins`。
  列表**分页加载**（底部「加载更多（已显示 x / y）」，状态行给总数），支持**站内搜索**（关键词 ≥2 字符，回车即搜）。
  注：这个游戏目前在 GameBanana 上总共就 **7 个模组**（分类计数 Gameplay 4 + Other/Misc 3；`Subfeed`、站内搜索、
  `_sModelName` 过滤四种路径交叉验证过），所以列表就 7 条、也没有第 2 页——
  列表底部会写明「已经到底了 · 共 7 个」，不会让你以为还有没加载出来的。
- **Nexus Mods**：<https://www.nexusmods.com/games/scavprototype> —— 需要自己在账号页生成 API Key。
  注意 Nexus 有官方限制：**免费账号不能用 API 直连下载文件**，工具会帮你打开网页；Premium 才能一键下载。
  Key 用 Windows DPAPI 加密后只存本机，不上传。

自动安装会判断两种打包方式：

- 包里自带 `BepInEx\` 结构 → 按游戏根目录铺开（只取 `BepInEx` 与 `Lang` 相关文件）
- **每个模组一个文件夹**：装进 `BepInEx\plugins\<模组名>\`，dll、贴图、音效、配置都在里面，禁用/删除干净
- 自带 BepInEx 结构的包按游戏根目录铺开，但**不会覆盖 BepInEx 核心**（核心由本程序统一管理）
- zip / 7z / rar 都能解（内置 SharpCompress），说明文档与资源不会丢

`.zip` 直接解；`.7z` / `.rar` 会尝试调用系统自带 `tar.exe`（Win10 1803+ 的 bsdtar），解不开会明确告诉你下载到哪了、怎么手动装。
下载路径做了 zip-slip 防护（`../` 之类的越界条目直接拒绝）。

## 发行者（发布者）与签名

Windows 里「属性 → 详细信息」的 **公司/版权** 已经在 exe 里了（若白令狐 / Copyright © 2026 若白令狐），
「设置 → 关于」也写明了**发行/维护：若白令狐**，并显示签名状态；点「签名与 SHA256」可以看本程序的哈希（自动复制）。

但 **SmartScreen / UAC / 「数字签名」标签页里的「发布者」只来自 Authenticode 证书**——没证书时 Windows 一定显示
「未知发布者」，这是系统行为，改程序集字段改不掉。签名做法：

```powershell
# 有证书（.pfx）
tools\sign.ps1 -Pfx D:\cert\cu.pfx -Password '你的密码'
# 或证书已装进证书存储
tools\sign.ps1 -SubjectName 'CU Installer'
# 只想本地验证签名流程（自签名，不能取信他人）
tools\selfsigned-test.ps1
```

签完记得更新 `SHA256SUMS.txt`。免费路径：SignPath.io 对开源项目提供免费签名。

## 杀软报毒怎么办（重要）

v1.1 起特意把**最容易触发启发式的行为去掉了**：BepInEx 安装包不再内嵌进 exe、exe 体积从 820 KB 降到约 180 KB、
补全了程序集版本信息与清单、不申请管理员权限、不写系统目录。真证书签名仍是最终解法（见下）。

如果仍被报毒，99% 是「无签名的新 exe + 会写游戏目录」的启发式误报。处理方式与证据见
[docs/误报说明.md](docs/误报说明.md)，里面有：

- 为什么会被误报（以及我们改了什么）
- 校验哈希 `SHA256SUMS.txt`
- 向微软/杀软厂商提交误报的具体入口与一段可直接粘贴的英文说明
- 代码签名证书的选购建议

## 细节按交接文档实现

- 版本比较**按最多 4 段**（`5.4.23.5` 与 `5.4.23.6` 能分出大小）
- 模组只认 `*.dll` / `*.dll.disabled` / 目录；`readme.txt`、`CHANGELOG.txt.dll` 这类假 dll 会被过滤
- 文件夹模组禁用会**连内部 dll 一起改名**（BepInEx 只看 dll，光改文件夹名没用），启用时一并还原
- 默认以管理员身份运行（启动时 UAC 提权），可在「设置 → 权限」关掉；命令行 --no-admin 可临时用普通权限启动
- 社区索引支持 compat / release_date，列表里显示「正式版 / 试玩版 x.y / 兼容待确认」标签，可按标签搜索
- 文件夹模组内部深度 ≤2 没有 dll 视为未启用，并单独标成「空文件夹」
- 解压时整个 `ZipArchive` 只在最外层释放一次，不在循环里提前 close
- 日志没匹配到的行**原样显示**，不做逐词替换

## 数据存在哪

| 内容 | 位置 |
|---|---|
| 设置 | `%LOCALAPPDATA%\CUInstaller\config.ini` |
| 游戏目录 | `%LOCALAPPDATA%\CUInstaller\gamedir.txt`（单独存，避免转义吃掉反斜杠） |
| Nexus Key | `%LOCALAPPDATA%\CUInstaller\nexus.key`（DPAPI 加密） |
| 程序日志 | `%LOCALAPPDATA%\CUInstaller\logs\app-yyyyMMdd.log` |
| 存档备份 | `%LOCALAPPDATA%\CUInstaller\backups\` |
| 在线下载缓存 | `%LOCALAPPDATA%\CUInstaller\downloads\` |

`%LOCALAPPDATA%` 不可写时自动降级到 `%APPDATA%\CUInstaller` → 程序目录 `CUInstallerData` → 临时目录。

---

## 技术栈与结构

- **VB.NET + WPF，.NET Framework 4.7.1**（与 PCL 同技术栈；换 4.8 只需改 `TargetFrameworkVersion`）
- 无第三方 NuGet 依赖；JSON 自己解析，解压用 `System.IO.Compression`，网络用 `HttpClient`

```
src/CUInstaller/
  App.xaml(.vb)              应用入口 + 全局异常兜底
  AssemblyInfo.vb            程序集元数据（版本/公司/版权，杀软启发式也看这些）
  app.manifest               asInvoker / 支持的 Windows 版本
  FormMain.xaml(.vb)         自定义标题栏窗口、左侧导航 + 右侧页面容器
  Theme/Theme.xaml           配色、控件样式（运行时可切换明暗）
  Controls/                  MyPageLeft / MyPageRight / MyCard / MyHint / MyMsg
  Pages/
    PageBase.vb              Title / OnPageEnter / OnPageExit / RefreshPage
    PageHome PageMod PageOnline PageLang PageSave PageLog PageSetup
  Modules/
    ModBase.vb               路径、日志、错误人话化、数据目录降级
    ModConfig.vb             ini 配置 + gamedir.txt
    ModJson.vb               够用的 JSON 解析
    ModGame.vb               游戏路径约定与识别
    ModBepInEx.vb            版本识别 / 4 段比较 / 解压安装
    ModPlugins.vb            模组扫描、过滤、可逆开关、导入
    ModLang.vb               语言包
    ModSave.vb               存档备份/恢复
    ModLog.vb                日志解析 + 中文翻译表
    ModNexus.vb              Nexus Mods API + Key(DPAPI) + 下载
    ModBanana.vb             GameBanana 公开接口（免 Key）
    ModOnline.vb             两个来源的统一模型与下载入口
    ModArchive.vb            zip/7z/rar → 两种安装布局 + zip-slip 防护
    ModTheme.vb  ModMain.vb  主题、全局状态
src/CUInstaller.Tests/       模块自检（控制台，95 项）+ fixtures 真实接口样本
```

## 构建

需要 Visual Studio 2022（或 MSBuild + VB/Roslyn + .NET Framework 目标包）：

```powershell
msbuild src\CUInstaller\CUInstaller.vbproj /t:Rebuild /p:Configuration=Release
msbuild src\CUInstaller.Tests\CUInstaller.Tests.vbproj
```

发布目录需要这两个文件在一起：`CUInstaller.exe` + `Resources\bepinex.zip`。

## 自检

```powershell
src\CUInstaller.Tests\bin\Debug\CUInstaller.Tests.exe "E:\路径\Casualties Unknown"
```

覆盖版本比较、JSON 校验、模组扫描与开关、语言包、存档备份/恢复、日志解析与翻译、真实解压安装、
GameBanana/Nexus 响应解析、压缩包两种布局安装与越界防护、API Key 加密存储。
最近一次：**通过 95 项，失败 0 项**（见 [docs/验收记录.md](docs/验收记录.md)）。

---

## 许可证与署名

- 代码：**MIT**（见 [LICENSE](LICENSE)）
- 名称「CU Installer / 未知伤亡管理器」与图标：版权归作者 **若白令狐**，不在 MIT 授权范围内
- 内置 **BepInEx 5.4.23.6**（LGPL-2.1，原样分发未修改，作为独立文件 `bepinex.zip` 随包分发，
  也天然满足「可替换组件」：换掉这个 zip 即可）
- 界面框架参考 **PCL**（作者 龙腾猫跃）。本项目未包含 PCL 源码、未基于 PCL 修改、不使用易混淆名称，
  属其许可说明中的「轻度使用」；详见 [NOTICE.md](NOTICE.md)
- 在线功能只读取 **GameBanana** / **Nexus Mods** 的公开接口，不代为点赞/收藏，不上传任何本地数据；
  模组版权归各自作者
- 不包含《Casualties Unknown》游戏本体，请自行合法获取

## 已知限制

- 只支持 Windows（WPF）；内置 BepInEx 是 win_x64 包
- 存档备份只覆盖 `slots` 与 `save.sv`，其它模组自定义存档位置需自理
- 在线安装只自动处理 zip（7z/rar 尽力用系统 tar），.exe 安装器类模组会提示手动处理
- Nexus 免费账号无法一键下载（官方限制），这是账号策略不是工具问题