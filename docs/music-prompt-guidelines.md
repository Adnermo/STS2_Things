# 《杀戮尖塔 2》原版音乐风味与 Suno 提示词制作规范

> 归档日期：`2026-12-05`  
> 数据依据：8 条历史 Suno 分享链接的完整提示词提取（`#8` 最老 → `#1` 最新，其中 `#1` 与 `#8` 经截图逐字复核，`#2–#7` 经 `suno.com` 页面 DOM 提取）、`STS2-V114.0/banks/desktop/*.bank` 全量目录扫描、20 段代表性音频直接试听（主菜单、商店、4 幕常规/探索、精英、全部 11 首原版 Boss 及 5 首库内 Suno 母带），以及 39 条音轨的定量声学分析（30 条原版 + 9 条库内 Suno 母带）。

---

## 一、历史 Suno 母带与 8 条分享链接留档

### 1. 库内原始 Suno 母带索引（[`source_assets/music/`](../source_assets/music/)）

> 母带 WAV 内的 `LIST/INFO` 与 `C2PA` 溯源块仅保存 Suno `id`（`contentId`）与创建时间，不含 prompt/lyrics。可通过 `https://suno.com/song/<id>` 回溯原曲。

| 曲目 / 母带 | 处理脚本记录的 `Downloads` 原文件名 | Suno 创建时间 (UTC) | Suno `id` |
| --- | --- | --- | --- |
| [`depths/depths_bgm2_master.wav`](../source_assets/music/depths/depths_bgm2_master.wav) | `BGM2.wav` | `2026-11-17T19:37:38Z` | `e7e8c1f2-4a34-4215-ba39-23f15c5e1137` |
| [`depths/depths_bgm1_master.wav`](../source_assets/music/depths/depths_bgm1_master.wav) | `BGM1.wav` | `2026-11-17T19:38:00Z` | `fdd37f4f-8c63-4ae5-b4b9-a66ae44e4c0f` |
| [`bowlbug_progenitor/bowlbug_progenitor_boss_master.wav`](../source_assets/music/bowlbug_progenitor/bowlbug_progenitor_boss_master.wav) | 同 `human_face_tower/Subterranean_Siege_master.wav` | `2026-11-17T18:56:06Z` | `aa299a50-0108-484a-b507-14061390f0d4` |
| [`origin_fogmog/origin_fogmog_boss_master.wav`](../source_assets/music/origin_fogmog/origin_fogmog_boss_master.wav) | `02_act1_the_kin.wav` | `2026-11-19T05:58:22Z` | `21114b6a-80ed-43df-9667-4643cef9bc39` |
| [`scale_beetle/scale_beetle_boss_master.wav`](../source_assets/music/scale_beetle/scale_beetle_boss_master.wav) | `02_act1_the_kin(1).wav` | `2026-11-19T05:59:38Z` | `9789644e-6139-44b5-98fe-6508e39436d4` |
| [`cave_god/cave_god_boss_master.wav`](../source_assets/music/cave_god/cave_god_boss_master.wav) | `09_act3_the_queen.wav` | `2026-11-19T11:10:53Z` | `04ea9cb6-d629-4ef2-a332-88811f3ec09b` |
| [`human_face_tower/human_face_tower_boss_master.wav`](../source_assets/music/human_face_tower/human_face_tower_boss_master.wav) | `09_act3_the_queen(2).wav` | `2026-11-19T11:20:17Z` | `0860a9e4-9663-4903-b98c-3ac8860fe7c9` |
| [`abyssal_inkmaw/abyssal_inkmaw_boss_master.wav`](../source_assets/music/abyssal_inkmaw/abyssal_inkmaw_boss_master.wav) | `05_act1b_waterfall_giant.wav` | `2026-11-20T14:15:57Z` | `40ba2363-cd98-4f42-ad8f-f35253453438` |
| [`gravetide_slug/gravetide_slug_boss_master.wav`](../source_assets/music/gravetide_slug/gravetide_slug_boss_master.wav) | `Dockyard Rot.wav` | `2026-11-22T09:57:45Z` | `503cf780-97ef-4db9-a769-a0863c41b6ff` |

配套裁剪/循环脚本：
- [`tools/BossMusic/prepare_overgrowth_boss_music.py`](../tools/BossMusic/prepare_overgrowth_boss_music.py)
- [`tools/BossMusic/prepare_act2_boss_music.py`](../tools/BossMusic/prepare_act2_boss_music.py)
- [`tools/DepthsMusic/prepare_depths_music.py`](../tools/DepthsMusic/prepare_depths_music.py)
- [`tools/HumanFaceTowerRig/prepare_music.py`](../tools/HumanFaceTowerRig/prepare_music.py)
- [`scripts/build_gravetide_audio_assets.py`](../scripts/build_gravetide_audio_assets.py)
- 原版 10 首 Boss 参考音频：[`build/vanilla_boss_refs/`](../build/vanilla_boss_refs/)

### 2. 8 条 Suno 分享链接时间线（最老 `#8` → 最新 `#1`）

> `#4`（`05_act1b_waterfall_giant`）和 `#2`（`08_act2_the_insatiable`）无模型版本号与滑块参数，属于上传到 Suno 的**原版参考音频本体**，其 Styles 仅为 Suno 自动反推描述。

| 序号 | 时间 (UTC+8) | 类型 | 标题 / 对应曲目 | 模型 / 时长 | 关键滑块参数 | 排除词数 |
| :---: | :--- | :--- | :--- | :---: | :--- | :---: |
| **#8**（最老） | `2026-11-19 13:57` | 生成曲 | `02_act1_the_kin`（即库内 `origin_fogmog_boss_master.wav`） | `V6` / `1:56` | `Weirdness 33%` · `Style 79%` · **`Audio 52%`** · `Variety Off` | 12 |
| **#7** | `2026-11-19 18:32` | 生成曲 | `09_act3_the_queen`（同批衍生洞神/人面塔） | `V6` / `2:37` | `Weirdness 33%` · `Style 76%` · `Variety Off` | 12 |
| **#6** | `2026-11-19 18:47` | 生成曲 | `09_act3_the_queen`（**无正向词，纯排除词**） | `V6` / `2:33` | `Weirdness 33%` · `Style 76%` · `Variety Off` | 12 |
| **#5** | `2026-11-19 18:47` | 生成曲 | `09_act3_the_queen`（与 `#7` 同词 reroll） | `V6` / `1:48` | `Weirdness 33%` · `Style 76%` · `Variety Off` | 12 |
| **#4** | `2026-11-20 22:04` | **上传原曲** | `05_act1b_waterfall_giant` | 无 / `2:01` | 无（自动反推误判为 EDM） | 0 |
| **#3** | `2026-11-20 22:07` | 生成曲 | `05_act1b_waterfall_giant`（同批衍生渊墨巨蛸） | `V6` / `1:44` | `Weirdness 36%` · `Style 72%` · `Variety Off` | 26 |
| **#2** | `2026-11-22 17:54` | **上传原曲** | `08_act2_the_insatiable` | 无 / `2:05` | 无（自动反推 `cinematic/epic`） | 0 |
| **#1**（最新） | `2026-11-22 17:54` | 生成曲 | `Dockyard Rot`（同批衍生 `gravetide_slug_boss_master.wav`） | `V6` / `1:57` | `Weirdness 35%` · `Style 75%` · `Variety Off` | 27 |

#### 提示词原文留档

- **#8** `https://suno.com/s/sx78uOodnC3PBBvz`（UUID `21114b6a-80ed-43df-9667-4643cef9bc39`，Lyrics: `[Instrumental]`）
  - 正向：`dark fantasy roguelike boss score inspired by ominous chamber symphony, eerie mushroom forest ritual tension, urgent minor strings and bassoon counterpoint, crisp timpani and hollow wood percussion, cold shimmering chimes, original new dark minor melody, warped subtle acoustic warmth, instrumental`
  - 排除：`-vocals, -choir, -singing, -electric guitar, -heavy metal, -EDM, -dubstep, -drum kit, -cheerful major key, -bright marching band, -anime opening, -lo-fi vinyl crackle`
- **#7** `https://suno.com/s/F26coNzwQmJWaUhV`（UUID `125da968-3d2f-4de8-a0a3-63ecde394228`，Lyrics: `[Instrumental]`）& **#5** `https://suno.com/s/o6nSIhUXHK53MZfq`（UUID `4e1fd387-d833-4026-aa7e-3043dfe9a34c`，完全同词）
  - 正向：`dark fantasy roguelike hive matriarch boss score, brooding pipe organ chords with frantic swarming tremolo strings, venomous contrabassoon and sharp woodwind counterpoint, crisp hollow bone and timpani percussion, unsettling regal insectoid majesty, relentless shifting rhythm, original new dark minor melody, natural acoustic chamber hall mix, instrumental`
  - 排除：`-electric guitar, -rock drums, -synth bass, -EDM, -choir vocals, -singing, -major key, -heroic adventure, -bright brass fanfare, -anime opening, -trailer braams, -lo-fi vinyl crackle`
- **#6** `https://suno.com/s/cJPq602sBkWXIbSJ`（UUID `c642c0ff-3a32-4ae6-a847-bbfc9bdc4bda`，Lyrics: `[Instrumental]`）
  - 正向：**（空）**
  - 排除：同 `#7`
- **#4** `https://suno.com/s/MRSkuOsvbrZ43hhp`（上传原曲 `05_act1b_waterfall_giant`）
  - Suno 自动描述：`An electronic dance instrumental featuring synthesizer, drum machine, and bass; energetic`
- **#3** `https://suno.com/s/XrtygKGOzDDykQSK`（UUID `93b0b7b6-03eb-485e-b7c4-9da1d4894a1e`，Lyrics: **空**）
  - 正向：`heavy dark subterranean leviathan boss score, 102 BPM relentless surging low cellos and contrabass ostinato, colossal wet cavern bass drums and thunderous timpani slams, ominous low trombones and contrabass tuba blasts from the abyss, jagged dissonant viola swells, suffocating black water dread, stark minimalist dark classical orchestration, deep wet stone vault acoustics, instrumental`
  - 排除：`-pirate, -sea shanty, -accordion, -swashbuckling, -pipe organ, -flute, -piccolo, -oboe, -clarinet, -playful, -whimsical, -cartoon, -disney, -harry potter, -pizzicato, -bouncy violin, -heroic, -major key, -choir vocals, -electric guitar, -metal, -synth bass, -EDM, -dubstep, -rock drums, -lo-fi`
- **#2** `https://suno.com/s/qnMSqMsWOF20XEd2`（上传原曲 `08_act2_the_insatiable`）
  - Suno 自动描述：`A cinematic instrumental featuring brass, strings, and percussion; epic`
- **#1** `https://suno.com/s/URpuSG7yY3Aojn3H`（UUID `6ecd799d-dddd-49f3-b0c5-2821b9d3268a`，Lyrics: `[Instrumental]`）
  - 正向：`heavy grotesque dark orchestral boss score, 96 BPM lurching slithering march, viscous sliding contrabass and gnarled low cello ostinato, raspy muted trombones and snarling tuba groans, wet thudding low drums, sparse hollow bone rattles and dull timpani slams, creeping chromatic viola dread, decaying subterranean dockyard rot, ravenous swarming menace, dry dark acoustic chamber hall mix, instrumental`
  - 排除：`-pipe organ, -flute, -piccolo, -oboe, -clarinet, -playful, -whimsical, -cartoon, -disney, -harry potter, -pirate, -sea shanty, -heroic, -triumphant, -major key, -upbeat, -bouncy violin, -pizzicato, -choir vocals, -singing, -electric guitar, -metal, -synth bass, -EDM, -dubstep, -rock drums, -lo-fi`

---

## 二、提示词演变复盘

### 有效进化
1. **去除泛化标签**：从 `#8/#7/#5` 的 `dark fantasy roguelike`、`original new dark minor melody` 进化为 `#3/#1` 的具体声部与演奏法。
2. **显式锁定 BPM 与步态**：`#3` 引入 `102 BPM relentless surging ... ostinato`，`#1` 细化为 `96 BPM lurching slithering march`。
3. **具象物理演奏法**：`viscous sliding contrabass`、`raspy muted trombones`、`snarling tuba groans`、`sparse hollow bone rattles` 对 Suno V6 响应精准。
4. **混响空间纠偏**：从 `#3` 的 `deep wet stone vault acoustics`（偏湿偏炸）收回 `#1` 的 `dry dark acoustic chamber hall mix`，频谱轮廓大幅贴近原版。

### 遗留短板
1. **过度一刀切封杀原版核心乐器**：`#3/#1` 禁掉 `-flute, -piccolo, -oboe, -clarinet, -pizzicato, -bouncy violin, -pipe organ, -choir vocals` 仅适合极少数腐烂巨兽；泛用到全模组会切掉原版木管对位、拨弦黑色幽默与管风琴灵魂。
2. **`#3/#1` 误删 `-trailer braams`**：且缺少 `-epic trailer, -hybrid cinematic, -wall of sound, -overcompressed, -bright air sheen` 动态/亮度刹车词。
3. **未指定调性导致塌缩到 `C min`**：库内 9 首 Suno 母带中有 **6 首锁死 `C min`**。
4. **`Lyrics` 栏未写结构元标签**：只写 `[Instrumental]` 或留空会导致全曲响度拉平，缺乏打牌思考所需的呼吸留白。

---

## 三、原版《杀戮尖塔 2》声学基准与风格 DNA（`v0.114.0`）

### 1. 定量声学中位数对照（39 条音轨）

| 分组 | 数量 | RMS (dBFS) | **Crest (dB)** | 质心 (Hz) | Rolloff85 (Hz) | 低频 `60-150Hz` | 中低 `150-400Hz` | 中频 `400-1.2kHz` | 中高 `1.2-3.5kHz` | 临场 `3.5-8kHz` | 空气 `8-20kHz` |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| 原版探索 `explore` | 4 | `-26.0` | **`20.4`** | `852` | `404` | `36.5%` | `25.4%` | `14.5%` | `0.8%` | `0.0%` | **`0.0%`** |
| 原版常规战 `combat` | 8 | `-21.1` | **`18.1`** | `1436` | `885` | `17.6%` | `29.7%` | `35.8%` | `9.1%` | `0.3%` | **`0.0%`** |
| 原版精英 `elite` | 4 | `-18.9` | **`17.5`** | `1497` | `806` | `26.7%` | `28.8%` | `29.9%` | `7.4%` | `0.3%` | **`0.0%`** |
| 原版 Boss（10 首混音） | 10 | `-20.6` | **`18.6`** | `1488` | `882` | `25.8%` | `25.0%` | `30.5%` | `8.0%` | `0.3%` | **`0.0%`** |
| 库内 Suno 母带 | 9 | **`-17.2`** | **`13.7`** | `1434` | `744` | `21.9%` | `30.8%` | `37.0%` | `4.5%` | `0.2%` | `0.0–0.2%` |

**单曲直接对照**：

| 对照组 | Crest (dB) | 质心 (Hz) | Sub `20-60` | Bass `60-150` | Pres `3.5-8k` | Air `8-20k` | 估计调性 |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :--- |
| 原版 `The Kin` | `16.8` | `1497` | `3.7%` | `23.1%` | `0.3%` | `0.0%` | `E min` |
| Suno `origin_fogmog`（**#8，Audio 52%**） | **`15.2`** | `1031` | `2.1%` | `21.9%` | `0.1%` | `0.0%` | `Eb min` |
| 原版 `The Queen` | `18.3` | `1782` | `5.9%` | **`34.5%`** | `0.5%` | `0.0%` | `C#` 模糊 |
| Suno `cave_god` / `human_tower`（#5/#7 同批） | **`13.0` / `14.6`** | **`2402` / `2600`** | `1.9%` / `3.9%` | **`17.3%` / `17.1%`** | **`1.2%`** | **`0.1–0.2%`** | `C min` |
| 原版 `Waterfall Giant` | `19.5` | `977` | **`16.3%`** | **`51.9%`** | `0.0%` | `0.0%` | `F#` 模糊 |
| Suno `abyssal_inkmaw`（#3 同批） | **`12.7`** | **`2046`** | `11.8%` | **`21.9%`** | **`0.8%`** | **`0.1%`** | `C#` 模糊 |
| 原版 `The Insatiable` | `18.8` | `1479` | `8.0%` | `38.5%` | `0.2%` | `0.0%` | `C#` 模糊 |
| Suno `gravetide_slug`（**#1 同批**） | **`13.9`** | **`1258`** | `14.2%` | **`30.9%`** | **`0.2%`** | **`0.0%`** | `C min` |

### 2. 原版作曲 DNA（Clark Aboud）
- **核心底色**：20 世纪斯拉夫/俄派与新古典主义戏剧化室内交响（写作技法接近普罗科菲耶夫、肖斯塔科维奇、斯特拉文斯基、穆索尔斯基、圣桑与伯纳德·赫尔曼；**写入 Suno 时切勿直接写作曲家名**）。
- **声部透明度**：通常仅 2–4 个清晰对位声部同时发声，独奏木管/圆号/大管暴露清晰，避免铺满全频段的厚糊 pad。
- **戏剧反差与黑色幽默**：庄严厚重低铜管后常突然转入狡黠跳跃的断奏木管、拨弦或尖锐铜管切分。
- **回合制思考留白**：重击间留有明确停顿（`The Insatiable`、`Waterfall Giant`），段落间有大幅动态落差（`Test Subject` DR 高达 `23.8 dB`）。
- **高频自然滚降**：30 条原版音轨 `8–20 kHz` 全部为 `0.0%`，`3.5–8 kHz` 几乎都在 `0.0–0.5%`。
- **分幕色彩**：
  - **Act 1A 蔓生密林 (`Overgrowth`)**：温暖低沉圆号/大提琴 + 突兀俏皮断奏巴松/双簧管/单簧管 + 拨弦与木鱼/干军鼓（`Ceremonial Beast` 仪式长笛、`The Kin` 悲怆急驰、`Vantom` 骷髅之舞）。
  - **Act 1B 幽暗船坞 (`Underdocks`)**：雾气夜曲弦乐 + 叹息圆号 + 稀疏竖琴/钢片琴（`Soul Fysh` 空灵泛音、`Waterfall Giant` 石窟巨鼓+克制无词暗黑合唱、`Lagavulin Matriarch` 厚重交响冲锋；**绝非海盗水手歌**）。
  - **Act 2 巢穴 (`Hive`)**：虫群/发条感木管颤音 + 干木琴/马林巴/拨弦咔哒 → 骤然不协和爆发（`Kaiser Crab` `190 BPM 3/4` 皇家怪诞华尔兹、`The Insatiable` 原始低铜管擦弦重锤、`Knowledge Demon` 禁忌学识低音管风琴/长号）。
  - **Act 3 荣光 (`Glory`)**：堕落金色圣殿，高傲铜管与管钟 + 歪斜巴松对位（`The Queen` 哥特大教堂管风琴→冷傲拨弦仪仗、`Test Subject` 干涩手术刀跳弓滴答→悲剧浪漫派爆发）。
  - **商店 (`Merchant`)**：俏皮室内乐，拨弦 + 马林巴 + 带轻微爵士摇摆感的木管。
  - **探索 (`NonCombat`)**：抽空主旋律与高频（低通至 `~400 Hz`），仅留低铜管脉冲、闷响定音鼓与稀疏巴松。

---

## 四、Suno V6 黄金提示词公式与工作流

### 1. 7 段式 Styles 公式（控制在 **320–480 字符**）

```text
[① 时代/编制基底] + [② BPM·拍号·步态·调性/调式] + [③ 核心低音引擎] + [④ 1~2个暴露独奏/主旋律声部] + [⑤ 打击乐与质地] + [⑥ 动态对比与留白] + [⑦ 声学空间与温润滚降] + instrumental
```

- **调性轮换表（打破 `C min` 锁死）**：`E minor` / `F# minor` / `B minor` / `D Dorian` / `G Phrygian` / `C# harmonic minor` / `A minor with chromatic tritone turns` / `F minor`
- **拍号轮换表**：`3/4 macabre waltz` / `6/8 lurching gallop` / `5/4 uneasy march` / `4/4 stalking processional` / `7/8 skittering meter`
- **必带呼吸感词**：`wide dynamic range`, `exposed solo passages`, `sudden quiet drops`, `clear contrapuntal lines`, `sparse rests between heavy hits`
- **必带温润声场词**：`warm natural acoustic concert hall, rolled-off highs, dry woody transients`

### 2. 分层 Exclude Styles

**A. 核心必排除（几乎全曲目通用）：**
```text
-vocals, -singing, -lyrics, -electric guitar, -metal, -rock drums, -drum kit, -synth bass, -EDM, -dubstep, -trailer braams, -epic trailer, -hybrid cinematic, -wall of sound, -overcompressed, -bright air sheen, -lo-fi vinyl crackle, -anime opening
```

**B. 按题材选配排除：**
- **沉重/腐烂/深渊巨兽**：追加 `-playful, -whimsical, -cartoon, -disney, -harry potter, -pirate, -sea shanty, -flute, -piccolo, -pizzicato, -major key, -heroic, -triumphant`
- **不需要管风琴**：追加 `-pipe organ, -harpsichord`
- **不需要无词合唱**：追加 `-choir, -operatic vocals`
- **俏皮/蔓生密林/巢穴/商店**：**保留** `flute, oboe, clarinet, pizzicato, bassoon`，仅排除 `-disney, -cartoon, -cheerful pop`

### 3. `Lyrics` 栏分段呼吸标签

```text
[Intro - sparse low strings pulse, quiet woodwind motif, wide room silence]

[Section A - stalking chamber ostinato, exposed solo melody, clear rests between phrases]

[Bridge - sudden quiet drop, eerie plucked strings and distant timpani tension]

[Section B - fuller brass and surging chromatic strings, sharp staccato accents, driving rhythm]

[Breakdown - minimalist ticking pulse, brooding low brass sustain, breathing space]

[Climax - full dark orchestra tutti, angular tritone brass jabs, resonant timpani slams]

[Outro - abrupt tail decay into low string drone for seamless loop]
```

### 4. 参数与后期母带规范
- **参考音频 Cover 模式**：`Weirdness 32–42%` · `Style Influence 72–80%` · **`Audio Influence 35–52%`** · `Variety Off`（务必清空 Suno 自动反推的错误 caption，切忌留空正向词）。
- **纯文生曲模式**：`Weirdness 38–48%` · `Style Influence 78–85%`。
- **后期母带微调**：对 `4.5–6 kHz` 以上做柔和 `-2 ~ -4 dB` high-shelf / 轻低通滚降；响度目标对齐原版——探索 **`-26 ~ -29 dBFS`**、常规战 **`-21 ~ -23 dBFS`**、精英/Boss **`-19 ~ -20.5 dBFS`**（Peak ≤ `-2.0 dBFS`）。

---

## 五、分幕 / 分原型即用模板（可直接粘贴至 Suno V6）

### 1. Act 1A 蔓生密林 · 常规战 / 诡谲仪式 Boss（对标 `Overgrowth` / `The Kin` / `Vantom`）
- **Styles**：
```text
20th-century dark neo-classical orchestral score, 122 BPM 4/4 brisk stalking march in E minor with chromatic turns, dry staccato bassoon and walking tuba bassline, sharp exposed oboe and clarinet counterpoint, sweeping bitter-tragic minor violins, sudden wry brass jabs, crisp timpani and hollow woodblock percussion, wide dynamic range with sparse chamber drops, warm concert hall acoustics, rolled-off highs, dry woody transients, instrumental
```
- **Exclude**：
```text
-vocals, -choir, -singing, -electric guitar, -metal, -rock drums, -drum kit, -synth bass, -EDM, -dubstep, -trailer braams, -epic trailer, -hybrid cinematic, -wall of sound, -overcompressed, -bright air sheen, -disney, -cartoon, -cheerful major key, -lo-fi vinyl crackle, -anime opening
```

### 2. Act 1B 幽暗船坞 · 常规战 / 幽灵空灵 Boss（对标 `Underdocks` / `Soul Fysh`）
- **Styles**：
```text
melancholic dark nocturnal orchestral score, 108 BPM 6/8 drifting tide pulse in A minor and D Dorian, brooding legato cellos and aching muted French horns, sparse glassy celesta and plucked harp glints, ghostly high violin harmonics, distant muffled cavern bass drums, hauntingly thin whisper of distant wordless choir pad, spacious breathing room and quiet sustained chords, damp stone concert hall warmth, rolled-off highs, instrumental
```
- **Exclude**：
```text
-singing, -lyrics, -solo vocals, -pirate, -sea shanty, -accordion, -swashbuckling, -electric guitar, -metal, -rock drums, -synth bass, -EDM, -trailer braams, -epic trailer, -wall of sound, -overcompressed, -playful, -cartoon, -bright air sheen, -heroic fanfare, -lo-fi
```

### 3. 深渊巨物 / 臃肿腐烂 Boss（`#1 Dockyard Rot` 呼吸感升级版，对标 `Waterfall Giant` / `The Insatiable`）
- **Styles**：
```text
stark dark minimalist orchestral boss score, 94 BPM 4/4 heavy lurching march in F# Phrygian with tritone dissonance, sparse cavernous rests between colossal low hits, snarling contrabass tuba and raspy muted trombone groans, gritty sul ponticello cello scrapes and sliding contrabass ostinato, booming muffled bass drum and hollow bone rattles, sudden dead-air drops letting decay ring, wide dynamic range, dry dark acoustic hall mix, rolled-off highs, instrumental
```
- **Exclude**：
```text
-vocals, -singing, -choir, -pirate, -sea shanty, -pipe organ, -flute, -piccolo, -oboe, -clarinet, -pizzicato, -bouncy violin, -playful, -whimsical, -cartoon, -disney, -harry potter, -heroic, -triumphant, -major key, -upbeat, -electric guitar, -metal, -rock drums, -synth bass, -EDM, -dubstep, -trailer braams, -epic trailer, -hybrid cinematic, -wall of sound, -overcompressed, -bright air sheen, -lo-fi
```

### 4. Act 2 巢穴 · 虫群/发条室内交响（对标 `Hive 2-A`）
- **Styles**：
```text
unsettling dark chamber orchestra score, 118 BPM 5/4 uneasy skittering meter in G minor, delicate fluttering high flute and staccato clarinet trills, dry wooden marimba and plucked pizzicato clicking ostinato, creeping contrabassoon line, sudden explosive dissonant brass and tremolo string swells returning abruptly to quiet ticking, angular modernist harmonies, wide dynamic range, crisp dry acoustic hall, rolled-off highs, instrumental
```
- **Exclude**：
```text
-vocals, -choir, -singing, -electric guitar, -metal, -rock drums, -synth bass, -EDM, -trailer braams, -epic trailer, -wall of sound, -overcompressed, -bright air sheen, -disney, -cheerful pop, -heroic adventure, -lo-fi vinyl crackle
```

### 5. 戏剧狂想华尔兹 Boss（对标 `Kaiser Crab`）
- **Styles**：
```text
ferocious macabre theatrical waltz orchestral score, 184 BPM 3/4 manic driving triple meter in B minor, biting staccato trumpets and barking low brass downbeats, frantic swirling minor violins, wry agile bassoon counterpoint, sharp military snare rims and punchy timpani accents, aristocratic yet menacing black-comedy flair, dramatic sudden pauses before brass stabs, live acoustic symphony hall, warm rolled-off highs, wide dynamic range, instrumental
```
- **Exclude**：
```text
-vocals, -choir, -singing, -electric guitar, -metal, -rock drums, -synth bass, -EDM, -trailer braams, -epic trailer, -wall of sound, -overcompressed, -bright air sheen, -disney, -romantic ballroom, -cheerful circus, -accordion, -lo-fi
```

### 6. Act 3 荣光 · 圣殿管风琴 / 贵族仪仗 Boss（`#5/#7` 修正版，对标 `The Queen`）
- **Styles**：
```text
regal gothic baroque-classical boss score, 92 BPM 4/4 stately processional in C# harmonic minor, massive slow slightly dissonant cathedral pipe organ chords with long natural pauses, dropping into poised sinister pizzicato low strings and dry contrabassoon, restrained arrogant brass fanfares, sparse tubular bells and solemn deep timpani, deep warm low end, wide dynamic contrast without constant frenzy, acoustic concert hall, rolled-off highs, instrumental
```
- **Exclude**：
```text
-vocals, -singing, -choir, -electric guitar, -metal, -rock drums, -synth bass, -EDM, -trailer braams, -epic trailer, -hybrid cinematic, -wall of sound, -overcompressed, -fast relentless action, -bright air sheen, -harsh shimmering highs, -heroic adventure, -anime opening, -lo-fi
```

### 7. 极简惊悚 → 悲壮爆发 Boss（对标 `Test Subject`）
- **Styles**：
```text
tense neo-classical tragic boss score, 114 BPM 4/4 clinical relentless pulse in F# minor, opening with ultra-dry minimalist spiccato cello and muted viola ticking like a fragile clockwork heartbeat, extreme dynamic contrast erupting suddenly into soaring anguished late-romantic violins, heavy dark French horns, and thunderous timpani, dropping back to bare tense strings, natural acoustic concert hall, rolled-off highs, instrumental
```
- **Exclude**：
```text
-vocals, -choir, -singing, -electric guitar, -metal, -rock drums, -synth bass, -EDM, -dubstep, -trailer braams, -epic trailer, -wall of sound, -overcompressed, -bright air sheen, -playful, -major key, -lo-fi
```

### 8. 探索 / 商店小品
- **探索 / 地图层（Explore / NonCombat）**：
```text
minimalist dark orchestral exploration underscore, 96 BPM 4/4 subtle pulse in D minor, deeply subdued low bassoon and warm low cello drone, very sparse muted timpani heartbeat, faint distant French horn harmonic sighs, no busy melody, warm heavily low-passed dark acoustic mix, generous silence and slow breathing phrasing, seamless background loop, instrumental
```
- **商店 / 奇遇小品（Merchant / Event）**：
```text
quirky intimate dark-fantasy chamber piece, 112 BPM 4/4 sneaky lopsided groove in C# minor, dry wooden marimba and crisp pizzicato cello walking bass, sly staccato clarinet and warm muted bassoon melody, subtle jazz-tinted minor seventh chords, tiny antique percussion clicks, cozy yet slightly suspicious atmosphere, dry close-mic acoustic room, rolled-off highs, instrumental
```

---

## 六、统一主旋律（Leitmotif）× 多风格变奏工作流（想象之兽 8 态蓝图）

> 配套实操生产包（含 3 版已生成可试听的干钢琴主旋律 `WAV/MIDI` 与全 8 态即用 Suno V6 宏伟提示词）：[`imagination-beast-music-prompts.md`](imagination-beast-music-prompts.md)

当需要为同一 Boss 的多个形态制作**主旋律一耳统一、流派截然不同、且能实时无缝切换**的配乐（如第三幕「征程」Boss `ThingsImaginationBeast` 的全部 8 大形态）时，**禁止拿完整混音成品做链式 Cover（A→B→C）**——这会导致原曲混响/铜管音色残留污染与旋律漂移。

### 1. 核心架构：星射式「干骨架母带（Dry Skeleton）」+ Suno V6 Cover

```mermaid
flowchart TD
    HUB["唯一干骨架母带 (Hub)<br/>零混响独奏干钢琴 / 音乐盒<br/>精确固定 BPM · 拍号 · 调性 · 整数小节"]
    HUB --> F1["STARRY_NIGHT<br/>星夜（印象派交响）"]
    HUB --> F2["COLLAGE<br/>拼贴剪报（复古剧场室内乐）"]
    HUB --> F3["PICASSO<br/>立体主义（地中海解构室内乐）"]
    HUB --> F4["INKWASH<br/>宋元泼墨（留白东方室内乐）"]
    HUB --> F5["AERO<br/>Frutiger Aero（玻璃水感电子）"]
    HUB --> F6["MAXIMALIST<br/>极繁主义（巴洛克赋格大交响）"]
    HUB --> F7["ASCII<br/>纯字符深渊（复古芯片/Tracker）"]
    HUB --> F8["REALISM<br/>现实之兽（纪录片极简祛魅）"]
```

**生成「干骨架母带」的三条路线（按推荐度排序）：**
1. **Suno 抽旋律 → Studio 提 MIDI → 渲染干钢琴骨架（最稳+最好听）**：先用 Suno 抽出最抓耳的主题动机，用 **Suno Studio** 拆分分轨并 `Get MIDI`，提取「主旋律 + 低音根音/简明和弦」，在 DAW 或 Python 中用**零混响干钢琴**按精确网格（例：`120 BPM`、`3/4` 或 `4/4`、精确 `64` 小节）渲染为无损 WAV，再上传作为 8 态的唯一共同 Cover 父源。
2. **先写 MIDI 干骨架 → 上传 Suno Cover（旋律/节拍 100% 精确可控）**：直接用 Python/DAW 编写 8–16 小节锐利、音符精简、带标志性音程跳跃的主导动机（跨 8 种极端流派仍能一耳辨认），展开为 A–B–C 整段干钢琴 WAV 后上传 Cover。
3. **纯 Suno 零工具路线**：直接在 Suno 生成一首 `solo dry grand piano and simple left-hand bassline, exact steady 120 BPM, stark clear memorable dark melody, no reverb, no drums, instrumental`，选出最佳一版后，**全部 8 态都直接 Cover 这首纯钢琴**。

### 2. 统一锚定铁律（避免切轨跑调与失拍）
- **三统一**：8 个形态的提示词**必须锁死相同 BPM、相同拍号、相同 `Lyrics` 段落结构**（以及相同主音，例：统一 `E minor`；仅 `AERO` 可做同主音大调/Lydian 亮色变奏 `E major / Lydian`）。
- **分档 `Audio Influence`（因流派跨度而异）**：
  - **同构管弦/剧场型**（`STARRY_NIGHT`、`MAXIMALIST`、`COLLAGE`）：`Audio 55–68%` · `Style 75–82%` · `Weirdness 30–38%`
  - **大跨度音色换血型**（`AERO`、`ASCII`、`PICASSO`）：`Audio 48–60%` · `Style 82–90%` · `Weirdness 35–45%`
  - **意境留白反转型**（`INKWASH`、`REALISM`）：`Audio 38–52%` · `Style 80–88%` · `Weirdness 35–42%`

### 3. `ThingsImaginationBeast` 八大形态音乐风格与压轴反差映射

| `DisplayKey` | 形态 / 场景 | 音乐流派与核心配器 | 特殊设计点 |
| :--- | :--- | :--- | :--- |
| `STARRY_NIGHT` | 星夜（固定 T1–T3 开场） | 印象派浪漫交响：流动竖琴琶音、旋转弦乐、温暖圆号、钢片琴 | 确立“原初完整版”主题；T1–T3 `0%→100%` 涂绘可联动低通滤波渐开 |
| `COLLAGE` | 拼贴剪报戏台 | 复古剧场/达达室内乐：旧立式钢琴、弱音小号/长号、手风琴/风琴、木鱼与纸张/打字机节拍 | 切入带轻微拼贴错位与黑色幽默断奏 |
| `PICASSO` | 立体地中海画室 | 解构地中海室内乐：尼龙古典吉他、响板、错位切分单簧管/巴松、棱角弦乐拨奏 | 保持同主音，允许轻微复调/半音错位 |
| `INKWASH` | 宋元泼墨长卷 | 极简留白东方室内乐：古琴/古筝泛音、洞箫/竹笛、松弛大鼓与磬 | 大量留白呼吸；排除现代网游古风电音与重金属 |
| `AERO` | Frutiger Aero | 2000s 透明水感电子：清澈 Rhodes 电钢、水滴木琴/风铃、轻盈柔顺 Breakbeat、透明弦乐 pad | 可转同主音大调 / Lydian，制造清澈微甜的违和梦境感 |
| `MAXIMALIST` | 极繁鎏金珍奇阁 | 超载巴洛克宫廷交响：羽管键琴急流、管风琴、密集弦乐赋格、镀金小号与管钟 | 8 态中织体最满、装饰音最华丽 |
| `ASCII` | `256×80` ANSI 主机 | 冷峻复古芯片 / Tracker：干脆方波/三角波/脉冲波、FM 低音、低比特噪点打击 | 零混响、硬核 8/16-bit 干声 |
| `REALISM` | 现实之兽（压轴「祛魅」） | **35mm 纪录片极简反高潮**：近场干涩略带老化感的独奏钢琴 + 孤独独奏大提琴 + 极淡真实海浪风雨底噪 | 抽离全部奇幻配器，赤裸演奏同一条主旋律，呼应「祛魅」机制 |

### 4. 后期对齐与 Godot 运行时无缝切换建议
- **后期节拍对齐**：即使用同一干钢琴 Cover，Suno 输出仍可能有 `±0.5–2 BPM` 漂移或前导拍差。建议在专用预处理脚本中裁掉前导静音并按小节锚点做轻微时间拉伸，把 **8 首锁到完全相同的总时长与小节网格**（例如 `64` 小节 = `128.000s`）。
- **PCK 体积控制**：8 首 `128s` 立体声 `48 kHz` 未压缩 PCM WAV 约 `185 MB`；建议采用 **OGG Vorbis**（或确认 Godot `compress/mode=2` QOA 压缩后体积），可将 8 轨总占用压至约 **`15–25 MB`** 且保持无缝循环。
- **运行时双流同相位淡化**：复用 [`STS2_Things/Audio/DepthsActMusicController.cs`](../STS2_Things/STS2_Things/Audio/DepthsActMusicController.cs) 的双 `AudioStreamPlayer` + `AudioEffectLowPassFilter` 模式（无需 8 轨常驻同时混音，仅保留**当前态 + 过渡旧态** 2 路）。形态切换触发径向波纹时，新轨从 `currentPlaybackPos` 同步起播，并在 `0.6–1.2s` 内做等功率交叉淡化，实现**主旋律不断、音色随画风波纹瞬变**。
