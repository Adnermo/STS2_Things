# 项目规则

## 发布规则

- 每次获准发布本模组的 Steam 创意工坊更新，必须同步对应源码到 GitHub，发布同版本 GitHub Release，并通过 `scripts/publish-r2-release.ps1` 上传同版本整合包与单文件至 Cloudflare R2 个人网盘（`https://pan.adnermo.online`）；GitHub 与 R2 网盘同步均包含在该次发布授权内，无需另行询问。
- 三端使用同一版本、对应源码提交／标签和同一套已验证运行文件。GitHub Release 附统一 ZIP、SHA256 校验文件与更新说明；R2 个人网盘同步同一套 ZIP、拆包单文件、校验文件与更新说明并更新 `latest` 指向；具体核验按 [发布准则](source_assets/production_skill/sts2-things-production/references/delivery.md)执行。
- **对外更新日志简洁规范（Steam 创意工坊 & GitHub Release）**：面向玩家撰写，内容力求简洁直白，只需说明**更新/调整了什么内容**以及**修复了什么问题**；**不要**写明具体代码改动（不出现类名、方法名、Harmony 补丁／Hook 名称、文件路径、着色器名、内部变量、协议实现细节、F2 报告哈希或探针断言数）。技术实现、根因排查与验证明细一律留存于仓库 `docs/reports/`、`docs/deliverables/` 与 `git commit` 中。
- 只有核实 Steam 更新、GitHub Release 与 R2 个人网盘均成功后，才算本次发布完成，并交付三端链接（Steam 创意工坊、GitHub Release、最新版本的个人网盘直链 `https://pan.adnermo.online/STS2_Things/v<版本>/` 与 `latest`）。单端失败时说明已完成与待完成部分，继续处理已授权的同步工作。

## 制作规则

- 制作或修改怪物、场景、卡牌、能力、事件、地图以及构建交付时，先读取 [个人制作规范 Skill](source_assets/production_skill/sts2-things-production/SKILL.md)，按其中路由读取本轮相关细则。当前用户指令和最新确认优先。
- 制作或调整怪物原画、画风提示词与骨骼切分前置规范时，先阅读 [怪物画风规范](docs/monster-art-guidelines.md) 与 [sts2-monster-art](file:///C:/Users/adner/.gemini/config/skills/sts2-monster-art/SKILL.md)。
- 制作或调整战斗背景原画、画风提示词与多画幅站位验收时，先阅读 [战斗背景美术规范](docs/background-art-guidelines.md) 与 [sts2-background-art](file:///C:/Users/adner/.gemini/config/skills/sts2-background-art/SKILL.md)。
- 制作或调整事件插画、留白与事件界面排版时，先阅读 [事件美术规范](docs/event-art-guidelines.md)；**除非用户明确指定提示词生图**，否则默认走项目自研 **Anima 双风格事件 LoRA 管线**（`@sts2_ev_min` v5 / `@sts2_ev_scenic` v4-R6，见 [source_assets/event_lora_training/README.md](source_assets/event_lora_training/README.md)），并按两阶段门控与 `3440 × 1616` 构图基准交付。
- 制作或调整事件机制、选项、文案时，先阅读 [事件设计规范](docs/event-design-guidelines.md)。
- 制作或调整遗物原画、画风提示词与图集打包时，先阅读 [遗物画风与提示词规范](docs/relic-art-guidelines.md)（纯平 `#181c22` 单连通 100% 无线哑光干水粉 + 官方一手参考板 + `scripts/build_relic_art.py`）。
- 制作或调整药水原画、画风提示词与图集打包时，先阅读 [药水画风与提示词规范](docs/potion-art-guidelines.md)（去描边 `2×2` 官方原版板 + 原生 `~42°` 顺时针倾角 + 扁平 2D 气泡 + `scripts/build_potion_art.py --lineless-dark-bg --keep-painted-glass`）。

## 交付规则（每次研发必守）

- 每次完成制作、改造或精修内容（怪物、形态、背景、卡牌、事件、遗物、能力、特效、UI 等）并完成核验后，实行**双轨同步交付**（仓库归档 + Antigravity 侧边栏 Artifact）：
  - **轨道 1 · 仓库归档**：交付一份面向审阅的 Markdown 报告至 `docs/deliverables/`（问题排查、数据审计或运维故障调查归档至 `docs/reports/`），在 [文档目录](docs/README.md) 中维护对应分类入口，并将本轮静态预览图、衍生物图与循环 `.gif` 落盘至 `docs/previews/`（文档内用相对路径嵌入）。
  - **轨道 2 · Antigravity 侧边栏 Artifact 总结条**：同步在当前会话的 Artifact 目录（`<appDataDir>/brain/<conversation-id>/`）使用 `write_file` 创建本回合交付总结 `.md`（如 `<主题>_delivery.md`），并显式传入 `ArtifactMetadata`（`UserFacing: true`、`RequestFeedback: false`、清晰多行 `Summary`），使回复下方显示可点击卡片并在右侧边栏直接打开本回合总结。
    - 凡要在 Artifact 中内嵌展示的截图、衍生物总览或动画 `.gif`，必须**先复制到该 Artifact 目录**再以绝对路径嵌入（`![说明](绝对路径)`），确保侧边栏完整显示图片与动图；
    - 生成 UserFacing Artifact 后，聊天回复正文保持简洁，不再重复复述全文，仅点明结论、指向 Artifact 与仓库归档路径及剩余边界／待确认事项（若当前客户端无 `ArtifactMetadata` 能力，则降级为仅轨道 1）。
- 报告正文必须完整涵盖四要素：
  1. **成品（Finished Artifacts）**：最终合入运行时的效果定格预览（实机或离屏探针全景）与核心源码／产物清单；
  2. **设计（Design & Specs）**：创作与改造动机、美术／构图规范、色板与参数口径、状态机及动效编排；
  3. **衍生物（Derivatives & Intermediate Assets）**：本轮产出的全部中间与配套衍生物汇总及预览图（如 Spine 分件贴图、皮肤图集对照、`*_flow` 流场图、VFX 序列／色阶带、配饰印记、着色器、辅助生成脚本与关键定格）；
  4. **动画渲染 GIF**：凡涉及骨骼动画、形态切换、着色器脉冲／转场、战斗特效、UI 扫光／故障动效或手牌流转，**必须真实渲染导出循环 `.gif` 动图**（随静态预览／衍生物图一并落盘至 `docs/previews/`，并同步复制到 Artifact 目录用于侧边栏嵌入），导出后须按解码实图复核清晰度与排版。
