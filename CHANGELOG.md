# 更新日志
## 1.4（2026-12-09）

### 安装逻辑重写
- **每个模组一个文件夹**：装进 `BepInEx\plugins\<模组名>\`，dll、贴图、音效、配置都在一起，禁用/删除都干净
- **自动识别包结构**：自带 BepInEx 的按游戏根目录铺开；只有 plugins/patchers/config 的映射到 BepInEx 下；纯资源包（没 dll）也照装不误
- **保护 BepInEx 核心**：模组包自带的核心/引导文件（BepInEx\core、winhttp.dll、doorstop_config.ini、BepInEx.cfg）一律跳过，避免把玩家的 BepInEx 装坏
- **不再丢文件**：说明文档、图标、作者放错位置的资源统一收进模组文件夹，报告里列出跳过项和原因
- **7z / rar 支持**：内置 SharpCompress（纯托管），不再依赖外部 7-Zip 或系统 tar
- **覆盖前自动备份**：被覆盖的文件备份到 数据目录\backups\<时间>\
- **失败自动回滚**：安装中途出错会删掉本次新写入的文件、还原被覆盖的原文件，不留半个模组
- **重复 dll 提醒**：装完检查同名 dll 是否已在其他模组里，冲突写进提示（忽略大小写，覆盖全部安装路径）
- **文件夹命名规则**：包内顶层文件夹名 > 索引 id（N 网纯数字 id 直接用数字，如 `plugins\828\`）> 净化后的显示名；数字目录在提示里会带上模组名

### 平铺布局自动回退（修 New Firearms）
- 检测到「dll 在根 + 同名资源目录」这种包时，**按作者要求平铺安装**（dll 放 plugins 根，资源目录放 plugins\<同名>\）
- 之前统一塞进模组文件夹会导致模组自检失败：New Firearms 会报 `NewFirearms/ is missing! Did you unpacked too deep?`

### 模组识别更准
- 文件夹里**没有 dll 但有文件**时，识别为「资源目录」，不再误报成「空文件夹」
- 若 plugins 根有同名 dll（如 `prosthetics.dll` 配 `prosthetics\`），标注「配合 xxx.dll 使用」
- **资源目录不允许禁用**：改名会让模组找不到贴图/配置，「全部启用 / 全部禁用」自动跳过
- 汇总行分开统计：「共 N 个模组（启用 x / 禁用 y）· 另有 M 个资源目录」
- 真正一个文件都没有的才叫「空文件夹」，可直接删

### 注入检查（新功能）
- 新增「注入检查」页：直接读 BepInEx 的加载记录，告诉你哪些模组真的进去了、哪些没进去、错在哪
- 新增「注入记录」插件：游戏启动后自动把「已加载 / 有文件没加载 / 日志错误」写进 `BepInEx\InjectReport.txt`，装 BepInEx 时自动带上
- 插件用 **C# 实现**：VB 编译出的程序集强制依赖 `Microsoft.VisualBasic.dll`，而游戏目录没有这个库，会导致插件加载后实例化静默失败（日志里只有一行 Loading，然后什么都没有）
- 报告只统计**真正的插件**（含 BepInPlugin 特性），不会把 LiteNetLib / opus 这类依赖库误报成「未加载」
- 同名重复库（如 Together 自带的 CUCoreLib）归为「可忽略」，不再重复报警

### Nexus 网页下载
- **修复点 Slow download 后弹系统「保存文件」窗口**：Nexus 是用新窗口打开下载页的，现在会拦截新窗口、收回主控件，下载由工具接管并在完成后自动安装
- 登录态保存在程序目录的 webview2 里，不再需要反复登录

### 命令行
- `CUInstaller.exe --install 包.zip --gamedir 游戏目录`：支持单个 `.dll`（之前只认压缩包）
- `CUInstaller.exe --diag --gamedir 游戏目录`：把注入检查结果写到 %TEMP%\cu-diag.txt

## 1.3（2026-12-04）

- Nexus 下载：点「下载并安装」打开该模组的 Files 页，登录后点 Slow Download，下好的文件拖回窗口即自动安装（不需要 API Key）
- **Nexus 免 Key 浏览**：走 N 网官网同款的公开 GraphQL v2 接口，不填 API Key 也能看列表/搜索/文件列表
- 新增 docs\Nexus密钥获取教程.md，界面里的「怎么获取 Key」步骤同步更新
- 与站点索引规范对齐：自动刷新改为 5 分钟（跟 Cache-Control: max-age=300 一致）
- replaced_by：被取代的条目显示「已被取代」，安装前提醒改用新条目
- Nexus 列表改成翻页：上一页 / 下一页 / 页码跳转（替代原来的「加载更多」）
- 修：点「保存并连接」后仍走旧 v1 通道只显示 10 条；现在浏览统一走 GraphQL（793 个可翻页）

## 1.2（2026-11-28）

- 在线模组：点「下载并安装」后，该行显示「安装中…」（淡蓝底），完成后变成绿色「已安装」
- 安装目录名改用索引 id（ASCII），模组页仍显示中文名
- 多地 BepInEx 段时优先选 plugins/patchers/core/config 那一处
- 支持索引的 bepinex_min：要求高于本机已装 BepInEx 时，列表显示「需 BepInEx ≥x」，点安装会先提醒
- 整窗拖放：任何页面都能把 zip / 7z / rar / dll / 文件夹拖进来自动解压安装，管理员运行时同样可用（放行 UIPI 消息）

## 1.0（2026-11-28）

### 首个对外版本

- 版本号统一为 1.0（标题栏、左下角、关于、文件属性、UA 全部一致）
- 左下角改为「原作者：若白令狐」署名
- 新增签名工具链：tools 下的 sign.ps1 / trust-cert.ps1 / untrust-cert.ps1（自签名可用，正式发行仍需 CA 证书）
