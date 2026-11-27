# 参与贡献

欢迎提 Issue 和 PR。这个项目很小，规则也简单。

## 提 Issue 前

1. 先看 [RELEASE-NOTES-1.0.md](RELEASE-NOTES-1.0.md) 的「已知问题」，很多问题那里已经有答案
2. 附上日志：「设置 → 位置 → 打开程序日志」，把最新的 app-*.log 发上来
   - 日志里可能有你的用户名和路径，发之前先看一眼，需要的话自己打码
3. 说清楚：Windows 版本、游戏版本（正式版 / 7.0.1 试玩）、用的哪个模组来源

## 提 PR

- 分支从 `main` 拉，PR 描述写清「改了什么 / 为什么 / 怎么验证的」
- 保持现有代码风格：VB.NET + Option Strict On，界面层薄、逻辑放 Modules 下
- **逻辑改动请补自检用例**（`src/CUInstaller.Tests`），跑通再提：
  - 构建：`msbuild src\CUInstaller.Tests\CUInstaller.Tests.vbproj`
  - 运行：`src\CUInstaller.Tests\bin\Debug\CUInstaller.Tests.exe`
  - 现在有 172 项，全绿才算通过
- 不要把 `bin/`、`obj/`、`dist/`、`_assets/`、`_testgame/` 提交进来（已在 .gitignore）
- 不要提交任何证书私钥（`*.pfx`）

## 不要做的事

- 不要在 PR 里加入游戏本体、游戏素材、别人打包的模组文件
- 不要引入需要账号/付费的依赖
- 不要加遥测、统计、崩溃上报

## 许可

提交的代码默认按 MIT 授权（与仓库一致）；如果你引入了第三方库，请在 PR 里说明其许可并加到 NOTICE.md。
