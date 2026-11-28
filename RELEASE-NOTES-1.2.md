# CU Installer 1.2（Windows 版）

发布日期：2026-11-28　·　包名：CUInstaller-1.2-win64.zip

## 这版修了什么

### 装模组不再丢数据文件
- 之前只拷 dll，模组自带的资源目录被丢掉（New Firearms 报 `NewFirearms/ is missing`）
- 现在整包安装：dll 旁边的资源目录、json、贴图都会跟着进去

### 布局按模组作者的要求来
- dll 在包根、且根下有资源目录时 → 直接铺到 `plugins\`（作者就是这么找资源的）
- 单个 dll → 仍收进 `plugins\<id>\`，方便整体禁用
- 支持 `mod/BepInEx/plugins/...` 外壳目录，不再多套一层

### 其它修整
- 重装同一个模组会先清掉旧版本，不再堆出 `可见陷阱 (2)(3)`
- 模组页会提示重复库：`发现重复库：CUCoreLib.dll（2 份）`
- 安装目录名改用索引 id（ASCII），界面仍显示中文名

## 新增
- **整窗拖放**：任何页面都能把 zip / 7z / rar / dll / 文件夹拖进来自动解压安装；管理员运行时同样生效
- **bepinex_min 支持**：索引要求更高 BepInEx 时，列表显示「需 BepInEx ≥x」，点安装会先提醒，可直接跳去主页更新

## 从 1.1 升级
打开旧版 → 设置 → 关于 →「检查更新」即可一键升级。

## 校验
SHA256 见 Release 说明。
