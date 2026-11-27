# 给「网站 AI」的需求：CU 模组索引站

## 极简版（一般用这段就够了）

\`\`\`text
帮我做一个模组索引站，给「CU Installer（未知伤亡模组管理器）」用，三样东西：

1. https://<域名>/cu/mods.json —— 静态 JSON，格式：
{"schema":1,"name":"CU 模组索引","submit_url":"https://<域名>/cu/submit","mods":[
 {"id":"xxx","name":"模组名","version":"1.0","author":"作者","summary":"一句话简介",
  "page":"https://...","download":"https://....zip 或 .dll 直链","mirrors":[],"sha256":"","size":0}]}

2. /cu/submit 投稿页 + POST /cu/api/submit：收 JSON 落到待审目录，体积限 8KB，
   同 IP 每小时 3 次，人工审核通过后再合并进 mods.json。

3. mods.json 走静态托管 + CDN，带 ETag 和 Cache-Control: max-age=300。
   JSON 接口不要加验证码或 JS 挑战（桌面客户端会直接挂）。

安全：只收 https 链接；拒收 .exe/.msi/.bat；每条尽量填 sha256；先上 10 条真实模组做种子数据
（可以从 GitHub 上 Casualties Unknown 的仓库整理）。
\`\`\`

下面是要细究时再看的长版（字段表、验收命令、防 DDoS 阈值都在）。

---

## 完整版（交给需要严谨实现的 AI）

> 用法：把下面「可复制提示词」整段丢给对方 AI（或你自己按它施工）。
> 协议细节见 [社区索引协议.md](社区索引协议.md)，示例文件见 [example-index.json](example-index.json)。
> 客户端已经就位：填上索引地址就能列出、下载、校验、安装。

---

### 可复制提示词（详细版）

\`\`\`text
你是一个网站开发者。请为一个 Windows 桌面工具「CU Installer（未知伤亡模组管理器）」做一个
「模组索引站」，终端产品只需要两个 URL：索引 JSON 和 投稿页。请一次性把可上线的东西做出来。

## 背景
- 目标游戏是《Casualties: Unknown（未知伤亡）》，模组是 BepInEx 插件（dll 或含
  BepInEx/plugins 的 zip）。
- 客户端（我用 VB.NET 写的桌面工具）会请求我给的索引地址，用里面的 download/mirrors
  直接下载文件，校验 sha256，然后解压装进游戏目录。
- 所以你的站点不需要提供下载代理，只需要「一份 JSON + 一个投稿入口 + 人工审核」。

## 交付物
1. GET <站点>/cu/mods.json —— 静态 JSON 索引，Content-Type: application/json，https 可访问
2. GET <站点>/cu/submit —— 投稿页（表单或说明页，移动端可用）
3. POST <站点>/cu/api/submit —— 接收投稿（JSON），落到待审目录，返回 JSON 结果
4. 一个后台/说明文档：怎么审核、怎么把通过的条目追加进 mods.json
5. 一份种子数据：先人工整理 10~20 个真实模组条目（可以来自 GitHub 上的
   Casualties Unknown 模组仓库），保证客户端第一次就能看到东西

## 索引格式（必须严格遵守，schema 固定为 1）
{
  "schema": 1,
  "name": "CU 模组索引",
  "updated": "2026-11-28T12:00:00Z",
  "submit_url": "https://<你的域名>/cu/submit",
  "mods": [
    {
      "id": "visible-hazards",              // 稳定唯一 slug，小写英文数字与短横线，勿改
      "name": "未知伤亡 · 可见陷阱",          // 必填
      "version": "1.0.2",
      "author": "humanresistor",
      "summary": "陷阱和敌人被灌木挡住时抬高层级",
      "category": "插件",                    // 插件/汉化/框架/整合/语音
      "page": "https://github.com/...",      // 详情页
      "download": "https://github.com/.../releases/download/v1.0.2/VisibleHazards.dll",  // 必填或 mirrors 至少一个
      "mirrors": ["https://cdn.<你的域名>/cu/VisibleHazards.dll"],
      "sha256": "小写十六进制 64 位",         // 强烈建议必填
      "size": 28160,
      "updated": "2026-11-28",
      "tags": ["可玩性", "BepInEx"]
    }
  ]
}

## 硬性规则
- 只允许 https 直链；save/form 提交的 download 必须 https
- 拒收 .exe / .msi / .bat / .cmd / .ps1 链接（工具不会运行安装器）
- 每个条目必须有 id、name，且 download 与 mirrors 至少一个
- 建议每条都算并填 sha256（工具会校验，不一致会删文件并报错）
- 索引不要做重定向链；设置 Cache-Control: max-age=300
- 投稿：同 IP 限流（例如每小时 3 次），只存 IP 哈希，不存原始 IP
- 所有投稿先进入待审，人工确认「外链能下、不是 exe、不是恶意包」后才进 mods.json

## 投稿接口（POST /cu/api/submit）
请求体（JSON）：
{ "name": "...", "version": "...", "author": "...", "summary": "...", "category": "...",
  "page": "https://...", "download": "https://...", "sha256": "...", "tags": ["..."] }
成功返回：{ "ok": true, "message": "已收到，人工审核后上架" }
失败返回 400 + { "ok": false, "error": "原因" }

## 验收（请自己用 curl 跑一遍并把结果贴给我）
1. curl -sI https://<域名>/cu/mods.json    → 200，Content-Type: application/json
2. 把 mods.json 用 jq 校验：schema=1，mods 是数组，每条都有 id/name，至少有一个下载地址
3. curl -s https://<域名>/cu/mods.json | python -c "import json,sys; d=json.load(sys.stdin); print(d['schema'], len(d['mods']))"
4. 至少 1 条带 sha256，且 sha256 与文件真实哈希一致（用 sha256sum 验证）
5. POST 一条非法数据（缺 name）→ 400；POST 一条 .exe 链接 → 400
6. 页面在手机上打开不自媒体溢出，表单能提交并看到成功提示

## 防 DDoS（必须做，方案见 [防DDoS方案.md](防DDoS方案.md)）

- `/cu/mods.json` 必须是**静态文件 + CDN 缓存**，响应头带 `Cache-Control` 与 `ETag`（支持 304）
- `/cu/mods.json` **绝不要**加 JS 挑战/验证码（桌面客户端没有浏览器，加了就是全量误伤）
- 限流按动作分档：读接口单 IP 60 次/分钟（burst 30）；投稿 10 次/分钟内、且 3 次/小时
- 超过阈值返回 **429 + `Retry-After`**，不要直接 403/封 IP
- 投稿要做：体积 ≤8KB、字段白名单、同内容去重、渐进式挑战（静默延迟 → honeypot → 验证码）
- 模组文件放对象存储 + CDN，不要放在跑 PHP 的那台机器上
- 日志只记 IP 的哈希，不存原始 IP

## 技术栈建议
- 纯静态首选：GitHub Pages / Gitee Pages / 对象存储 + CDN，直接放 mods.json
- 需要投稿接口就用 PHP/Node 任一：把 JSON 落盘到 pending/ 目录，人工审核后合并进 mods.json
- 不要把索引做成「任意 URL 下载器」，也不要在服务端代理别人的下载链接
\`\`\`

---

## 我这边（客户端）已经做了什么

| 能力 | 状态 |
|---|---|
| 读索引（schema 校验、字段容错、跳过无下载地址的条目） | ✅ 已实现 |
| 拉不到索引时回退本地缓存 \`index-cache.json\`，标注「离线缓存」 | ✅ 已实现 |
| 下载：\`download\` 失败自动按顺序重试 \`mirrors\` | ✅ 已实现 |
| 校验：索引给了 \`sha256\` 就校验，不一致删文件并报错 | ✅ 已实现 |
| 安装：zip（自带 BepInEx 结构 / 只有 dll 两种布局）、7z/rar（系统 tar）、单 dll | ✅ 已实现 |
| 投稿按钮：填了 \`submit_url\` 就显示，点了打开你的投稿页 | ✅ 已实现 |
| 地址配置：设置 → 社区索引（索引地址 / 投稿地址），可清缓存 | ✅ 已实现 |

## 站长自测清单

- [ ] \`mods.json\` 能直接浏览器打开，中文不乱码（\`Content-Type: application/json; charset=utf-8\`）
- [ ] 至少 10 个条目，每个都能下到文件
- [ ] 每条都有 \`sha256\`，且与实际文件一致
- [ ] 有一个「故意没下载地址」的条目也能被客户端安全跳过（不会崩）
- [ ] 投稿页提交后能在后台看到待审，审核通过后客户端刷新即出现
- [ ] 站点换 CDN/域名后，记得同步更新 \`download\` 与 \`mirrors\`