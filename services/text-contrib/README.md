# STS2_Things 文案众包与审核服务 (`sts2-things-text-contrib`)

面向《杀戮尖塔 2》模组 **尖塔：琐事（STS2_Things）** 的轻量级社区文案众包、投票与审核后端服务，部署于 Cloudflare Workers + D1 + Static Assets（零运行时外部依赖）。

线上域名：**`https://text.adnermo.online`**（管理台入口：**`https://text.adnermo.online/admin`**）。

---

## 目录结构（后端与运维）

| 文件 | 用途 |
| --- | --- |
| `wrangler.toml` | Cloudflare Worker、D1（`DB`）、Static Assets（`./public`）与自定义域名配置 |
| `schema.sql` | D1 表结构与索引（`submissions`、`submission_votes`、`rate_limits`） |
| `migrate.mjs` | 幂等 D1 建表与增量列迁移脚本（`--local` / `--remote`） |
| `worker.js` | Cloudflare Worker API 路由、SmartFormat `{DynamicVar}` 检查、D1 原子限流、Cookie/Bearer 双模鉴权与 HTML 严格 CSP |
| `scripts/pull-approved.mjs` | 拉取远端 `approved` 文案补丁、按原文件 CRLF/LF 与键序无 BOM 写回 `STS2_Things/localization/zhs/*.json`，并支持 `--mark-merged` |
| `tests/worker.test.mjs` | Miniflare + D1 全链路集成测试（使用 Wrangler 内置 Miniflare，零外部 npm 安装） |

---

## 本地开发与验证

```powershell
cd D:\Things\Things-Workspace\STS2_Things\services\text-contrib

# 1. 运行全套 Miniflare + D1 集成测试与 pull-approved 单元测试
node --test tests/worker.test.mjs

# 2. 本地初始化 / 幂等迁移 D1 数据库
node migrate.mjs --local

# 3. 启动本地开发服务器（需要 .dev.vars 或本地环境变量配置 ADMIN_PASSWORD / SESSION_SECRET）
wrangler dev
```

`.dev.vars` 示例（**切勿提交到 git**）：

```ini
ADMIN_PASSWORD=change-me-local-only
SESSION_SECRET=change-me-long-random-hex
ADMIN_API_TOKEN=change-me-cli-bearer-token
VOTE_PEPPER=change-me-vote-pepper
```

---

## 首次上线与远端部署

```powershell
cd D:\Things\Things-Workspace\STS2_Things\services\text-contrib

# 1. 创建远端 D1 数据库并将返回的 database_id 填入 wrangler.toml
wrangler d1 create sts2-things-text-contrib

# 2. 执行远端幂等建表与索引迁移
node migrate.mjs --remote

# 3. 配置 Cloudflare Worker Secrets（切勿明文写入仓库）
wrangler secret put ADMIN_PASSWORD
wrangler secret put SESSION_SECRET
wrangler secret put ADMIN_API_TOKEN   # 推荐：供 scripts/pull-approved.mjs 无头调用
wrangler secret put VOTE_PEPPER       # 可选：未配置时自动回退至 SESSION_SECRET

# 4. 部署 Worker 与静态资源
wrangler deploy
```

> 本机私钥/Token 推荐仅存放在 Windows 当前用户私有目录：
> `%LOCALAPPDATA%\STS2_Things\private\text-contrib-secrets.txt`（格式 `ADMIN_API_TOKEN=...`）。

---

## API 速览

### 公开接口
- `GET /api/health`：健康检查与各状态/总投票计数。
- `GET /api/stats`：全站汇总（`totals`）、分区统计（`zones`）、条目统计（`entries`）、贡献者榜（`leaderboard`）与最近 25 条非拒绝提案（`recent`）。
- `GET /api/submissions`：支持 `zone_id`、`entry_id`、`table_name`、`status`（`active|all|pending|approved|rejected|merged`，默认 `active`）、`q`、`author`、`sort`（`votes|newest`，默认 `votes`）、`limit`（`1..500`）、`offset`，并附带当前访问者 `viewer_voted`。
- `POST /api/submissions`：提交单条文案润色建议；校验 17 张白名单表与 `{DynamicVar}` 占位符，对相同 `(entry_id, proposed_zhs)` 自动去重并追加投票（`200 duplicate: true`），新建返回 `201`。限流 `80/小时/IP`。
- `POST /api/submissions/batch`：单次批量提交 `1..50` 条提案（按条数计入 `80/小时/IP` 限流）。
- `POST /api/submissions/:id/vote`：原子切换赞成票并返回最新 `voted` 与 `votes_count`。限流 `240/小时/IP`。
- `GET /api/export/approved`：公开只读导出当前所有 `approved` 文案及贡献者名单。

### 管理接口
支持 12 小时 HMAC-SHA256 `HttpOnly; Secure; SameSite=Strict` Cookie（`spire_contrib_admin`，写操作强制校验同源 `Origin`）或 `Authorization: Bearer <ADMIN_API_TOKEN>`（常量时间比对，免除浏览器同源校验）：
- `POST /api/admin/login` / `POST /api/admin/logout`（登录限流 `20/小时/IP`）。
- `GET /api/admin/me`：始终返回 `200`（`{ ok: true, authenticated: true, mode }` 或 `{ ok: true, authenticated: false }`）。
- `PATCH /api/admin/submissions/:id`：更新 `status` / `reviewer_note`；默认 `exclusive_approve: true`，采纳时自动将同一 `entry_id` 下其他已采纳提案降回 `pending`。
- `POST /api/admin/submissions/batch-review`：批量更新最多 500 条提案状态与备注。
- `DELETE /api/admin/submissions/:id`：原子删除提案及其投票记录。
- `GET /api/admin/export-patch?status=approved`：导出带 `submission_ids`、`credits` 与 `details` 的结构化补丁包。

---

## 拉取已采纳文案到本地仓库

```powershell
cd D:\Things\Things-Workspace\STS2_Things\services\text-contrib

# 1. 先干跑预览 diff、行尾格式（CRLF/LF）与贡献者致谢名单
node scripts/pull-approved.mjs --dry-run

# 2. 实际写回 STS2_Things/localization/zhs/*.json（保留原文件 CRLF/LF、键序与无 BOM）
node scripts/pull-approved.mjs

# 3. 写回并自动将远端对应 approved 提案标记为 merged
node scripts/pull-approved.mjs --mark-merged

# 仅拉取指定表（例如 powers 与 cards）
node scripts/pull-approved.mjs --tables powers,cards --dry-run
```

常用参数：
- `--url <baseUrl>`：服务地址（默认 `https://text.adnermo.online`）
- `--token <token>`：Bearer Token（未传时依次读取 `CONTRIB_ADMIN_TOKEN` 与 `%LOCALAPPDATA%\STS2_Things\private\text-contrib-secrets.txt`）
- `--dry-run`：仅预览变更，不写文件也不触发 `--mark-merged`
- `--mark-merged`：写入成功后调用 `/api/admin/submissions/batch-review` 标记为 `merged`
- `--tables <a,b>`：仅应用指定表
- `--allow-new`：默认拒绝写入目标 JSON 中不存在的未知键；显式传入此开关才允许新增键
