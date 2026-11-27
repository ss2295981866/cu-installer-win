# 防 DDoS 方案（不误伤版）

适用于「CU 模组索引站」：一个静态 JSON（\`/cu/mods.json\`）+ 一个投稿接口（\`/cu/api/submit\`）+ 可选的投稿页。
目标：**挡掉洪水和刷量，同时正常用户（含公司/校园共享出口）一次都别被拦。**

核心思路只有三条：

1. **读接口靠缓存扛**（JSON 静态化 + CDN），源站根本不该承受流量
2. **写接口才做限流**，且按「动作」分档，阈值宽到正常人碰不到
3. **人机校验只放在 HTML 投稿页**，绝不能放在 JSON 接口上（否则桌面客户端必"死"——这就是最大的误伤来源）

---

## 一、先把正常流量算清楚

客户端（CU Installer 1.2）已经做了这些自律（代码里已实现）：

| 行为 | 说明 |
|---|---|
| 只按需拉取 | 用户打开「在线模组 → 社区索引」才请求，不在后台轮询 |
| 30 秒内不重复 | 自动加载命中本地缓存直接返回；手动点「刷新」才会强制拉 |
| 条件请求 | 缓存带了 \`ETag\` / \`Last-Modified\`，下次带 \`If-None-Match\` / \`If-Modified-Since\`，没变就吃你回的 **304** |
| 失败用缓存 | 站点挂了/限流了就展示上次的清单并标注「离线缓存」，不会反复重试 |
| 429 不硬刚 | 读到 \`Retry-After\` 会提示"稍后再试"，不会立刻重连 |
| 下载不走你 | 模组文件从 \`download\`/\`mirrors\` 走（GitHub/CDN），索引站只出 JSON |

**估算**：1000 日活、每人每天开 3 次在线页 ≈ 3000 请求/天 ≈ 高峰 **60~120 请求/分钟**，其中 90% 以上应该被 CDN 吃掉。
所以给源站定「单 IP 60 次/分钟」这种阈值，正常用户连边都摸不到。

---

## 二、分层防护

### L1 · CDN 与静态化（最重要，也最省事）

\`mods.json\` 不要用动态脚本生成，直接是静态文件（对象存储/GitHub Pages 都行），前面挂 CDN：

\`\`\`nginx
location = /cu/mods.json {
    etag on;
    add_header Cache-Control "public, max-age=300, s-maxage=600, stale-while-revalidate=86400";
    add_header Content-Type "application/json; charset=utf-8";
    # 只允许 GET/HEAD，其它方法直接 405（洪水常常乱打方法）
    limit_except GET HEAD { deny all; }
}
\`\`\`

- Cloudflare 免费版就能做到：缓存规则 → \`/cu/mods.json\` 边缘缓存 300s
- 效果：源站回源量从「每用户每次」降到「每 5~10 分钟一次」
- **必须保留 \`ETag\`/\`Last-Modified\`**，否则客户端的 304 优化失效（多耗你的流量）

### L2 · 边缘限流（只对源站/IP，阈值放很宽）

只在 CDN 未命中、打到源站时才限流；命中缓存的请求由 CDN 直接回，不消耗源站额度。

\`\`\`nginx
# 读接口：单 IP 60 次/分钟，允许 30 的突发（够一整间网吧/NAT 一起开）
limit_req_zone $binary_remote_addr zone=cu_read:10m rate=60r/m;
# 写接口：单 IP 1 次/秒 + 突发 5（只挡洪水，不挡人）
limit_req_zone $binary_remote_addr zone=cu_write:10m rate=1r/s;

location = /cu/mods.json {
    limit_req zone=cu_read burst=30 nodelay;
    limit_req_status 429;
    add_header Retry-After 60 always;
    # ……上面的缓存头
}

location = /cu/api/submit {
    limit_req zone=cu_write burst=5 nodelay;
    limit_req_status 429;
    add_header Retry-After 10 always;
    client_max_body_size 8k;      # 只收一个小 JSON
    limit_except POST { deny all; }
}
\`\`\`

Cloudflare 免费版（1 条 Rate limiting 规则）建议这么用：
- 路径 \`/cu/api/submit\`：**10 次/分钟/IP** → Block（对投稿来说已经很宽松）
- **不要**对 \`/cu/mods.json\` 用 Block 类规则；如果一定要，设成「100 次/分钟/IP」并且动作选 *Managed Challenge* 之外的处理方式
- **关掉 Bot Fight Mode**（它会给非浏览器 UA 出 JS 挑战，直接打死我们的客户端）
- 不要开 "I'm Under Attack" 模式（同样会打死 JSON 客户端）

### L3 · 应用层：按「人」而不是按「IP」

IP 会被 NAT/代理共享，只按 IP 会误伤；按「业务动作」做账号级/内容级限流更准：

| 动作 | 建议阈值 | 依据 |
|---|---|---|
| 读索引 | 不额外限制（靠 CDN + L2） | 读是幂等的，缓存能扛 |
| 投稿 | **3 次/小时/IP** 且 **1 次/10 分钟/内容指纹** | 正常作者一天投 1~2 个 |
| 同内容重复提交 | 直接合并，不新增队列项 | 防"脚本刷爆审核队列" |
| 单请求体 | ≤ 8 KB，字段白名单 | 防大包 |
| 单字段长度 | name/summary ≤ 200 字，URL ≤ 500 字 | 防注入与垃圾 |

实现上就是三个计数器（\`pending/\` 目录里数文件名 + 一个 SQLite/JSON 计数表），不需要 Redis。

### L4 · 渐进式挑战（正常用户基本碰不到）

只在**同一个 IP 触发阈值之后**才升级，而不是一上来就弹验证码：

| 档位 | 触发 | 对用户的影响 |
|---|---|---|
| 0 档 | 默认 | 无 |
| 1 档：静默延迟 | 10 分钟内提交 > 2 次 | 提交慢 1~2 秒，用户几乎无感 |
| 2 档：honeypot + 时间戳 | 同 IP > 5 次或表单提交 < 3 秒 | 隐藏字段被填 / 太快提交 → 静默丢弃（真人不会中） |
| 3 档：Turnstile 验证码 | 同 IP > 10 次 / 内容像垃圾 | 点一下就能过 |

这就是「不误伤」的关键：**正常路径永远是 0 档**，只有出现刷量特征才逐级升级，而且升级只作用于 HTML 表单页。

### L5 · 文件别自己扛

- 模组文件放对象存储（R2/OSS/COS/又拍/七牛）+ CDN，**不要放在你跑 PHP 的那台机器上**
- 需要防盗链就发**限时签名 URL**（客户端会跟随 302，没问题）
- 索引里 \`mirrors\` 写 CDN 地址，主地址写 GitHub（等于把流量分给两家）

### L6 · 观测与应急

- 只记录：时间、路径、状态码、\`UA 前 30 字符\`、\`IP 的 SHA256 前 16 位\`（不存原始 IP）
- 关注三件事：**429 比率**、**CDN 命中率**、**回源 QPS**
- 应急开关（一键，5 秒生效）：
  1. 把 \`mods.json\` 的 CDN TTL 提到 1 小时（源站立刻减压）
  2. 投稿接口返回 503 + \`Retry-After: 600\`（客户端会自动提示等待，不会硬刷）
  3. 实在被打：Cloudflare 开 "Under Attack" 只对 \`/cu/submit\` 页面，**JSON 接口保持正常**

---

## 三、为什么说"不会误伤"

| 常见误伤点 | 本方案怎么避开 |
|---|---|
| 对 JSON 接口上 JS 挑战 / 验证码 | **绝对不做**；JSON 接口只靠 CDN 缓存 + 宽阈值限流 |
| 按 IP 卡得很死（NAT 后几十人共享出口） | 读接口 60 次/分钟 + 突发 30；写接口只 1 次/秒 + 突发 5 |
| 一上来就弹验证码 | 分 4 档渐进，正常用户永远 0 档 |
| 客户端自动化被当机器人 | 我们客户端有固定 UA（\`CUInstaller/1.2 ...\`），**只用于统计与软限流**，不作为封禁依据 |
| 用户反复切页导致请求变多 | 客户端 30 秒内复用缓存 + 304；手动刷新才强制拉 |
| 站点抖动时客户端疯狂重试放大流量 | 客户端失败即用缓存，429 时按 \`Retry-After\` 等待 |
| 缓存导致更新看不到 | TTL 300s + 「刷新」按钮强制拉；站长更新后最多 5 分钟可见 |

---

## 四、自测（上线前跑一遍）

\`\`\`bash
# 1) 正常访问：连续 5 次都应该 200（或 304），不能出现 429
for i in 1 2 3 4 5; do curl -s -o /dev/null -w "%{http_code} " https://<域名>/cu/mods.json; done; echo

# 2) 条件请求：第二次带 If-None-Match 应该拿到 304
ETAG=$(curl -sI https://<域名>/cu/mods.json | grep -i etag | cut -d' ' -f2- | tr -d '\r')
curl -s -o /dev/null -w "%{http_code}\n" -H "If-None-Match: $ETAG" https://<域名>/cu/mods.json

# 3) 洪水：100 个并发读，看是否只有极少数 429（源站被 CDN 保护时应几乎全是 200）
seq 100 | xargs -P 20 -I{} curl -s -o /dev/null -w "%{http_code}\n" https://<域名>/cu/mods.json | sort | uniq -c

# 4) 投稿限流：1 秒内连发 10 次，应看到前几次成功、后面 429 且带 Retry-After
for i in $(seq 1 10); do
  curl -s -o /dev/null -w "%{http_code} " -X POST https://<域名>/cu/api/submit \
       -H 'Content-Type: application/json' -d '{"name":"t","download":"https://example.com/a.zip"}';
done; echo

# 5) 大包：应被 413 拒绝
head -c 20000 /dev/zero | tr '\0' 'a' | curl -s -o /dev/null -w "%{http_code}\n" -X POST \
     https://<域名>/cu/api/submit -H 'Content-Type: application/json' --data-binary @-
\`\`\`

通过标准：

- [ ] 单用户连续请求全部 200/304，无 429
- [ ] 100 并发（模拟小规模洪水）时，**正常客户端仍能拿到 200**
- [ ] 投稿 10 连发：前 5 次左右成功，之后 429 且带 \`Retry-After\`
- [ ] 20 KB 请求体被拒（413）
- [ ] \`/cu/mods.json\` 的响应头里有 \`Cache-Control\` 与 \`ETag\`

---

## 五、成本与规模

| 规模 | 建议 | 月成本 |
|---|---|---|
| ≤ 1 万日活 | 静态 JSON + Cloudflare 免费 + 对象存储 | ≈ 0 |
| 1 万~50 万日活 | 同上，文件走 CDN 回源 | 几元~几十元 |
| 被打时 | 提 TTL + 只对投稿页上挑战 | 同上（CDN 吸收） |

**结论**：索引本身是静态文件，天然抗打；真正需要防的是「投稿接口」和「你自己托管的文件」。
把这两样隔离出去（投稿限流 + 人工审核、文件放对象存储），剩下几乎不需要花钱。
