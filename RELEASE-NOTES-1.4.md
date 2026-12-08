# CU Installer 1.4（Windows 版）

发布日期：2026-12-09　·　包名：CUInstaller-1.4-win64.zip

## 这版重点：安装逻辑重写 + 注入检查

模组装进游戏后到底有没有生效，以前只能翻 `LogOutput.log` 猜。1.4 把这件事变成一眼可见。

## 新增：注入检查

- 新页面「注入检查」，一键告诉你：BepInEx 装没装好、哪些模组真加载了、哪些有文件但没进去、日志里有没有报错
- 新插件「注入记录」随 BepInEx 一起装好，每次启动游戏自动写 `BepInEx\InjectReport.txt`
- 报告区分「真正的插件」和「依赖库」，不会把 LiteNetLib、opus 这类库误报成未加载
- 同名重复库（例如 Together 自带的 CUCoreLib）标为「可忽略」

## 安装逻辑重写

- **一个模组一个文件夹**：`BepInEx\plugins\<模组名>\`，dll / 贴图 / 音效 / 配置都在一起，删除干净
- **自动识别包结构**：自带 BepInEx 的按游戏根目录铺开，只有 plugins/patchers 的映射到 BepInEx 下
- **保护核心文件**：模组自带的 BepInEx\core、winhttp.dll、doorstop_config.ini、BepInEx.cfg 一律跳过
- **失败自动回滚**：中途出错会删掉新写入的文件、还原被覆盖的原文件
- **覆盖前自动备份**：备份到 数据目录\backups\<时间>\
- **7z / rar 支持**：内置 SharpCompress，不需要外部 7-Zip

## 修复：平铺布局的模组

New Firearms 这类「dll 在根 + 同名资源目录」的包，装进模组文件夹后会自检失败：

```
[Fatal :New Firearms] NewFirearms/ is missing! Did you unpacked too deep?
```

现在检测到这种结构会**按作者要求平铺安装**，实测已正常加载。

## 修复：模组识别误报「空文件夹」

prosthetics、NewFirearms 这类平铺布局模组，资源目录里没有 dll，之前被误报成「空文件夹」。现在：

- 有文件但没 dll → 识别为「资源目录」，有同名 dll 时标注「配合 xxx.dll 使用」
- 资源目录**不允许禁用**（改名会让模组找不到贴图），「全部启用 / 全部禁用」自动跳过
- 真正空的目录才显示「空文件夹」

## 修复：Nexus 网页下载弹「保存文件」

点 Slow download 后弹系统另存为窗口——因为 Nexus 是用新窗口打开下载页的，事件挂不到。现在会拦截新窗口、收回主控件，下载由工具接管并自动安装。登录态保留在程序目录，不用反复登录。

## 命令行

- `CUInstaller.exe --install 包.zip --gamedir 游戏目录`：现在也支持单个 `.dll`
- `CUInstaller.exe --diag --gamedir 游戏目录`：注入检查结果写到 %TEMP%\cu-diag.txt

## 校验

- 包大小：1,910.1 KB
- SHA256：`88a301e101db4900a346ba7b5b8ccfcb1178c512eba1a541727c0c10d6516738`
