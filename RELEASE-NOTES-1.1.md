# CU Installer 1.1（Windows 版）

发布日期：2026-11-28　·　包名：CUInstaller-1.1-win64.zip

## 这版修了什么

### 装不上的模组能装了
- **支持外壳目录**：包里是 `mod\BepInEx\plugins\...` 这种结构的（比如 Together 联机模组），
  现在会把外壳目录去掉、直接铺到游戏根，不再变成 `plugins\<模组名>\BepInEx\plugins\...` 这种多一层的错误路径
- **多处 BepInEx 段**：包里有说明用的 `docs\BepInEx\` 和真插件时，优先选 plugins/patchers/core/config 那一处

### 中文目录不再出错
- 从在线索引装的模组，目录名改用索引 id（纯 ASCII，如 `casualtiesunknown-visiblehazards`），
  界面里依然显示中文名 —— 修掉部分模组因中文路径报错的问题
- 已装成中文目录的老模组：删掉重装一次即可（不会自动迁移）

### 新增
- **程序自更新**：设置 → 关于 →「检查更新」，从 GitHub Releases 读最新版；
  有新版可一键下载、替换、自动重启。设置与模组都不受影响
- 在线模组列表：点「下载并安装」后该行显示「安装中…」，完成后变「已安装」

### 打包
- 发行包只含 `CUInstaller.exe` + `Resources\`，不再夹带开发文档
- zip 内部路径统一正斜杠、文件名 UTF-8，Linux/第三方解压器不再解错

## 安装

解压 → 双击 `CUInstaller.exe`（UAC 选「是」）→ 主页选游戏目录（能看到 `CasualtiesUnknown.exe` 的那层）→ 一键安装 BepInEx。

## 已知问题

- 未做代码签名，首次运行可能提示「未知发布者」，点「更多信息 → 仍要运行」
- 自更新的替换步骤需要程序目录可写（以管理员运行时正常）

## 校验

SHA256 见 Release 说明与 `dist\SHA256SUMS.txt`。
