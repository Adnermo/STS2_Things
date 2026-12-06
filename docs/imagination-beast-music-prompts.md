# 《想象之兽》宏伟恢弘感 · 8 态统一主旋律 BGM 生产包

> 关联总规范：[`music-prompt-guidelines.md`](music-prompt-guidelines.md)  
> 作曲与渲染脚本：[`tools/BossMusic/compose_imagination_leitmotifs.py`](../tools/BossMusic/compose_imagination_leitmotifs.py)  
> 干钢琴主旋律 Demo 目录（含 `.gdignore`，不打入 PCK）：[`source_assets/music/imagination_beast/leitmotif_demos/`](../source_assets/music/imagination_beast/leitmotif_demos/)

---

## 一、3 版「宏伟恢弘」干钢琴主旋律 Demo（WAV + MIDI）

已按 **48 kHz / 24-bit 无损立体声 WAV** 与 **标准 Type-1 多轨 MIDI**（Lead Melody / Inner Harmony / Bass Anchor 三轨分离）生成，刻意保持**零大厅湿混响、干净槌击瞬态、精确整数小节循环、高动态余量（Crest `16.0–16.1 dB`）**，可直接上传 Suno V6 作为 8 态平行 Cover 的**唯一共同父音频（Hub）**，或导入 DAW / Suno Studio 精修。

![想象之兽三版干钢琴主旋律 Demo 频谱与动态曲线复核](previews/imagination-beast-leitmotif-demos-check.png)

| 版本 | 气质与推荐场景 | 速度 / 拍号 / 调性 | 小节 / 时长 | 响度 / Peak / Crest | 关键段落（含拿坡里 `bII` 宏伟转调） | 文件 |
| :--- | :--- | :--- | :---: | :---: | :--- | :--- |
| **Demo A · 星穹巨鲸** | **宏阔三拍宇宙圆舞曲**：如巨鲸在星海翻涌旋转，对标 STS2 三拍戏剧张力但更苍穹壮丽；适合想突出「星夜/极繁/拼贴」华丽流转感 | `132 BPM` · `3/4` · **`E minor`** | `32` 小节 / **`43.636s`** | `-17.5` / `-1.4 dBFS` / **`16.1 dB`** | `A(0s)` 庄严主题 → `A'(10.91s)` 涌浪琶音 → `B(21.82s)` `F` 大调拿坡里爬升 + 2v3 赫米奥拉 → `C(32.73s)` 八度全奏高潮 | [`WAV`](../source_assets/music/imagination_beast/leitmotif_demos/demo_A_starry_waltz_132bpm_3-4_Em.wav) · [`MIDI`](../source_assets/music/imagination_beast/leitmotif_demos/demo_A_starry_waltz_132bpm_3-4_Em.mid) |
| **Demo B · 造物圣咏（首选推荐）** | **教堂级庄严四拍史诗**：恢弘感与终章 Boss 压迫力最强，主旋律 `D-F-A-Bb \| A` 配巨鲸式小六度跃升 `A→F5`，在**现实之兽「祛魅」态**剥成独奏钢琴/大提琴时杀伤力最大 | `108 BPM` · `4/4` · **`D minor`** | `24` 小节 / **`53.333s`** | `-17.5` / `-1.5 dBFS` / **`16.0 dB`** | `A(0s)` 圣殿宣告 → `B(17.78s)` 半音与 `Eb` 拿坡里攀升 → `C(35.56s)` 君王级八度高潮 | [`WAV`](../source_assets/music/imagination_beast/leitmotif_demos/demo_B_cathedral_march_108bpm_4-4_Dm.wav) · [`MIDI`](../source_assets/music/imagination_beast/leitmotif_demos/demo_B_cathedral_march_108bpm_4-4_Dm.mid) |
| **Demo C · 万象潮汐** | **恢弘 6/8 史诗涌浪**：三连音海潮推进感最强，明亮与悲壮交织，跨「千禧 Aero / 水墨 / 星夜 / 字符急驰」衔接极其顺滑 | `q=126` (`dq=84 BPM`) · `6/8` · **`F# minor`** | `32` 小节 / **`45.714s`** | `-17.5` / `-1.4 dBFS` / **`16.1 dB`** | `A(0s)` 海平线涌动 → `A'(11.43s)` 升浪应答 → `B(22.86s)` `G` 拿坡里 + `B` 多利亚光辉 → `C(34.29s)` 破浪高潮 | [`WAV`](../source_assets/music/imagination_beast/leitmotif_demos/demo_C_prism_tide_126bpm_6-8_Fsm.wav) · [`MIDI`](../source_assets/music/imagination_beast/leitmotif_demos/demo_C_prism_tide_126bpm_6-8_Fsm.mid) |

> **试听挑选后**：如果你选中其中任意一版，我可以立刻把它**扩写成完整的 `64` / `96` 小节（`~110–140s`）正式母源骨架 WAV**（带更丰富的过渡呼吸段与终极尾奏循环点），避免单局战斗循环过短。

---

## 二、两条开工路线（任选其一）

- **路线 A（推荐 · 使用上方干钢琴 WAV 直出 8 态）**：把选中的 `.wav` 上传到 Suno → **清空 Suno 自动生成的描述** → 全部 8 个形态都**直接 Cover 这一份干钢琴母源**（星射式，**禁止链式 Cover**）。
- **路线 B（纯 Suno 现抽母源骨架）**：如果想先用 Suno V6 自己抽一条宏伟主旋律，先用下方「0 号母源提示词」抽到最满意的 1 首 → 用 Suno Studio `Get MIDI` 导出干钢琴（或直接用 0A 抽出的纯钢琴）→ 再平行 Cover 8 态。

### 0A · 纯 Suno 干钢琴骨架提示词（零工具直抽 Hub）
- **Styles**：
```text
monumental solo grand piano leitmotif skeleton, 108 BPM 4/4 stately processional in D minor with dramatic Neapolitan chord lifts, bold unforgettable sweeping noble melody with soaring wide interval leaps, crisp booming octave bass anchor, clear rhythmic downbeats, vast majestic solemn grandeur, ultra-dry close-mic studio piano, no reverb wash, wide dynamic range, instrumental
```
- **Exclude**：
```text
-vocals, -singing, -choir, -drums, -percussion, -strings, -brass, -synth, -ambient pad, -heavy reverb, -hall echo, -jazz improvisation, -lo-fi vinyl crackle, -rubato tempo drift, -overcompressed
```

### 0B · 先抽宏伟「星夜交响」再进 Studio 提 MIDI
- 直接使用下方 **形态 01 `STARRY_NIGHT`** 提示词（纯文生曲参数：`Weirdness 40%` · `Style Influence 82%` · `Variety Off`）。

---

## 三、全 8 态共用基准与一键替换速查

下方 8 套提示词默认按 **Demo B（`108 BPM 4/4 in D minor`）** 写成，**不含任何占位符，可直接整段复制**。若改用 Demo A 或 Demo C，只需把每套 `Styles` 里的速度/拍号/调性短语按表替换即可：

| 选用母源 | 其余 7 态短语替换 | `05 · 千禧之兽 (AERO)` 亮色同主音短语 |
| :--- | :--- | :--- |
| **Demo B（默认）** | `108 BPM 4/4 ... in D minor` | `108 BPM 4/4 ... in D Lydian major` |
| **Demo A** | `132 BPM 3/4 waltz ... in E minor` | `132 BPM 3/4 waltz ... in E Lydian major` |
| **Demo C** | `84 BPM 6/8 surging compound meter ... in F# minor` | `84 BPM 6/8 surging compound meter ... in F# Lydian major` |

### 全 8 态共用 `Lyrics` 栏结构表（务必 8 态保持一致以锁死段落对齐！）
```text
[Section A - solemn monumental main theme statement, majestic space and clear melodic contour]

[Bridge - brief hushed breath, low pedal sustain and rising harmonic anticipation]

[Section B - soaring dramatic harmonic ascent, grand tension building with bold countermelodies]

[Pre-Climax - towering dominant hold and sudden half-bar intake of breath]

[Section C - colossal full-force main theme climax, triumphant yet tragic octave sweep]

[Outro - crisp resonant cadence resolving back into opening downbeat for seamless loop]
```

> **关于「宏伟恢弘感」同时不失 STS2 原版味的关键**：
> 我们用 **晚期浪漫派/新古典宽广铜管齐鸣、宏大低音八度托底、管风琴/竖琴/定音鼓/大锣空间层次、巨大 `pp→ff` 段落反差** 打造真正的**交响大厅级恢弘**，同时继续用 **`-trailer braams, -wall of sound, -overcompressed, -bright air sheen`** 拦住廉价刺耳的现代预告片轰炸感。

---

## 四、想象之兽 8 大形态完整 Suno V6 提示词（星射式平行 Cover）

### 01 · 星夜之兽（`starry_night` · 固定 T1–T3 开场 · 梵高厚涂星夜四拱廊）
- **定位**：确立“原初完整版”宇宙巨鲸主题——璀璨、旋转、悲壮而辽阔的晚期浪漫/印象派大交响。
- **推荐滑块**：`Audio Influence 60%` · `Style Influence 78%` · `Weirdness 34%` · `Variety Off`
- **Styles**：
```text
monumental late-romantic impressionist orchestral boss score, 108 BPM 4/4 stately sweeping majesty in D minor, swirling harp arpeggios and luminous celesta starlight, towering soaring violins and noble French horn unison carrying the grand main theme, deep rolling timpani and warm contrabass ocean swell, vast celestial awe and tragic wonder, wide dynamic range with hushed starry drops, rich warm acoustic symphony hall, rolled-off highs, instrumental
```
- **Exclude**：
```text
-vocals, -singing, -lyrics, -electric guitar, -metal, -rock drums, -drum kit, -synth bass, -EDM, -dubstep, -trailer braams, -epic trailer, -hybrid cinematic, -wall of sound, -overcompressed, -bright air sheen, -lo-fi vinyl crackle, -anime opening, -cartoon
```

---

### 02 · 拼贴之兽（`collage` · 维多利亚剪报微缩纸艺戏台）
- **定位**：**宏大而怪诞的维多利亚大剧院交响**——不是轻飘飘的搞笑小品，而是像整座百年木质戏台与巨型纸艺齿轮轰然运转的暗黑华丽剧场！
- **推荐滑块**：`Audio Influence 58%` · `Style Influence 80%` · `Weirdness 36%` · `Variety Off`
- **Styles**：
```text
grand theatrical Victorian dark carnival orchestral score, 108 BPM 4/4 imposing dramatic march in D minor, commanding vintage grand piano and booming fairground pipe organ chords, bold muted trombones and snarling theatrical tuba, crisp agile bassoon and sweeping dramatic strings, resonant bass drum with sharp woodblock snaps and crisp antique snare accents, magnificent eccentric paper-theatre grandeur, wide dynamic contrast, dry warm historic hall acoustics, rolled-off highs, instrumental
```
- **Exclude**：
```text
-vocals, -singing, -lyrics, -choir, -electric guitar, -metal, -rock drums, -synth bass, -EDM, -dubstep, -trailer braams, -epic trailer, -wall of sound, -overcompressed, -bright air sheen, -silly kids cartoon, -happy circus pop, -lo-fi hip hop, -anime opening
```

---

### 03 · 立体之兽（`picasso` · 综合立体主义碎裂地中海画室 × 菱格石砖广场）
- **定位**：**棱角分明、炽热宏大的地中海现代派交响协奏**——古典尼龙吉他群、烈日铜管、响板与立体主义错位弦乐对位，恢弘而锐利。
- **推荐滑块**：`Audio Influence 54%` · `Style Influence 84%` · `Weirdness 40%` · `Variety Off`
- **Styles**：
```text
grand modernist Mediterranean orchestral concerto score, 108 BPM 4/4 bold angular processional in D minor with Spanish Phrygian flashes, powerful rasgueado classical nylon guitars locked with towering tragic strings, proud dramatic trumpets and deep resonant French horns, crisp castanets and taut concert snare with booming timpani, sharp geometric clarinet counterpoint and cubist off-beat accents, noble sun-scorched majesty, wide dynamic range, warm dry acoustic concert hall, rolled-off highs, instrumental
```
- **Exclude**：
```text
-vocals, -singing, -lyrics, -choir, -electric guitar, -metal, -rock drums, -synth bass, -EDM, -reggaeton, -latin pop, -bossa nova elevator music, -trailer braams, -epic trailer, -wall of sound, -overcompressed, -bright air sheen, -lo-fi vinyl crackle, -anime opening
```

---

### 04 · 水墨之兽（`inkwash` · 宋元千里泼墨长卷 · 云海孤舟 · 古松与朱砂落日）
- **定位**：**千里江山级的苍茫东方史诗交响**——用洪钟大鼓、古琴/古筝宽阔拨弦、苍凉洞箫/竹笛与克制低沉大提琴托出“沧海一粟、巨鲸凌云”的浩瀚留白，**坚决杜绝廉价网游古风电音**。
- **推荐滑块**：`Audio Influence 46%` · `Style Influence 85%` · `Weirdness 38%` · `Variety Off`
- **Styles**：
```text
vast monumental classical Chinese ink-wash orchestral score, 108 BPM 4/4 sweeping majestic processional in D minor with pentatonic color, resonant booming Chinese tanggu war drums and solemn bronze temple gong swells, expressive ancient guqin and wide sweeping guzheng carrying the grand theme, soaring mournful xiao bamboo flute and rich bowed erhu joined by deep cinematic cellos and contrabass, breathtaking misty mountain grandeur with generous poetic rests, natural acoustic hall, warm rolled-off highs, instrumental
```
- **Exclude**：
```text
-vocals, -singing, -lyrics, -opera singing, -electric guitar, -metal, -rock drums, -drum kit, -synth bass, -EDM, -trap, -c-pop, -cheap mobile game gufeng, -modern digital synth lead, -trailer braams, -wall of sound, -overcompressed, -bright air sheen, -pipe organ, -lo-fi
```

---

### 05 · 千禧之兽（`aero` · Frutiger Aero `v6` 手绘海玻璃融合 · 生态地球晴空浅海）
- **定位**：**澄澈、浩瀚、神圣感拉满的千禧乌托邦电子交响**——故意转**同主音大调 / Lydian（`D Lydian major`）**，像一颗悬浮在晴空浅海中的琉璃生态地球在发光，宏伟而带着令人恍惚的清澈梦境感！
- **推荐滑块**：`Audio Influence 50%` · `Style Influence 86%` · `Weirdness 38%` · `Variety Off`
- **Styles**：
```text
vast radiant Frutiger Aero electronic-orchestral score, 108 BPM 4/4 soaring majestic pulse in D Lydian major, crystalline glass Rhodes electric piano and shimmering marimba-bell arpeggios, sweeping lush warm acoustic strings and utopian brass swells, sparkling water-droplet chimes, crisp airy liquid breakbeat percussion anchoring deep resonant sub-bass warmth, monumental sunlit oceanic optimism and nostalgic 2000s planetary wonder, wide spacious stereo clarity, smooth warm highs, instrumental
```
- **Exclude**：
```text
-vocals, -singing, -lyrics, -electric guitar, -metal, -dubstep screech, -harsh aggressive EDM, -trap hi-hats, -dark horror, -pipe organ, -trailer braams, -overcompressed clipping, -muddy distortion, -lo-fi vinyl crackle, -vaporwave slowed, -harsh piercing treble
```
> *注：如果测试发现 `D Lydian major` 与其他 7 态 `D minor` 交叉淡化时某几拍三度音（`F#` vs `F`）略有碰撞，可将 `D Lydian major` 改回 **`D Dorian with radiant major IV chords`**，既有晴空海玻璃亮度，又与 `D minor` 100% 和谐相融。*

---

### 06 · 极繁之兽（`maximalist` · 巴洛克鎏金天球穹顶 · 蒂芙尼玫瑰窗 × 皇家珍奇阁）
- **定位**：**8 态中织体最饱满、金碧辉煌到令人窒息的帝国巴洛克大交响**——教堂大管风琴 + 急流羽管键琴 + 繁复弦乐赋格 + 鎏金高音小号 + 庄严管钟 + 远景克制无词圣咏。
- **推荐滑块**：`Audio Influence 62%` · `Style Influence 80%` · `Weirdness 34%` · `Variety Off`
- **Styles**：
```text
opulent colossal baroque-imperial orchestral boss score, 108 BPM 4/4 towering regal march in D minor with ornate harmonic minor flourishes, thundering cathedral pipe organ and intricate rapid harpsichord filigree, dense multi-voiced fugal string counterpoint, gleaming baroque trumpets and massive low brass choir, resonant tubular bells and thunderous ceremonial timpani, subtle distant majestic wordless cathedral choir swells, overwhelming gilded celestial grandeur, rich resonant cathedral acoustics, warm rolled-off highs, instrumental
```
- **Exclude**：
```text
-solo singing, -lyrics, -pop vocals, -electric guitar, -metal, -symphonic metal, -rock drums, -drum kit, -synth bass, -EDM, -dubstep, -trailer braams, -hybrid cinematic, -overcompressed clipping, -harsh brittle treble, -minimalist sparse, -lo-fi vinyl crackle, -anime opening
```

---

### 07 · 字符之兽（`ascii` · `256×80` CP437 ANSI 轨道主机深渊 · 双环戴森星盘与数据总线）
- **定位**：**冷峻、巨构、冰冷神圣的复古轨道主机芯片交响**——不是可爱小游戏 8-bit，而是“戴森球级古老大型机正在演算宇宙命运”的宏伟 Tracker / FM + Chiptune 史诗！
- **推荐滑块**：`Audio Influence 56%` · `Style Influence 88%` · `Weirdness 36%` · `Variety Off`
- **Styles**：
```text
monumental retro mainframe chiptune tracker boss score, 108 BPM 4/4 colossal relentless march in D minor, soaring sharp pulse-wave and square-wave lead melody, towering dense rapid 16-bit chiptune chord arpeggios, heavy commanding FM synthesis bass and gritty triangle sub-octave, crisp low-bit noise-channel snare and punchy synthesized timpani hits, vast cold orbital megastructure awe and mathematical majesty, ultra-clean dry zero-reverb digital console tone, wide dynamic programming, instrumental
```
- **Exclude**：
```text
-vocals, -singing, -lyrics, -choir, -acoustic violin, -real orchestra, -live brass, -acoustic guitar, -pipe organ, -modern EDM supersaw, -dubstep wobble, -future bass, -heavy hall reverb, -cute happy platformer, -kawaii, -lullaby, -lo-fi vinyl crackle, -overcompressed fuzz
```

---

### 08 · 现实之兽（`realism` · 压轴第 8 态「祛魅」· 35mm 暴风雨灯塔海岸超写实座头鲸）
- **定位**：**震撼人心的“祛魅式宏伟”**——六叶光学快门切入的瞬间，**全部奇幻华丽配器瞬间熄灭**，只剩冰冷庞大的真实自然：近场干涩的音乐会钢琴 + 深沉孤独的独奏大提琴 + 极低沉遥远的雾角般低音铜管长音 + 暴风雨深海的窒息威严，赤裸演奏同一条主旋律，把“大梦初醒、直面巨物本身”的史诗苍凉感推到顶点！
- **推荐滑块**：`Audio Influence 44%` · `Style Influence 85%` · `Weirdness 36%` · `Variety Off`
- **Styles**：
```text
stark monumental 35mm documentary minimalist score, 108 BPM 4/4 solemn awe-inspiring gravity in D minor, stripping away fantasy into raw reality, exposed resonant solo acoustic concert piano playing the bare iconic main melody with heavy deliberate weight, lone deeply mourning solo cello counterpoint, sparse distant foghorn-like contrabass trombone sustains and hollow sub-bass ocean thunder, vast cold stormy lighthouse sea majesty and quiet humbling dread, extreme dynamic silence between sparse chords, intimate dry raw acoustic recording, rolled-off highs, instrumental
```
- **Exclude**：
```text
-vocals, -singing, -lyrics, -choir, -magic sparkles, -celesta, -harp glissando, -fantasy adventure, -playful, -whimsical, -heroic fanfare, -busy fast strings, -pipe organ, -harpsichord, -chiptune, -synth lead, -electric guitar, -metal, -rock drums, -drum kit, -EDM, -trailer braams, -epic trailer, -wall of sound, -overcompressed, -bright air sheen, -lo-fi vinyl crackle
```
> *可选加分项：运行时在 `REALISM` 态叠加一层极淡的真实暴风雨海浪 + 远方灯塔风声环境层，反差效果会比让 Suno 直接生成海浪噪点干净得多。*

---

## 五、抽卡完成后的下一步流水线

1. **你试听上方 3 版干钢琴 Demo**（`Demo A / B / C`），挑定最合心意的主旋律（或告诉我需要怎么改某个乐句/速度/调性）。
2. 我帮你把选定 Demo **扩写成完整 `64–96` 小节正式母源 WAV**（~`110–140s` 完整战斗循环）。
3. 你将这一份干钢琴母源上传 Suno V6，按第四节 8 套提示词**星射式平行 Cover** 出 8 首母带放入 `source_assets/music/imagination_beast/`。
4. 我编写 `tools/BossMusic/prepare_imagination_beast_music.py`（自动对齐 8 轨精确拍网格与总时长、轻柔高频滚降贴合 STS2 原版频谱、压缩导出轻量化循环音轨）并接入 `ThingsImaginationBeast` 的 **8 态同相位径向波纹无缝交叉淡化音乐控制器**（含 T1–T3 星夜 `0%→100%` 渐进低通打开）。
