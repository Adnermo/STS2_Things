# F2 Bug 修复致谢通知系统交付（2026-12-16）

- **日期**：2026-12-16
- **覆盖模块**：Cloudflare Worker + D1 + `/admin` 管理后台（已上线 `reports.adnermo.online`）· 游戏客户端（`v0.111.1` & `v0.115.0` 零 `#if` 双版本）· `STS2-MCP` `sts2_report_triage` 工具
- **基线保持**：模组版本保持 `v3.3.1`（未递增版本号、未改动 `dist/` 与 Steam 本地 `mods/`；零存档/数值/联机校验和影响）

---

## 1. 成品与实机渲染预览（Finished Artifacts）

![F2 Bug 修复致谢三场景原生弹窗渲染对照（ZHS 单条 / ZHS 多条合并+作者回复+升级提示 / ENG 单条+作者回复）](../previews/f2-bug-fix-thankyou-notice-20261216.png)

### 核心源码与服务端产物清单

| 层级 | 文件 | 职责 |
| --- | --- | --- |
| **Cloudflare Worker & D1** | [`services/bug-reports/migrations/0003_player_reply.sql`](../../services/bug-reports/migrations/0003_player_reply.sql) · [`schema.sql`](../../services/bug-reports/schema.sql) · [`migrate.mjs`](../../services/bug-reports/migrate.mjs) | 幂等新增 `reports.player_reply TEXT NOT NULL DEFAULT ''`（生产 D1 已完成非破坏式升级，`total_columns=30`） |
| **Worker API** | [`services/bug-reports/worker.js`](../../services/bug-reports/worker.js) | 新增公开只读 `POST /api/reports/status`（及 `/api/v1/reports/status`）与后台 `player_reply` 单条/批量分流字段；独立 `"status"` 限流桶（`60/h`），严禁暴露 `developer_note`/`payload_json`/附件 |
| **管理后台 UI** | [`services/bug-reports/dashboard.html`](../../services/bug-reports/dashboard.html) | 在详情分拣与批量分拣面板新增「玩家感谢回复（可选，提交者可见）」与内部备注清晰分区（严格 `default-src 'none'` CSP） |
| **客户端收件箱** | [`STS2_Things/Diagnostics/BugReportFeedbackInbox.cs`](../../STS2_Things/Diagnostics/BugReportFeedbackInbox.cs) | 管理 `tracked-reports.json`（上限 32 条，**仅记录本功能上线后新提交的报告，不追溯旧 `.sent.json`**），负责只读状态轮询、语义版本比较、BBCode 转义与已读/闭环裁剪 |
| **主菜单弹窗** | [`STS2_Things/Diagnostics/NThingsFixThankYouNotice.cs`](../../STS2_Things/Diagnostics/NThingsFixThankYouNotice.cs) | 挂接 `NMainMenu._Ready` 延迟约 2 秒展示单次合并原生 `NGenericPopup`，自动避让首次公告、子菜单、其他弹窗及 `TestMode`/`STS2_MCP_Bridge` |
| **上传挂钩与配置** | [`STS2_Things/Diagnostics/BugReportStore.cs`](../../STS2_Things/Diagnostics/BugReportStore.cs) · [`BugRunRecorder.Core.cs`](../../STS2_Things/Diagnostics/BugRunRecorder.Core.cs) | F2 上传成功后非阻塞写入 `tracked-reports.json`，提供 `6s` 超时专用 `StatusHttpClient` 与 `ReportTest` 本地回环测试覆盖 |
| **中英本地化** | [`STS2_Things/localization/zhs/settings_ui.json`](../../STS2_Things/localization/zhs/settings_ui.json) · [`eng/settings_ui.json`](../../STS2_Things/localization/eng/settings_ui.json) | 对称新增 `15` 个 `THINGS_BUG_FIX_NOTICE.*` 词条（`361/361` 零缺键） |
| **MCP 分流集成** | `STS2-MCP/src/sts2_mcp/reports.py` · `server.py` · `tests/test_reports_v2.py` | 为 `sts2_report_triage` 新增可选 `player_reply` 参数（单条与批量均支持） |

---

## 2. 设计规格与隐私/边界约束（Design & Specs）

1. **零身份追踪隐私模型**：不采集任何 Steam ID、账号、设备指纹或 IP；客户端仅凭本地上传时生成的 128 位随机 `client_report_id`（32 位十六进制能力令牌）查询自己的报告状态。
2. **零额外联网开销**：
   - 未通过 F2 新提交过 Bug 的玩家，本地不存在未闭环的 `tracked-reports.json` 条目，**永远不发起任何 HTTP 请求**；
   - 已被后台标为非修复终态（`external_mod` / `not_a_bug` / `duplicate` / `wontfix` / `resolved` 且无 `player_reply`）的报告，服务端返回 `state = "closed"`，客户端立即本地标闭环，后续启动不再重复轮询；
   - 网络离线、超时（`6s`）、非 2xx 或 JSON 异常全部静默跳过，绝不阻塞主菜单或写入 `Log.Error`。
3. **通知策略（按已确认需求锁定）**：
   - **触发条件**：仅当 `state == "fixed"`（即 `status == "fixed_in_version"`）或作者填写了 `player_reply`（`state == "replied"`）时弹窗；
   - **版本提示**：当玩家当前版本 `>= fixed_in_version` 时显示「您提交的 Bug 已在此版本（vX.Y.Z）修复，感谢您的支持！」；若当前版本 `< fixed_in_version` 则温和提示更新至 `vX.Y.Z` 即可生效；
   - **不追溯历史旧报告**：严格不扫描历史 `reports/*.sent.json`，仅跟踪新上传记录；
   - **排版安全与防注入**：首次渲染即发现多条合并在原版 `473×389` 文本框内会溢出（`contentH=488`），随即将合并模式改为紧凑单行徽标（每屏最多 3 条 + 溢出汇总），实测降至 `314 / 389`（零溢出）；玩家自填摘要与作者回复均经 `[` → `[lb]` 转义，彻底杜绝 BBCode 注入。

---

## 3. 衍生物资产与动画说明（Derivatives & Animated GIF）

- **衍生物资产**：原生 Godot 4.5.1 三场景预览板 [`f2-bug-fix-thankyou-notice-20261216.png`](../previews/f2-bug-fix-thankyou-notice-20261216.png)（由 [`BugReportProbeNode.cs`](../../tools/BugReportProbe/BugReportProbeNode.cs) `--render-thankyou-preview` 直出裁剪合成，完整覆盖 `zhs` 单条、`zhs` 多条合并+作者回复+升级提示、`eng` 单条+作者回复）。
- **动画渲染 GIF**：**N/A**（本功能直接复用原版静态确认弹窗 `NGenericPopup`，不新增骨骼动画、着色器或粒子动效）。

---

## 4. 全链路验证明细

| 验证项 | 范围 / 目标 | 实测结果 |
| --- | --- | --- |
| `services/bug-reports` 单元测试 | `node --test tests/worker.test.mjs` | **20/20 PASS**（覆盖状态映射、零隐私泄露、参数校验、限流桶隔离、单/批量 `player_reply` 与 CSP） |
| D1 迁移幂等与线上部署 | `migrate.mjs --local`（双次）+ `--remote` + `wrangler deploy` | 远端 D1 升级至 `30` 列；Worker `cd9c9529-fc1a-412b-8706-8365b8520a42` 上线；实测 `GET /health`、`POST /api/reports/status`（真实 `dd17747a` 返回 `state=fixed, fixed_in_version=3.3.1` 且零内部字段；未知 ID 返回 `[]`；非法 ID 返回 `422`）全绿 |
| `STS2-MCP` 单元测试 | `pytest tests/test_reports_v2.py` | **5/5 PASS** |
| 本地化与源码静检 | `sts2_localization_audit` + `verify_project.py --pck` | `settings_ui.json` **`361/361` 键对称零问题**；`source audit: PASS`、`PCK runtime asset contract: PASS` |
| 双版本 Release 构建与 Harmony | `build.ps1` `v115.0` & `v111.1 -ReusePck` | 双版 **0 警告 0 错误**；共享 PCK（`9265E384...`）；`SavedProperty (49 types) PASS`；双版 `Harmony target probe: PASS (3.3.1.0)` |
| 客户端全量探针 | `BugReportStoreTests` + 双版 `test-bug-reports.ps1` | `BugReportStoreTests`: **612 断言 PASS**；`BugReportProbe`: **`v115.0` `205` 断言 & `v111.1` `205` 断言双绿** |
| 原生弹窗像素与排版审计 | `BugReportProbe --render-thankyou-preview` (`1920×1080`) | `zhs_single_fixed` `140/389`、`zhs_multi_merged` `314/389`、`eng_single_reply` `264/389` 全部 `overflow=False` |
