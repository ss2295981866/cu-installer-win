# CU Installer 1.5.1（Windows 版）

发布日期：2026-12-15　·　包名：CUInstaller-1.5.1-win64.zip

## 适配游戏 1.1.0 的存档改动

游戏 1.1.0 把单存档改成了多存档位：每次保存都写成一个新的 `<GUID>.sv` 文件，
由存档菜单列出全部 `*.sv`。存档内容格式本身没有变化（body / limbs / items / itemComponents / runSettings 等）。

- 存档列表现在能正确列出 `1.1.0` 的 GUID 存档，显示为「存档 MM-dd HH:mm:ss」，不再是一串 UUID
- 旧存档（save.sv / slot_1~3.sv / autosave.sv）照常列出、打开、编辑
- 编辑、备份、清空洞等功能对 GUID 存档同样可用（已用真实存档跑过往返测试）

## 物品与设置跟上 1.1.0

- 新增「应急信号弹 flare」「烤熟的动物肉块 cookedanimalflesh」的中文名、图标与能力行
- 从可添加物品里移除 1.1.0 已删除的「加固绳索 reinforcedrope」（旧存档里已有的仍能显示）
- 本局设置新增 `eldercount`（第 5 层主要威胁数量），原样显示、可修改

## 验证

- 自检默认 415 项全部通过
- 设置 `CUINSTALLER_EXTRA_SAVE_DIR` 指向真实存档目录时，会额外检查：所有 `.sv` 可打开、GUID 存档可完成「加物品→保存→回读」往返，共 431 项全部通过

## 已知问题

- 游戏 1.1.0 后，装了存档相关 mod（如 QoL Save Manager）的用户会在存档目录同时看到 mod 镜像出的 `save.sv` / `slot_*.sv` 和游戏自己的 GUID 文件；这些都能在列表里看到
- 游戏 1.1.0 提示「更新后已装 mod（无论启用与否）可能出问题」，如遇游戏异常请先排查 mod
