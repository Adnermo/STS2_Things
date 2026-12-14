/* ============================================================================
   STS2_Things Scriptorium — Single-Item Focus Studio & Zone Creative Showcase
   Zero external dependencies, strict CSP compliant, XSS-safe DOM rendering.
   ============================================================================ */
(() => {
  "use strict";

  const LS_AUTHOR = "sts2_contrib_author_v1";
  const LS_VOTER = "sts2_contrib_voter_token_v1";
  const LS_DRAFTS = "sts2_contrib_drafts_v1";
  const LS_VAR_MODE = "sts2_contrib_varmode_v1";
  const LS_SUBMITTED = "sts2_contrib_submitted_entries_v1";

  const DEFAULT_ZONE_ID = "boss-imagination-beast";

  const BIG_CATEGORIES = [
    { id: "bosses", title: "首领 Boss", icon: "top_bar_ascension.webp", navGroups: ["bosses-act1", "bosses-act2", "bosses-act3"] },
    { id: "encounters", title: "精英与遭遇", icon: "ico_swords.webp", navGroups: ["encounters"] },
    { id: "items", title: "卡牌与道具", icon: "ico_cards.webp", navGroups: ["items"] },
    { id: "events", title: "奇遇事件", icon: "ico_question.webp", navGroups: ["events"] },
    { id: "system", title: "章节与界面", icon: "top_bar_map.webp", navGroups: ["system"] },
  ];

  const ACT_SHORT_BY_NAV = {
    "bosses-act1": "一幕",
    "bosses-act2": "二幕",
    "bosses-act3": "三幕",
  };

  const SUBSECTION_TITLES = {
    encounter: "遭遇与战败提示",
    ascension: "进阶恐惧强化",
    monsters: "本体与招式名称",
    powers: "专属能力",
    afflictions: "卡牌附着",
    intents: "专属意图",
    cards: "衍生与专属卡牌",
    intentgraph: "意图图注解",
    settings: "模组配置界面",
    acts: "章节与地图说明",
    "rest-shop": "火堆与商店界面",
    "settings-crossroad": "联机横路与 F2 反馈",
    "settings-cfg-panel": "可视化配置面板",
    "settings-toggles": "章节与内容开关",
    props: "战场地物与拾取物",
    "intentgraph-rem": "其余意图图注解",
    ironclad: "铁甲战士牌池",
    silent: "静默猎手牌池",
    defect: "故障机器人牌池",
    event: "奇遇事件牌",
    quest: "任务牌",
    token: "衍生与状态牌",
    neow: "涅奥开局遗物",
    shared: "通用药水池",
    necrobinder: "亡灵契约师药水",
    regent: "储君药水池",
    cocktail: "星光吧台特调",
    enchantments: "全部卡牌附魔",
    Act1Shared: "第一幕通用事件",
    Act1Overgrowth: "第一幕 · 密林",
    Act1Underdocks: "第一幕 · 暗港",
    Act2Hive: "第二幕 · 巢穴",
    Act2Depths: "第二幕 · 深处",
    Act3Glory: "第三幕 · 荣耀",
    Act3JourneyCorridor: "第三幕 · 征程长廊",
    Act3JourneyTrain: "第三幕 · 海滨铁道",
    CoopShared: "联机专属事件",
    AllActShared: "全幕通用事件",
  };

  const SUBSECTION_SHORT_TITLES = {
    encounter: "遭遇",
    ascension: "进阶",
    monsters: "本体招式",
    powers: "能力",
    afflictions: "附着",
    intents: "意图",
    cards: "卡牌",
    intentgraph: "意图图",
    settings: "配置",
    acts: "章节",
    "rest-shop": "火堆商店",
    "settings-crossroad": "横路F2",
    "settings-cfg-panel": "配置面板",
    "settings-toggles": "内容开关",
    props: "战场地物",
    "intentgraph-rem": "其余意图图",
    ironclad: "铁甲",
    silent: "猎手",
    defect: "机器人",
    event: "事件牌",
    quest: "任务牌",
    token: "衍生牌",
    neow: "涅奥",
    shared: "通用",
    necrobinder: "亡灵",
    regent: "储君",
    cocktail: "吧台特调",
    enchantments: "附魔",
    Act1Shared: "一幕通用",
    Act1Overgrowth: "密林",
    Act1Underdocks: "暗港",
    Act2Hive: "巢穴",
    Act2Depths: "深处",
    Act3Glory: "荣耀",
    Act3JourneyCorridor: "长廊",
    Act3JourneyTrain: "铁道",
    CoopShared: "联机",
    AllActShared: "全幕通用",
  };

  const CARD_TYPE_CN = {
    Attack: "攻击",
    Skill: "技能",
    Power: "能力",
    Status: "状态",
    Curse: "诅咒",
    Quest: "任务",
  };

  // Bilingual defaults ONLY for runtime-substituted entity names / dynamic gauges.
  // All static gameplay numbers come directly from C# sources via `entry.sv` / `entry.sve` in catalog.json.
  const SAMPLE_STR_ZHS = {
    character: "铁甲战士",
    encounter: "该遭遇战",
    event: "该事件",
    OwnerName: "自身",
    PlayerName: "玩家",
    Player: "玩家",
    Actor: "玩家",
    HeroName: "玩家",
    CardTitle: "打击",
    Card: "打击",
    RandomCard: "打击",
    LatestCard: "打击",
    TradeCard: "打击",
    BottleCard: "打击",
    ReceivedCard: "打击",
    RecoveredCard: "打击",
    CompartmentCard: "打击",
    RelicName: "燃烧之血",
    Relic: "燃烧之血",
    AuctionRelic: "燃烧之血",
    FeaturedRelic: "燃烧之血",
    MyRelic: "燃烧之血",
    SelectedRelic: "燃烧之血",
    TargetRelic: "燃烧之血",
    PawnRelic: "燃烧之血",
    PotionName: "火焰药水",
    Potion: "火焰药水",
    CollectedPotion: "火焰药水",
    TargetPotion: "火焰药水",
    DistillPotion: "火焰药水",
    Curse: "笨拙",
    DebtCurse: "笨拙",
    ClumsyCurse: "笨拙",
    RemovedCurse: "笨拙",
    Enchantment: "锋利",
    BottomEnchant: "锋利",
    SleeveEnchant: "锋利",
    BossName: "想象之兽",
    CorridorBoss: "想象之兽",
    RailBoss: "杰作 #A0002 日 · #A0003 月",
    NextFace: "怒面",
    Room: "商店",
    FromRoom: "密林",
    ToRoom: "商店",
    ClockTime: "12:00",
    Hotkey: "None",
    CardType: "Attack",
    DoodleEffect: "Unrolled",
    PaintPct: "50",
    Gear: "2",
    MaxGear: "5",
    Pressure: "2",
    MaxPressure: "3",
    LivingPlayers: "1",
    DayCount: "1",
    HoursRemaining: "6",
  };

  const SAMPLE_STR_ENG = {
    character: "Ironclad",
    encounter: "this encounter",
    event: "this event",
    OwnerName: "this creature",
    PlayerName: "Player",
    Player: "Player",
    Actor: "Player",
    HeroName: "Player",
    CardTitle: "Strike",
    Card: "Strike",
    RandomCard: "Strike",
    LatestCard: "Strike",
    TradeCard: "Strike",
    BottleCard: "Strike",
    ReceivedCard: "Strike",
    RecoveredCard: "Strike",
    CompartmentCard: "Strike",
    RelicName: "Burning Blood",
    Relic: "Burning Blood",
    AuctionRelic: "Burning Blood",
    FeaturedRelic: "Burning Blood",
    MyRelic: "Burning Blood",
    SelectedRelic: "Burning Blood",
    TargetRelic: "Burning Blood",
    PawnRelic: "Burning Blood",
    PotionName: "Fire Potion",
    Potion: "Fire Potion",
    CollectedPotion: "Fire Potion",
    TargetPotion: "Fire Potion",
    DistillPotion: "Fire Potion",
    Curse: "Clumsy",
    DebtCurse: "Clumsy",
    ClumsyCurse: "Clumsy",
    RemovedCurse: "Clumsy",
    Enchantment: "Sharp",
    BottomEnchant: "Sharp",
    SleeveEnchant: "Sharp",
    BossName: "Beast of Imagination",
    CorridorBoss: "Beast of Imagination",
    RailBoss: "Masterpiece #A0002 Sun & #A0003 Moon",
    NextFace: "Wrath Face",
    Room: "Shop",
    FromRoom: "Overgrowth",
    ToRoom: "Shop",
    ClockTime: "12:00",
    Hotkey: "None",
    CardType: "Attack",
    DoodleEffect: "Unrolled",
    PaintPct: "50",
    Gear: "2",
    MaxGear: "5",
    Pressure: "2",
    MaxPressure: "3",
    LivingPlayers: "1",
    DayCount: "1",
    HoursRemaining: "6",
  };

  const state = {
    catalog: null,
    zoneById: new Map(),
    groupById: new Map(),
    entryById: new Map(),
    groupsByZone: new Map(),
    categoryByNavGroup: new Map(),

    activeCategoryId: "bosses",
    activeZoneId: DEFAULT_ZONE_ID,
    activeSubSection: "",
    activeEntryId: "",
    lastZoneByCategory: new Map([["bosses", DEFAULT_ZONE_ID]]),

    searchQuery: "",
    showInternal: false,
    showMobileEng: false,
    varMode: localStorage.getItem(LS_VAR_MODE) || "sample", // sample | raw
    authorName: localStorage.getItem(LS_AUTHOR) || "",
    voterToken: ensureVoterToken(),
    drafts: loadDrafts(),
    viewerSubmittedEntries: loadSubmittedSet(),

    // Backend stats & endorsements
    stats: {
      totals: { submissions: 0, pending: 0, approved: 0, merged: 0, rejected: 0, votes: 0, endorsements: 0, comments: 0, unique_entries: 0, contributors: 0 },
      zones: {},
      entries: {},
      endorsements: { counts: {}, by_zone: {}, viewer_endorsed: [] },
      leaderboard: [],
      recent: [],
    },
    endorsementCounts: new Map(), // entry_id -> number
    viewerEndorsed: new Set(),    // entry_id

    // Active zone submissions & Showcase state
    loadedSubmissionsZoneId: null,
    zoneSubmissionsList: [],      // Submission[] for activeZoneId
    zoneSubmissionsByEntry: new Map(), // entry_id -> Submission[]
    allLoadedSubmissions: new Map(),   // sub_id -> Submission
    showcaseScope: "zone",        // zone | part | entry (default = zone!)
    showcaseSort: "votes",        // votes | newest | discussed
    expandedComments: new Set(),  // sub_id
    commentsCache: new Map(),     // sub_id -> Comment[]
    loadingComments: new Set(),   // sub_id

    isAdmin: false,
    activeDrawer: null,           // community | drafts | admin
    pendingZoneFetchId: 0,
    pickerFilter: "all",          // all | unreviewed | has_subs | endorsed | drafts
    pickerQuery: "",
  };

  // ---------------- Storage & Core Utilities ----------------
  function ensureVoterToken() {
    let tok = localStorage.getItem(LS_VOTER);
    if (!tok || tok.length < 8) {
      tok = (crypto.randomUUID ? crypto.randomUUID() : String(Date.now()) + Math.random().toString(36).slice(2));
      localStorage.setItem(LS_VOTER, tok);
    }
    return tok;
  }

  function loadDrafts() {
    try {
      const raw = localStorage.getItem(LS_DRAFTS);
      const parsed = raw ? JSON.parse(raw) : {};
      return parsed && typeof parsed === "object" ? parsed : {};
    } catch {
      return {};
    }
  }

  function persistDrafts() {
    localStorage.setItem(LS_DRAFTS, JSON.stringify(state.drafts));
    updateDraftBadge();
  }

  function loadSubmittedSet() {
    try {
      const raw = localStorage.getItem(LS_SUBMITTED);
      const parsed = raw ? JSON.parse(raw) : [];
      return new Set(Array.isArray(parsed) ? parsed : []);
    } catch {
      return new Set();
    }
  }

  function persistSubmittedSet() {
    try {
      localStorage.setItem(LS_SUBMITTED, JSON.stringify([...state.viewerSubmittedEntries].slice(-500)));
    } catch {
      // Ignore storage quota issues
    }
  }

  function getAuthorName() {
    if (state.authorName && state.authorName.trim()) return state.authorName.trim();
    return "匿名旅人";
  }

  function escHtml(s) {
    return String(s ?? "")
      .replaceAll("&", "&amp;")
      .replaceAll("<", "&lt;")
      .replaceAll(">", "&gt;")
      .replaceAll('"', "&quot;")
      .replaceAll("'", "&#39;");
  }

  function ico(name, cls = "ui-ico") {
    return `<img class="${cls}" src="/assets/ui/${name}" alt="" aria-hidden="true">`;
  }

  function formatRelTime(iso) {
    if (!iso) return "";
    const ts = Date.parse(iso);
    if (Number.isNaN(ts)) return "";
    const diffSec = Math.max(0, Math.floor((Date.now() - ts) / 1000));
    if (diffSec < 60) return "刚刚";
    if (diffSec < 3600) return `${Math.floor(diffSec / 60)} 分钟前`;
    if (diffSec < 86400) return `${Math.floor(diffSec / 3600)} 小时前`;
    if (diffSec < 86400 * 30) return `${Math.floor(diffSec / 86400)} 天前`;
    return iso.slice(0, 10);
  }

  function stripMarkup(s) {
    return String(s ?? "").replace(/\[\/?[a-z=#0-9A-F]+\]/gi, "").replace(/\s+/g, " ").trim();
  }

  let toastTimer = null;
  function showToast(msg) {
    const el = document.getElementById("toast");
    if (!el) return;
    el.textContent = msg;
    el.classList.add("show");
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => el.classList.remove("show"), 2800);
  }

  async function apiFetch(url, opts = {}) {
    const headers = {
      "X-Voter-Token": state.voterToken,
      ...(opts.headers || {}),
    };
    const fetchOpts = { ...opts, headers, credentials: "same-origin" };
    if (fetchOpts.body && typeof fetchOpts.body === "object" && !(fetchOpts.body instanceof FormData)) {
      headers["Content-Type"] = "application/json";
      fetchOpts.body = JSON.stringify(fetchOpts.body);
    }
    const res = await fetch(url, fetchOpts);
    const text = await res.text();
    let data = null;
    try { data = text ? JSON.parse(text) : {}; } catch { data = { raw: text }; }
    if (!res.ok) {
      const err = new Error(data?.error || `HTTP ${res.status}`);
      err.status = res.status;
      err.data = data;
      throw err;
    }
    return data;
  }

  function normalizeSubmission(raw) {
    const up = Number(raw.upvotes_count ?? Math.max(0, Number(raw.votes_count ?? 0)));
    const down = Number(raw.downvotes_count ?? 0);
    const net = raw.votes_count !== undefined ? Number(raw.votes_count) : (up - down);
    const viewerVote = raw.viewer_vote !== undefined
      ? Number(raw.viewer_vote)
      : (raw.viewer_voted ? 1 : 0);
    return {
      ...raw,
      upvotes_count: up,
      downvotes_count: down,
      votes_count: net,
      comments_count: Number(raw.comments_count ?? 0),
      viewer_vote: viewerVote,
      viewer_voted: viewerVote === 1,
    };
  }

  // ---------------- Authentic STS2 BBCode & SmartFormat Renderer ----------------
  function splitTopLevel(str, delim = "|") {
    const out = [];
    let depth = 0;
    let start = 0;
    for (let i = 0; i < str.length; i++) {
      const ch = str[i];
      if (ch === "{") depth++;
      else if (ch === "}") depth = Math.max(0, depth - 1);
      else if (ch === delim && depth === 0) {
        out.push(str.slice(start, i));
        start = i + 1;
      }
    }
    out.push(str.slice(start));
    return out;
  }

  function lookupSampleVar(varName, ctx) {
    const entry = ctx?.entry || null;
    const isEng = ctx?.lang === "eng";
    if (entry) {
      if (isEng && entry.sve && Object.prototype.hasOwnProperty.call(entry.sve, varName)) {
        return entry.sve[varName];
      }
      if (entry.sv && Object.prototype.hasOwnProperty.call(entry.sv, varName)) {
        return entry.sv[varName];
      }
    }
    const table = isEng ? SAMPLE_STR_ENG : SAMPLE_STR_ZHS;
    if (Object.prototype.hasOwnProperty.call(table, varName)) {
      return table[varName];
    }
    return null;
  }

  function resolveSampleSmartFormat(expr, ctx, depth = 0) {
    if (depth > 6) return `<span class="bb-var">{${escHtml(expr)}}</span>`;
    const colonIdx = expr.indexOf(":");
    const varName = (colonIdx === -1 ? expr : expr.slice(0, colonIdx)).trim();
    const fmt = colonIdx === -1 ? "" : expr.slice(colonIdx + 1);

    if (varName === "GoldIcon") {
      return ico("ico_gold.webp", "ui-ico ico-xs");
    }

    const val = lookupSampleVar(varName, ctx);

    // {Var:energyIcons()}
    if (fmt.startsWith("energyIcons(")) {
      const n = Math.max(1, Math.min(5, Number(val) || 1));
      return `<span class="bb-sample" title="{${escHtml(expr)}}">${ctx?.lang === "eng" ? `${n} Energy` : `${n}点能量`}</span>`;
    }

    // {Var:choose(A|B|...):branch0|branch1|...}
    if (fmt.startsWith("choose(")) {
      const closeParen = fmt.indexOf("):");
      if (closeParen !== -1) {
        const opts = fmt.slice(7, closeParen).split("|").map(s => s.trim());
        const branches = splitTopLevel(fmt.slice(closeParen + 2), "|");
        let chosenIdx = val !== null ? opts.indexOf(String(val)) : -1;
        if (chosenIdx === -1) {
          chosenIdx = (branches.length > opts.length && val !== null) ? opts.length : 0;
        }
        let branch = branches[Math.min(chosenIdx, branches.length - 1)] ?? "";
        if (branch.includes("{}")) {
          branch = branch.replaceAll("{}", val !== null ? String(val) : `{${varName}}`);
        }
        return renderSTS2RichText(branch, ctx, "sample", depth + 1);
      }
    }

    // {Var:show:whenTrue|whenFalse} (e.g. IfUpgraded:show:燃料+|燃料 -> show base unupgraded branch)
    if (fmt.startsWith("show:")) {
      const parts = splitTopLevel(fmt.slice(5), "|");
      const branch = parts.length >= 2 ? parts[1] : "";
      return renderSTS2RichText(branch, ctx, "sample", depth + 1);
    }

    // {Var:plural:singular|plural}
    if (fmt.startsWith("plural:")) {
      const parts = splitTopLevel(fmt.slice(7), "|");
      const n = Number(val);
      const chosen = (val !== null && n === 1 ? parts[0] : (parts[1] ?? parts[0])) || "";
      const replaced = chosen.replaceAll("{}", val !== null ? String(val) : `{${varName}}`);
      return renderSTS2RichText(replaced, ctx, "sample", depth + 1);
    }

    // Boolean conditional {Cond:trueBranch|falseBranch} (brace-aware!)
    const topPipeParts = splitTopLevel(fmt, "|");
    if (topPipeParts.length >= 2) {
      const branch = topPipeParts[1] !== undefined ? topPipeParts[1] : topPipeParts[0];
      return renderSTS2RichText(branch, ctx, "sample", depth + 1);
    }

    // Standard value or diff() formatter — NEVER hallucinate a fake "3"!
    if (val !== null && val !== undefined) {
      return `<span class="bb-sample" title="{${escHtml(expr)}}">${escHtml(val)}</span>`;
    }
    return `<span class="bb-var" title="运行时动态数值">{${escHtml(varName)}}</span>`;
  }

  function renderBBCodeOnly(raw) {
    let html = escHtml(raw);
    html = html.replace(/\[color=(#[0-9a-fA-F]{3,8})\]([\s\S]*?)\[\/color\]/g, '<span style="color:$1;font-weight:700">$2</span>');
    const tags = ["gold", "blue", "green", "red", "purple", "aqua", "orange"];
    for (let pass = 0; pass < 3; pass++) {
      for (const t of tags) {
        const re = new RegExp(`\\[${t}\\]([\\s\\S]*?)\\[\\/${t}\\]`, "g");
        html = html.replace(re, `<span class="bb-${t}">$1</span>`);
      }
      html = html.replace(/\[b\]([\s\S]*?)\[\/b\]/g, "<strong>$1</strong>");
      html = html.replace(/\[i\]([\s\S]*?)\[\/i\]/g, "<em>$1</em>");
      html = html.replace(/\[(?:sine|jitter|rainbow)\]([\s\S]*?)\[\/(?:sine|jitter|rainbow)\]/g, "$1");
    }
    return html.replaceAll("\n", "<br>");
  }

  function extractTopLevelBraces(text) {
    const out = [];
    let i = 0;
    while (i < text.length) {
      if (text[i] === "{") {
        let depth = 1;
        let j = i + 1;
        while (j < text.length && depth > 0) {
          if (text[j] === "{") depth++;
          else if (text[j] === "}") depth--;
          j++;
        }
        if (depth === 0) {
          out.push({ type: "var", raw: text.slice(i, j), inner: text.slice(i + 1, j - 1) });
          i = j;
          continue;
        }
      }
      let next = text.indexOf("{", i + 1);
      if (next === -1) next = text.length;
      out.push({ type: "txt", raw: text.slice(i, next) });
      i = next;
    }
    return out;
  }

  function renderSTS2RichText(text, ctx = null, forceMode = null, depth = 0) {
    const mode = forceMode || state.varMode;
    const chunks = extractTopLevelBraces(String(text ?? ""));
    let assembled = "";
    const placeholders = [];
    for (const ch of chunks) {
      if (ch.type === "txt") {
        assembled += ch.raw;
      } else {
        const idx = placeholders.length;
        if (mode === "sample") {
          placeholders.push(resolveSampleSmartFormat(ch.inner, ctx, depth));
        } else {
          placeholders.push(`<span class="bb-var">${escHtml(ch.raw)}</span>`);
        }
        assembled += `\uE000${idx}\uE001`;
      }
    }
    let html = renderBBCodeOnly(assembled);
    html = html.replace(/\uE000(\d+)\uE001/g, (_, idx) => placeholders[Number(idx)] || "");
    return html;
  }

  // ---------------- Validation & Diff ----------------
  function extractVarNames(text) {
    const found = new Set();
    const re = /\{([A-Za-z_][A-Za-z0-9_]*)(?::[^}]*)?\}/g;
    let m;
    while ((m = re.exec(text)) !== null) found.add(m[1]);
    return [...found].sort();
  }

  function validateDraft(entry, text) {
    const warnings = [];
    const expectedVars = entry.vars || [];
    const actualVars = extractVarNames(text);
    const actualSet = new Set(actualVars);
    const expectedSet = new Set(expectedVars);

    const missingVars = expectedVars.filter(v => !actualSet.has(v));
    const extraVars = actualVars.filter(v => !expectedSet.has(v));
    if (missingVars.length) warnings.push(`缺少动态变量：${missingVars.map(v => `{${v}}`).join("、")}`);
    if (extraVars.length) warnings.push(`原文不含的变量：${extraVars.map(v => `{${v}}`).join("、")}`);

    const colorTags = ["gold", "blue", "green", "red", "purple", "aqua", "orange", "b", "i"];
    for (const t of colorTags) {
      const opens = (text.match(new RegExp(`\\[${t}\\]`, "g")) || []).length;
      const closes = (text.match(new RegExp(`\\[\\/${t}\\]`, "g")) || []).length;
      if (opens !== closes) warnings.push(`标签 [${t}] 未闭合（开 ${opens} / 闭 ${closes}）`);
    }

    let depth = 0;
    for (const ch of text) {
      if (ch === "{") depth++;
      else if (ch === "}") depth--;
      if (depth < 0) break;
    }
    if (depth !== 0) warnings.push("花括号 { } 未成对闭合");

    if (entry.table === "cards" && /\[(blue|red)\]/.test(text)) {
      warnings.push("cards.json 规范：卡牌描述不使用 [blue]/[red]，动态数值由引擎自动着色");
    }
    if (entry.table === "afflictions" && entry.key.endsWith(".extraCardText") && /\[gold\]/.test(text)) {
      warnings.push("afflictions extraCardText 不应使用 [gold] 标签");
    }

    const visOld = entry.zhs.replace(/\[\/?[a-z=#0-9A-F]+\]/gi, "").replace(/\n/g, "").length;
    const visNew = text.replace(/\[\/?[a-z=#0-9A-F]+\]/gi, "").replace(/\n/g, "").length;
    const delta = visNew - visOld;

    return {
      ok: warnings.length === 0,
      warnings,
      missingVars,
      delta,
      changed: text.trim() !== entry.zhs.trim() && text.trim().length > 0,
    };
  }

  function computeDiffHtml(oldStr, newStr) {
    if (oldStr === newStr) return escHtml(newStr);
    const a = Array.from(oldStr);
    const b = Array.from(newStr);
    if (a.length * b.length > 250000) {
      return `<span class="diff-del">${escHtml(oldStr)}</span><br><span class="diff-ins">${escHtml(newStr)}</span>`;
    }
    const n = a.length;
    const m = b.length;
    const dp = new Uint16Array((n + 1) * (m + 1));
    const stride = m + 1;
    for (let i = n - 1; i >= 0; i--) {
      for (let j = m - 1; j >= 0; j--) {
        if (a[i] === b[j]) dp[i * stride + j] = dp[(i + 1) * stride + (j + 1)] + 1;
        else dp[i * stride + j] = Math.max(dp[(i + 1) * stride + j], dp[i * stride + (j + 1)]);
      }
    }
    const segs = [];
    let i = 0, j = 0;
    const push = (t, ch) => {
      if (segs.length && segs[segs.length - 1].t === t) segs[segs.length - 1].s += ch;
      else segs.push({ t, s: ch });
    };
    while (i < n && j < m) {
      if (a[i] === b[j]) { push("eq", a[i]); i++; j++; }
      else if (dp[(i + 1) * stride + j] >= dp[i * stride + (j + 1)]) { push("del", a[i]); i++; }
      else { push("ins", b[j]); j++; }
    }
    while (i < n) { push("del", a[i++]); }
    while (j < m) { push("ins", b[j++]); }
    return segs.map(seg => {
      const h = escHtml(seg.s).replaceAll("\n", "<br>");
      if (seg.t === "del") return `<span class="diff-del">${h}</span>`;
      if (seg.t === "ins") return `<span class="diff-ins">${h}</span>`;
      return h;
    }).join("");
  }

  // ---------------- Authentic STS2 Live Card Frame Renderer ----------------
  function renderCardVisualHtml(group, overrideTitle = null, overrideDesc = null) {
    const meta = group.meta || {};
    const cid = meta.cardId || "";
    const titleEntry = state.entryById.get(`cards::${cid}.title`);
    const descEntry = state.entryById.get(`cards::${cid}.description`);
    const title = overrideTitle ?? (state.drafts[titleEntry?.id]?.text || titleEntry?.zhs || group.title);
    const desc = overrideDesc ?? (state.drafts[descEntry?.id]?.text || descEntry?.zhs || "");

    const isAncient = Boolean(meta.isAncient);
    const cardType = meta.cardType || "Skill";
    const rarity = (meta.rarity || "Common").toLowerCase();
    const pool = ["ironclad", "silent", "defect"].includes(meta.pool) ? meta.pool : "colorless";
    const frameKind = cardType === "Attack" ? "attack" : (cardType === "Power" ? "power" : "skill");
    const framePath = isAncient
      ? "/assets/ui/cards/frame_ancient.webp"
      : (cardType === "Quest" ? "/assets/ui/cards/frame_quest.webp" : `/assets/ui/cards/frame_${frameKind}_${pool}.webp`);
    const bannerKey = isAncient ? "ancient" : (["common", "uncommon", "rare", "event", "status", "quest"].includes(rarity) ? rarity : "common");
    const pborderPath = `/assets/ui/cards/pborder_${frameKind}_${bannerKey}.webp`;
    const plaquePath = `/assets/ui/cards/plaque_${bannerKey}.webp`;
    const bannerPath = `/assets/ui/cards/banner_${bannerKey}.webp`;
    const energyKey = cardType === "Quest" ? "quest" : (["ironclad", "silent", "defect"].includes(pool) ? pool : "colorless");
    const energyPath = meta.cost === null || meta.cost === undefined
      ? "/assets/ui/cards/unplayable.webp"
      : `/assets/ui/cards/energy_${energyKey}.webp`;

    return `
      <div class="sts-card is-${frameKind} ${isAncient ? "is-ancient" : ""}" data-card-preview="${escHtml(cid)}">
        ${group.art ? `<img class="sts-card-layer sts-card-portrait" src="${escHtml(group.art)}" alt="">` : ""}
        <img class="sts-card-layer sts-card-frame" src="${framePath}" alt="">
        ${isAncient ? "" : `<img class="sts-card-layer sts-card-pborder" src="${pborderPath}" alt="">`}
        <img class="sts-card-layer sts-card-banner" src="${bannerPath}" alt="">
        <div class="sts-card-title">${escHtml(title)}</div>
        ${isAncient ? "" : `<img class="sts-card-layer sts-card-plaque" src="${plaquePath}" alt="">`}
        ${isAncient ? "" : `<div class="sts-card-type">${escHtml(CARD_TYPE_CN[cardType] || cardType)}</div>`}
        <img class="sts-card-layer sts-card-energy" src="${energyPath}" alt="">
        ${meta.cost !== null && meta.cost !== undefined ? `<div class="sts-card-cost">${escHtml(meta.cost)}</div>` : ""}
        <div class="sts-card-desc"><div class="sts-card-desc-inner">${renderSTS2RichText(desc, { entry: descEntry, lang: "zhs" })}</div></div>
      </div>
    `;
  }

  function updateCardPreviewForEntry(entryId, liveTextOverride = null) {
    const entry = state.entryById.get(entryId);
    if (!entry || entry.table !== "cards") return;
    const cid = entry.key.split(".")[0];
    const group = state.groupById.get(entry.groupId);
    if (!group) return;
    const slot = document.querySelector(`[data-card-live-slot="${CSS.escape(cid)}"]`);
    if (!slot) return;
    const titleId = `cards::${cid}.title`;
    const descId = `cards::${cid}.description`;
    let tVal = state.drafts[titleId]?.text || state.entryById.get(titleId)?.zhs || "";
    let dVal = state.drafts[descId]?.text || state.entryById.get(descId)?.zhs || "";
    if (liveTextOverride !== null) {
      if (entryId === titleId && liveTextOverride.trim()) tVal = liveTextOverride;
      if (entryId === descId && liveTextOverride.trim()) dVal = liveTextOverride;
    }
    const hasDraft = Boolean(state.drafts[titleId]?.text || state.drafts[descId]?.text);
    slot.innerHTML = `<div class="sts-card-filigree-wrap">${renderCardVisualHtml(group, tVal, dVal)}</div>` +
      `<div class="sts-card-caption">${hasDraft ? `${ico("ico_star_gold.webp", "ui-ico ico-xs")} 实时草稿卡面预览` : "现用卡面预览（修改实时同步）"}</div>`;
  }

  function boxStyleForEntry(entry, group) {
    if (group.kind === "affliction") return "box-affliction";
    if (group.kind === "ascension") return "box-gold";
    if (group.kind === "event") {
      if (entry.role === "event_option_title" || entry.role === "event_option_desc") return "box-event-btn";
      if (entry.role === "event_page") return "box-event";
    }
    if (["intentgraph", "settings"].includes(group.kind)) return "box-compact";
    return "";
  }

  function kindBadgeLabel(kind) {
    return {
      encounter: "遭遇",
      ascension: "进阶恐惧",
      monster: "怪物",
      power: "能力",
      affliction: "附着",
      intent: "专属意图",
      card: "卡牌",
      relic: "遗物",
      potion: "药水",
      enchantment: "附魔",
      event: "奇遇事件",
      intentgraph: "意图图",
      settings: "配置界面",
      ui: "界面文本",
    }[kind] || kind;
  }

  function statusLabel(st) {
    return {
      pending: "待审核",
      approved: `${ico("ico_medal.webp", "ui-ico ico-xs")} 已采纳`,
      merged: `${ico("ico_tick_green.webp", "ui-ico ico-xs")} 已合入`,
      rejected: "已驳回",
    }[st] || st;
  }

  // ---------------- Catalog Hierarchy Helpers ----------------
  function getCategoryForZone(zone) {
    return state.categoryByNavGroup.get(zone?.navGroup) || BIG_CATEGORIES[0];
  }

  function getZonesInCategory(catId) {
    const cat = BIG_CATEGORIES.find(c => c.id === catId) || BIG_CATEGORIES[0];
    return state.catalog.zones.filter(z => cat.navGroups.includes(z.navGroup));
  }

  function getPartLabel(subSection, sampleGroup = null, isShort = false) {
    if (isShort && SUBSECTION_SHORT_TITLES[subSection]) return SUBSECTION_SHORT_TITLES[subSection];
    if (!isShort && SUBSECTION_TITLES[subSection]) return SUBSECTION_TITLES[subSection];
    const fallback = sampleGroup ? sampleGroup.title : subSection;
    if (subSection.startsWith("enc-")) {
      const base = fallback.split(" · 意图图注解")[0].split("（")[0].trim();
      return isShort ? `${base.slice(0, 6)}·图` : `${base} · 意图图`;
    }
    return isShort ? fallback.split("（")[0].slice(0, 6) : fallback.split("（")[0];
  }

  function getZoneParts(zoneId) {
    const groups = state.groupsByZone.get(zoneId) || [];
    const standardOrder = [];
    const encIntentOrder = [];
    const map = new Map();

    for (const g of groups) {
      if (g.isInternal && !state.showInternal) continue;
      const visibleEntries = g.entryIds
        .map(id => state.entryById.get(id))
        .filter(e => e && (state.showInternal || !e.isInternal));
      if (!visibleEntries.length) continue;

      if (!map.has(g.subSection)) {
        map.set(g.subSection, {
          subSection: g.subSection,
          sampleGroup: g,
          items: [], // { entry, group }
        });
        if (g.subSection.startsWith("enc-")) encIntentOrder.push(g.subSection);
        else standardOrder.push(g.subSection);
      }
      const bucket = map.get(g.subSection);
      for (const e of visibleEntries) {
        bucket.items.push({ entry: e, group: g });
      }
    }

    return [...standardOrder, ...encIntentOrder].map(sub => {
      const b = map.get(sub);
      let subCount = 0;
      let hasDraft = false;
      for (const it of b.items) {
        const est = state.stats.entries?.[it.entry.id];
        const loadedSubs = state.zoneSubmissionsByEntry.get(it.entry.id);
        subCount += loadedSubs ? loadedSubs.length : (est?.count || 0);
        if (state.drafts[it.entry.id]?.text) hasDraft = true;
      }
      return {
        subSection: b.subSection,
        title: getPartLabel(b.subSection, b.sampleGroup, false),
        shortTitle: getPartLabel(b.subSection, b.sampleGroup, true),
        items: b.items,
        count: b.items.length,
        subCount,
        hasDraft,
      };
    });
  }

  function getAllZoneEntries(zoneId) {
    const parts = getZoneParts(zoneId);
    const flat = [];
    for (const p of parts) {
      for (const it of p.items) {
        flat.push({ ...it, subSection: p.subSection });
      }
    }
    return flat;
  }

  function isEntryReviewed(entryId) {
    return (
      state.viewerEndorsed.has(entryId) ||
      Boolean(state.drafts[entryId]?.text) ||
      state.viewerSubmittedEntries.has(entryId)
    );
  }

  function ensureValidFocusSelection() {
    if (!state.zoneById.has(state.activeZoneId)) state.activeZoneId = DEFAULT_ZONE_ID;
    const zone = state.zoneById.get(state.activeZoneId);
    const cat = getCategoryForZone(zone);
    state.activeCategoryId = cat.id;
    state.lastZoneByCategory.set(cat.id, zone.id);

    const parts = getZoneParts(zone.id);
    if (!parts.length) {
      state.activeSubSection = "";
      state.activeEntryId = "";
      return { zone, parts, activePart: null, entryIndex: -1 };
    }

    let activePart = parts.find(p => p.subSection === state.activeSubSection);
    if (!activePart) {
      activePart = parts[0];
      state.activeSubSection = activePart.subSection;
    }

    let entryIndex = activePart.items.findIndex(it => it.entry.id === state.activeEntryId);
    if (entryIndex === -1) {
      entryIndex = 0;
      state.activeEntryId = activePart.items[0].entry.id;
    }
    return { zone, parts, activePart, entryIndex };
  }

  function syncUrlHash() {
    if (!state.activeZoneId || !state.activeSubSection || !state.activeEntryId) return;
    const nextHash = `#${encodeURIComponent(state.activeZoneId)}/${encodeURIComponent(state.activeSubSection)}/${encodeURIComponent(state.activeEntryId)}`;
    if (location.hash !== nextHash) {
      history.replaceState(null, "", nextHash);
    }
  }

  // ---------------- Stats & Global Badge Sync ----------------
  function hydrateStats(data) {
    state.stats = data || state.stats;
    state.endorsementCounts.clear();
    const counts = data?.endorsements?.counts || {};
    for (const [eid, cnt] of Object.entries(counts)) {
      state.endorsementCounts.set(eid, Number(cnt) || 0);
    }
    state.viewerEndorsed = new Set(data?.endorsements?.viewer_endorsed || []);
  }

  function updateGlobalStatsUI() {
    const t = state.stats.totals || {};
    const topSubEl = document.getElementById("topSubCount");
    if (topSubEl) topSubEl.textContent = String(t.submissions || 0);

    const mKeys = document.getElementById("mStatKeys");
    const mSubs = document.getElementById("mStatSubs");
    const mEnd = document.getElementById("mStatEndorse");
    const mApp = document.getElementById("mStatApproved");
    if (mKeys && state.catalog) mKeys.textContent = state.catalog.totalKeys.toLocaleString();
    if (mSubs) mSubs.textContent = String(t.submissions || 0);
    if (mEnd) mEnd.textContent = String(t.endorsements || 0);
    if (mApp) mApp.textContent = String((t.approved || 0) + (t.merged || 0));

    updateDraftBadge();
  }

  function updateDraftBadge() {
    const n = Object.keys(state.drafts).length;
    const badge = document.getElementById("draftCount");
    if (badge) badge.textContent = String(n);
    const btn = document.getElementById("draftsBtn");
    if (btn) btn.classList.toggle("has-drafts", n > 0);
  }

  function syncAuthorUI() {
    const name = getAuthorName();
    const d = document.getElementById("authorDisplay");
    const m = document.getElementById("mobileAuthorDisplay");
    if (d) d.textContent = name;
    if (m) m.textContent = name;
  }

  function syncVarModeUI() {
    const isRaw = state.varMode === "raw";
    const btn = document.getElementById("varModeBtn");
    if (btn) btn.classList.toggle("var-raw", isRaw);
    const lbl = document.getElementById("varModeLabel");
    if (lbl) lbl.textContent = isRaw ? "预览：占位符" : "预览：示例值";
    const mLbl = document.getElementById("mobileVarModeLabel");
    if (mLbl) mLbl.textContent = isRaw ? "占位符" : "示例值";
  }

  function syncInternalCheckboxes() {
    const c1 = document.getElementById("toggleInternal");
    const c2 = document.getElementById("toggleInternalMobile");
    if (c1) c1.checked = state.showInternal;
    if (c2) c2.checked = state.showInternal;
  }

  function syncAdminUI() {
    document.getElementById("adminBanner")?.classList.toggle("hidden", !state.isAdmin);
    const btn = document.getElementById("adminBtn");
    if (btn) btn.classList.toggle("is-admin", state.isAdmin);
    const lbl = document.getElementById("adminBtnLabel");
    if (lbl) lbl.textContent = state.isAdmin ? "审核中" : "管理";
    const mLbl = document.getElementById("mobileAdminLabel");
    if (mLbl) mLbl.textContent = state.isAdmin ? "审核中（打开队列）" : "登录管理";
  }

  // ---------------- 3-Tier Cascade Navigation Rendering ----------------
  function renderCascadeNav() {
    const { zone, parts } = ensureValidFocusSelection();
    const l1 = document.getElementById("cascadeL1");
    const l2 = document.getElementById("cascadeL2");
    const l3 = document.getElementById("cascadeL3");
    if (!l1 || !l2 || !l3) return;

    // Level 1: 5 Big Categories
    l1.innerHTML = BIG_CATEGORIES.map(cat => {
      const zones = getZonesInCategory(cat.id);
      const subTotal = zones.reduce((acc, z) => acc + (state.stats.zones?.[z.id]?.total || 0), 0);
      const active = state.activeCategoryId === cat.id;
      return `
        <button type="button" role="tab" aria-selected="${active ? "true" : "false"}"
          class="cat-tab ${active ? "active" : ""}" data-cat-id="${escHtml(cat.id)}">
          ${cat.icon ? ico(cat.icon, "ui-ico cat-tab-ico") : ""}
          <span>${escHtml(cat.title)}</span>
          ${subTotal > 0 ? `<span class="cat-badge">${subTotal}</span>` : ""}
        </button>
      `;
    }).join("");

    // Level 2: Bosses (2x5 desktop grid / horizontal strip mobile) or Category Zones
    const isBosses = state.activeCategoryId === "bosses";
    const catZones = getZonesInCategory(state.activeCategoryId);
    l2.className = `cascade-row cascade-l2 ${isBosses ? "is-bosses" : "is-zones"}`;
    l2.innerHTML = catZones.map(z => {
      const active = z.id === zone.id;
      const zStat = state.stats.zones?.[z.id];
      const subTotal = zStat?.total || 0;
      const hasApproved = ((zStat?.approved || 0) + (zStat?.merged || 0)) > 0;
      const shortAct = ACT_SHORT_BY_NAV[z.navGroup] || "";
      const kcnt = state.showInternal ? z.keyCount : z.visibleKeyCount;
      return `
        <button type="button" class="zone-chip ${active ? "active" : ""}"
          data-zone-id="${escHtml(z.id)}" title="${escHtml(z.title)} · ${escHtml(z.actBadge)}（${kcnt} 词条）">
          <img class="zone-chip-icon" src="${escHtml(z.icon || "/assets/ui/compendium.webp")}" alt="" loading="lazy">
          <span class="zone-chip-copy">
            <span class="zone-chip-title">${escHtml(z.title)}</span>
            <span class="zone-chip-meta">
              ${shortAct ? `<span class="act-mini-tag">${escHtml(shortAct)}</span>` : `<span class="act-mini-tag">${kcnt} 项</span>`}
            </span>
          </span>
          ${subTotal > 0 ? `<span class="zone-chip-badge ${hasApproved ? "has-approved" : ""}" title="${subTotal} 条创意提案">${subTotal}</span>` : ""}
        </button>
      `;
    }).join("");

    // Level 3: Parts inside selected Zone
    l3.innerHTML = `
      <span class="part-row-label">部分：</span>
      ${parts.map(p => {
        const active = p.subSection === state.activeSubSection;
        return `
          <button type="button" class="part-pill ${active ? "active" : ""}" data-part-id="${escHtml(p.subSection)}" title="${escHtml(p.title)}（${p.count} 项）">
            <span class="part-long">${escHtml(p.title)}</span>
            <span class="part-short">${escHtml(p.shortTitle)}</span>
            <span class="part-count">(${p.count})</span>
            ${p.hasDraft ? `<span class="part-dot has-draft" title="含本地草稿"></span>` : (p.subCount > 0 ? `<span class="part-dot" title="含社区提案"></span>` : "")}
          </button>
        `;
      }).join("")}
    `;

    // Keep active chip scrolled gently into view on mobile horizontal strips
    if (window.innerWidth <= 900) {
      l2.querySelector(".zone-chip.active")?.scrollIntoView({ inline: "nearest", block: "nearest" });
      l3.querySelector(".part-pill.active")?.scrollIntoView({ inline: "nearest", block: "nearest" });
    }
  }

  // ---------------- Single-Item Focus Stage Rendering ----------------
  function renderValidationAndPreviewHtml(entry, group, text, valRes) {
    if (!text.trim()) return "";
    if (!valRes.changed) {
      return `<div class="validation-strip info"><span>已载入现用文本，修改任意文字即可实时预览差异并提交</span><span>与原文一致</span></div>`;
    }
    const deltaTxt = valRes.delta === 0 ? "字数不变" : (valRes.delta > 0 ? `+${valRes.delta} 字` : `${valRes.delta} 字`);
    const statusBar = valRes.ok
      ? `<div class="validation-strip ok"><span class="inline-ico-txt">${ico("ico_tick_green.webp", "ui-ico ico-sm")} 动态变量与标签校验通过</span><span>${deltaTxt}</span></div>`
      : `<div class="validation-strip warn"><span class="inline-ico-txt">${ico("ico_warn.webp", "ui-ico ico-sm")} ${escHtml(valRes.warnings.join("；"))}</span><span>${deltaTxt}</span></div>`;

    const boxCls = boxStyleForEntry(entry, group);
    return `
      ${statusBar}
      <div class="live-preview-wrap">
        <div class="live-preview-label"><span class="inline-ico-txt">${ico("ico_star_gold.webp", "ui-ico ico-xs")} 你的改写 · 实机预览</span><span>逐字差异</span></div>
        <div class="sts-tip-box preview-box ${boxCls}">${renderSTS2RichText(text, { entry, lang: "zhs" })}</div>
        <div class="diff-box">${computeDiffHtml(entry.zhs, text)}</div>
      </div>
    `;
  }

  function renderFocusStage() {
    const stage = document.getElementById("focusStage");
    if (!stage) return;

    const { zone, parts, activePart, entryIndex } = ensureValidFocusSelection();
    if (!activePart || entryIndex < 0) {
      stage.innerHTML = `<div class="empty-state"><h3>该分区暂无可见词条</h3></div>`;
      return;
    }

    const { entry, group } = activePart.items[entryIndex];
    const partIndex = parts.findIndex(p => p.subSection === activePart.subSection);
    const isFirstInZone = partIndex === 0 && entryIndex === 0;
    const isLastInZone = partIndex === parts.length - 1 && entryIndex === activePart.items.length - 1;
    const prevLabel = entryIndex === 0 && partIndex > 0
      ? `${ico("ico_arrow_left.webp", "ui-ico ico-sm")}<span>上一部分</span>`
      : `${ico("ico_arrow_left.webp", "ui-ico ico-sm")}<span>上一条</span>`;
    const nextLabel = entryIndex === activePart.items.length - 1 && partIndex < parts.length - 1
      ? `<span>下一部分</span>${ico("ico_arrow_right.webp", "ui-ico ico-sm")}`
      : `<span>下一条</span>${ico("ico_arrow_right.webp", "ui-ico ico-sm")}`;
    const pct = Math.round(((entryIndex + 1) / activePart.items.length) * 100);

    const endorseCount = state.endorsementCounts.get(entry.id) || 0;
    const isEndorsed = state.viewerEndorsed.has(entry.id);
    const entrySubs = state.zoneSubmissionsByEntry.get(entry.id) || [];

    const draft = state.drafts[entry.id];
    const draftText = draft ? draft.text : "";
    const draftRationale = draft ? (draft.rationale || "") : "";
    const valRes = draftText ? validateDraft(entry, draftText) : null;
    const missingSet = new Set(valRes ? valRes.missingVars : []);

    const boxCls = boxStyleForEntry(entry, group);
    const showTipHeader = ["power", "affliction", "relic", "potion", "enchantment"].includes(group.kind) && entry.role !== "title";
    const allowColorButtons = entry.table !== "cards";

    let visualHtml = "";
    if (group.kind === "card" && group.meta?.cardId) {
      const cid = group.meta.cardId;
      visualHtml = `
        <div class="focus-visual-stage">
          <div data-card-live-slot="${escHtml(cid)}">
            <div class="sts-card-filigree-wrap">${renderCardVisualHtml(group)}</div>
            <div class="sts-card-caption">${draftText ? `${ico("ico_star_gold.webp", "ui-ico ico-xs")} 实时草稿卡面预览` : "现用卡面预览（修改实时同步）"}</div>
          </div>
          <div class="focus-card-meta">
            类型 <code>${escHtml(CARD_TYPE_CN[group.meta.cardType] || group.meta.cardType)}</code> ·
            稀有度 <code>${escHtml(group.meta.rarity || "Common")}</code> ·
            耗能 <code>${group.meta.cost === null || group.meta.cost === undefined ? "不可打出" : group.meta.cost}</code>
          </div>
        </div>
      `;
    } else if (group.kind === "event" && group.art) {
      visualHtml = `
        <div class="focus-visual-stage">
          <div class="event-diorama-banner">
            <img src="${escHtml(group.art)}" alt="${escHtml(group.title)}" loading="lazy">
            <span class="reticle-corner reticle-tl"></span>
            <span class="reticle-corner reticle-br"></span>
          </div>
        </div>
      `;
    }

    const pickerText = `${group.title} · ${entry.label}`;

    stage.innerHTML = `
      <!-- Compact Context & Entry Stepper Header -->
      <div class="focus-header">
        ${zone.kind === "boss" && zone.heroBg ? `<div class="focus-header-bg" style="background-image:url('${escHtml(zone.heroBg)}')"></div>` : ""}
        <div class="focus-header-vignette"></div>
        ${zone.kind === "boss" ? `
          <span class="reticle-corner reticle-tl"></span>
          <span class="reticle-corner reticle-tr"></span>
          <span class="reticle-corner reticle-bl"></span>
          <span class="reticle-corner reticle-br"></span>
        ` : ""}
        <div class="focus-header-inner">
          <div class="focus-context">
            <div class="focus-zone-icon-wrap">
              <img class="focus-zone-icon" src="${escHtml(zone.icon || "/assets/ui/compendium.webp")}" alt="">
            </div>
            <div class="focus-context-copy">
              <div class="focus-breadcrumb">
                <span class="focus-zone-name">${escHtml(zone.title)}</span>
                <span class="focus-crumb-sep">·</span>
                <span class="focus-part-name">${escHtml(activePart.title)}</span>
              </div>
              <div class="focus-progress-meta">
                <span>第 <span class="focus-pos-num">${entryIndex + 1} / ${activePart.items.length}</span> 项</span>
                <span class="zone-act-pill">${escHtml(zone.actBadge)}</span>
                ${entrySubs.length > 0 ? `<span>· 本条已有 <strong class="focus-pos-num">${entrySubs.length}</strong> 条提案</span>` : ""}
              </div>
            </div>
          </div>

          <div class="stepper-bar">
            <button type="button" id="prevEntryBtn" class="step-btn" data-action="prev-entry" title="上一条 (Alt + 左方向键)" ${isFirstInZone ? "disabled" : ""}>${prevLabel}</button>
            <button type="button" id="entryPickerBtn" class="picker-trigger" data-action="open-entry-picker" title="点击打开本部分全部词条目录">
              <span class="picker-trigger-text">${escHtml(pickerText)}</span>
              <span class="picker-caret">${ico("ico_caret_down.webp", "ui-ico ico-xs")}</span>
            </button>
            <button type="button" id="nextEntryBtn" class="step-btn" data-action="next-entry" title="下一条 (Alt + 右方向键)" ${isLastInZone ? "disabled" : ""}>${nextLabel}</button>
            <button type="button" id="nextUnreviewedBtn" class="step-btn unreviewed-btn" data-action="next-unreviewed" title="跳到下一条你尚未认可或修改的词条"><span>下一条未评</span><span class="ff-arrows">${ico("ico_arrow_right.webp", "ui-ico ico-sm")}${ico("ico_arrow_right.webp", "ui-ico ico-sm")}</span></button>
          </div>
        </div>
        <div class="focus-progress-track">
          <div class="focus-progress-fill" style="width:${pct}%"></div>
        </div>
      </div>

      <!-- 1-on-1 Focus Workbench (Left: Original Entry | Right: Single Rewrite Box) -->
      <div class="focus-workbench" id="focusWorkbench" data-entry-id="${escHtml(entry.id)}">
        <!-- LEFT PANE: Original Current Mod Text -->
        <div class="focus-pane pane-original ${state.showMobileEng ? "show-eng" : ""}" id="paneOriginal">
          <div class="pane-head">
            <span class="pane-eyebrow">当前词条</span>
            <div class="pane-head-right">
              <span class="field-badge">${escHtml(entry.label)}</span>
              <span class="key-chip" data-action="copy-key" data-key="${escHtml(entry.key)}" title="点击复制完整键名">${escHtml(entry.table)} · ${escHtml(entry.key)}</span>
              <button type="button" class="mini-link-btn mobile-only ${state.showMobileEng ? "active" : ""}" data-action="toggle-focus-eng">EN</button>
            </div>
          </div>

          <div class="focus-entity-bar">
            <div class="focus-entity-left">
              ${group.art ? `<div class="entity-art-thumb ${group.kind === "event" ? "event-thumb" : ""}"><img src="${escHtml(group.art)}" alt="" loading="lazy"></div>` : ""}
              <div class="entity-title-wrap">
                <h2 class="entity-title">${escHtml(group.title)}</h2>
                ${group.subtitle ? `<div class="entity-sub">${escHtml(group.subtitle)}</div>` : ""}
              </div>
            </div>
            <span class="kind-tag kind-${escHtml(group.kind)}">${escHtml(kindBadgeLabel(group.kind))}</span>
          </div>

          ${visualHtml}

          <div class="sts-tip-box ${boxCls}">
            ${showTipHeader ? `<div class="tip-title-row">${group.art ? `<img src="${escHtml(group.art)}" alt="" loading="lazy">` : ""}<span>${escHtml(group.title)}</span></div>` : ""}
            <div class="${entry.role === "flavor" ? "tip-flavor" : ""}">${renderSTS2RichText(entry.zhs, { entry, lang: "zhs" })}</div>
          </div>

          <div class="eng-ref-box">
            <span class="eng-tag">ENG 对照</span>${renderSTS2RichText(entry.eng, { entry, lang: "eng" })}
          </div>

          <div class="endorse-bar">
            <button type="button" id="endorseBtn" class="endorse-btn ${isEndorsed ? "is-endorsed" : ""}"
              data-action="toggle-endorse" data-entry-id="${escHtml(entry.id)}">
              <span class="inline-ico-txt">${isEndorsed ? `${ico("ico_tick_green.webp", "ui-ico")}<span>已认可当前文本</span>` : `${ico("ico_thumb_up.webp", "ui-ico")}<span>当前文本挺好</span>`}</span>
              <span class="endorse-count" id="endorseCountNum">${endorseCount}</span>
            </button>
          </div>

          <div class="left-tools">
            <button type="button" class="mini-link-btn" data-action="copy-to-editor" data-entry-id="${escHtml(entry.id)}">${ico("ico_quill.webp", "ui-ico ico-xs")} 载入到右侧修改</button>
            <button type="button" class="mini-link-btn" data-action="toggle-raw" data-entry-id="${escHtml(entry.id)}">查看原始代码</button>
          </div>
          <div class="raw-code-box hidden" data-raw-box="${escHtml(entry.id)}">${escHtml(entry.zhs)}</div>
        </div>

        <!-- RIGHT PANE: Single Dedicated Rewrite Editor -->
        <div class="focus-pane pane-editor">
          <div class="pane-head">
            <span class="pane-eyebrow">你的改写</span>
            <div class="pane-head-right">
              <span class="status-pill approved ${draftText ? "" : "hidden"}" id="editorDraftPill">${ico("ico_quill.webp", "ui-ico ico-xs")} 草稿已保存</span>
            </div>
          </div>

          <div class="editor-card ${draftText ? "has-draft" : ""}" id="focusEditorCard">
            <div class="editor-toolbar">
              <button type="button" class="bb-btn load-orig-btn" data-action="copy-to-editor" data-entry-id="${escHtml(entry.id)}">载入原文</button>
              <span class="toolbar-label">标签：</span>
              <button type="button" class="bb-btn t-gold" data-action="wrap-tag" data-entry-id="${escHtml(entry.id)}" data-tag="gold">[gold]</button>
              ${allowColorButtons ? `
                <button type="button" class="bb-btn t-blue" data-action="wrap-tag" data-entry-id="${escHtml(entry.id)}" data-tag="blue">[blue]</button>
                <button type="button" class="bb-btn t-green" data-action="wrap-tag" data-entry-id="${escHtml(entry.id)}" data-tag="green">[green]</button>
                <button type="button" class="bb-btn t-red" data-action="wrap-tag" data-entry-id="${escHtml(entry.id)}" data-tag="red">[red]</button>
              ` : ""}
              ${(entry.vars || []).length ? `<span class="toolbar-label">变量：</span>` : ""}
              ${(entry.vars || []).map(v => `
                <button type="button" class="var-insert-btn ${missingSet.has(v) ? "is-missing" : ""}"
                  data-action="insert-var" data-entry-id="${escHtml(entry.id)}" data-var="{${escHtml(v)}}">{${escHtml(v)}}</button>
              `).join("")}
            </div>

            <textarea
              id="focusEditorTextarea"
              class="editor-textarea"
              data-editor-input="${escHtml(entry.id)}"
              rows="${Math.min(7, Math.max(4, Math.ceil(entry.zhs.length / 32)))}"
              placeholder="在此写下更贴合《杀戮尖塔 2》风格的中文译文…"
            >${escHtml(draftText)}</textarea>

            <div class="validation-slot" data-val-slot="${escHtml(entry.id)}">
              ${valRes ? renderValidationAndPreviewHtml(entry, group, draftText, valRes) : ""}
            </div>

            <div class="editor-foot">
              <input
                type="text"
                class="rationale-input"
                data-rationale-input="${escHtml(entry.id)}"
                maxlength="240"
                placeholder="修改理由（可选，如：统一「仍在手牌中」表述）"
                value="${escHtml(draftRationale)}"
              >
              <button type="button" class="spire-btn" data-action="reset-draft" data-entry-id="${escHtml(entry.id)}" ${draftText ? "" : "disabled"}>清空</button>
              <button type="button" class="spire-btn gold-btn" data-action="submit-entry" data-entry-id="${escHtml(entry.id)}" ${valRes && valRes.changed ? "" : "disabled"}>提交创意版本</button>
            </div>
          </div>
        </div>
      </div>
    `;
  }

  // ---------------- Bottom Section: Zone Creative Showcase ----------------
  function sortSubmissionsLocal(list, sortKey) {
    const arr = [...list];
    if (sortKey === "newest") {
      arr.sort((a, b) => Date.parse(b.created_at || 0) - Date.parse(a.created_at || 0));
    } else if (sortKey === "discussed") {
      arr.sort((a, b) => (b.comments_count - a.comments_count) || (b.votes_count - a.votes_count) || (Date.parse(b.created_at || 0) - Date.parse(a.created_at || 0)));
    } else {
      arr.sort((a, b) => (b.votes_count - a.votes_count) || (b.upvotes_count - a.upvotes_count) || (Date.parse(b.created_at || 0) - Date.parse(a.created_at || 0)));
    }
    return arr;
  }

  function renderCommentsPanelHtml(sub) {
    const isLoading = state.loadingComments.has(sub.id);
    const list = state.commentsCache.get(sub.id);
    let listHtml = "";
    if (isLoading && !list) {
      listHtml = `<div class="comment-empty">正在加载讨论…</div>`;
    } else if (!list || !list.length) {
      listHtml = `<div class="comment-empty">暂无评论，来写下第一条建议或点评吧</div>`;
    } else {
      listHtml = `<div class="comments-list">${list.map(c => `
        <div class="comment-item" data-comment-id="${escHtml(c.id)}">
          <div class="comment-head">
            <div>
              <span class="comment-author">${escHtml(c.author_name)}</span>
              <span class="comment-time">${escHtml(formatRelTime(c.created_at))}</span>
            </div>
            ${state.isAdmin ? `<button type="button" class="mini-link-btn admin-reject" data-action="admin-delete-comment" data-comment-id="${escHtml(c.id)}" data-sub-id="${escHtml(sub.id)}">删除</button>` : ""}
          </div>
          <div class="comment-body">${escHtml(c.body)}</div>
        </div>
      `).join("")}</div>`;
    }

    return `
      <div class="comments-panel" data-comments-panel="${escHtml(sub.id)}">
        ${listHtml}
        <form class="comment-composer" data-comment-form="${escHtml(sub.id)}">
          <input type="text" class="comment-input" maxlength="500" placeholder="写下你的看法或润色建议…" required>
          <button type="submit" class="comment-submit-btn">发表</button>
        </form>
      </div>
    `;
  }

  function renderShowcaseCardHtml(sub) {
    const entry = state.entryById.get(sub.entry_id);
    const group = entry ? state.groupById.get(entry.groupId) : null;
    const shortPart = entry ? getPartLabel(entry.subSection, group, true) : sub.table_name;
    const targetLabel = entry && group
      ? `${shortPart} · ${group.title} · ${entry.label}`
      : `${sub.table_name} · ${sub.loc_key}`;
    const isCurrent = sub.entry_id === state.activeEntryId;
    const isCommentsOpen = state.expandedComments.has(sub.id);
    const totalReactions = sub.upvotes_count + sub.downvotes_count;
    const netSign = sub.votes_count > 0 ? `+${sub.votes_count}` : String(sub.votes_count);
    const netCls = sub.votes_count > 0 ? "pos" : (sub.votes_count < 0 ? "neg" : "");

    return `
      <article class="showcase-card status-${escHtml(sub.status)} ${isCurrent ? "is-current-entry" : ""}" data-sub-id="${escHtml(sub.id)}">
        <div class="showcase-card-top">
          <button type="button" class="showcase-target-chip" data-action="jump-entry" data-entry-id="${escHtml(sub.entry_id)}" title="定位到该条目">
            <span class="showcase-target-text">${escHtml(targetLabel)}</span>
            ${ico("ico_arrow_right.webp", "ui-ico ico-xs")}
          </button>
          ${isCurrent ? `<span class="status-pill current-tag">当前聚焦</span>` : ""}
        </div>

        <div class="showcase-meta-row">
          <span class="status-pill ${escHtml(sub.status)}">${statusLabel(sub.status)}</span>
          <span class="prop-author">${escHtml(sub.author_name)}</span>
          <span class="prop-time">${escHtml(formatRelTime(sub.created_at))}</span>
          ${sub.has_var_warning ? `<span class="status-pill rejected" title="该提案存在占位符或标签差异提醒">${ico("ico_warn.webp", "ui-ico ico-xs")} 变量提醒</span>` : ""}
        </div>

        <div class="prop-text">${renderSTS2RichText(sub.proposed_zhs, { entry, lang: "zhs" })}</div>
        <div class="diff-box hidden" data-prop-diff="${escHtml(sub.id)}">${computeDiffHtml(entry ? entry.zhs : (sub.base_zhs || ""), sub.proposed_zhs)}</div>

        ${sub.rationale ? `<div class="prop-rationale">${ico("ico_tip.webp", "ui-ico ico-sm")}<span>${escHtml(sub.rationale)}</span></div>` : ""}
        ${sub.reviewer_note ? `<div class="prop-reviewer-note">${ico("ico_shield.webp", "ui-ico ico-sm")}<span>审核备注：${escHtml(sub.reviewer_note)}</span></div>` : ""}

        <div class="showcase-actions">
          <button type="button" class="vote-pill vote-up ${sub.viewer_vote === 1 ? "is-active" : ""}"
            data-action="vote" data-sub-id="${escHtml(sub.id)}" data-vote-dir="1" title="赞同此版本">
            ${ico("ico_thumb_up.webp", "ui-ico ico-sm")}
            <span>赞</span>
            <span class="up-num">${sub.upvotes_count}</span>
          </button>
          <button type="button" class="vote-pill vote-down ${sub.viewer_vote === -1 ? "is-active" : ""}"
            data-action="vote" data-sub-id="${escHtml(sub.id)}" data-vote-dir="-1" title="不赞同此版本">
            ${ico("ico_thumb_down.webp", "ui-ico ico-sm")}
            <span>踩</span>
            <span class="down-num">${sub.downvotes_count}</span>
          </button>
          ${totalReactions > 0 ? `<span class="net-score-chip ${netCls}" data-net-score="${escHtml(sub.id)}">净 ${netSign}</span>` : `<span class="net-score-chip" data-net-score="${escHtml(sub.id)}"></span>`}

          <button type="button" class="comment-toggle-btn ${isCommentsOpen ? "is-open" : ""}"
            data-action="toggle-comments" data-sub-id="${escHtml(sub.id)}">
            ${ico("ico_comment.webp", "ui-ico ico-sm")}
            <span>评论</span>
            <span class="comment-num">${sub.comments_count}</span>
          </button>

          <div class="showcase-actions-right">
            <button type="button" class="mini-link-btn" data-action="toggle-prop-diff" data-sub-id="${escHtml(sub.id)}">对比差异</button>
            <button type="button" class="mini-link-btn" data-action="fork-proposal" data-entry-id="${escHtml(sub.entry_id)}" data-sub-id="${escHtml(sub.id)}">以此改写</button>
          </div>
        </div>

        ${state.isAdmin ? `
          <div class="admin-inline-bar">
            <button type="button" class="mini-link-btn admin-approve" data-action="admin-review" data-sub-id="${escHtml(sub.id)}" data-status="approved">${ico("ico_tick_gold.webp", "ui-ico ico-xs")} 采纳</button>
            <button type="button" class="mini-link-btn admin-reject" data-action="admin-review" data-sub-id="${escHtml(sub.id)}" data-status="rejected">${ico("ico_close_red.webp", "ui-ico ico-xs")} 驳回</button>
            <button type="button" class="mini-link-btn" data-action="admin-delete" data-sub-id="${escHtml(sub.id)}">${ico("ico_trash.webp", "ui-ico ico-xs")} 删除</button>
          </div>
        ` : ""}

        ${isCommentsOpen ? renderCommentsPanelHtml(sub) : ""}
      </article>
    `;
  }

  function renderShowcaseSection() {
    const sec = document.getElementById("showcaseSection");
    if (!sec) return;

    const { zone, activePart } = ensureValidFocusSelection();
    const allZoneSubs = state.zoneSubmissionsList || [];
    const partSubs = allZoneSubs.filter(s => {
      const e = state.entryById.get(s.entry_id);
      return e && e.subSection === state.activeSubSection;
    });
    const entrySubs = allZoneSubs.filter(s => s.entry_id === state.activeEntryId);

    const activeRawList = state.showcaseScope === "entry"
      ? entrySubs
      : (state.showcaseScope === "part" ? partSubs : allZoneSubs);
    const activeList = sortSubmissionsLocal(activeRawList, state.showcaseSort);

    const zStat = state.stats.zones?.[zone.id] || {};
    const zoneEndorseTotal = Number(zStat.endorsements ?? state.stats.endorsements?.by_zone?.[zone.id] ?? 0);
    const zoneCommentsTotal = allZoneSubs.reduce((acc, s) => acc + (s.comments_count || 0), 0);

    let cardsHtml = "";
    if (!activeList.length) {
      const scopeName = state.showcaseScope === "entry"
        ? "当前条目"
        : (state.showcaseScope === "part" ? `「${activePart?.title || "当前部分"}」` : `「${zone.title}」`);
      cardsHtml = `
        <div class="empty-state">
          <h3>${escHtml(scopeName)}暂无社区创意版本</h3>
          <p>在上方专注工作台点击「载入原文」即可润色并提交第一份创意版本${state.showcaseScope !== "zone" && allZoneSubs.length > 0 ? `，或者切换到「本区全部」浏览本区其余 ${allZoneSubs.length} 条创意` : ""}。</p>
          ${state.showcaseScope !== "zone" && allZoneSubs.length > 0 ? `<button type="button" class="spire-btn gold-btn" data-showcase-scope="zone">查看本区全部 (${allZoneSubs.length})</button>` : ""}
        </div>
      `;
    } else {
      cardsHtml = `<div class="showcase-grid">${activeList.map(renderShowcaseCardHtml).join("")}</div>`;
    }

    sec.innerHTML = `
      <div class="showcase-head">
        <div class="sts-ribbon-banner">
          <h2 class="sts-ribbon-title">分区创意展示 · ${escHtml(zone.title)}</h2>
        </div>
        <div class="showcase-summary">
          <span class="showcase-stat-chip">${ico("ico_star_gold.webp", "ui-ico ico-sm")} <strong>${allZoneSubs.length}</strong> 提案</span>
          <span class="showcase-stat-sep">·</span>
          <span class="showcase-stat-chip">${ico("ico_thumb_up.webp", "ui-ico ico-sm")} <strong>${zoneEndorseTotal}</strong> 认可</span>
          <span class="showcase-stat-sep">·</span>
          <span class="showcase-stat-chip">${ico("ico_comment.webp", "ui-ico ico-sm")} <strong>${zoneCommentsTotal}</strong> 讨论</span>
        </div>
      </div>

      <div class="showcase-controls">
        <div class="scope-tabs" role="tablist" aria-label="创意展示范围">
          <button type="button" class="scope-tab ${state.showcaseScope === "zone" ? "active" : ""}" data-showcase-scope="zone">本区全部 (${allZoneSubs.length})</button>
          <button type="button" class="scope-tab ${state.showcaseScope === "part" ? "active" : ""}" data-showcase-scope="part">当前部分 (${partSubs.length})</button>
          <button type="button" class="scope-tab ${state.showcaseScope === "entry" ? "active" : ""}" data-showcase-scope="entry">当前条目 (${entrySubs.length})</button>
        </div>

        <div class="sort-pills" aria-label="排序方式">
          <button type="button" class="sort-pill ${state.showcaseSort === "votes" ? "active" : ""}" data-showcase-sort="votes">净赞最高</button>
          <button type="button" class="sort-pill ${state.showcaseSort === "newest" ? "active" : ""}" data-showcase-sort="newest">最新提交</button>
          <button type="button" class="sort-pill ${state.showcaseSort === "discussed" ? "active" : ""}" data-showcase-sort="discussed">热议评论</button>
        </div>
      </div>

      ${cardsHtml}
    `;
  }

  // ---------------- Global Search Overlay ----------------
  function renderSearchStage() {
    const searchStage = document.getElementById("searchStage");
    const focusStage = document.getElementById("focusStage");
    const showcase = document.getElementById("showcaseSection");
    const qRaw = state.searchQuery.trim();

    if (!qRaw) {
      searchStage.classList.add("hidden");
      focusStage.classList.remove("hidden");
      showcase.classList.remove("hidden");
      return;
    }

    focusStage.classList.add("hidden");
    showcase.classList.add("hidden");
    searchStage.classList.remove("hidden");

    const q = qRaw.toLowerCase();
    const hits = [];
    for (const e of state.catalog.entries) {
      if (e.isInternal && !state.showInternal) continue;
      const g = state.groupById.get(e.groupId);
      const z = state.zoneById.get(e.zoneId);
      if (
        e.zhs.toLowerCase().includes(q) ||
        e.eng.toLowerCase().includes(q) ||
        e.key.toLowerCase().includes(q) ||
        (g && g.title.toLowerCase().includes(q)) ||
        (z && z.title.toLowerCase().includes(q))
      ) {
        hits.push({ entry: e, group: g, zone: z });
        if (hits.length >= 100) break;
      }
    }

    searchStage.innerHTML = `
      <div class="search-head">
        <div>
          <span class="pane-eyebrow">尖塔典籍 · 全库检索</span>
          <h2>搜索「${escHtml(qRaw)}」</h2>
          <p class="search-sub">找到 ${hits.length}${hits.length >= 100 ? "+" : ""} 条匹配词条 · 点击任意结果直达词条工作台</p>
        </div>
        <button type="button" class="spire-btn" id="exitSearchBtn">返回工作台</button>
      </div>
      ${hits.length ? `
        <div class="search-results-list">
          ${hits.map(({ entry, group, zone }) => {
            const subCnt = state.stats.entries?.[entry.id]?.count || 0;
            const endCnt = state.endorsementCounts.get(entry.id) || 0;
            const hasDraft = Boolean(state.drafts[entry.id]?.text);
            const shortPart = getPartLabel(entry.subSection, group, true);
            return `
              <button type="button" class="search-hit-card" data-action="jump-entry" data-entry-id="${escHtml(entry.id)}">
                <div class="search-hit-top">
                  <span class="search-hit-path">
                    ${zone?.icon ? `<img src="${escHtml(zone.icon)}" alt="" loading="lazy">` : ""}
                    <span>${escHtml(zone ? zone.title : entry.zoneId)} · ${escHtml(shortPart)} · ${escHtml(group ? group.title : entry.table)} · ${escHtml(entry.label)}</span>
                  </span>
                  <span class="search-hit-badges">
                    ${endCnt > 0 ? `<span class="picker-mini-badge ${state.viewerEndorsed.has(entry.id) ? "is-endorsed" : ""}">${ico("ico_thumb_up.webp", "ui-ico ico-xs")} ${endCnt}</span>` : ""}
                    ${subCnt > 0 ? `<span class="picker-mini-badge has-subs">${ico("ico_star_gold.webp", "ui-ico ico-xs")} ${subCnt}</span>` : ""}
                    ${hasDraft ? `<span class="picker-mini-badge has-draft">${ico("ico_quill.webp", "ui-ico ico-xs")}</span>` : ""}
                  </span>
                </div>
                <div class="search-hit-zhs">${renderSTS2RichText(entry.zhs, { entry, lang: "zhs" })}</div>
                ${entry.eng ? `<div class="search-hit-eng">${escHtml(stripMarkup(entry.eng))}</div>` : ""}
              </button>
            `;
          }).join("")}
        </div>
      ` : `
        <div class="empty-state">
          <h3>未找到匹配「${escHtml(qRaw)}」的词条</h3>
          <p>尝试搜索关键词如「流笔星潮」「想象之兽」「涂鸦」「日全食」「GILDED_PASS」。</p>
        </div>
      `}
    `;
  }

  function renderAllViews() {
    renderCascadeNav();
    renderSearchStage();
    if (!state.searchQuery.trim()) {
      renderFocusStage();
      renderShowcaseSection();
    }
  }

  // ---------------- Entry Picker Modal ----------------
  function openEntryPickerModal() {
    const { zone, activePart } = ensureValidFocusSelection();
    if (!activePart) return;
    state.pickerQuery = "";
    state.pickerFilter = "all";

    const card = document.getElementById("modalCard");
    card.classList.add("is-picker");
    openModal(`${zone.title} · ${activePart.title}（${activePart.items.length} 项）`, `
      <div class="picker-controls">
        <input id="pickerSearchInput" class="modal-input" type="search" placeholder="快速筛选本部分词条（中文、英文或实体名）…" autocomplete="off">
        <div class="picker-filter-row" id="pickerFilterRow">
          <button type="button" class="filter-chip active" data-picker-filter="all">全部 (${activePart.items.length})</button>
          <button type="button" class="filter-chip" data-picker-filter="unreviewed">未评</button>
          <button type="button" class="filter-chip" data-picker-filter="has_subs">有提案</button>
          <button type="button" class="filter-chip" data-picker-filter="endorsed">已认可</button>
          <button type="button" class="filter-chip" data-picker-filter="drafts">有草稿</button>
        </div>
      </div>
      <div id="pickerListWrap"></div>
      <div class="picker-footer">
        <label class="internal-toggle-label">
          <input type="checkbox" id="pickerToggleInternal" ${state.showInternal ? "checked" : ""}>
          <span>显示隐藏内部占位能力 (10)</span>
        </label>
        <span>点击任意词条跳转聚焦</span>
      </div>
    `);

    renderEntryPickerList();
    const input = document.getElementById("pickerSearchInput");
    input?.focus();
    input?.addEventListener("input", () => {
      state.pickerQuery = input.value;
      renderEntryPickerList();
    });
    document.getElementById("pickerFilterRow")?.addEventListener("click", ev => {
      const btn = ev.target.closest("[data-picker-filter]");
      if (!btn) return;
      state.pickerFilter = btn.dataset.pickerFilter;
      document.querySelectorAll("#pickerFilterRow [data-picker-filter]").forEach(b => b.classList.toggle("active", b === btn));
      renderEntryPickerList();
    });
    document.getElementById("pickerToggleInternal")?.addEventListener("change", ev => {
      state.showInternal = ev.target.checked;
      syncInternalCheckboxes();
      renderAllViews();
      renderEntryPickerList();
    });
    document.getElementById("pickerListWrap")?.addEventListener("click", ev => {
      const btn = ev.target.closest("[data-pick-entry]");
      if (!btn) return;
      closeModal();
      selectEntry(btn.dataset.pickEntry, true);
    });

    // Scroll active item gently into view
    requestAnimationFrame(() => {
      document.querySelector("#pickerListWrap .picker-item.active")?.scrollIntoView({ block: "center" });
    });
  }

  function renderEntryPickerList() {
    const wrap = document.getElementById("pickerListWrap");
    if (!wrap) return;
    const { activePart } = ensureValidFocusSelection();
    if (!activePart) return;

    const q = state.pickerQuery.trim().toLowerCase();
    const groupsOrder = [];
    const byGroup = new Map();

    activePart.items.forEach(({ entry, group }, idx) => {
      const subCnt = state.zoneSubmissionsByEntry.get(entry.id)?.length ?? (state.stats.entries?.[entry.id]?.count || 0);
      const endCnt = state.endorsementCounts.get(entry.id) || 0;
      const isEndorsed = state.viewerEndorsed.has(entry.id);
      const hasDraft = Boolean(state.drafts[entry.id]?.text);

      if (state.pickerFilter === "unreviewed" && isEntryReviewed(entry.id)) return;
      if (state.pickerFilter === "has_subs" && subCnt === 0) return;
      if (state.pickerFilter === "endorsed" && !isEndorsed) return;
      if (state.pickerFilter === "drafts" && !hasDraft) return;

      if (q) {
        const match =
          entry.zhs.toLowerCase().includes(q) ||
          entry.eng.toLowerCase().includes(q) ||
          entry.label.toLowerCase().includes(q) ||
          group.title.toLowerCase().includes(q);
        if (!match) return;
      }

      if (!byGroup.has(group.id)) {
        groupsOrder.push(group);
        byGroup.set(group.id, []);
      }
      byGroup.get(group.id).push({ entry, group, idx, subCnt, endCnt, isEndorsed, hasDraft });
    });

    if (!groupsOrder.length) {
      wrap.innerHTML = `<div class="empty-state"><h3>没有符合条件的词条</h3><p>试试清空搜索词或切换回「全部」。</p></div>`;
      return;
    }

    wrap.innerHTML = groupsOrder.map(g => {
      const rows = byGroup.get(g.id);
      return `
        <div class="picker-group">
          <div class="picker-group-head">
            ${g.art ? `<img src="${escHtml(g.art)}" alt="" loading="lazy">` : ""}
            <span>${escHtml(g.title)}</span>
          </div>
          ${rows.map(r => `
            <button type="button" class="picker-item ${r.entry.id === state.activeEntryId ? "active" : ""}" data-pick-entry="${escHtml(r.entry.id)}">
              <div class="picker-item-left">
                <div class="picker-item-title">
                  <span class="picker-idx">#${r.idx + 1}</span>
                  <span>${escHtml(r.entry.label)}</span>
                </div>
                <div class="picker-item-snippet">${escHtml(stripMarkup(r.entry.zhs))}</div>
              </div>
              <div class="picker-item-badges">
                ${r.endCnt > 0 || r.isEndorsed ? `<span class="picker-mini-badge ${r.isEndorsed ? "is-endorsed" : ""}">${ico("ico_thumb_up.webp", "ui-ico ico-xs")} ${r.endCnt}</span>` : ""}
                ${r.subCnt > 0 ? `<span class="picker-mini-badge has-subs">${ico("ico_star_gold.webp", "ui-ico ico-xs")} ${r.subCnt}</span>` : ""}
                ${r.hasDraft ? `<span class="picker-mini-badge has-draft">${ico("ico_quill.webp", "ui-ico ico-xs")}</span>` : ""}
              </div>
            </button>
          `).join("")}
        </div>
      `;
    }).join("");
  }

  // ---------------- Data Loading & Navigation ----------------
  async function loadStats() {
    try {
      const data = await apiFetch("/api/stats");
      hydrateStats(data);
      updateGlobalStatsUI();
      renderCascadeNav();
    } catch (err) {
      console.warn("stats load error:", err);
    }
  }

  async function loadZoneSubmissions(zoneId) {
    const fetchSeq = ++state.pendingZoneFetchId;
    try {
      const statusParam = state.isAdmin ? "all" : "active";
      const sortParam = encodeURIComponent(state.showcaseSort);
      const data = await apiFetch(`/api/submissions?zone_id=${encodeURIComponent(zoneId)}&status=${statusParam}&limit=500&sort=${sortParam}`);
      if (fetchSeq !== state.pendingZoneFetchId) return;

      const items = (data.items || []).map(normalizeSubmission);
      state.loadedSubmissionsZoneId = zoneId;
      state.zoneSubmissionsList = items;
      state.zoneSubmissionsByEntry.clear();
      for (const item of items) {
        state.allLoadedSubmissions.set(item.id, item);
        if (!state.zoneSubmissionsByEntry.has(item.entry_id)) {
          state.zoneSubmissionsByEntry.set(item.entry_id, []);
        }
        state.zoneSubmissionsByEntry.get(item.entry_id).push(item);
      }
    } catch (err) {
      console.warn("zone submissions load error:", err);
    }
  }

  async function selectCategory(catId) {
    const cat = BIG_CATEGORIES.find(c => c.id === catId);
    if (!cat) return;
    state.activeCategoryId = cat.id;
    const zones = getZonesInCategory(cat.id);
    const remembered = state.lastZoneByCategory.get(cat.id);
    const targetZone = zones.find(z => z.id === remembered)?.id || zones[0]?.id;
    if (targetZone) await selectZone(targetZone);
  }

  async function selectZone(zoneId, targetSub = null, targetEntryId = null, scrollFocus = false) {
    if (!state.zoneById.has(zoneId)) zoneId = DEFAULT_ZONE_ID;
    const needFetch = state.loadedSubmissionsZoneId !== zoneId;
    const zoneChanged = state.activeZoneId !== zoneId;
    state.activeZoneId = zoneId;
    state.activeCategoryId = getCategoryForZone(state.zoneById.get(zoneId)).id;
    state.lastZoneByCategory.set(state.activeCategoryId, zoneId);
    state.showMobileEng = false;
    clearSearchSilently();

    if (targetEntryId && state.entryById.has(targetEntryId)) {
      const e = state.entryById.get(targetEntryId);
      state.activeSubSection = e.subSection;
      state.activeEntryId = e.id;
    } else if (targetSub) {
      state.activeSubSection = targetSub;
      state.activeEntryId = "";
    } else if (zoneChanged) {
      state.activeSubSection = "";
      state.activeEntryId = "";
    }

    if (zoneChanged) {
      state.showcaseScope = "zone";
      state.expandedComments.clear();
    }

    ensureValidFocusSelection();
    syncUrlHash();
    renderAllViews();

    if (needFetch) {
      await loadZoneSubmissions(zoneId);
      renderAllViews();
    }
    if (scrollFocus) {
      document.getElementById("focusStage")?.scrollIntoView({ behavior: "smooth", block: "start" });
    }
  }

  function selectPart(subSection) {
    state.activeSubSection = subSection;
    state.activeEntryId = "";
    state.showMobileEng = false;
    clearSearchSilently();
    ensureValidFocusSelection();
    syncUrlHash();
    renderAllViews();
  }

  function selectEntry(entryId, scrollFocus = false) {
    const entry = state.entryById.get(entryId);
    if (!entry) return;
    if (entry.isInternal && !state.showInternal) {
      state.showInternal = true;
      syncInternalCheckboxes();
    }
    if (entry.zoneId !== state.activeZoneId) {
      selectZone(entry.zoneId, entry.subSection, entry.id, scrollFocus);
      return;
    }
    state.activeSubSection = entry.subSection;
    state.activeEntryId = entry.id;
    state.showMobileEng = false;
    clearSearchSilently();
    ensureValidFocusSelection();
    syncUrlHash();
    renderAllViews();
    if (scrollFocus) {
      document.getElementById("focusStage")?.scrollIntoView({ behavior: "smooth", block: "start" });
    }
  }

  function stepEntry(delta) {
    const flat = getAllZoneEntries(state.activeZoneId);
    if (!flat.length) return;
    const curIdx = flat.findIndex(it => it.entry.id === state.activeEntryId);
    const nextIdx = curIdx + delta;
    if (nextIdx < 0 || nextIdx >= flat.length) return;
    const prevSub = state.activeSubSection;
    const target = flat[nextIdx];
    selectEntry(target.entry.id, false);
    if (target.subSection !== prevSub) {
      const partLabel = getPartLabel(target.subSection, target.group, false);
      showToast(`已切换至「${partLabel}」`);
    }
  }

  function jumpNextUnreviewed() {
    const flat = getAllZoneEntries(state.activeZoneId);
    if (!flat.length) return;
    const curIdx = Math.max(0, flat.findIndex(it => it.entry.id === state.activeEntryId));
    for (let step = 1; step <= flat.length; step++) {
      const cand = flat[(curIdx + step) % flat.length];
      if (!isEntryReviewed(cand.entry.id)) {
        const prevSub = state.activeSubSection;
        selectEntry(cand.entry.id, false);
        if (cand.subSection !== prevSub) {
          showToast(`已跳至下一未评部分「${getPartLabel(cand.subSection, cand.group, false)}」`);
        }
        return;
      }
    }
    showToast("本分区所有词条均已认可或编辑完成！");
  }

  function clearSearchSilently() {
    if (!state.searchQuery) return;
    state.searchQuery = "";
    const inp = document.getElementById("globalSearch");
    if (inp) inp.value = "";
    document.getElementById("clearSearchBtn")?.classList.add("hidden");
    document.getElementById("topbar")?.classList.remove("search-open");
  }

  async function jumpToEntry(entryId) {
    const entry = state.entryById.get(entryId);
    if (!entry) return;
    closeDrawer();
    closeModal();
    closeMobileMenu();
    if (entry.isInternal && !state.showInternal) {
      state.showInternal = true;
      syncInternalCheckboxes();
    }
    await selectZone(entry.zoneId, entry.subSection, entry.id, true);
  }

  // ---------------- Editor Live State & Actions ----------------
  function handleEditorChange(entryId, value) {
    const entry = state.entryById.get(entryId);
    if (!entry) return;
    const group = state.groupById.get(entry.groupId);
    const card = document.getElementById("focusEditorCard");
    const draftPill = document.getElementById("editorDraftPill");
    const valSlot = document.querySelector(`[data-val-slot="${CSS.escape(entryId)}"]`);
    const submitBtn = document.querySelector(`[data-action="submit-entry"][data-entry-id="${CSS.escape(entryId)}"]`);
    const resetBtn = document.querySelector(`[data-action="reset-draft"][data-entry-id="${CSS.escape(entryId)}"]`);
    const ratInput = document.querySelector(`[data-rationale-input="${CSS.escape(entryId)}"]`);

    const trimmed = value.trim();
    const isModified = trimmed.length > 0 && trimmed !== entry.zhs.trim();

    if (isModified) {
      state.drafts[entryId] = {
        text: value,
        rationale: ratInput ? ratInput.value : (state.drafts[entryId]?.rationale || ""),
        updatedAt: new Date().toISOString(),
      };
      persistDrafts();
    } else if (state.drafts[entryId]) {
      delete state.drafts[entryId];
      persistDrafts();
    }

    card?.classList.toggle("has-draft", isModified);
    if (draftPill) {
      draftPill.classList.toggle("hidden", !isModified);
    }

    if (trimmed) {
      const valRes = validateDraft(entry, value);
      if (valSlot) valSlot.innerHTML = renderValidationAndPreviewHtml(entry, group, value, valRes);
      if (submitBtn) submitBtn.disabled = !valRes.changed;
      if (resetBtn) resetBtn.disabled = false;

      const missing = new Set(valRes.missingVars);
      card?.querySelectorAll(".var-insert-btn").forEach(b => {
        const vname = b.dataset.var.slice(1, -1);
        b.classList.toggle("is-missing", missing.has(vname));
      });
    } else {
      if (valSlot) valSlot.innerHTML = "";
      if (submitBtn) submitBtn.disabled = true;
      if (resetBtn) resetBtn.disabled = true;
      card?.querySelectorAll(".var-insert-btn").forEach(b => b.classList.remove("is-missing"));
    }

    if (entry.table === "cards") updateCardPreviewForEntry(entryId, value);
  }

  // ---------------- API Mutations: Submit, Endorse, Up/Down Vote, Comments ----------------
  async function submitSingleEntry(entryId) {
    const entry = state.entryById.get(entryId);
    if (!entry) return;
    const ta = document.querySelector(`[data-editor-input="${CSS.escape(entryId)}"]`);
    const rat = document.querySelector(`[data-rationale-input="${CSS.escape(entryId)}"]`);
    const text = ta ? ta.value : (state.drafts[entryId]?.text || "");
    const rationale = rat ? rat.value : (state.drafts[entryId]?.rationale || "");

    if (!text.trim() || text.trim() === entry.zhs.trim()) {
      showToast("请先输入与现用文本不同的修改版本");
      return;
    }
    if (!state.authorName) {
      openAuthorModal(() => submitSingleEntry(entryId));
      return;
    }
    const val = validateDraft(entry, text);
    const btn = document.querySelector(`[data-action="submit-entry"][data-entry-id="${CSS.escape(entryId)}"]`);
    if (btn) btn.disabled = true;
    try {
      const res = await apiFetch("/api/submissions", {
        method: "POST",
        body: {
          entry_id: entry.id,
          table_name: entry.table,
          loc_key: entry.key,
          zone_id: entry.zoneId,
          base_zhs: entry.zhs,
          proposed_zhs: text,
          rationale,
          author_name: getAuthorName(),
          has_var_warning: val.ok ? 0 : 1,
        },
      });
      delete state.drafts[entryId];
      persistDrafts();
      state.viewerSubmittedEntries.add(entryId);
      persistSubmittedSet();
      showToast(res.duplicate ? "社区已有相同提案，已为你自动赞同" : "创意版本已提交到分区展示！");
      await Promise.all([loadStats(), loadZoneSubmissions(state.activeZoneId)]);
      renderAllViews();
    } catch (err) {
      showToast(`提交失败：${err.message}`);
      if (btn) btn.disabled = false;
    }
  }

  async function submitAllDrafts() {
    const ids = Object.keys(state.drafts).filter(id => {
      const e = state.entryById.get(id);
      return e && state.drafts[id]?.text && state.drafts[id].text.trim() !== e.zhs.trim();
    });
    if (!ids.length) {
      showToast("当前没有待提交的有效草稿");
      return;
    }
    if (!state.authorName) {
      openAuthorModal(() => submitAllDrafts());
      return;
    }
    const batch = ids.slice(0, 50).map(id => {
      const e = state.entryById.get(id);
      const d = state.drafts[id];
      const val = validateDraft(e, d.text);
      return {
        entry_id: e.id,
        table_name: e.table,
        loc_key: e.key,
        zone_id: e.zoneId,
        base_zhs: e.zhs,
        proposed_zhs: d.text,
        rationale: d.rationale || "",
        has_var_warning: val.ok ? 0 : 1,
      };
    });
    try {
      const res = await apiFetch("/api/submissions/batch", {
        method: "POST",
        body: { author_name: getAuthorName(), items: batch },
      });
      for (const it of res.items || []) {
        delete state.drafts[it.entry_id];
        state.viewerSubmittedEntries.add(it.entry_id);
      }
      persistDrafts();
      persistSubmittedSet();
      showToast(`批量提交完成：新增 ${res.created} 条，重复自动赞同 ${res.duplicates} 条`);
      await Promise.all([loadStats(), loadZoneSubmissions(state.activeZoneId)]);
      renderAllViews();
      if (state.activeDrawer === "drafts") renderDraftsDrawer();
    } catch (err) {
      showToast(`批量提交失败：${err.message}`);
    }
  }

  async function toggleEndorse(entryId, btnEl) {
    const entry = state.entryById.get(entryId);
    if (!entry) return;
    if (btnEl) btnEl.disabled = true;
    try {
      const res = await apiFetch("/api/endorsements/toggle", {
        method: "POST",
        body: { entry_id: entry.id, zone_id: entry.zoneId },
      });
      state.endorsementCounts.set(entry.id, Number(res.count) || 0);
      if (res.endorsed) state.viewerEndorsed.add(entry.id);
      else state.viewerEndorsed.delete(entry.id);

      if (btnEl) {
        btnEl.classList.toggle("is-endorsed", Boolean(res.endorsed));
        btnEl.innerHTML = `
          <span class="inline-ico-txt">${res.endorsed ? `${ico("ico_tick_green.webp", "ui-ico")}<span>已认可当前文本</span>` : `${ico("ico_thumb_up.webp", "ui-ico")}<span>当前文本挺好</span>`}</span>
          <span class="endorse-count" id="endorseCountNum">${Number(res.count) || 0}</span>
        `;
      }
      showToast(res.endorsed ? "已认可现用中文，感谢反馈" : "已取消当前条目认可");
      await loadStats();
      renderShowcaseSection();
    } catch (err) {
      showToast(`认可操作失败：${err.message}`);
    } finally {
      if (btnEl) btnEl.disabled = false;
    }
  }

  async function handleVote(subId, dirInt) {
    const sub = state.allLoadedSubmissions.get(subId);
    const targetDir = sub && sub.viewer_vote === dirInt ? 0 : dirInt;
    try {
      const res = await apiFetch(`/api/submissions/${encodeURIComponent(subId)}/vote`, {
        method: "POST",
        body: { direction: targetDir },
      });
      if (sub) {
        sub.viewer_vote = Number(res.viewer_vote ?? targetDir);
        sub.viewer_voted = Boolean(res.voted);
        sub.votes_count = Number(res.votes_count ?? 0);
        sub.upvotes_count = Number(res.upvotes_count ?? 0);
        sub.downvotes_count = Number(res.downvotes_count ?? 0);
      }

      // Live DOM sync for this card
      const card = document.querySelector(`.showcase-card[data-sub-id="${CSS.escape(subId)}"]`);
      if (card && sub) {
        const upBtn = card.querySelector(`.vote-up`);
        const downBtn = card.querySelector(`.vote-down`);
        const netEl = card.querySelector(`[data-net-score="${CSS.escape(subId)}"]`);
        if (upBtn) {
          upBtn.classList.toggle("is-active", sub.viewer_vote === 1);
          const un = upBtn.querySelector(".up-num");
          if (un) un.textContent = String(sub.upvotes_count);
        }
        if (downBtn) {
          downBtn.classList.toggle("is-active", sub.viewer_vote === -1);
          const dn = downBtn.querySelector(".down-num");
          if (dn) dn.textContent = String(sub.downvotes_count);
        }
        if (netEl) {
          const total = sub.upvotes_count + sub.downvotes_count;
          netEl.textContent = total > 0 ? `净 ${sub.votes_count > 0 ? "+" : ""}${sub.votes_count}` : "";
          netEl.className = `net-score-chip ${sub.votes_count > 0 ? "pos" : (sub.votes_count < 0 ? "neg" : "")}`;
        }
      }
      loadStats();
    } catch (err) {
      showToast(`投票失败：${err.message}`);
    }
  }

  async function toggleComments(subId) {
    if (state.expandedComments.has(subId)) {
      state.expandedComments.delete(subId);
      renderShowcaseSection();
      return;
    }
    state.expandedComments.add(subId);
    if (!state.commentsCache.has(subId)) {
      state.loadingComments.add(subId);
      renderShowcaseSection();
      try {
        const data = await apiFetch(`/api/submissions/${encodeURIComponent(subId)}/comments`);
        state.commentsCache.set(subId, data.items || []);
        const sub = state.allLoadedSubmissions.get(subId);
        if (sub && typeof data.total === "number") sub.comments_count = data.total;
      } catch (err) {
        showToast(`评论加载失败：${err.message}`);
      } finally {
        state.loadingComments.delete(subId);
      }
    }
    renderShowcaseSection();
    const inp = document.querySelector(`[data-comment-form="${CSS.escape(subId)}"] .comment-input`);
    inp?.focus();
  }

  async function submitComment(subId, bodyText) {
    const body = String(bodyText || "").trim();
    if (!body) {
      showToast("请先输入评论内容");
      return;
    }
    if (!state.authorName) {
      openAuthorModal(() => submitComment(subId, body));
      return;
    }
    try {
      const res = await apiFetch(`/api/submissions/${encodeURIComponent(subId)}/comments`, {
        method: "POST",
        body: { body, author_name: getAuthorName() },
      });
      const existing = state.commentsCache.get(subId) || [];
      if (res.item) existing.push(res.item);
      state.commentsCache.set(subId, existing);
      const sub = state.allLoadedSubmissions.get(subId);
      if (sub) sub.comments_count = Number(res.comments_count ?? existing.length);
      state.expandedComments.add(subId);
      showToast("评论已发表");
      renderShowcaseSection();
      loadStats();
    } catch (err) {
      showToast(`发表评论失败：${err.message}`);
    }
  }

  async function adminDeleteComment(commentId, subId) {
    if (!window.confirm("确定删除这条评论吗？")) return;
    try {
      const res = await apiFetch(`/api/admin/comments/${encodeURIComponent(commentId)}`, { method: "DELETE" });
      const list = (state.commentsCache.get(subId) || []).filter(c => c.id !== commentId);
      state.commentsCache.set(subId, list);
      const sub = state.allLoadedSubmissions.get(subId);
      if (sub) sub.comments_count = Number(res.comments_count ?? list.length);
      showToast("评论已删除");
      renderShowcaseSection();
      loadStats();
    } catch (err) {
      showToast(`删除评论失败：${err.message}`);
    }
  }

  // ---------------- Admin Auth & Review ----------------
  async function checkAdminSession() {
    try {
      const res = await apiFetch("/api/admin/me");
      state.isAdmin = Boolean(res.authenticated);
    } catch {
      state.isAdmin = false;
    }
    syncAdminUI();
  }

  async function adminReview(subId, newStatus) {
    let note = "";
    if (newStatus === "rejected") {
      note = window.prompt("可选：填写驳回说明（留空则直接驳回）", "") ?? "";
    }
    try {
      await apiFetch(`/api/admin/submissions/${encodeURIComponent(subId)}`, {
        method: "PATCH",
        body: { status: newStatus, reviewer_note: note, exclusive_approve: true },
      });
      showToast(newStatus === "approved" ? "已采纳为该词条胜出版本" : "已更新审核状态");
      await Promise.all([loadStats(), loadZoneSubmissions(state.activeZoneId)]);
      renderAllViews();
      if (state.activeDrawer === "admin") renderAdminDrawer();
    } catch (err) {
      showToast(`审核操作失败：${err.message}`);
    }
  }

  async function adminDelete(subId) {
    if (!window.confirm("确定永久删除这条提案及其投票和评论记录吗？")) return;
    try {
      await apiFetch(`/api/admin/submissions/${encodeURIComponent(subId)}`, { method: "DELETE" });
      state.expandedComments.delete(subId);
      state.commentsCache.delete(subId);
      showToast("已删除该提案");
      await Promise.all([loadStats(), loadZoneSubmissions(state.activeZoneId)]);
      renderAllViews();
      if (state.activeDrawer === "admin") renderAdminDrawer();
    } catch (err) {
      showToast(`删除失败：${err.message}`);
    }
  }

  async function exportApprovedJson() {
    try {
      const data = await apiFetch("/api/admin/export-patch?status=approved");
      const blob = new Blob([JSON.stringify(data, null, 2)], { type: "application/json" });
      const url = URL.createObjectURL(blob);
      const a = document.createElement("a");
      a.href = url;
      a.download = `sts2-things-approved-patch-${new Date().toISOString().slice(0, 10)}.json`;
      a.click();
      URL.revokeObjectURL(url);
      showToast(`已导出 ${data.count} 条已采纳改动`);
    } catch (err) {
      showToast(`导出失败：${err.message}`);
    }
  }

  // ---------------- Drawers, Mobile Quick Menu & Modals ----------------
  function openMobileMenu() {
    document.getElementById("mobileMenuBackdrop")?.classList.remove("hidden");
    const sheet = document.getElementById("mobileMenuSheet");
    sheet?.classList.remove("hidden");
    sheet?.setAttribute("aria-hidden", "false");
    document.getElementById("mobileMenuBtn")?.setAttribute("aria-expanded", "true");
  }

  function closeMobileMenu() {
    document.getElementById("mobileMenuBackdrop")?.classList.add("hidden");
    const sheet = document.getElementById("mobileMenuSheet");
    sheet?.classList.add("hidden");
    sheet?.setAttribute("aria-hidden", "true");
    document.getElementById("mobileMenuBtn")?.setAttribute("aria-expanded", "false");
  }

  function openDrawer(kind, eyebrow, title) {
    closeMobileMenu();
    state.activeDrawer = kind;
    document.getElementById("drawerEyebrow").textContent = eyebrow;
    document.getElementById("drawerTitle").textContent = title;
    document.getElementById("drawerBackdrop").classList.remove("hidden");
    const el = document.getElementById("sideDrawer");
    el.classList.remove("hidden");
    el.setAttribute("aria-hidden", "false");
  }

  function closeDrawer() {
    state.activeDrawer = null;
    document.getElementById("drawerBackdrop").classList.add("hidden");
    const el = document.getElementById("sideDrawer");
    el.classList.add("hidden");
    el.setAttribute("aria-hidden", "true");
  }

  async function renderCommunityDrawer(tab = "recent") {
    openDrawer("community", "社区动态", "社区提案动态与贡献榜");
    const body = document.getElementById("drawerBody");
    body.innerHTML = `<p style="color:var(--text-muted)">正在同步社区数据…</p>`;
    await loadStats();
    const recent = state.stats.recent || [];
    const lb = state.stats.leaderboard || [];

    body.innerHTML = `
      <div class="drawer-tabs">
        <button type="button" class="filter-chip ${tab === "recent" ? "active" : ""}" id="tabCommRecent">最新提案 (${recent.length})</button>
        <button type="button" class="filter-chip ${tab === "leaders" ? "active" : ""}" id="tabCommLeaders">贡献者榜单 (${lb.length})</button>
      </div>
      ${tab === "recent" ? (recent.length ? recent.map(s => {
        const entry = state.entryById.get(s.entry_id);
        const grp = entry ? state.groupById.get(entry.groupId) : null;
        return `
          <div class="drawer-card">
            <div class="drawer-card-head">
              <div class="showcase-meta-row">
                <span class="status-pill ${escHtml(s.status)}">${statusLabel(s.status)}</span>
                <span class="prop-author">${escHtml(s.author_name)}</span>
                <span class="prop-time">${escHtml(formatRelTime(s.created_at))}</span>
              </div>
              <span class="picker-mini-badge">${ico("ico_thumb_up.webp", "ui-ico ico-xs")} ${Number(s.votes_count || 0)}</span>
            </div>
            <div style="font-size:12px;color:var(--sts-gold-soft);font-weight:700">${escHtml(grp ? `${grp.title} · ${entry.label}` : s.entry_id)}</div>
            <div class="prop-text">${renderSTS2RichText(s.proposed_zhs, { entry, lang: "zhs" })}</div>
            <div class="left-tools">
              <button type="button" class="mini-link-btn" data-action="jump-entry" data-entry-id="${escHtml(s.entry_id)}">定位到工作台 ${ico("ico_arrow_right.webp", "ui-ico ico-xs")}</button>
            </div>
          </div>
        `;
      }).join("") : `<div class="empty-state"><h3>暂无社区提案</h3><p>成为第一位为《尖塔：琐事》润色文案的贡献者吧！</p></div>`) : (lb.length ? lb.map((row, idx) => `
        <div class="leaderboard-row">
          <div style="display:flex;align-items:center;gap:10px">
            <span class="rank-num">${idx + 1}</span>
            <div>
              <strong style="color:var(--sts-cream)">${escHtml(row.author_name)}</strong>
              <div style="font-size:11px;color:var(--text-muted)">提交 ${row.submissions} 条 · 采纳 ${row.approved} 条</div>
            </div>
          </div>
          <span class="status-pill approved">净赞 ${row.votes}</span>
        </div>
      `).join("") : `<div class="empty-state"><h3>贡献榜虚位以待</h3></div>`)}
    `;
    document.getElementById("tabCommRecent")?.addEventListener("click", () => renderCommunityDrawer("recent"));
    document.getElementById("tabCommLeaders")?.addEventListener("click", () => renderCommunityDrawer("leaders"));
  }

  function renderDraftsDrawer() {
    openDrawer("drafts", "本地草稿", "本地草稿箱（批量提交）");
    const body = document.getElementById("drawerBody");
    const ids = Object.keys(state.drafts);
    if (!ids.length) {
      body.innerHTML = `<div class="empty-state"><h3>草稿箱为空</h3><p>你在专注工作台右侧修改的任意词条都会自动暂存在这里，支持一次性批量提交到社区。</p></div>`;
      return;
    }
    body.innerHTML = `
      <div style="display:flex;justify-content:space-between;align-items:center;gap:10px;margin-bottom:14px;flex-wrap:wrap">
        <span style="font-size:12px;color:var(--text-sub)">共 ${ids.length} 条本地未提交修改（署名：<strong>${escHtml(getAuthorName())}</strong>）</span>
        <div style="display:flex;gap:8px">
          <button type="button" class="spire-btn danger-btn" id="clearAllDraftsBtn">全部清空</button>
          <button type="button" class="spire-btn gold-btn" id="batchSubmitBtn">一次性全部提交</button>
        </div>
      </div>
      ${ids.map(id => {
        const e = state.entryById.get(id);
        const g = e ? state.groupById.get(e.groupId) : null;
        const d = state.drafts[id];
        if (!e) return "";
        const val = validateDraft(e, d.text);
        return `
          <div class="drawer-card">
            <div class="drawer-card-head">
              <strong style="color:var(--sts-gold-soft);font-size:13px">${escHtml(g ? g.title : e.table)} · ${escHtml(e.label)}</strong>
              <span class="status-pill ${val.ok ? "approved" : "rejected"}">${val.ok ? `${ico("ico_tick_green.webp", "ui-ico ico-xs")} 校验通过` : `${ico("ico_warn.webp", "ui-ico ico-xs")} 变量预警`}</span>
            </div>
            <div class="diff-box">${computeDiffHtml(e.zhs, d.text)}</div>
            <div class="left-tools">
              <button type="button" class="mini-link-btn" data-action="jump-entry" data-entry-id="${escHtml(id)}">定位编辑 ${ico("ico_arrow_right.webp", "ui-ico ico-xs")}</button>
              <button type="button" class="mini-link-btn" data-action="reset-draft" data-entry-id="${escHtml(id)}">移除此草稿</button>
            </div>
          </div>
        `;
      }).join("")}
    `;
    document.getElementById("batchSubmitBtn")?.addEventListener("click", submitAllDrafts);
    document.getElementById("clearAllDraftsBtn")?.addEventListener("click", () => {
      if (!window.confirm("确定清空所有本地未提交草稿？")) return;
      state.drafts = {};
      persistDrafts();
      renderDraftsDrawer();
      renderAllViews();
    });
  }

  async function renderAdminDrawer(statusFilter = "pending") {
    if (!state.isAdmin) { openAdminLoginModal(); return; }
    openDrawer("admin", "典籍审校", "管理员审核与写回工作台");
    const body = document.getElementById("drawerBody");
    body.innerHTML = `<p style="color:var(--text-muted)">正在加载审核队列…</p>`;
    try {
      const data = await apiFetch(`/api/submissions?status=${encodeURIComponent(statusFilter)}&limit=100&sort=votes`);
      const items = (data.items || []).map(normalizeSubmission);
      for (const it of items) state.allLoadedSubmissions.set(it.id, it);
      body.innerHTML = `
        <div class="drawer-tabs">
          ${["pending", "approved", "merged", "rejected"].map(st =>
            `<button type="button" class="filter-chip ${statusFilter === st ? "active" : ""}" data-admin-tab="${st}">${statusLabel(st)}</button>`
          ).join("")}
        </div>
        <div class="admin-cli-box">
          本地一键写回命令（严格保留原表 CRLF/LF）：<br>
          <code style="color:var(--sts-gold)">node scripts/pull-approved.mjs --mark-merged</code>
        </div>
        ${items.length ? items.map(s => {
          const entry = state.entryById.get(s.entry_id);
          const grp = entry ? state.groupById.get(entry.groupId) : null;
          return `
            <div class="drawer-card">
              <div class="drawer-card-head">
                <div class="showcase-meta-row">
                  <span class="status-pill ${escHtml(s.status)}">${statusLabel(s.status)}</span>
                  <span class="prop-author">${escHtml(s.author_name)}</span>
                  <span class="prop-time">${escHtml(formatRelTime(s.created_at))}</span>
                </div>
                <span class="picker-mini-badge">${ico("ico_thumb_up.webp", "ui-ico ico-xs")} ${s.upvotes_count} / ${ico("ico_thumb_down.webp", "ui-ico ico-xs")} ${s.downvotes_count}</span>
              </div>
              <div style="font-size:12px;color:var(--sts-gold-soft);font-weight:700">${escHtml(grp ? `${grp.title} · ${entry.label}` : s.entry_id)}</div>
              <div class="diff-box">${entry ? computeDiffHtml(entry.zhs, s.proposed_zhs) : escHtml(s.proposed_zhs)}</div>
              ${s.rationale ? `<div class="prop-rationale">${ico("ico_tip.webp", "ui-ico ico-sm")}<span>${escHtml(s.rationale)}</span></div>` : ""}
              <div class="left-tools">
                <button type="button" class="mini-link-btn" data-action="jump-entry" data-entry-id="${escHtml(s.entry_id)}">定位词条 ${ico("ico_arrow_right.webp", "ui-ico ico-xs")}</button>
                <button type="button" class="mini-link-btn admin-approve" data-action="admin-review" data-sub-id="${escHtml(s.id)}" data-status="approved">${ico("ico_tick_gold.webp", "ui-ico ico-xs")} 采纳</button>
                <button type="button" class="mini-link-btn admin-reject" data-action="admin-review" data-sub-id="${escHtml(s.id)}" data-status="rejected">${ico("ico_close_red.webp", "ui-ico ico-xs")} 驳回</button>
                <button type="button" class="mini-link-btn" data-action="admin-delete" data-sub-id="${escHtml(s.id)}">${ico("ico_trash.webp", "ui-ico ico-xs")} 删除</button>
              </div>
            </div>
          `;
        }).join("") : `<div class="empty-state"><h3>当前状态队列为空</h3></div>`}
      `;
      body.querySelectorAll("[data-admin-tab]").forEach(btn => {
        btn.addEventListener("click", () => renderAdminDrawer(btn.dataset.adminTab));
      });
    } catch (err) {
      body.innerHTML = `<div class="empty-state"><h3>加载失败</h3><p>${escHtml(err.message)}</p></div>`;
    }
  }

  function openModal(title, bodyHtml) {
    document.getElementById("modalTitle").textContent = title;
    document.getElementById("modalBody").innerHTML = bodyHtml;
    document.getElementById("modalBackdrop").classList.remove("hidden");
  }

  function closeModal() {
    document.getElementById("modalBackdrop").classList.add("hidden");
    document.getElementById("modalCard")?.classList.remove("is-picker");
  }

  function openAuthorModal(onSaved = null) {
    closeMobileMenu();
    document.getElementById("modalCard")?.classList.remove("is-picker");
    openModal("设置贡献者署名昵称", `
      <form id="authorForm">
        <div class="modal-field">
          <label for="authorInput">你希望在社区提案、评论与鸣谢名单中显示的署名（无需注册，随时可改）：</label>
          <input id="authorInput" class="modal-input" type="text" maxlength="32" required placeholder="例如：爬塔文字校对员 / 你的 ID" value="${escHtml(state.authorName)}">
        </div>
        <div class="modal-actions">
          <button type="button" class="spire-btn" id="cancelModalBtn">取消</button>
          <button type="submit" class="spire-btn gold-btn">保存署名</button>
        </div>
      </form>
    `);
    const inp = document.getElementById("authorInput");
    inp?.focus();
    document.getElementById("cancelModalBtn")?.addEventListener("click", closeModal);
    document.getElementById("authorForm")?.addEventListener("submit", ev => {
      ev.preventDefault();
      const name = inp.value.trim().slice(0, 32);
      if (!name) return;
      state.authorName = name;
      localStorage.setItem(LS_AUTHOR, name);
      syncAuthorUI();
      closeModal();
      showToast(`已设置署名：${name}`);
      if (onSaved) onSaved();
    });
  }

  function openAdminLoginModal() {
    closeMobileMenu();
    document.getElementById("modalCard")?.classList.remove("is-picker");
    openModal("管理员审核登录", `
      <form id="adminLoginForm">
        <div class="modal-field">
          <label for="adminPassInput">管理员访问密钥（安全会话）：</label>
          <input id="adminPassInput" class="modal-input" type="password" required autocomplete="current-password" placeholder="输入管理员密钥">
          <div id="adminLoginErr" style="color:var(--sts-red);font-size:12px;margin-top:6px"></div>
        </div>
        <div class="modal-actions">
          <button type="button" class="spire-btn" id="cancelModalBtn">取消</button>
          <button type="submit" class="spire-btn gold-btn">安全登录</button>
        </div>
      </form>
    `);
    document.getElementById("adminPassInput")?.focus();
    document.getElementById("cancelModalBtn")?.addEventListener("click", closeModal);
    document.getElementById("adminLoginForm")?.addEventListener("submit", async ev => {
      ev.preventDefault();
      const pw = document.getElementById("adminPassInput").value;
      const errEl = document.getElementById("adminLoginErr");
      errEl.textContent = "";
      try {
        await apiFetch("/api/admin/login", { method: "POST", body: { password: pw } });
        state.isAdmin = true;
        syncAdminUI();
        closeModal();
        showToast("已进入管理员审核模式");
        await loadZoneSubmissions(state.activeZoneId);
        renderAllViews();
      } catch (err) {
        errEl.textContent = err.status === 401 ? "密钥不正确，请检查后重试" : `登录失败：${err.message}`;
      }
    });
  }

  // ---------------- URL Hash Parsing ----------------
  function parseHashRoute() {
    const raw = (location.hash || "").replace(/^#/, "");
    if (!raw) return null;

    // Legacy #zone=... compatibility
    const legacy = raw.match(/^zone=([^&]+)/);
    if (legacy) {
      try {
        const z = decodeURIComponent(legacy[1]);
        if (state.zoneById.has(z)) return { zoneId: z, subSection: null, entryId: null };
      } catch {
        return null;
      }
    }

    const parts = raw.split("/").map(seg => {
      try { return decodeURIComponent(seg); } catch { return seg; }
    });
    const [zoneId, subSection, entryId] = parts;
    if (entryId && state.entryById.has(entryId)) {
      const e = state.entryById.get(entryId);
      return { zoneId: e.zoneId, subSection: e.subSection, entryId: e.id };
    }
    if (zoneId && state.zoneById.has(zoneId)) {
      return { zoneId, subSection: subSection || null, entryId: null };
    }
    return null;
  }

  // ---------------- Delegated Event Binding ----------------
  function bindEvents() {
    // Mobile quick menu sheet
    document.getElementById("mobileMenuBtn")?.addEventListener("click", openMobileMenu);
    document.getElementById("closeMobileMenuBtn")?.addEventListener("click", closeMobileMenu);
    document.getElementById("mobileMenuBackdrop")?.addEventListener("click", closeMobileMenu);

    const toggleVarMode = () => {
      state.varMode = state.varMode === "sample" ? "raw" : "sample";
      localStorage.setItem(LS_VAR_MODE, state.varMode);
      syncVarModeUI();
      renderAllViews();
    };
    document.getElementById("varModeBtn")?.addEventListener("click", toggleVarMode);
    document.getElementById("mobileVarModeBtn")?.addEventListener("click", toggleVarMode);

    document.getElementById("authorBtn")?.addEventListener("click", () => openAuthorModal());
    document.getElementById("mobileAuthorBtn")?.addEventListener("click", () => openAuthorModal());

    const openAdminAction = () => {
      if (state.isAdmin) renderAdminDrawer("pending");
      else openAdminLoginModal();
    };
    document.getElementById("adminBtn")?.addEventListener("click", openAdminAction);
    document.getElementById("mobileAdminBtn")?.addEventListener("click", openAdminAction);

    const onInternalToggle = ev => {
      state.showInternal = ev.target.checked;
      syncInternalCheckboxes();
      renderAllViews();
    };
    document.getElementById("toggleInternal")?.addEventListener("change", onInternalToggle);
    document.getElementById("toggleInternalMobile")?.addEventListener("change", onInternalToggle);

    // Topbar search (Desktop + Mobile expandable bar)
    const searchEl = document.getElementById("globalSearch");
    const clearBtn = document.getElementById("clearSearchBtn");
    const topbar = document.getElementById("topbar");

    document.getElementById("mobileSearchBtn")?.addEventListener("click", () => {
      const opened = topbar.classList.toggle("search-open");
      if (opened) searchEl.focus();
    });

    let searchTimer = null;
    searchEl?.addEventListener("input", () => {
      clearTimeout(searchTimer);
      clearBtn.classList.toggle("hidden", !searchEl.value);
      searchTimer = setTimeout(() => {
        state.searchQuery = searchEl.value;
        renderSearchStage();
      }, 140);
    });
    clearBtn?.addEventListener("click", () => {
      searchEl.value = "";
      clearBtn.classList.add("hidden");
      state.searchQuery = "";
      topbar.classList.remove("search-open");
      renderAllViews();
    });

    // Global keyboard shortcuts: Ctrl+K, Alt+Left / Alt+Right, Escape
    window.addEventListener("keydown", ev => {
      if ((ev.ctrlKey || ev.metaKey) && ev.key.toLowerCase() === "k") {
        ev.preventDefault();
        topbar.classList.add("search-open");
        searchEl.focus();
        searchEl.select();
      } else if (ev.altKey && ev.key === "ArrowLeft" && !state.searchQuery.trim()) {
        ev.preventDefault();
        stepEntry(-1);
      } else if (ev.altKey && ev.key === "ArrowRight" && !state.searchQuery.trim()) {
        ev.preventDefault();
        stepEntry(1);
      } else if (ev.key === "Escape") {
        closeModal();
        closeDrawer();
        closeMobileMenu();
        if (state.searchQuery.trim()) {
          clearSearchSilently();
          renderAllViews();
        }
      }
    });

    // Topbar actions
    document.getElementById("brandHome")?.addEventListener("click", ev => {
      ev.preventDefault();
      selectZone(DEFAULT_ZONE_ID, null, null, false);
    });
    document.getElementById("communityBtn")?.addEventListener("click", () => renderCommunityDrawer("recent"));
    document.getElementById("draftsBtn")?.addEventListener("click", renderDraftsDrawer);
    document.getElementById("openAdminQueueBtn")?.addEventListener("click", () => renderAdminDrawer("pending"));
    document.getElementById("exportPatchBtn")?.addEventListener("click", exportApprovedJson);
    document.getElementById("adminLogoutBtn")?.addEventListener("click", async () => {
      await apiFetch("/api/admin/logout", { method: "POST" }).catch(() => {});
      state.isAdmin = false;
      syncAdminUI();
      showToast("已退出管理员模式");
      await loadZoneSubmissions(state.activeZoneId);
      renderAllViews();
    });

    // Drawer / Modal backdrops
    document.getElementById("closeDrawerBtn")?.addEventListener("click", closeDrawer);
    document.getElementById("drawerBackdrop")?.addEventListener("click", closeDrawer);
    document.getElementById("closeModalBtn")?.addEventListener("click", closeModal);
    document.getElementById("modalBackdrop")?.addEventListener("click", ev => {
      if (ev.target.id === "modalBackdrop") closeModal();
    });

    // 3-Tier Cascade Navigation clicks
    document.getElementById("cascadeNav")?.addEventListener("click", ev => {
      const catBtn = ev.target.closest("[data-cat-id]");
      if (catBtn) {
        selectCategory(catBtn.dataset.catId);
        return;
      }
      const zoneBtn = ev.target.closest("[data-zone-id]");
      if (zoneBtn) {
        selectZone(zoneBtn.dataset.zoneId);
        return;
      }
      const partBtn = ev.target.closest("[data-part-id]");
      if (partBtn) {
        selectPart(partBtn.dataset.partId);
      }
    });

    // Delegated clicks inside mainStage & sideDrawer
    const handleActionClick = async ev => {
      if (ev.target.id === "exitSearchBtn") {
        clearSearchSilently();
        renderAllViews();
        return;
      }

      const scopeBtn = ev.target.closest("[data-showcase-scope]");
      if (scopeBtn) {
        state.showcaseScope = scopeBtn.dataset.showcaseScope;
        renderShowcaseSection();
        return;
      }

      const sortBtn = ev.target.closest("[data-showcase-sort]");
      if (sortBtn) {
        const nextSort = sortBtn.dataset.showcaseSort;
        if (state.showcaseSort !== nextSort) {
          state.showcaseSort = nextSort;
          renderShowcaseSection();
          await loadZoneSubmissions(state.activeZoneId);
          renderShowcaseSection();
        }
        return;
      }

      const actEl = ev.target.closest("[data-action]");
      if (!actEl) return;
      const act = actEl.dataset.action;

      if (act === "prev-entry") {
        stepEntry(-1);
      } else if (act === "next-entry") {
        stepEntry(1);
      } else if (act === "next-unreviewed") {
        jumpNextUnreviewed();
      } else if (act === "open-entry-picker") {
        openEntryPickerModal();
      } else if (act === "copy-key") {
        navigator.clipboard?.writeText(actEl.dataset.key);
        showToast(`已复制键名：${actEl.dataset.key}`);
      } else if (act === "toggle-focus-eng") {
        state.showMobileEng = !state.showMobileEng;
        document.getElementById("paneOriginal")?.classList.toggle("show-eng", state.showMobileEng);
        actEl.classList.toggle("active", state.showMobileEng);
      } else if (act === "toggle-raw") {
        const box = document.querySelector(`[data-raw-box="${CSS.escape(actEl.dataset.entryId)}"]`);
        if (box) box.classList.toggle("hidden");
      } else if (act === "toggle-endorse") {
        toggleEndorse(actEl.dataset.entryId, actEl);
      } else if (act === "copy-to-editor") {
        const eid = actEl.dataset.entryId;
        const entry = state.entryById.get(eid);
        const ta = document.querySelector(`[data-editor-input="${CSS.escape(eid)}"]`);
        if (entry && ta) {
          ta.value = entry.zhs;
          ta.focus();
          handleEditorChange(eid, ta.value);
        }
      } else if (act === "fork-proposal") {
        const eid = actEl.dataset.entryId;
        const sub = state.allLoadedSubmissions.get(actEl.dataset.subId);
        if (!sub) return;
        await jumpToEntry(eid);
        const ta = document.querySelector(`[data-editor-input="${CSS.escape(eid)}"]`);
        if (ta) {
          ta.value = sub.proposed_zhs;
          ta.focus();
          handleEditorChange(eid, ta.value);
          showToast(`已载入「${sub.author_name}」的创意版本作为底稿`);
        }
      } else if (act === "wrap-tag") {
        const eid = actEl.dataset.entryId;
        const tag = actEl.dataset.tag;
        const ta = document.querySelector(`[data-editor-input="${CSS.escape(eid)}"]`);
        if (ta) {
          const s = ta.selectionStart ?? ta.value.length;
          const e = ta.selectionEnd ?? ta.value.length;
          const sel = ta.value.slice(s, e) || "关键词";
          const ins = `[${tag}]${sel}[/${tag}]`;
          ta.value = ta.value.slice(0, s) + ins + ta.value.slice(e);
          ta.focus();
          ta.setSelectionRange(s + tag.length + 2, s + tag.length + 2 + sel.length);
          handleEditorChange(eid, ta.value);
        }
      } else if (act === "insert-var") {
        const eid = actEl.dataset.entryId;
        const vtok = actEl.dataset.var;
        const ta = document.querySelector(`[data-editor-input="${CSS.escape(eid)}"]`);
        if (ta) {
          const s = ta.selectionStart ?? ta.value.length;
          const e = ta.selectionEnd ?? ta.value.length;
          ta.value = ta.value.slice(0, s) + vtok + ta.value.slice(e);
          ta.focus();
          ta.setSelectionRange(s + vtok.length, s + vtok.length);
          handleEditorChange(eid, ta.value);
        }
      } else if (act === "reset-draft") {
        const eid = actEl.dataset.entryId;
        delete state.drafts[eid];
        persistDrafts();
        const ta = document.querySelector(`[data-editor-input="${CSS.escape(eid)}"]`);
        if (ta) ta.value = "";
        const rat = document.querySelector(`[data-rationale-input="${CSS.escape(eid)}"]`);
        if (rat) rat.value = "";
        handleEditorChange(eid, "");
        if (state.activeDrawer === "drafts") renderDraftsDrawer();
      } else if (act === "submit-entry") {
        submitSingleEntry(actEl.dataset.entryId);
      } else if (act === "vote") {
        const dir = Number(actEl.dataset.voteDir || 1);
        handleVote(actEl.dataset.subId, dir);
      } else if (act === "toggle-comments") {
        toggleComments(actEl.dataset.subId);
      } else if (act === "toggle-prop-diff") {
        const dbox = document.querySelector(`[data-prop-diff="${CSS.escape(actEl.dataset.subId)}"]`);
        if (dbox) {
          const hidden = dbox.classList.toggle("hidden");
          actEl.classList.toggle("active", !hidden);
        }
      } else if (act === "jump-entry") {
        jumpToEntry(actEl.dataset.entryId);
      } else if (act === "admin-review") {
        adminReview(actEl.dataset.subId, actEl.dataset.status);
      } else if (act === "admin-delete") {
        adminDelete(actEl.dataset.subId);
      } else if (act === "admin-delete-comment") {
        adminDeleteComment(actEl.dataset.commentId, actEl.dataset.subId);
      }
    };

    document.getElementById("mainStage")?.addEventListener("click", handleActionClick);
    document.getElementById("sideDrawer")?.addEventListener("click", handleActionClick);

    // Inline comment form submission (delegated)
    document.getElementById("mainStage")?.addEventListener("submit", ev => {
      const form = ev.target.closest("[data-comment-form]");
      if (!form) return;
      ev.preventDefault();
      const subId = form.dataset.commentForm;
      const inp = form.querySelector(".comment-input");
      if (!inp) return;
      const val = inp.value;
      submitComment(subId, val);
    });

    // Live textarea / rationale input
    document.getElementById("mainStage")?.addEventListener("input", ev => {
      const ta = ev.target.closest("[data-editor-input]");
      if (ta) {
        handleEditorChange(ta.dataset.editorInput, ta.value);
        return;
      }
      const rat = ev.target.closest("[data-rationale-input]");
      if (rat) {
        const eid = rat.dataset.rationaleInput;
        if (state.drafts[eid]) {
          state.drafts[eid].rationale = rat.value;
          persistDrafts();
        }
      }
    });

    // Hash deep-link change listener
    window.addEventListener("hashchange", () => {
      const parsed = parseHashRoute();
      if (!parsed) return;
      if (
        parsed.zoneId !== state.activeZoneId ||
        (parsed.subSection && parsed.subSection !== state.activeSubSection) ||
        (parsed.entryId && parsed.entryId !== state.activeEntryId)
      ) {
        selectZone(parsed.zoneId, parsed.subSection, parsed.entryId, false);
      }
    });
  }

  // ---------------- Boot ----------------
  async function boot() {
    try {
      for (const cat of BIG_CATEGORIES) {
        for (const ng of cat.navGroups) {
          state.categoryByNavGroup.set(ng, cat);
        }
      }
      syncAuthorUI();
      syncVarModeUI();
      syncInternalCheckboxes();

      const catRes = await fetch("/data/catalog.json");
      if (!catRes.ok) throw new Error(`catalog HTTP ${catRes.status}`);
      const catalog = await catRes.json();
      state.catalog = catalog;

      for (const z of catalog.zones) {
        state.zoneById.set(z.id, z);
        state.groupsByZone.set(z.id, []);
      }
      for (const g of catalog.groups) {
        state.groupById.set(g.id, g);
        if (state.groupsByZone.has(g.zoneId)) state.groupsByZone.get(g.zoneId).push(g);
      }
      for (const e of catalog.entries) state.entryById.set(e.id, e);

      bindEvents();
      await Promise.all([checkAdminSession(), loadStats()]);

      const route = parseHashRoute();
      const initZone = route?.zoneId || DEFAULT_ZONE_ID;
      const initSub = route?.subSection || null;
      const initEntry = route?.entryId || null;

      document.getElementById("bootSplash")?.classList.add("hidden");
      document.getElementById("app")?.classList.remove("hidden");

      await selectZone(initZone, initSub, initEntry, false);

      if (location.pathname === "/admin") {
        if (state.isAdmin) renderAdminDrawer("pending");
        else openAdminLoginModal();
      }
    } catch (err) {
      const el = document.getElementById("bootStatus");
      if (el) el.textContent = `加载失败：${err.message}，请刷新重试`;
    }
  }

  boot();
})();
