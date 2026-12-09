# 社区文本共创工坊（`https://text.adnermo.online`）部署与交付报告

- **日期**：`2026-12-08`
- **线上生产地址**：**https://text.adnermo.online**（管理员入口：`https://text.adnermo.online/admin` 或点击顶栏「管理」）
- **Worker 名称 / 版本**：`sts2-things-text-contrib`（初始版 `78ed368b` → 手机极简版 `ba223289` → v2.0.0 单项专注版 `0025e030` → **2026-12-09 原版 STS2 图鉴化重铸版 `2ded2902-649f-4a3a-9a2b-d1d3acd374c5`**）
- **D1 数据库**：`sts2-things-text-contrib`（UUID `3f61299b-30e7-46c6-ae28-6c9048f575f9`，区域 `APAC`）
- **改动边界**：独立部署于 `STS2_Things/services/text-contrib/`（已被 `export_presets.cfg` 与 `services/.gdignore` 隔离，零 PCK 污染）；**零游戏 C# / 本地化 JSON / `build/` / Steam `mods/` 改动**

---

## 1. 成品与实机视觉验收

![尖塔：琐事社区文本共创工坊实机验收总览（8 面板）](../previews/text-contrib-site-20261208.png)

> [!NOTE]
> 本站为静态文本共创与实时排版预览 Web 应用，不涉及骨骼动画或连续帧着色器录制，按规范以 8 面板高分辨率原生 Chromium 实拍总览图替代冗余 GIF。

### 1.1 核心源码与生产产物清单

| 文件 / 目录 | 职责说明 |
| --- | --- |
| `services/text-contrib/wrangler.toml` | Cloudflare Worker + `[assets]`（`./public`）+ D1（`DB`）+ 自定义域名 `text.adnermo.online` 配置 |
| `services/text-contrib/worker.js` | 零第三方依赖纯 Web Crypto 后端 API（公开提案、批量提交、原子点赞切换、统计与贡献榜、IP 限流、12h HMAC-SHA256 Cookie + CSRF / Bearer 管理员鉴权、单胜出者采纳、补丁导出、严格 CSP 与 SPA 静态资源代理） |
| `services/text-contrib/schema.sql` & `migrate.mjs` | `submissions` / `submission_votes` / `rate_limits` 三表结构、6 组复合索引及可重入 `--local` / `--remote` 迁移脚本 |
| `services/text-contrib/scripts/build_assets_and_catalog.py` | 一键从 `STS2-V111` 与 `STS2_Things/images/` 提取原版 UI 九宫格、YIQ HSV 染色卡框、WOFF2 子集字体、模组 WebP 美术并构建 100% 覆盖 `4,336` 键的 `catalog.json` |
| `services/text-contrib/scripts/pull-approved.mjs` | 本地一键拉取已采纳提案并无损写回 `STS2_Things/STS2_Things/localization/zhs/*.json`（严格保留原表 CRLF/LF、2 空格缩进、原键序与无 BOM，支持 `--dry-run` / `--mark-merged`） |
| `services/text-contrib/public/{index.html,styles.css,app.js}` | 零外部 CDN 的原版杀戮尖塔 2 手抄本共创前端界面 |
| `services/text-contrib/tests/worker.test.mjs` | 本地 Miniflare + D1 全链路集成测试套件（`8/8` 用例） |
| `%LOCALAPPDATA%\STS2_Things\private\text-contrib-secrets.txt` | 本机私有凭据文件（`ADMIN_PASSWORD` / `SESSION_SECRET` / `ADMIN_API_TOKEN` / `VOTE_PEPPER`，**严禁提交 git**） |

---

## 2. 设计规格与原版 UI 资产复用（承袭会话 `0cf8d1d9` 与 `sts2_chrome.py`）

### 2.1 原版 `STS2-V111` 资产复用明细

沿用 [promo_v2/tools/sts2_chrome.py](../../../promo_v2/tools/sts2_chrome.py) 的解包与着色算法，将原版杀戮尖塔 2 UI 资产无损移植到浏览器端：

1. **原版九宫格（CSS `border-image`）**：
   - `hover_tip.png`（精确九宫格切片 `43 91 32 55`）：用于全部能力（Powers）、遗物、药水与附魔的实机悬浮框预览；
   - `dialogue_nine_patch.png`（切片 `28 27 28 27`）三色正片叠底变体：石板蓝（事件叙事卷轴）、猩红（`涂鸦`/`拼贴`/`解构`/`着火` 等 Affliction 附着框，与实机截图 1:1 呼应）、鎏金青铜（Boss 进阶恐惧强化）；
   - `combat_reticle.png`（48×48 四角镜像瞄准框）、`cursor_quill.png`（羽毛笔徽记）、`event_button.png`（含官方 `StsColors.blueGlow` `#78FFFE` 悬停辉光）、`top_bar/*` 与 `map/*` 鎏金节点图标。
2. **原版 YIQ HSV 卡框与多层实时卡牌渲染**：
   - 解析 `images/atlases/ui_atlas.sprites/card/*` 与 `materials/cards/{frames,banners}/*.tres`，通过 `apply_yiq_hsv`（原版 `shaders/hsv.gdshader` 精确移植）预渲染铁甲/猎手/机器人/无色/任务/古代全套卡框、肖像框、稀有度横幅、能量球与类型铭牌；
   - 前端将 63 张卡牌全部实时拼装为可交互原版卡面，**在右侧修改卡牌名称或描述时左侧/顶部原版卡面实时刷新**。
3. **原版官方字体全自托管（WOFF2，零外部 CDN）**：
   - 完整打包 `Kreon`（数字/耗能/英文正文）、`Spectral`（英文副标题）、`SourceCodePro`（占位符/代码键名）；
   - 使用 `fontTools` + `brotli` 将原版 `SourceHanSerifSC-Bold.otf`（24.1 MB）与 `SourceHanSerifSC-Medium.otf`（23.3 MB）按 **全模组 17 表汉字 + GB2312 一级常用字（`4,013` 码位）** 子集化为 `1.36 MB` / `1.33 MB` WOFF2，确保无论展示原文本还是贡献者新敲入常见中文都直出原版思源宋体。

### 2.2 全量 `4,336` 词条与「10 位 Boss 独立连续分区」设计

- **100% 覆盖全部 17 张本地化表（`4,336` 键，`570` 视觉实体组，`24` 分区）**；默认仅开放简体中文投稿，英文全量保留在每条左栏底部作只读对照参考；10 个 `IsVisibleInternal => false` 隐藏内部能力默认折叠，可通过左下角开关显隐。
- **单个 Boss 独立连续分区（10 位首领，合计 `690` 键）**：
  - 一幕：**始源雾菇**（`28`）、**放缩巨甲虫**（`26`）、**墓潮蛞蝓**（`32`）、**腐化之遗**（`23`）
  - 二幕：**盛碗虫族母**（`33`）、**活体巨岩**（`136`）、**人面塔**（`99`）、**渊墨巨蛸**（`74`）
  - 三幕：**想象之兽**（`133`，含全部 8 画风与 5 种附着）、**杰作 #A0002 日 · #A0003 月**（`106`，含 9 能力含新日月律与 3 附着）
  - 每个 Boss 均配有真实房间背景图 + 鎏金 Boss 地图徽章 + 顶部吸顶目录跳转条，按「遭遇战 → 进阶恐惧 → 本体/随从/招式 → 专属能力 → 专属附着 → 衍生卡牌 → 意图图注解（底部可折叠）→ 配置 UI（底部可折叠）」一气呵成连续阅读编辑，彻底消除跨框术语分裂。
- **非 Boss 内容连续聚合（`3,646` 键）**：
  - 精英与常规遭遇按幕/路线/物种聚合（如 **瓦库之余孽** 连续聚合其遭遇、2 能力、6 专属意图与 28 张指令牌；**餐车侍者** 聚合其 9 道菜肴牌）；
  - 职业/事件/任务牌、38 件遗物、38 瓶药水（含 12 款星光吧台特调）、9 种附魔、81 个奇遇事件（按幕与路线分 4 区，配微缩场景插画与原版对话卷轴）及章节/火堆/商店/设置界面。

### 2.3 社区协作与防坏文本机制

- **左现用 · 右提案与编辑**：右侧直接展示其他玩家提交的所有版本、按赞同数排序（已采纳版本金框置顶）、支持一键赞同/取消赞同、字级差异对照（Diff）、以及「以此为底稿修改」二次润色。
- **零门槛免登录 + 草稿箱批量提交**：首次提交填写署名昵称即可（自动存浏览器），右侧任意编辑自动存本地草稿箱，支持跨多个 Boss 改完后一键批量提交（`POST /api/submissions/batch`）。
- **实时 BBCode / `{DynamicVar}` 校验与快捷芯片**：自动解析原文全部 `{变量}` 与 `[颜色]` 标签，提供一键包裹/插入按钮；若漏写或拼错动态变量、括号未闭合或在 `cards.json` 中误用 `[blue]/[red]`，立即标红预警，并支持切换「实机示例值 / 占位符」两种实时预览模式。
- **管理员审核与本地无损写回**：登录后可在任意提案或全局待审队列一键「采纳（同键自动保持单一胜出版本）/ 驳回 / 删除」；随后在本地运行：
  ```powershell
  cd D:\Things\Things-Workspace\STS2_Things\services\text-contrib
  node --use-env-proxy scripts/pull-approved.mjs --dry-run
  node --use-env-proxy scripts/pull-approved.mjs --mark-merged
  ```

---

## 3. 衍生物与静态资产汇总

- 静态托管资产 `services/text-contrib/public/`：共 **`442` 个文件，`8.45 MiB`**（`catalog.json` 原文 `2.53 MB` / Gzip **`360.3 KB`**；2 份 WOFF2 思源宋体子集 `2.69 MB` + 4 份拉丁 WOFF2 `< 320 KB`；10 张 Boss 背景 + 10 枚鎏金 Boss 徽章 + 118 能力图标 + 63 卡图 + 38 遗物 + 38 药水 + 9 附魔 + 81 事件微缩插画 + 全套原版 UI 九宫格与 YIQ HSV 染色卡框）。
- 本地刷新命令（未来模组更新本地化文本后同步网站目录）：
  ```powershell
  python d:\Things\Things-Workspace\STS2_Things\services\text-contrib\scripts\build_assets_and_catalog.py
  wrangler deploy --config d:\Things\Things-Workspace\STS2_Things\services\text-contrib\wrangler.toml
  ```

---

## 4. 分层校验矩阵与诚实边界

| 校验项 | 结果 | 详情 |
| --- | --- | --- |
| `build_assets_and_catalog.py` 资产与覆盖校验 | **PASS** | `4,336/4,336` 键 `100%` 覆盖、`0` 缺失、`0` 重复、`0` 坏路径；`4,013` CJK 码位 WOFF2 子集完成 |
| `node --test tests/worker.test.mjs`（Miniflare + D1） | **8/8 PASS** | 覆盖建表幂等、投稿校验、变量预警、去重自动点赞、批量提交、投票切换、Cookie+CSRF/Bearer 鉴权、独占采纳、限流清理、CSP 与 `pull-approved.mjs` CRLF/LF 无损写回 |
| `node migrate.mjs --local` & `--remote` | **PASS** | 本地与远端 APAC D1 均返回 `reentrant: true, total_columns: 16` |
| 本地 Miniflare + Playwright 实机视觉回归 | **PASS** | 桌面 `1600×1000` + 移动端 `412×915` 共 9 景实拍，`0` 报错/`0` 坏图，修复卡牌内联换行、遭遇变量名、背景透出度与移动端目录栏吸顶 4 项细节后复检全绿 |
| 生产部署 `https://text.adnermo.online` 端到端冒烟 | **PASS** | `GET /api/health`、`GET /api/stats`、Bearer `/api/admin/me`、`POST /api/submissions` → 投票切换 `0→1` → `DELETE` 清理回滚至 `0` 条；Playwright 实访问生产域 `0` 控制台错误（已放行 Cloudflare Web Analytics 至 CSP）、`0` 坏图、6 组原版 WOFF2 字体全部加载 |
| `node --use-env-proxy scripts/pull-approved.mjs --dry-run` | **PASS** | 成功使用本机私有 `ADMIN_API_TOKEN` 鉴权连通 `https://text.adnermo.online` 并返回 `No approved submissions to pull.` |
| `python scripts/verify_project.py` | **PASS** | `STS2_Things source audit: PASS`（零违规、零 PCK 污染） |

> [!IMPORTANT]
> **后续使用提醒**：
> 1. 你的管理员登录口令与 `ADMIN_API_TOKEN` 已保存在本机私有文件 `C:\Users\adner\AppData\Local\STS2_Things\private\text-contrib-secrets.txt`（未提交到仓库，也未打印在聊天记录中）；
> 2. 在 Windows 开启本地代理时运行 `pull-approved.mjs` 请带上 Node 24 原生参数 `--use-env-proxy`；
> 3. 未来每次更新 `STS2_Things/localization/` 后，只需重跑 `build_assets_and_catalog.py` 与 `wrangler deploy` 即可增量同步线上基线文本。

---

## 5. 2026-12-09 手机端 UI 极简化重构更新（`ba223289-86ee-4640-b55a-e8be34c86382`）

针对手机小屏（`<= 900px`）响应「去掉非必要的东西、改得更简洁」，仅调整 `services/text-contrib/public/{index.html,styles.css,app.js}`，**桌面端（`> 900px`）零改动**，已部署上线至 **https://text.adnermo.online**：

![手机端 UI 极简化改前/改后实站 5 面板对比](../previews/text-contrib-mobile-clean-20261209.png)

### 5.1 手机端精简指标（`390×844` 真机视口实测）

| 区块 | 改前 | 改后 | 关键精简点 |
| --- | --- | --- | --- |
| 顶部导航栏 | `~148 px`（3 行换行） | **`50 px`（单行）** | 仅留 `☰`、`尖塔：琐事`、`⌕` 搜索触发、`✦ N`、`✎ N`；搜索条点击 `⌕` 按需下拉展开并去除原生重复 `×`；署名/管理/变量模式收纳进侧滑目录 |
| Boss / 分区头部 | `~265 px` | **`98 px`** | 去掉四角准星、长副标题与 3 个大指标方块，改为徽章 + 标题 + 单行计数摘要（`133 词条 · 0 社区提案 · 0 赞`） |
| 本区子目录跳转 | `~295 px`（5 行折行） | **`45 px`（单行横滑）** | 短标签胶囊（`遭遇 / 进阶 / 本体招式 / 能力 / 附着 / 卡牌`）横向滑动，首条词条从 `y = 305 px` 起直接落入首屏 |
| 词条阅读流 | `~720 px/条` | **`121 px/条`** | 隐藏技术键名、原始代码/复制按钮、英文副标、冗余类型标签与卡面注释；**默认仅展示原版九宫格中文框 + 已有社区提案（可直接点赞）**；英文对照与编辑区改为按需点按 `EN` / `✎ 改写` 就地展开，且未改动时不误记草稿 |
| 侧滑分类抽屉 | `top: 62px` 与多行顶栏重叠 | **`top: 0` 全高 `100dvh`** | 独立顶栏 `尖塔手抄本 · 目录` + `✕` 关闭按钮、单行横滑筛选、底部 `[匿名旅人]` / `[管理]`，一屏直览全部 10 位 Boss |

### 5.2 校验结果

- `node --test services/text-contrib/tests/worker.test.mjs`：**8/8 PASS**
- 本地 Miniflare + Playwright 手机端（`390×844`）6 场景 + 桌面端（`1600×1000`）回归：**PASS**（`overflowX: 0`，桌面端 `0` 手机元素泄漏）
- 线上 **`https://text.adnermo.online`** Playwright 真机视口与桌面端实站巡检：**PASS**（`HTTP 200`、`0` 报错、`0` 破图、6 组原版 WOFF2 字体全部加载）
- `python scripts/verify_project.py`：**PASS**

---

## 6. 2026-12-09 v2.0.0 单项专注型工作台与分区创意展示架构升级（`0025e030-a51d-4e84-9d2d-6fa8f683d2b7`）

响应「改为单项专注型、大类别 → 各 Boss → 各部分级联选择、同屏仅展示 1 个原版条目与修改框、支持投票『当前文本挺好』、下方开设分区创意展示并支持点赞/点踩/评论」需求，完成前后端全栈升级并无损迁移远端 APAC D1：

![尖塔：琐事文本共创工坊 v2.0 单项专注与分区创意展示 6 面板实拍](../previews/text-contrib-focus-v2-20261209.png)

### 6.1 核心变更一览

1. **顶部三级阶梯导航（去掉常驻左侧栏，页面居中更专注）**：
   - **第一级（大类别）**：`首领 Boss` / `精英与遭遇` / `卡牌与道具` / `奇遇事件` / `章节与界面`；
   - **第二级（各 Boss / 具体分区）**：`首领 Boss` 下 2×5 陈列全部 10 位首领及鎏金地图图标与幕次标识（手机端单行横滑）；
   - **第三级（各个部分）**：按选中 Boss/分区动态展开其下全部部分（如 `想象之兽` 下的 `遭遇 / 进阶 / 本体招式 / 能力 / 附着 / 卡牌 / 意图图 / 配置`）。
2. **单项专注工作台（同屏严格仅 1 条原版 + 1 个修改框）**：
   - 配 `[← 上一条]`、`条目下拉选择器（按实体分组 + 搜索/状态筛选）`、`[下一条 →]`、`[下一条未评 ⏭]` 与进度条，支持 `Alt + ←/→` 快捷键与 URL Hash 深链（`#<zoneId>/<part>/<entryId>`）；
   - 左侧原版区保留全套原版九宫格（`hover_tip.png` / 三色 `dialogue_panel`）、实时原版卡面渲染、事件微缩场景、英文对照，并新增醒目 **`👍 当前文本挺好 (N)`**（`POST /api/endorsements/toggle`，点击认可/撤销并停留当前条）；
   - 右侧仅放当前条目的专属修改框，编辑即实时联动左侧卡面预览、校验 `{DynamicVar}` / BBCode 并仅在真正改动后存入本地草稿箱。
3. **下方「分区创意展示」（支持点赞、点踩与评论）**：
   - 默认聚合展示整个当前分区（如当前 Boss 全部提案），提供 **`本区全部 / 当前部分 / 当前条目`** 三档范围切换与 **`净赞最高 / 最新提交 / 热议评论`** 三档排序；
   - 每张社区创意卡片支持点击条目徽章一键跳回聚焦、**`▲ 赞 (N)`** / **`▼ 踩 (N)`** 原子切换与净赞展示、**`💬 评论 (N)`** 内联讨论串（免登录凭昵称即可发言，管理员可一键删除评论）、`对比差异` 与 `以此改写`。
4. **D1 v2 无损迁移与 Worker v2.0.0 扩展**：
   - [schema.sql](../../services/text-contrib/schema.sql) & [migrate.mjs](../../services/text-contrib/migrate.mjs) 幂等新增 `entry_endorsements`、`submission_comments` 两张表，为 `submissions` 新增 `upvotes_count` / `downvotes_count` / `comments_count`，为 `submission_votes` 新增 `vote (+1/-1)`，远端实跑 `--remote` 返回 `added_columns: 4, reentrant: true`；
   - [worker.js](../../services/text-contrib/worker.js) 升级 `POST /api/submissions/:id/vote`（支持 `direction: 1 | -1 | 0` 且向下兼容旧调用），新增 `POST /api/endorsements/toggle`、`GET /api/endorsements`、`GET/POST /api/submissions/:id/comments`、`DELETE /api/admin/comments/:id` 及删提案级联清评论，保持 `pull-approved.mjs` 100% 兼容。

### 6.2 v2.0.0 全栈验收矩阵

| 校验项 | 结果 | 详情 |
| --- | --- | --- |
| `node --test services/text-contrib/tests/worker.test.mjs` | **12/12 PASS** | 含 v1→v2 迁移与回填幂等、赞/踩/清除切换、认可投票、评论 CRUD + CSRF 管理删评 + 级联清理 |
| `node migrate.mjs --remote`（远端 APAC D1） | **PASS** | `added_columns: 4 (3 submissions + 1 vote), total_columns: 19, reentrant: true` |
| 本地 Miniflare v2 + Playwright（`1600×1000` + `390×844`） | **PASS** | 全流程实测 10 景（三级导航、条目挑选器、认可投票、赞/踩/评论、三档范围、实时卡面、手机端菜单与单行 `51px` 顶栏），`0` 错 `0` 破图 `0` 溢出 |
| 线上 `https://text.adnermo.online` 生产 v2.0.0 端到端冒烟 | **PASS** | `/api/health` `2.0.0`、认可切换 `1→0`、投票 `-1→+1`、评论发表 + 管理删评 + 删提案回滚至 `0` 条；实访问桌面 & 手机均 `0` 错 `0` 破图 `0` 溢出，6 组原版 WOFF2 字体齐备 |
| `python scripts/verify_project.py` | **PASS** | `STS2_Things source audit: PASS` |

---

## 7. 2026-12-09 原版《杀戮尖塔 2》图鉴化视觉重铸（`2ded2902-649f-4a3a-9a2b-d1d3acd374c5`）

针对「再杀戮尖塔 2 风格化一点，当前 AI 味太浓了」反馈，系统盘点本机 `STS2-V111` 全部原版图集与 Godot 界面样式，扩展 [build_assets_and_catalog.py](../../services/text-contrib/scripts/build_assets_and_catalog.py) 提取 `124` 份原版 UI 资产（总计 `2.17 MiB`），彻底替换全部通用暗色 SaaS 卡片边框、圆角胶囊与 Unicode Emoji：

![尖塔：琐事词典共创原版杀戮尖塔 2 图鉴化重铸 6 面板实拍](../previews/text-contrib-sts2-skin-20261209.png)

### 7.1 去 AI 味与原生 STS2 贴图替换清单

1. **原版星空石板底图与原生游戏指针**：整页背景替换为无缝拼接的 `glory_00` 暗青裂纹石板星空 + 柔和塔心琥珀云晕（`bg_spire_sky.webp`）；桌面端启用游戏原生 32×32 金色指针（`cur_default.png` / `cur_pointer.png` / `cur_quill.png`）。
2. **全量原生九宫格石板、羊皮卷轴与手绘按钮**：
   - 顶栏直接套用游戏 `top_bar.tres` 锯齿青灰石栏（`top_bar_bg.png`）与 `top_bar_char_backdrop` 槽位框；
   - 外框与创意卡片套用 `reward_panel_dark.png` / `reward_panel.png` 凿刻石板、弹窗套用 `popup_vertical_slate.png`、评论区套用 Bestiary `dialogue_panel_teal.png`（`#28454F`）；
   - 三级页签与筛选套用 `settings_tab_idle.png` / `settings_tab_active_gold.png`（`#EFC851`）/ `settings_tab_active_cyan.png`（`#B1F8FF`）；
   - 翻页按钮套用 `reward_skip_button.png` 尖角六边形青石、「当前文本挺好」套用 `event_button.png` → `event_button_endorsed.png` 八角青瓷按钮、提交/发表/清空/删改套用 `btn_ribbon_gold.png` / `btn_ribbon_teal.png` / `popup_cancel_btn.png` 手绘布带；
   - 分区创意展示以 `reward_banner.png` 卷边羊皮卷轴领衔，卡牌预览叠加 `relic_inspect_frame.png` 鎏金雕花角框，页脚快捷键与勾选框复用 `keyboard_keycap.png` 与 `checkbox_ticked/unticked.webp`。
3. **100% 零 Unicode Emoji 与精简原版风味文案**：全部 `👍 💡 💬 ✦ ★ ✎ ✓ ✕ ⚠ 🗑 🛡 ⌕ ☰ ← → ▲ ▼ ▾ ⏭` 均替换为 `STS2-V111` 原版手绘图标（`thumb_up/down`、`energy_star`、`dialogue` 气泡、`ftue_popup` 小灯泡、`cursor_quill`、`cursor_inspect`、`block`、`language_warning`、`delete_button`、`settings_tiny_left/right_arrow`、`stats_questionmark` 等），同步清理英文 SaaS 标头与冗长占位提示。

### 7.2 验收结果

- `69/69` 静态引用的原版资产全部命中（`Missing: []`），`0` 残留 Emoji、`0` 外链、`0` 内联脚本；
- 本地与线上 **`https://text.adnermo.online`** 桌面（`1600×1000`）+ 手机（`390×844`，单行锯齿顶栏 `52px`）实站冒烟与 Playwright 视觉验收全绿（`0` 错、`0` 破图、`0` 横向溢出、`6` 组原版 WOFF2 字体齐备）；
- `python scripts/verify_project.py`：**PASS**
