# 遗物与药水画风规范及原文提示词全量入库交付

> 交付日期：`2026-12-07`  
> 改动性质：**纯文档、`source_assets/` 提示词归档与无密钥离线参考板工具**（零 C# / 本地化 / 运行时贴图改动，不增大 PCK 体积，未安装至 Steam `mods/`）。

按用户确认的「**只要能还原当前最佳画风 + 双 `docs` 规范 + 逐件 `prompt.txt` + 接入 `AGENTS`/Skill 路由**」方案，已将《尖塔：琐事（`STS2_Things`）》当前实证最佳的**遗物**（`2026-12-06` 无线哑光干水粉基准）与**药水**（`2026-12-03/04` `v6` 去描边 `2×2` 原版板 + `~42°` 原生倾角基准）完整提示词、规范文档、共享模板与离线参考板生成脚本整理入库。

---

## 一、成品（Finished Artifacts）与画风锚定预览

````carousel
![遗物画风锚定：8 件重绘遗物 vs 8 件官方原版遗物 1:1 穿插及 52px 模拟顶栏](../previews/relics_restyle_8_20261206/compare_8redrawn_vs_vanilla_20261206.png)
<!-- slide -->
![药水画风锚定（池药水）：21 瓶重绘 vs 原版 256×256 交错对照及 60px HUD 栏位](../previews/potions_vanilla_restyle_20261204/potions-21-vs-vanilla-v2.png)
<!-- slide -->
![药水画风锚定（新增 4 瓶）：深底 / 亮底 / 60px HUD 对照](../previews/potions_new4_20261204/compare_new4_vs_vanilla.png)
<!-- slide -->
![药水画风锚定（v6 事件药水 13 瓶）：4 款独立基底 vs 原版对比](../previews/journey_bar_switchbox/potions-v6-vanilla-audit.png)
````

### 核心新增与更新清单

| 路径（相对仓库根） | 作用 |
| :--- | :--- |
| [`docs/relic-art-guidelines.md`](../relic-art-guidelines.md) | 遗物专项规范：`NRelic` 五件套合同、五大画风铁律、按品类原版参考选型表、可复用提示词模板、翻车纠偏表、打包自审流、全 38 现役 + 2 退役索引 |
| [`docs/potion-art-guidelines.md`](../potion-art-guidelines.md) | 药水专项规范：`NPotion` 五件套合同、`v1–v5 → v6` 失败根因复盘、五大铁律、`SHARED_DNA` 原文 + `SUBJECT` 槽位公式、按职业 `2×2` 配板、`--keep-painted-glass` 说明与全 38 瓶（29 款）100% 索引 |
| [`scripts/build_vanilla_icon_ref_board.py`](../../scripts/build_vanilla_icon_ref_board.py) | 零网络、零密钥离线工具：泛洪剥除 `STS2-V111` 遗物 `10px RGBA(0,0,0,128)` / 药水 `8px RGBA(0,0,0,127)` 程序外影并拼出零文字 `#181c22` 参考板 |
| [`source_assets/relics/SHARED_STYLE_TEMPLATE.txt`](../../source_assets/relics/SHARED_STYLE_TEMPLATE.txt) | 遗物可复用无线干水粉提示词纯文本模板 |
| [`source_assets/potions/SHARED_DNA.txt`](../../source_assets/potions/SHARED_DNA.txt) | 药水 `2026-12-04` 终版 `SHARED_DNA` 逐字原文纯文本底座（含 `v6` 差异说明） |
| `source_assets/potions/<slug>/prompt.txt`（**25** 份） | 21 瓶重绘 + 4 瓶新增池药水的完整逐字原文（`SHARED_DNA + SUBJECT`）与复现命令头注 |
| `source_assets/events_bar_switchbox/prompts/*.txt`（**6** 份） | 4 款 `v6` 事件药水基底（覆盖 13 瓶事件药水）+ 2 件信号楼遗物（`超速罚单`/`星轨时刻表`）终稿逐字原文 |
| `source_assets/relics/<slug>/prompt.txt`（**11** 份） | 8 件 `2026-12-06` 重绘遗物 + `余香瓶塞` + 2 件已退役（`沉铅牌夹`/`顺手暗牌`，明确标注 `RETIRED`）逐字原文 |
| [`source_assets/relics/README.md`](../../source_assets/relics/README.md) & [`source_assets/potions/README.md`](../../source_assets/potions/README.md) | 补齐逐件 `prompt.txt` 链接、共享模板入口、离线参考板命令与最新英文译名对齐（`Ember Pact`/`Severed Sleeve`/`Claim Ticket`） |
| [`AGENTS.md`](../../AGENTS.md) & [`docs/README.md`](../README.md) | 在项目制作规则与文档目录登记两份专项规范与本交付报告 |
| [`source_assets/production_skill/sts2-things-production/references/art.md`](../../source_assets/production_skill/sts2-things-production/references/art.md) | 补充「遗物」「药水」两条风格基准路由，并同步至工作区 `.agents/skills/sts2-things-production/references/art.md` |

---

## 二、设计（Design & Specs）与覆盖边界

- **药水覆盖率 — `38 / 38` 瓶（`29 / 29` 款独立原画，`100%`）**：通过纯静态 `ast.parse` 从 `2026-12-03/04` 终版生成脚本提取逐字字符串（含 `things_lancet_vinegar` 定向修嘴终版及 `v6` 4 张 `2×2` 配板定义），未执行任何外部脚本或网络请求。
- **遗物覆盖率 — 现役 `11` + 退役 `2` 无线水粉原文 ＋ `10` 早期旧 `.txt`**：
  - 完整收录代表当前最佳画风的 `2026-12-06` 8 件重绘遗物与 `2026-12-03` 2 件极简纸票/书册范例（`超速罚单`/`星轨时刻表`），外加 `余香瓶塞` 与 2 件退役稿；
  - 保留既有 10 份 `2026-10/11` 早期有黑描边 `.txt` 原位不动，在规范与 `README` 中明确标为**画风条款已废弃、仅作主题意象参考**；
  - 早期 15 件老遗物无线重绘（母版齐全）与其余 12 件第三幕事件遗物的生图原文在本地历史会话日志中未留存，文档如实注明，后续重绘直接套用 `SHARED_STYLE_TEMPLATE.txt` 即可稳定还原同画风。
- **安全脱敏与可移植性**：
  - 严格剔除历史脚本中出现过的 API Key、第三方代理域名与环境变量凭证；
  - 将提示词内失效的本机绝对路径（`C:/Users/.../scratch/...`、`D:/Things/Things-Workspace/STS2-V111/`）统一替换为 `<PATH_TO_VANILLA_RELIC_REF_BOARD.png>` / `<STS2-V111>/` 占位符，并在文件头注给出 `scripts/build_vanilla_icon_ref_board.py` 一键重建命令；全部美术/造型/配色措辞保持 100% 原文。

---

## 三、衍生物（Derivatives & Intermediate Assets）

- 新增离线工具 [`scripts/build_vanilla_icon_ref_board.py`](../../scripts/build_vanilla_icon_ref_board.py)，已分别实测生成：
  - `12` 件 `4×3` 去描边遗物参考板（`1092×824`）；
  - `4` 件 `2×2` 去描边药水参考板（`556×556`）；
  - 两张实测输出均存放在会话临时 `scratch/`（未污染仓库），并经实图目检确认：`10px/8px` 外黑边与 `blood_potion` 拉环/`lantern` 提梁/`anchor` 环孔剥除干净，同时完整保留 `block_potion` 与 `kings_courage` 的暗灰半透玻璃上腔。
- **动画 GIF 说明**：本轮为纯文档、提示词文本与静态离线参考板脚本归档，不涉及骨骼动画、着色器或战斗 VFX，无需导出循环 `.gif`。

---

## 四、校验结果

- **敏感词与路径泄露扫描**：全部 53 个新增与修改文件扫描 `sk-*`、第三方代理域名、API Key 环境变量名、`Bearer` Token 与本机用户名路径 -> **`0` 命中**。
- **Markdown 相对链接与 `prompt.txt` 存在性校验**：全部新增/编辑 `.md` 内 **176** 条实际相对链接逐一解析 -> **`176 / 176`（`100%`）存在**（`AGENTS.md` 原有行内代码示例 `![说明](绝对路径)` 除外）。
- **双份 `art.md` 一致性校验**：`source_assets/production_skill/.../art.md` 与 `.agents/skills/.../art.md` 逐字节一致。
- **仓库审计**：`python scripts/verify_project.py` -> **`PASS`**。
- **未改动项**：未触碰工作区既有并发修改的 5 个怪物/骨骼文件，未重编 DLL/PCK，未安装至 Steam `mods/`。
