// STS2_Things IntentGraph Review Workbench Controller
// Loaded via classic <script src="app.js"> for 100% file:// and static-host compatibility.
(function () {
  "use strict";

  const DATA = window.IG2_WEB_DATA;
  const R = window.IG2Renderer;

  if (!DATA || !R) {
    document.body.innerHTML =
      '<div style="padding:32px;color:#fca5a5;font-family:sans-serif;">' +
      "<h2>未加载到 data.js</h2><p>请先运行 <code>.\\scripts\\export-intentgraph-web.ps1</code> 生成数据文件。</p></div>";
    return;
  }

  const STORAGE_KEY = "sts2_things_ig2_review_v1";
  const ISSUE_TAGS = [
    "文本遮挡",
    "箭头穿节点",
    "数值偏差",
    "缺 A8/A9 档",
    "缺恐惧档",
    "变体/阶段不全",
    "术语不统一",
    "英文漏译/排版",
    "布局拥挤",
    "图标不准确",
    "条件表达式问题",
  ];

  const ACT_ORDER = [
    { key: "all", label: "全部" },
    { key: "act1", label: "一幕原版" },
    { key: "act2_hive", label: "二幕蜂巢" },
    { key: "act2_depths", label: "二幕深处" },
    { key: "act3_journey_corridor", label: "三幕长廊" },
    { key: "act3_journey_train", label: "三幕列车" },
    { key: "event_special", label: "事件/特殊" },
  ];

  const MODE_LABELS = {
    a0: "A0 基础",
    a8: "A8 强韧",
    a9: "A9 致命",
    dread: "恐惧 (Dread)",
  };

  // =========================================================================
  // Application State
  // =========================================================================
  const state = {
    view: "focus", // focus | diff | gallery
    diffSubMode: "difficulty", // difficulty | language | variants
    diffOnlyChanged: false,
    diffIncludeOverview: false,
    gallerySplitForms: true,
    expandedSplitCls: { ThingsImaginationBeast: true },
    lang: "zhs",
    mode: "a0",
    selectedCls: DATA.monsters[0] ? DATA.monsters[0].cls : null,
    variantByCls: {}, // cls -> variantId
    inspectorTab: "review", // review | json | loc
    inspectorCollapsed: false,
    showGrid: false,
    showAuditBoxes: true,
    search: "",
    actFilter: "all",
    roomFilter: "all",
    reviewFilter: "all",
    zoom: 1,
    panX: 24,
    panY: 24,
    reviews: loadReviews(),
  };

  // Pre-build fast search index per monster
  const searchCorpus = new Map();
  for (const m of DATA.monsters) {
    const parts = [
      m.cls,
      m.id,
      m.name.zhs,
      m.name.eng,
      m.actLabel.zhs,
      m.actLabel.eng,
      m.roomType,
    ];
    for (const e of m.encounters || []) {
      parts.push(e.cls, e.name.zhs, e.name.eng);
    }
    for (const l of m.locKeys || []) {
      parts.push(l.key, l.zhs, l.eng);
    }
    const seenG = new Set();
    for (const v of m.variants || []) {
      parts.push(v.id, v.label.zhs, v.label.eng);
      for (const lg of ["zhs", "eng"]) {
        for (const md of ["a0", "a8", "a9", "dread"]) {
          const gi = v.g[lg][md];
          if (seenG.has(gi)) continue;
          seenG.add(gi);
          const g = DATA.graphs[gi];
          if (!g) continue;
          if (g.cond) parts.push(g.cond);
          for (const mv of g.moves || []) {
            parts.push(mv.id, mv.title || "");
            for (const ic of mv.icons || []) {
              if (ic.detailId && DATA.details[ic.detailId]) {
                const det = DATA.details[ic.detailId];
                parts.push(det.id, det.title.zhs, det.title.eng);
              }
            }
          }
          for (const lbl of g.labels || []) {
            if (lbl.text) parts.push(lbl.text);
          }
        }
      }
    }
    searchCorpus.set(m.cls, parts.join(" ").toLowerCase());
  }

  // =========================================================================
  // LocalStorage Review Persistence
  // =========================================================================
  function loadReviews() {
    try {
      const raw = localStorage.getItem(STORAGE_KEY);
      if (!raw) return {};
      const parsed = JSON.parse(raw);
      return parsed && typeof parsed === "object" ? parsed : {};
    } catch {
      return {};
    }
  }

  function saveReviews() {
    try {
      localStorage.setItem(STORAGE_KEY, JSON.stringify(state.reviews));
    } catch {
      // Ignore storage quota errors
    }
  }

  function getReview(cls) {
    const r = state.reviews[cls];
    if (!r) return { status: "pending", tags: [], note: "", updatedAt: null };
    return {
      status: r.status || "pending",
      tags: Array.isArray(r.tags) ? r.tags : [],
      note: typeof r.note === "string" ? r.note : "",
      updatedAt: r.updatedAt || null,
    };
  }

  function updateReview(cls, patch) {
    const cur = getReview(cls);
    const next = Object.assign({}, cur, patch, {
      updatedAt: new Date().toISOString().slice(0, 19).replace("T", " "),
    });
    if (next.status === "pending" && next.tags.length === 0 && !next.note.trim()) {
      delete state.reviews[cls];
    } else {
      state.reviews[cls] = next;
    }
    saveReviews();
    renderProgress();
    renderSidebarList();
    if (state.view === "gallery") renderGallery();
  }

  // =========================================================================
  // DOM References
  // =========================================================================
  const dom = {
    brandMeta: document.getElementById("brandMeta"),
    viewSwitcher: document.getElementById("viewSwitcher"),
    modeSwitcher: document.getElementById("modeSwitcher"),
    langSwitcher: document.getElementById("langSwitcher"),
    progBarPass: document.getElementById("progBarPass"),
    progBarFix: document.getElementById("progBarFix"),
    progStats: document.getElementById("progStats"),
    btnOpenExport: document.getElementById("btnOpenExport"),
    btnOpenBackup: document.getElementById("btnOpenBackup"),
    btnToggleInspector: document.getElementById("btnToggleInspector"),

    searchInput: document.getElementById("searchInput"),
    btnClearSearch: document.getElementById("btnClearSearch"),
    actPills: document.getElementById("actPills"),
    roomFilter: document.getElementById("roomFilter"),
    reviewFilter: document.getElementById("reviewFilter"),
    sidebarCount: document.getElementById("sidebarCount"),
    btnPrevMonster: document.getElementById("btnPrevMonster"),
    btnNextMonster: document.getElementById("btnNextMonster"),
    monsterList: document.getElementById("monsterList"),

    viewFocus: document.getElementById("viewFocus"),
    focusName: document.getElementById("focusName"),
    focusAltName: document.getElementById("focusAltName"),
    focusRoomBadge: document.getElementById("focusRoomBadge"),
    focusHp: document.getElementById("focusHp"),
    focusClassTag: document.getElementById("focusClassTag"),
    focusActTag: document.getElementById("focusActTag"),
    btnFocusAllForms: document.getElementById("btnFocusAllForms"),
    variantRow: document.getElementById("variantRow"),
    variantTabs: document.getElementById("variantTabs"),
    btnFit: document.getElementById("btnFit"),
    btnZoom100: document.getElementById("btnZoom100"),
    btnZoomOut: document.getElementById("btnZoomOut"),
    btnZoomIn: document.getElementById("btnZoomIn"),
    zoomLabel: document.getElementById("zoomLabel"),
    btnToggleGrid: document.getElementById("btnToggleGrid"),
    btnToggleAuditBoxes: document.getElementById("btnToggleAuditBoxes"),
    btnExportSvg: document.getElementById("btnExportSvg"),
    coordReadout: document.getElementById("coordReadout"),
    condPill: document.getElementById("condPill"),
    canvasViewport: document.getElementById("canvasViewport"),
    canvasTransform: document.getElementById("canvasTransform"),
    graphFrame: document.getElementById("graphFrame"),

    viewDiff: document.getElementById("viewDiff"),
    diffMonsterTitle: document.getElementById("diffMonsterTitle"),
    diffSubMode: document.getElementById("diffSubMode"),
    diffOnlyChangedWrap: document.getElementById("diffOnlyChangedWrap"),
    chkDiffOnlyChanged: document.getElementById("chkDiffOnlyChanged"),
    diffIncludeOverviewWrap: document.getElementById("diffIncludeOverviewWrap"),
    chkDiffIncludeOverview: document.getElementById("chkDiffIncludeOverview"),
    btnDiffBackFocus: document.getElementById("btnDiffBackFocus"),
    diffGrid: document.getElementById("diffGrid"),

    viewGallery: document.getElementById("viewGallery"),
    chkGallerySplitForms: document.getElementById("chkGallerySplitForms"),
    gallerySummary: document.getElementById("gallerySummary"),
    galleryGrid: document.getElementById("galleryGrid"),

    inspector: document.getElementById("inspector"),
    inspectorBody: document.getElementById("inspectorBody"),

    tooltip: document.getElementById("floatingTooltip"),
    toast: document.getElementById("toast"),

    exportModal: document.getElementById("exportModal"),
    btnCloseExport: document.getElementById("btnCloseExport"),
    expIncFix: document.getElementById("expIncFix"),
    expIncNoted: document.getElementById("expIncNoted"),
    expIncAudit: document.getElementById("expIncAudit"),
    expIncSummary: document.getElementById("expIncSummary"),
    exportTextarea: document.getElementById("exportTextarea"),
    btnDownloadMd: document.getElementById("btnDownloadMd"),
    btnCopyMd: document.getElementById("btnCopyMd"),

    backupModal: document.getElementById("backupModal"),
    btnCloseBackup: document.getElementById("btnCloseBackup"),
    backupTextarea: document.getElementById("backupTextarea"),
    btnClearAllReviews: document.getElementById("btnClearAllReviews"),
    btnDownloadBackup: document.getElementById("btnDownloadBackup"),
    btnApplyBackup: document.getElementById("btnApplyBackup"),
  };

  // =========================================================================
  // Helpers
  // =========================================================================
  let toastTimer = null;
  function showToast(msg) {
    dom.toast.textContent = msg;
    dom.toast.classList.add("show");
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => dom.toast.classList.remove("show"), 1900);
  }

  function copyText(text, label) {
    if (navigator.clipboard && navigator.clipboard.writeText) {
      navigator.clipboard.writeText(text).then(
        () => showToast(`已复制 ${label || ""}`.trim()),
        () => fallbackCopy(text, label)
      );
    } else {
      fallbackCopy(text, label);
    }
  }

  function fallbackCopy(text, label) {
    const ta = document.createElement("textarea");
    ta.value = text;
    ta.style.position = "fixed";
    ta.style.left = "-9999px";
    document.body.appendChild(ta);
    ta.select();
    try {
      document.execCommand("copy");
      showToast(`已复制 ${label || ""}`.trim());
    } catch {
      showToast("复制失败，请手动选中复制");
    }
    document.body.removeChild(ta);
  }

  function escapeHtml(s) {
    return String(s || "")
      .replace(/&/g, "&amp;")
      .replace(/</g, "&lt;")
      .replace(/>/g, "&gt;")
      .replace(/"/g, "&quot;");
  }

  function getMonster(cls) {
    return DATA.monsters.find((m) => m.cls === cls) || DATA.monsters[0];
  }

  function getActiveVariant(mon) {
    const vid = state.variantByCls[mon.cls];
    return mon.variants.find((v) => v.id === vid) || mon.variants[0];
  }

  function getActiveGraph(mon, variant, lang, mode) {
    const v = variant || getActiveVariant(mon);
    const gi = v.g[lang || state.lang][mode || state.mode];
    return DATA.graphs[gi];
  }

  function formatHp(hp) {
    const fmt = (a, b) => (a === b ? `${a}` : `${a}-${b}`);
    const s0 = fmt(hp.minA0, hp.maxA0);
    const s8 = fmt(hp.minA8, hp.maxA8);
    return s0 === s8 ? `HP ${s0}` : `HP ${s0} / A8 ${s8}`;
  }

  function roomBadgeHtml(roomType) {
    const map = {
      Boss: ["BOSS", "badge-boss"],
      Elite: ["精英", "badge-elite"],
      Normal: ["常规", "badge-normal"],
      Weak: ["弱怪", "badge-weak"],
      Event: ["事件", "badge-event"],
      Minion: ["召唤", "badge-minion"],
      Prop: ["道具", "badge-prop"],
    };
    const [lbl, cls] = map[roomType] || [roomType, "badge-normal"];
    return `<span class="badge ${cls}">${lbl}</span>`;
  }

  function getFilteredMonsters() {
    const q = state.search.trim().toLowerCase();
    return DATA.monsters.filter((m) => {
      if (state.actFilter !== "all" && m.act !== state.actFilter) return false;
      if (state.roomFilter !== "all") {
        if (state.roomFilter === "Special") {
          if (m.roomType !== "Event" && m.roomType !== "Prop" && m.roomType !== "Minion") return false;
        } else if (m.roomType !== state.roomFilter) {
          return false;
        }
      }
      const rev = getReview(m.cls);
      switch (state.reviewFilter) {
        case "audit":
          if (m.auditSummary.errors === 0 && m.auditSummary.warns === 0) return false;
          break;
        case "fix":
          if (rev.status !== "fix") return false;
          break;
        case "pending":
          if (rev.status !== "pending") return false;
          break;
        case "pass":
          if (rev.status !== "pass") return false;
          break;
        case "noted":
          if (!rev.note.trim() && rev.tags.length === 0) return false;
          break;
        case "variants":
          if (!m.diffs.hasVariants) return false;
          break;
        case "diff_a8":
          if (!m.diffs.a8) return false;
          break;
        case "diff_a9":
          if (!m.diffs.a9) return false;
          break;
        case "diff_dread":
          if (!m.diffs.dread) return false;
          break;
      }
      if (q) {
        const hay = searchCorpus.get(m.cls) || "";
        const terms = q.split(/\s+/).filter(Boolean);
        for (const t of terms) {
          if (!hay.includes(t) && !rev.note.toLowerCase().includes(t)) return false;
        }
      }
      return true;
    });
  }

  // =========================================================================
  // Topbar & Sidebar Rendering
  // =========================================================================
  function renderHeaderMeta() {
    const m = DATA.meta;
    const as = m.auditSummary || {};
    dom.brandMeta.textContent =
      `v${m.modVersion} · ${m.gameVersion} · IG2 v${m.ig2Version} · ${m.monsterCount} 怪 / ${m.graphPoolCount} 图`;
    dom.brandMeta.title = `导出时间: ${m.exportedAt}\n图标数: ${m.iconCount}\n自动审计: ${as.totalErrors || 0} 错误 / ${as.totalWarns || 0} 警告`;
  }

  function renderProgress() {
    const total = DATA.monsters.length;
    let pass = 0;
    let fix = 0;
    let auditMonsters = 0;
    for (const m of DATA.monsters) {
      const r = getReview(m.cls);
      if (r.status === "pass") pass++;
      else if (r.status === "fix") fix++;
      if (m.auditSummary.errors > 0 || m.auditSummary.warns > 0) auditMonsters++;
    }
    dom.progBarPass.style.width = `${(pass / total) * 100}%`;
    dom.progBarFix.style.width = `${(fix / total) * 100}%`;
    dom.progStats.innerHTML =
      `<span>已审 ${pass + fix}/${total}</span>` +
      `<span class="stat-pass">✓${pass}</span>` +
      `<span class="stat-fix">⚠${fix}</span>` +
      (auditMonsters > 0 ? `<span class="stat-audit" title="程序自动检出存在告警或错误的怪物数">检${auditMonsters}</span>` : "");
  }

  function renderActPills() {
    const counts = { all: DATA.monsters.length };
    for (const m of DATA.monsters) {
      counts[m.act] = (counts[m.act] || 0) + 1;
    }
    dom.actPills.innerHTML = "";
    for (const item of ACT_ORDER) {
      const cnt = counts[item.key] || 0;
      if (item.key !== "all" && cnt === 0) continue;
      const btn = document.createElement("button");
      btn.type = "button";
      btn.className = "pill" + (state.actFilter === item.key ? " active" : "");
      btn.innerHTML = `${item.label}<span class="pill-count">${cnt}</span>`;
      btn.addEventListener("click", () => {
        state.actFilter = item.key;
        renderActPills();
        renderSidebarList();
        if (state.view === "gallery") renderGallery();
      });
      dom.actPills.appendChild(btn);
    }
  }

  function renderModeDiffDots() {
    const mon = getMonster(state.selectedCls);
    const v = getActiveVariant(mon);
    const gMap = v.g[state.lang];
    const diffFlags = {
      a0: false,
      a8: gMap.a8 !== gMap.a0,
      a9: gMap.a9 !== gMap.a8,
      dread: gMap.dread !== gMap.a9,
    };
    const labels = { a0: "A0", a8: "A8", a9: "A9", dread: "恐惧" };
    dom.modeSwitcher.querySelectorAll("button").forEach((btn) => {
      const m = btn.getAttribute("data-mode");
      btn.classList.toggle("active", m === state.mode);
      btn.innerHTML = labels[m] + (diffFlags[m] ? '<span class="diff-dot" title="该档位相对上一档位有变化"></span>' : "");
    });
  }

  function renderSidebarList() {
    const list = getFilteredMonsters();
    dom.sidebarCount.textContent = `显示 ${list.length} / ${DATA.monsters.length}`;

    const frag = document.createDocumentFragment();
    for (const m of list) {
      const rev = getReview(m.cls);
      const item = document.createElement("button");
      item.type = "button";
      item.className = "monster-item" + (m.cls === state.selectedCls ? " selected" : "");
      item.setAttribute("data-cls", m.cls);

      const dotCls = rev.status === "pass" ? "pass" : rev.status === "fix" ? "fix" : "";
      const primaryName = state.lang === "zhs" ? m.name.zhs : m.name.eng;

      let extraBadges = "";
      if (m.auditSummary.errors > 0) {
        extraBadges += `<span class="badge badge-err" title="自动检出错误">${m.auditSummary.errors}错</span>`;
      } else if (m.auditSummary.warns > 0) {
        extraBadges += `<span class="badge badge-warn" title="自动检出排版告警">${m.auditSummary.warns}警</span>`;
      }
      if (m.splitForms) {
        const splitCount = m.variants.filter((v) => !v.isOverview).length;
        const exp = !!state.expandedSplitCls[m.cls];
        extraBadges += `<span class="split-toggle-btn" data-toggle-split="${escapeHtml(m.cls)}" title="展开或折叠各形态独立状态机">${exp ? "▾" : "▸"} ${splitCount}形态</span>`;
      } else if (m.variants.length > 1) {
        extraBadges += `<span class="badge badge-var" title="包含多个战斗状态/槽位变体">${m.variants.length}态</span>`;
      }
      if (rev.note.trim() || rev.tags.length > 0) {
        extraBadges += `<span class="badge badge-note" title="已写审核批注">注</span>`;
      }

      item.innerHTML =
        `<span class="status-dot ${dotCls}"></span>` +
        `<div class="monster-item-main">` +
          `<div class="monster-item-top">` +
            `<span class="monster-item-name">${escapeHtml(primaryName)}</span>` +
          `</div>` +
          `<div class="monster-item-sub">${escapeHtml(m.cls)} · ${formatHp(m.hp)}</div>` +
        `</div>` +
        `<div class="monster-item-badges">${extraBadges}${roomBadgeHtml(m.roomType)}</div>`;

      item.addEventListener("click", (ev) => {
        const toggle = ev.target.closest && ev.target.closest("[data-toggle-split]");
        if (toggle) {
          ev.stopPropagation();
          state.expandedSplitCls[m.cls] = !state.expandedSplitCls[m.cls];
          renderSidebarList();
          return;
        }
        selectMonster(m.cls, true);
      });
      frag.appendChild(item);

      // Expandable per-form sub-list for split-form bosses (ThingsImaginationBeast)
      if (m.splitForms && state.expandedSplitCls[m.cls]) {
        const subWrap = document.createElement("div");
        subWrap.className = "monster-sublist";
        const activeVid = getActiveVariant(m).id;
        for (const v of m.variants) {
          if (v.isOverview) continue;
          const sb = document.createElement("button");
          sb.type = "button";
          const isSubSel = m.cls === state.selectedCls && v.id === activeVid;
          sb.className = "monster-subitem" + (isSubSel ? " selected" : "");
          const g = DATA.graphs[v.g[state.lang][state.mode]];
          const hasWarn = (g && g.audit && g.audit.length > 0);
          sb.innerHTML =
            `<span class="form-dot" style="background:${escapeHtml(v.accent || "#67b8ff")};"></span>` +
            `<span style="flex:1;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;">${escapeHtml(state.lang === "zhs" ? v.label.zhs : v.label.eng)}</span>` +
            (hasWarn ? `<span class="badge badge-warn">${g.audit.length}</span>` : "");
          sb.addEventListener("click", () => {
            state.variantByCls[m.cls] = v.id;
            selectMonster(m.cls, true);
          });
          subWrap.appendChild(sb);
        }
        frag.appendChild(subWrap);
      }
    }

    dom.monsterList.innerHTML = "";
    if (list.length === 0) {
      dom.monsterList.innerHTML =
        '<div style="padding:24px 12px;text-align:center;color:var(--text-muted);font-size:12px;">没有匹配的怪物</div>';
    } else {
      dom.monsterList.appendChild(frag);
    }
  }

  function selectMonster(cls, switchToFocusIfGallery) {
    state.selectedCls = cls;
    if (switchToFocusIfGallery && state.view === "gallery") {
      setView("focus");
      return;
    }
    renderSidebarList();
    renderModeDiffDots();
    if (state.view === "focus") {
      renderFocusView(true);
    } else if (state.view === "diff") {
      renderDiffView();
    }
    renderInspector();

    // Ensure selected item stays visible in sidebar
    const el = dom.monsterList.querySelector(`[data-cls="${CSS.escape(cls)}"]`);
    if (el) el.scrollIntoView({ block: "nearest" });
  }

  function stepMonster(delta) {
    const list = getFilteredMonsters();
    if (list.length === 0) return;
    let idx = list.findIndex((m) => m.cls === state.selectedCls);
    if (idx < 0) idx = 0;
    else idx = (idx + delta + list.length) % list.length;
    selectMonster(list[idx].cls, false);
  }

  // =========================================================================
  // Focus Canvas Rendering + Pan/Zoom
  // =========================================================================
  let activeSvg = null;

  function applyTransform() {
    dom.canvasTransform.style.transform =
      `translate(${state.panX.toFixed(1)}px, ${state.panY.toFixed(1)}px) scale(${state.zoom.toFixed(3)})`;
    dom.zoomLabel.textContent = `${Math.round(state.zoom * 100)}%`;
  }

  function fitCanvas() {
    const vp = dom.canvasViewport;
    const frame = dom.graphFrame;
    if (!vp || !frame) return;
    const vpW = vp.clientWidth;
    const vpH = vp.clientHeight;
    const fw = frame.offsetWidth;
    const fh = frame.offsetHeight;
    if (vpW <= 0 || vpH <= 0 || fw <= 0 || fh <= 0) return;

    const pad = 44;
    const scaleX = (vpW - pad) / fw;
    const scaleY = (vpH - pad) / fh;
    const z = Math.min(1.25, Math.max(0.35, Math.min(scaleX, scaleY)));
    state.zoom = z;
    state.panX = Math.max(18, (vpW - fw * z) / 2);
    state.panY = Math.max(18, (vpH - fh * z) / 2);
    applyTransform();
  }

  function zoomAt(factor, clientX, clientY) {
    const rect = dom.canvasViewport.getBoundingClientRect();
    const mx = (clientX !== undefined ? clientX : rect.left + rect.width / 2) - rect.left;
    const my = (clientY !== undefined ? clientY : rect.top + rect.height / 2) - rect.top;
    const nextZoom = Math.min(3.0, Math.max(0.25, state.zoom * factor));
    const ratio = nextZoom / state.zoom;
    state.panX = mx - (mx - state.panX) * ratio;
    state.panY = my - (my - state.panY) * ratio;
    state.zoom = nextZoom;
    applyTransform();
  }

  function renderFocusView(shouldFit) {
    const mon = getMonster(state.selectedCls);
    const variant = getActiveVariant(mon);
    const graph = getActiveGraph(mon, variant, state.lang, state.mode);

    dom.focusName.textContent = state.lang === "zhs" ? mon.name.zhs : mon.name.eng;
    dom.focusAltName.textContent = state.lang === "zhs" ? mon.name.eng : mon.name.zhs;
    dom.focusRoomBadge.innerHTML = roomBadgeHtml(mon.roomType);
    dom.focusHp.textContent = formatHp(mon.hp);
    dom.focusClassTag.textContent = `${mon.cls} · intentgraph.json:${mon.igJsonLine}`;
    dom.focusActTag.textContent = state.lang === "zhs" ? mon.actLabel.zhs : mon.actLabel.eng;
    dom.btnFocusAllForms.classList.toggle("hidden", !mon.splitForms);

    // Variant switcher
    if (mon.variants.length > 1) {
      dom.variantRow.classList.remove("hidden");
      dom.variantTabs.innerHTML = "";
      for (const v of mon.variants) {
        const b = document.createElement("button");
        b.type = "button";
        b.className = "variant-tab" + (v.id === variant.id ? " active" : "");
        const dotHtml = v.accent
          ? `<span class="form-dot" style="background:${escapeHtml(v.accent)};"></span>`
          : "";
        b.innerHTML = `${dotHtml}<span>${escapeHtml(state.lang === "zhs" ? v.label.zhs : v.label.eng)}</span>`;
        b.addEventListener("click", () => {
          state.variantByCls[mon.cls] = v.id;
          renderModeDiffDots();
          renderSidebarList();
          renderFocusView(true);
          renderInspector();
        });
        dom.variantTabs.appendChild(b);
      }
    } else {
      dom.variantRow.classList.add("hidden");
    }

    // Condition pill
    const condText = graph.cond || "(auto)";
    const entryTag = graph.entryIdx >= 0 ? `#${graph.entryIdx}` : "auto";
    dom.condPill.innerHTML = `命中规则 <strong>${entryTag}</strong>: ${escapeHtml(condText)}`;
    dom.condPill.title = `匹配到的 intentgraph.json 条目索引 ${entryTag}\n条件表达式: ${condText}`;

    // Render SVG
    dom.graphFrame.innerHTML = "";
    if (graph.warn) {
      const wb = document.createElement("div");
      wb.className = "graph-warning-banner";
      wb.textContent = `⚠ IntentGraph 引擎告警: ${graph.warn}`;
      dom.graphFrame.appendChild(wb);
    }

    const isEmpty =
      (graph.moves || []).length === 0 &&
      (graph.icons || []).length === 0 &&
      (graph.labels || []).length === 0;
    if (isEmpty) {
      const empty = document.createElement("div");
      empty.className = "empty-graph-box";
      empty.textContent = "该状态下无展示节点（例如非武装普通场景道具默认隐藏状态图）。";
      dom.graphFrame.appendChild(empty);
      activeSvg = null;
    } else {
      activeSvg = R.renderGraphSvg(DATA, graph, {
        interactive: true,
        showGrid: state.showGrid,
        showAudit: state.showAuditBoxes,
        mini: false,
      });
      dom.graphFrame.appendChild(activeSvg);
    }

    dom.btnToggleGrid.classList.toggle("active", state.showGrid);
    dom.btnToggleAuditBoxes.classList.toggle("active", state.showAuditBoxes);

    if (shouldFit) {
      requestAnimationFrame(fitCanvas);
    }
  }

  // =========================================================================
  // Rich Interactive Hover Tooltip (Icons & Labels)
  // =========================================================================
  function showIconTooltip(icon, move, clientX, clientY) {
    const det = icon.detailId ? DATA.details[icon.detailId] : null;
    const lang = state.lang;
    let html = "";

    if (det) {
      const imgUrl = R.resolveIconUrl(DATA, icon.imgRes || det.iconRes);
      const isCard = det.kind === "Card";
      const subBits = [det.id];
      if (isCard) {
        subBits.push(det.cardType);
        if (det.cost >= 0) subBits.push(`${det.cost}费`);
      } else if (det.powerType) {
        subBits.push(det.powerType);
      }
      html +=
        `<div class="tt-header">` +
          (imgUrl ? `<img class="tt-icon ${isCard ? "card-crop" : ""}" src="${escapeHtml(imgUrl)}" alt="" />` : "") +
          `<div>` +
            `<div class="tt-title">${escapeHtml(det.title[lang] || det.title.zhs)}</div>` +
            `<div class="tt-sub">${escapeHtml(subBits.join(" · "))}</div>` +
          `</div>` +
        `</div>`;
      const desc = det.desc[lang] || det.desc.zhs || "";
      if (desc) {
        html += `<div class="tt-desc">${R.formatSts2Text(desc)}</div>`;
      }
    } else {
      const baseUrl = R.resolveIconUrl(DATA, icon.baseRes);
      const intentLabel = icon.intent + (icon.text ? ` (${icon.text})` : "");
      html +=
        `<div class="tt-header">` +
          (baseUrl ? `<img class="tt-icon" src="${escapeHtml(baseUrl)}" alt="" />` : "") +
          `<div>` +
            `<div class="tt-title">${escapeHtml(intentLabel)}</div>` +
            `<div class="tt-sub">${escapeHtml(move ? move.id : "Loose Icon")}</div>` +
          `</div>` +
        `</div>`;
    }

    const rows = [];
    if (move) {
      rows.push(["招式", `${move.title ? move.title + " · " : ""}${move.id}`]);
    }
    rows.push(["意图类型", `${icon.intent} (#${icon.intentId})`]);
    if (icon.text) rows.push(["显示文本", icon.text]);
    if (icon.val !== null && icon.val !== undefined) {
      rows.push(["基础数值", `${icon.val}${icon.times > 1 ? " × " + icon.times : ""}`]);
    }
    rows.push(["网格坐标", `(${icon.x}, ${icon.y})`]);
    if (icon.rel) rows.push(["relativeTo", icon.rel]);

    html +=
      `<div class="tt-meta-grid">` +
      rows.map(([k, v]) => `<span>${escapeHtml(k)}</span><span>${escapeHtml(v)}</span>`).join("") +
      `</div>`;

    dom.tooltip.innerHTML = html;
    positionTooltip(clientX, clientY);
  }

  function showLabelTooltip(lbl, clientX, clientY) {
    dom.tooltip.innerHTML =
      `<div class="tt-title" style="margin-bottom:4px;">标签节点 (点击复制坐标)</div>` +
      `<div class="tt-desc">${escapeHtml(lbl.text)}</div>` +
      `<div class="tt-meta-grid">` +
        `<span>网格坐标</span><span>(${lbl.x}, ${lbl.y})</span>` +
        `<span>字号 / 对齐</span><span>${lbl.fs}px · ${escapeHtml(lbl.align)}</span>` +
        `<span>Godot 实测宽</span><span>${lbl.estW}px</span>` +
        (lbl.rel ? `<span>relativeTo</span><span>${escapeHtml(lbl.rel)}</span>` : "") +
      `</div>`;
    positionTooltip(clientX, clientY);
  }

  function positionTooltip(clientX, clientY) {
    dom.tooltip.classList.add("visible");
    const pad = 14;
    const tw = dom.tooltip.offsetWidth;
    const th = dom.tooltip.offsetHeight;
    let x = clientX + pad;
    let y = clientY + pad;
    if (x + tw > window.innerWidth - 10) x = Math.max(10, clientX - tw - pad);
    if (y + th > window.innerHeight - 10) y = Math.max(10, clientY - th - pad);
    dom.tooltip.style.left = `${x}px`;
    dom.tooltip.style.top = `${y}px`;
  }

  function hideTooltip() {
    dom.tooltip.classList.remove("visible");
  }

  // =========================================================================
  // Diff View (Difficulty / Language / All Variants)
  // =========================================================================
  function summarizeDiff(baseG, targetG) {
    if (baseG === targetG) return "与基准完全一致";
    const diffs = [];
    if (baseG.entryIdx !== targetG.entryIdx) {
      diffs.push(`规则 #${baseG.entryIdx}→#${targetG.entryIdx}`);
    }
    const baseMoves = (baseG.moves || []).map((m) => m.icons.map((i) => i.text || i.intent).join("+")).join(" | ");
    const targMoves = (targetG.moves || []).map((m) => m.icons.map((i) => i.text || i.intent).join("+")).join(" | ");
    if (baseMoves !== targMoves) diffs.push("数值/意图变更");
    const baseLbls = (baseG.labels || []).map((l) => l.text).join("\n");
    const targLbls = (targetG.labels || []).map((l) => l.text).join("\n");
    if (baseLbls !== targLbls) diffs.push("注释/文本变更");
    if (baseG.w !== targetG.w || baseG.h !== targetG.h) diffs.push(`画布 ${baseG.w}×${baseG.h}→${targetG.w}×${targetG.h}`);
    return diffs.length ? diffs.join(" · ") : "细节位置变更";
  }

  function renderDiffView() {
    const mon = getMonster(state.selectedCls);
    const variant = getActiveVariant(mon);
    dom.diffMonsterTitle.textContent =
      `${state.lang === "zhs" ? mon.name.zhs : mon.name.eng} (${mon.cls})`;

    dom.diffSubMode.querySelectorAll("button").forEach((b) => {
      b.classList.toggle("active", b.getAttribute("data-diff") === state.diffSubMode);
    });
    dom.diffOnlyChangedWrap.classList.toggle("hidden", state.diffSubMode !== "difficulty");
    dom.diffIncludeOverviewWrap.classList.toggle(
      "hidden",
      state.diffSubMode !== "variants" || !mon.variants.some((v) => v.isOverview)
    );

    const cards = [];
    if (state.diffSubMode === "difficulty") {
      const baseGi = variant.g[state.lang].a0;
      const baseG = DATA.graphs[baseGi];
      const modes = ["a0", "a8", "a9", "dread"];
      let prevGi = null;
      for (const md of modes) {
        const gi = variant.g[state.lang][md];
        const changed = prevGi !== null && gi !== prevGi;
        if (state.diffOnlyChanged && prevGi !== null && !changed) {
          continue;
        }
        cards.push({
          title: MODE_LABELS[md],
          badge: md === "a0" ? "基准" : changed ? "有变更" : "同前档",
          changed,
          graph: DATA.graphs[gi],
          sub: md === "a0" ? `规则 #${baseG.entryIdx}` : summarizeDiff(DATA.graphs[prevGi], DATA.graphs[gi]),
          onJump: () => {
            state.mode = md;
            setView("focus");
          },
        });
        prevGi = gi;
      }
    } else if (state.diffSubMode === "language") {
      const zhsG = DATA.graphs[variant.g.zhs[state.mode]];
      const engG = DATA.graphs[variant.g.eng[state.mode]];
      cards.push({
        title: `简体中文 · ${MODE_LABELS[state.mode]}`,
        badge: "ZHS",
        changed: false,
        graph: zhsG,
        sub: `标签 ${zhsG.labels.length} · 告警 ${zhsG.audit.length}`,
        onJump: () => { state.lang = "zhs"; setView("focus"); },
      });
      cards.push({
        title: `English · ${MODE_LABELS[state.mode]}`,
        badge: "ENG",
        changed: false,
        graph: engG,
        sub: `Labels ${engG.labels.length} · Audit ${engG.audit.length}`,
        onJump: () => { state.lang = "eng"; setView("focus"); },
      });
    } else {
      const baseG = DATA.graphs[mon.variants[0].g[state.lang][state.mode]];
      for (const v of mon.variants) {
        if (v.isOverview && !state.diffIncludeOverview) continue;
        const g = DATA.graphs[v.g[state.lang][state.mode]];
        cards.push({
          title: state.lang === "zhs" ? v.label.zhs : v.label.eng,
          accent: v.accent || null,
          badge: v.isOverview ? "合图" : v.inBestiary ? "图鉴" : "战斗态",
          changed: v.id !== mon.variants[0].id && g !== baseG,
          graph: g,
          sub: `规则 #${g.entryIdx} · ${g.cond || "auto"}`,
          onJump: () => {
            state.variantByCls[mon.cls] = v.id;
            setView("focus");
          },
        });
      }
    }

    dom.diffGrid.innerHTML = "";
    for (const c of cards) {
      const card = document.createElement("div");
      card.className = "diff-card" + (c.changed ? " changed" : "");

      const head = document.createElement("div");
      head.className = "diff-card-head";
      const dotHtml = c.accent
        ? `<span class="form-dot" style="background:${escapeHtml(c.accent)};margin-right:6px;"></span>`
        : "";
      head.innerHTML =
        `<span class="diff-card-title" title="${escapeHtml(c.title)}">${dotHtml}${escapeHtml(c.title)}</span>` +
        `<div style="display:flex;gap:6px;align-items:center;flex:0 0 auto;">` +
          `<span class="badge ${c.changed ? "badge-warn" : "badge-normal"}">${escapeHtml(c.badge)}</span>` +
          `<button type="button" style="padding:2px 7px;font-size:11px;">打开</button>` +
        `</div>`;
      head.querySelector("button").addEventListener("click", c.onJump);

      const body = document.createElement("div");
      body.className = "diff-card-body";
      const svg = R.renderGraphSvg(DATA, c.graph, {
        interactive: true,
        showGrid: state.showGrid,
        showAudit: state.showAuditBoxes,
        mini: false,
      });
      svg.style.maxWidth = "100%";
      svg.style.height = "auto";
      body.appendChild(svg);

      const foot = document.createElement("div");
      foot.className = "diff-card-foot";
      const dimW = Number(c.graph.w).toFixed(1);
      const dimH = Number(c.graph.h).toFixed(1);
      foot.innerHTML =
        `<span title="${escapeHtml(c.sub)}">${escapeHtml(c.sub)}</span>` +
        `<span>${dimW}×${dimH} · ${(c.graph.audit || []).length} 告警</span>`;

      card.appendChild(head);
      card.appendChild(body);
      card.appendChild(foot);
      dom.diffGrid.appendChild(card);
    }
  }

  // =========================================================================
  // Gallery Wall (All Filtered Monsters)
  // =========================================================================
  let galleryObserver = null;

  function renderGallery() {
    if (galleryObserver) {
      galleryObserver.disconnect();
      galleryObserver = null;
    }
    const list = getFilteredMonsters();
    dom.galleryGrid.innerHTML = "";

    // Expand split-form bosses (e.g. ThingsImaginationBeast) into individual crisp form cards when enabled
    const entries = [];
    for (const m of list) {
      if (state.gallerySplitForms && m.splitForms) {
        for (const v of m.variants) {
          if (v.isOverview) continue;
          entries.push({ m, v, isSplitChild: true });
        }
      } else {
        entries.push({ m, v: m.variants[0], isSplitChild: false });
      }
    }
    if (dom.gallerySummary) {
      dom.gallerySummary.textContent = `展示 ${entries.length} 张状态机卡片（${list.length} 怪）`;
    }

    galleryObserver = new IntersectionObserver(
      (obsEntries) => {
        for (const ent of obsEntries) {
          if (!ent.isIntersecting) continue;
          const slot = ent.target;
          if (slot.dataset.rendered) continue;
          slot.dataset.rendered = "1";
          const mon = getMonster(slot.dataset.cls);
          const v = mon.variants.find((x) => x.id === slot.dataset.vid) || mon.variants[0];
          const g = getActiveGraph(mon, v, state.lang, state.mode);
          slot.innerHTML = "";
          const svg = R.renderGraphSvg(DATA, g, {
            interactive: false,
            showGrid: false,
            showAudit: false,
            mini: true,
          });
          slot.appendChild(svg);
          galleryObserver.unobserve(slot);
        }
      },
      { root: dom.viewGallery, rootMargin: "220px" }
    );

    const frag = document.createDocumentFragment();
    for (const { m, v, isSplitChild } of entries) {
      const rev = getReview(m.cls);
      const card = document.createElement("div");
      card.className =
        "gallery-card" +
        (rev.status === "pass" ? " status-pass" : rev.status === "fix" ? " status-fix" : "");
      if (isSplitChild && v.accent) {
        card.style.borderTop = `2px solid ${v.accent}`;
      }

      const baseTitle = state.lang === "zhs" ? m.name.zhs : m.name.eng;
      const formLabel = state.lang === "zhs" ? v.label.zhs : v.label.eng;
      const title = isSplitChild ? `${baseTitle} · ${formLabel}` : baseTitle;
      const gCur = getActiveGraph(m, v, state.lang, state.mode);
      let auditBadge = "";
      if (isSplitChild) {
        const cnt = (gCur && gCur.audit ? gCur.audit.length : 0);
        if (cnt > 0) auditBadge = `<span class="badge badge-warn">${cnt}警</span>`;
      } else {
        if (m.auditSummary.errors > 0) auditBadge = `<span class="badge badge-err">${m.auditSummary.errors}错</span>`;
        else if (m.auditSummary.warns > 0) auditBadge = `<span class="badge badge-warn">${m.auditSummary.warns}警</span>`;
      }

      const openCard = () => {
        if (isSplitChild) state.variantByCls[m.cls] = v.id;
        selectMonster(m.cls, true);
      };

      const head = document.createElement("div");
      head.className = "gallery-card-head";
      head.innerHTML =
        `<div style="min-width:0;">` +
          `<div style="font-weight:700;font-size:13px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${escapeHtml(title)}</div>` +
          `<div style="font-family:var(--font-mono);font-size:10.5px;color:var(--text-muted);">${escapeHtml(m.cls)} · ${formatHp(m.hp)}</div>` +
        `</div>` +
        `<div style="display:flex;gap:4px;flex-shrink:0;">${auditBadge}${roomBadgeHtml(m.roomType)}</div>`;
      head.addEventListener("click", openCard);

      const canvas = document.createElement("div");
      canvas.className = "gallery-card-canvas";
      canvas.dataset.cls = m.cls;
      canvas.dataset.vid = v.id;
      canvas.innerHTML = '<span style="color:var(--text-muted);font-size:11px;">加载中...</span>';
      canvas.addEventListener("click", openCard);
      galleryObserver.observe(canvas);

      const foot = document.createElement("div");
      foot.className = "gallery-card-foot";
      foot.innerHTML =
        `<span style="font-size:11px;color:var(--text-muted);">${escapeHtml(state.lang === "zhs" ? m.actLabel.zhs : m.actLabel.eng)}${!isSplitChild && m.variants.length > 1 ? ` · ${m.variants.length}态` : ""}</span>` +
        `<div class="gallery-quick-actions">` +
          `<button type="button" class="g-pass ${rev.status === "pass" ? "active" : ""}" style="${rev.status === "pass" ? "border-color:var(--emerald);color:var(--emerald);" : ""}">✓ 通过</button>` +
          `<button type="button" class="g-fix ${rev.status === "fix" ? "active" : ""}" style="${rev.status === "fix" ? "border-color:var(--crimson);color:var(--crimson);" : ""}">⚠ 需改</button>` +
        `</div>`;

      foot.querySelector(".g-pass").addEventListener("click", (e) => {
        e.stopPropagation();
        const cur = getReview(m.cls);
        updateReview(m.cls, { status: cur.status === "pass" ? "pending" : "pass" });
      });
      foot.querySelector(".g-fix").addEventListener("click", (e) => {
        e.stopPropagation();
        const cur = getReview(m.cls);
        updateReview(m.cls, { status: cur.status === "fix" ? "pending" : "fix" });
      });

      card.appendChild(head);
      card.appendChild(canvas);
      card.appendChild(foot);
      frag.appendChild(card);
    }
    dom.galleryGrid.appendChild(frag);
  }

  // =========================================================================
  // Right Developer & Review Inspector
  // =========================================================================
  function renderInspector() {
    const mon = getMonster(state.selectedCls);
    const variant = getActiveVariant(mon);
    const graph = getActiveGraph(mon, variant, state.lang, state.mode);

    dom.inspector.querySelectorAll(".inspector-tab").forEach((t) => {
      t.classList.toggle("active", t.getAttribute("data-tab") === state.inspectorTab);
    });

    if (state.inspectorTab === "review") {
      renderReviewTab(mon, variant, graph);
    } else if (state.inspectorTab === "json") {
      renderJsonTab(mon, graph);
    } else {
      renderLocTab(mon);
    }
  }

  function renderReviewTab(mon, variant, graph) {
    const rev = getReview(mon.cls);

    // Collect audit items across ALL variants/modes/langs for cross-jump links
    const otherAudits = [];
    const seen = new Set();
    for (const v of mon.variants) {
      for (const lg of ["zhs", "eng"]) {
        for (const md of ["a0", "a8", "a9", "dread"]) {
          const g = DATA.graphs[v.g[lg][md]];
          for (const a of g.audit || []) {
            const sig = `${v.id}|${lg}|${a.code}|${a.msg}`;
            if (seen.has(sig)) continue;
            seen.add(sig);
            otherAudits.push({ v, lg, md, a });
          }
        }
      }
    }

    const wrap = document.createElement("div");
    wrap.style.display = "flex";
    wrap.style.flexDirection = "column";
    wrap.style.gap = "12px";

    // 1. Author Review Decision Card
    const cardRev = document.createElement("div");
    cardRev.className = "section-card";
    cardRev.innerHTML =
      `<div class="section-title"><span>作者审核结论</span><span style="font-weight:400;font-family:var(--font-mono);">${rev.updatedAt ? rev.updatedAt : "未保存"}</span></div>` +
      `<div class="review-status-row">` +
        `<button type="button" class="status-btn ${rev.status === "pending" ? "active-pending" : ""}" data-st="pending">待审</button>` +
        `<button type="button" class="status-btn ${rev.status === "pass" ? "active-pass" : ""}" data-st="pass">✓ 已通过 [P]</button>` +
        `<button type="button" class="status-btn ${rev.status === "fix" ? "active-fix" : ""}" data-st="fix">⚠ 需改进 [F]</button>` +
      `</div>` +
      `<div style="font-size:11px;color:var(--text-muted);margin-top:2px;">快捷问题标签</div>` +
      `<div class="tag-grid" id="revTagGrid"></div>` +
      `<div style="font-size:11px;color:var(--text-muted);margin-top:2px;">改进批注 / 修改建议</div>` +
      `<textarea class="note-textarea" id="revNoteInput" placeholder="记录要调整的坐标、数值、描述、变体或排版意见（自动保存到浏览器，可一键导出 Markdown 清单）..."></textarea>`;

    cardRev.querySelectorAll(".status-btn").forEach((b) => {
      b.addEventListener("click", () => {
        updateReview(mon.cls, { status: b.getAttribute("data-st") });
        renderInspector();
      });
    });

    const tagGrid = cardRev.querySelector("#revTagGrid");
    for (const tag of ISSUE_TAGS) {
      const tb = document.createElement("button");
      tb.type = "button";
      const on = rev.tags.includes(tag);
      tb.className = "issue-tag" + (on ? " active" : "");
      tb.textContent = tag;
      tb.addEventListener("click", () => {
        const cur = getReview(mon.cls);
        const nextTags = cur.tags.includes(tag)
          ? cur.tags.filter((x) => x !== tag)
          : cur.tags.concat([tag]);
        const nextStatus = cur.status === "pending" && nextTags.length > 0 ? "fix" : cur.status;
        updateReview(mon.cls, { tags: nextTags, status: nextStatus });
        renderInspector();
      });
      tagGrid.appendChild(tb);
    }

    const noteEl = cardRev.querySelector("#revNoteInput");
    noteEl.value = rev.note;
    noteEl.addEventListener("input", () => {
      updateReview(mon.cls, { note: noteEl.value });
    });
    wrap.appendChild(cardRev);

    // 2. Auto-Audit Diagnostics Card
    const cardAudit = document.createElement("div");
    cardAudit.className = "section-card";
    cardAudit.innerHTML = `<div class="section-title"><span>程序自动几何/文本审计</span><span>${otherAudits.length} 项</span></div>`;
    const auditList = document.createElement("div");
    auditList.className = "audit-list";
    if (otherAudits.length === 0) {
      auditList.innerHTML = '<div class="audit-item ok">✓ 全变体、全难度、中英双语均未检出几何碰撞或文本异常。</div>';
    } else {
      for (const item of otherAudits) {
        const row = document.createElement("div");
        row.className = `audit-item ${item.a.severity}`;
        row.style.cursor = "pointer";
        row.title = "点击切换到该变体/语言/难度查看";
        row.innerHTML =
          `<div><strong>[${escapeHtml(item.a.code)}]</strong> ${escapeHtml(item.a.msg)}</div>` +
          `<div style="font-family:var(--font-mono);font-size:10px;opacity:0.8;margin-top:2px;">` +
            `${escapeHtml(item.v.label.zhs)} · ${item.lg.toUpperCase()} · ${item.md.toUpperCase()} (点击定位)` +
          `</div>`;
        row.addEventListener("click", () => {
          state.variantByCls[mon.cls] = item.v.id;
          state.lang = item.lg;
          state.mode = item.md;
          state.showAuditBoxes = true;
          syncTopbarControls();
          renderModeDiffDots();
          if (state.view !== "focus") setView("focus");
          else {
            renderFocusView(true);
            renderInspector();
          }
        });
        auditList.appendChild(row);
      }
    }
    cardAudit.appendChild(auditList);
    wrap.appendChild(cardAudit);

    // 3. Monster Metadata & Diff Summary
    const cardMeta = document.createElement("div");
    cardMeta.className = "section-card";
    const diffChips = [
      mon.diffs.a8 ? '<span class="badge badge-warn">A8 变化</span>' : '<span class="badge badge-normal">A8 同 A0</span>',
      mon.diffs.a9 ? '<span class="badge badge-warn">A9 变化</span>' : '<span class="badge badge-normal">A9 同 A8</span>',
      mon.diffs.dread ? '<span class="badge badge-err">恐惧变化</span>' : '<span class="badge badge-normal">无恐惧变化</span>',
    ].join(" ");

    const encHtml =
      (mon.encounters || []).length > 0
        ? mon.encounters
            .map((e) => `<span class="enc-chip" title="${escapeHtml(e.cls)}">${escapeHtml(state.lang === "zhs" ? e.name.zhs : e.name.eng)} (${e.roomType})</span>`)
            .join("")
        : '<span style="color:var(--text-muted);font-size:11.5px;">召唤物 / 独立阶段 / 场景实体</span>';

    cardMeta.innerHTML =
      `<div class="section-title"><span>怪物与配置档案</span><span>${mon.diffs.entryCount} 条规则</span></div>` +
      `<div style="display:flex;gap:5px;flex-wrap:wrap;">${diffChips}</div>` +
      `<div class="kv-grid">` +
        `<span class="kv-k">ModelId</span><span class="kv-v mono">${escapeHtml(mon.id)}</span>` +
        `<span class="kv-k">血量</span><span class="kv-v">${formatHp(mon.hp)}</span>` +
        `<span class="kv-k">画布尺寸</span><span class="kv-v mono">${graph.w} × ${graph.h} 格 (${Math.round(graph.w * 80)}×${Math.round(graph.h * 80)}px)</span>` +
        `<span class="kv-k">C# 源码</span><span class="kv-v mono" style="cursor:pointer;" id="copyCsPath" title="点击复制路径">${escapeHtml(mon.csPath)}</span>` +
        `<span class="kv-k">JSON 定位</span><span class="kv-v mono" style="cursor:pointer;" id="copyJsonLoc" title="点击复制路径与行号">STS2_Things/intentgraph.json:${mon.igJsonLine}</span>` +
      `</div>` +
      `<div style="font-size:11px;color:var(--text-muted);margin-top:2px;">所属遭遇</div>` +
      `<div class="enc-chip-list">${encHtml}</div>`;

    cardMeta.querySelector("#copyCsPath").addEventListener("click", () => copyText(mon.csPath, "C# 路径"));
    cardMeta.querySelector("#copyJsonLoc").addEventListener("click", () =>
      copyText(`STS2_Things/intentgraph.json:${mon.igJsonLine}`, "JSON 行号")
    );
    wrap.appendChild(cardMeta);

    dom.inspectorBody.innerHTML = "";
    dom.inspectorBody.appendChild(wrap);
  }

  function renderJsonTab(mon, graph) {
    const wrap = document.createElement("div");
    wrap.style.display = "flex";
    wrap.style.flexDirection = "column";
    wrap.style.gap = "10px";

    const head = document.createElement("div");
    head.style.display = "flex";
    head.style.justifyContent = "space-between";
    head.style.alignItems = "center";
    head.innerHTML =
      `<span style="font-family:var(--font-mono);font-size:11px;color:var(--cyan);">intentgraph.json:${mon.igJsonLine} (${mon.igJsonRaw.length} 条)</span>` +
      `<button type="button" id="btnCopyAllJson" style="padding:3px 8px;font-size:11px;">复制整段 JSON</button>`;
    head.querySelector("#btnCopyAllJson").addEventListener("click", () =>
      copyText(JSON.stringify({ [mon.fullName]: mon.igJsonRaw }, null, 2), "整段 JSON")
    );
    wrap.appendChild(head);

    let matchedCard = null;
    mon.igJsonRaw.forEach((entry, idx) => {
      const isMatched = idx === graph.entryIdx;
      const card = document.createElement("div");
      card.className = "json-entry-card" + (isMatched ? " matched" : "");
      const cond = entry.condition || "true";

      const eh = document.createElement("div");
      eh.className = "json-entry-head";
      eh.innerHTML =
        `<span style="overflow:hidden;text-overflow:ellipsis;white-space:nowrap;" title="${escapeHtml(cond)}">#${idx} · ${escapeHtml(cond)}</span>` +
        `<div style="display:flex;gap:5px;flex-shrink:0;">` +
          (isMatched ? '<span class="badge badge-warn">当前命中</span>' : "") +
          `<button type="button" class="copy-entry-btn" style="padding:1px 6px;font-size:10px;">复制</button>` +
        `</div>`;
      eh.querySelector(".copy-entry-btn").addEventListener("click", () =>
        copyText(JSON.stringify(entry, null, 2), `条目 #${idx}`)
      );

      const pre = document.createElement("pre");
      pre.className = "json-pre";
      pre.innerHTML = R.highlightJson(entry);

      card.appendChild(eh);
      card.appendChild(pre);
      wrap.appendChild(card);
      if (isMatched) matchedCard = card;
    });

    dom.inspectorBody.innerHTML = "";
    dom.inspectorBody.appendChild(wrap);
    if (matchedCard) {
      requestAnimationFrame(() => matchedCard.scrollIntoView({ block: "nearest" }));
    }
  }

  function renderLocTab(mon) {
    const wrap = document.createElement("div");
    wrap.style.display = "flex";
    wrap.style.flexDirection = "column";
    wrap.style.gap = "8px";

    const head = document.createElement("div");
    head.style.display = "flex";
    head.style.justifyContent = "space-between";
    head.style.alignItems = "center";
    head.innerHTML =
      `<span style="font-size:11.5px;color:var(--text-muted);">引用本地化词条 (${mon.locKeys.length} 个)</span>` +
      `<button type="button" id="btnCopyLocTable" style="padding:3px 8px;font-size:11px;">复制双语 JSON</button>`;
    head.querySelector("#btnCopyLocTable").addEventListener("click", () => {
      const obj = { zhs: {}, eng: {} };
      for (const r of mon.locKeys) {
        obj.zhs[r.key] = r.zhs;
        obj.eng[r.key] = r.eng;
      }
      copyText(JSON.stringify(obj, null, 2), "双语词条");
    });
    wrap.appendChild(head);

    if (mon.locKeys.length === 0) {
      const empty = document.createElement("div");
      empty.style.color = "var(--text-muted)";
      empty.style.padding = "18px 8px";
      empty.style.textAlign = "center";
      empty.textContent = "该怪物未引用自定义 intentgraph.json 词条键（仅使用原生招式名与图标）。";
      wrap.appendChild(empty);
    } else {
      for (const row of mon.locKeys) {
        const card = document.createElement("div");
        card.className = "loc-row";
        card.innerHTML =
          `<div class="loc-key" title="点击复制词条键">${escapeHtml(row.key)}</div>` +
          `<div class="loc-val-zhs">${escapeHtml(row.zhs || "(缺失中文)")}</div>` +
          `<div class="loc-val-eng">${escapeHtml(row.eng || "(Missing ENG)")}</div>`;
        card.querySelector(".loc-key").addEventListener("click", () => copyText(row.key, "词条键"));
        wrap.appendChild(card);
      }
    }

    dom.inspectorBody.innerHTML = "";
    dom.inspectorBody.appendChild(wrap);
  }

  // =========================================================================
  // Markdown Todo Exporter & Backup
  // =========================================================================
  function buildMarkdownTodo() {
    const incFix = dom.expIncFix.checked;
    const incNoted = dom.expIncNoted.checked;
    const incAudit = dom.expIncAudit.checked;
    const incSummary = dom.expIncSummary.checked;

    const lines = [];
    lines.push("# STS2_Things 意图状态机审核改进清单");
    lines.push("");
    lines.push(
      `> 基线版本: \`STS2_Things v${DATA.meta.modVersion}\` · \`${DATA.meta.gameVersion}\` · \`IntentGraph2 v${DATA.meta.ig2Version}\` · 生成时间: ${new Date().toISOString().slice(0, 16).replace("T", " ")}`
    );
    lines.push("");

    let pass = 0, fix = 0, pending = 0;
    for (const m of DATA.monsters) {
      const r = getReview(m.cls);
      if (r.status === "pass") pass++;
      else if (r.status === "fix") fix++;
      else pending++;
    }

    if (incSummary) {
      lines.push("## 审核总览");
      lines.push(`- 怪物总数: **${DATA.monsters.length}**`);
      lines.push(`- 已通过: **${pass}** · 需改进: **${fix}** · 待审: **${pending}**`);
      lines.push(`- 程序自动检出异常怪物: **${DATA.meta.auditSummary.monstersWithIssues}** (${DATA.meta.auditSummary.totalErrors} 错误 / ${DATA.meta.auditSummary.totalWarns} 告警)`);
      lines.push("");
    }

    const items = [];
    for (const m of DATA.monsters) {
      const r = getReview(m.cls);
      const hasNote = r.note.trim().length > 0 || r.tags.length > 0;
      const hasAudit = m.auditSummary.errors > 0 || m.auditSummary.warns > 0;
      const include =
        (incFix && r.status === "fix") ||
        (incNoted && hasNote) ||
        (incAudit && hasAudit);
      if (!include) continue;
      items.push({ m, r, hasAudit });
    }

    lines.push(`## 待处理条目 (${items.length})`);
    lines.push("");
    if (items.length === 0) {
      lines.push("_当前筛选条件下没有待改进条目。_");
    } else {
      for (const { m, r, hasAudit } of items) {
        const stTag = r.status === "fix" ? "⚠ 需改进" : r.status === "pass" ? "✓ 已通过(含备注)" : "待审(自动检出)";
        lines.push(`### [ ] ${m.name.zhs} / ${m.name.eng} (\`${m.cls}\`) — ${stTag}`);
        lines.push(`- **定位**: \`STS2_Things/intentgraph.json:${m.igJsonLine}\` · \`${m.csPath}\` · ${m.actLabel.zhs} (${m.roomType})`);
        if (r.tags.length > 0) {
          lines.push(`- **问题标签**: ${r.tags.map((t) => `\`${t}\``).join(" ")}`);
        }
        if (r.note.trim()) {
          lines.push(`- **改进意见**:`);
          for (const nl of r.note.trim().split("\n")) {
            lines.push(`  > ${nl}`);
          }
        }
        if (incAudit && hasAudit) {
          const uniq = new Set();
          for (const v of m.variants) {
            for (const lg of ["zhs", "eng"]) {
              for (const md of ["a0", "a8", "a9", "dread"]) {
                for (const a of DATA.graphs[v.g[lg][md]].audit || []) {
                  uniq.add(`[${a.code}] (${v.id}/${lg}/${md}) ${a.msg}`);
                }
              }
            }
          }
          if (uniq.size > 0) {
            lines.push(`- **自动审计**:`);
            for (const u of uniq) lines.push(`  - ${u}`);
          }
        }
        lines.push("");
      }
    }

    return lines.join("\n");
  }

  function downloadFile(filename, content, mime) {
    const blob = new Blob([content], { type: mime || "text/plain;charset=utf-8" });
    const url = URL.createObjectURL(blob);
    const a = document.createElement("a");
    a.href = url;
    a.download = filename;
    document.body.appendChild(a);
    a.click();
    document.body.removeChild(a);
    setTimeout(() => URL.revokeObjectURL(url), 500);
  }

  // =========================================================================
  // View Switching & Controls Sync
  // =========================================================================
  function syncTopbarControls() {
    dom.viewSwitcher.querySelectorAll("button").forEach((b) => {
      b.classList.toggle("active", b.getAttribute("data-view") === state.view);
    });
    dom.langSwitcher.querySelectorAll("button").forEach((b) => {
      b.classList.toggle("active", b.getAttribute("data-lang") === state.lang);
    });
    renderModeDiffDots();
  }

  function setView(view) {
    state.view = view;
    syncTopbarControls();
    dom.viewFocus.classList.toggle("hidden", view !== "focus");
    dom.viewDiff.classList.toggle("hidden", view !== "diff");
    dom.viewGallery.classList.toggle("hidden", view !== "gallery");

    if (view === "focus") {
      renderFocusView(true);
    } else if (view === "diff") {
      renderDiffView();
    } else {
      renderGallery();
    }
    renderInspector();
  }

  // =========================================================================
  // Event Listeners
  // =========================================================================
  function bindEvents() {
    dom.viewSwitcher.addEventListener("click", (e) => {
      const btn = e.target.closest("button[data-view]");
      if (btn) setView(btn.getAttribute("data-view"));
    });

    dom.modeSwitcher.addEventListener("click", (e) => {
      const btn = e.target.closest("button[data-mode]");
      if (!btn) return;
      state.mode = btn.getAttribute("data-mode");
      renderModeDiffDots();
      if (state.view === "focus") renderFocusView(false);
      else if (state.view === "diff") renderDiffView();
      else renderGallery();
      renderInspector();
    });

    dom.langSwitcher.addEventListener("click", (e) => {
      const btn = e.target.closest("button[data-lang]");
      if (!btn) return;
      state.lang = btn.getAttribute("data-lang");
      syncTopbarControls();
      renderSidebarList();
      if (state.view === "focus") renderFocusView(false);
      else if (state.view === "diff") renderDiffView();
      else renderGallery();
      renderInspector();
    });

    dom.btnToggleInspector.addEventListener("click", () => {
      state.inspectorCollapsed = !state.inspectorCollapsed;
      dom.inspector.classList.toggle("collapsed", state.inspectorCollapsed);
      dom.btnToggleInspector.classList.toggle("active", !state.inspectorCollapsed);
      if (state.view === "focus") setTimeout(fitCanvas, 40);
    });

    dom.searchInput.addEventListener("input", () => {
      state.search = dom.searchInput.value;
      dom.btnClearSearch.classList.toggle("hidden", !state.search);
      renderSidebarList();
      if (state.view === "gallery") renderGallery();
    });

    dom.btnClearSearch.addEventListener("click", () => {
      state.search = "";
      dom.searchInput.value = "";
      dom.btnClearSearch.classList.add("hidden");
      renderSidebarList();
      if (state.view === "gallery") renderGallery();
    });

    dom.roomFilter.addEventListener("change", () => {
      state.roomFilter = dom.roomFilter.value;
      renderSidebarList();
      if (state.view === "gallery") renderGallery();
    });

    dom.reviewFilter.addEventListener("change", () => {
      state.reviewFilter = dom.reviewFilter.value;
      renderSidebarList();
      if (state.view === "gallery") renderGallery();
    });

    dom.btnPrevMonster.addEventListener("click", () => stepMonster(-1));
    dom.btnNextMonster.addEventListener("click", () => stepMonster(1));

    dom.focusClassTag.addEventListener("click", () => {
      const mon = getMonster(state.selectedCls);
      copyText(`STS2_Things/intentgraph.json:${mon.igJsonLine}`, "JSON 位置");
    });

    dom.btnFocusAllForms.addEventListener("click", () => {
      state.diffSubMode = "variants";
      setView("diff");
    });

    dom.btnFit.addEventListener("click", fitCanvas);
    dom.btnZoom100.addEventListener("click", () => {
      state.zoom = 1;
      const vp = dom.canvasViewport;
      const fw = dom.graphFrame.offsetWidth;
      const fh = dom.graphFrame.offsetHeight;
      state.panX = Math.max(18, (vp.clientWidth - fw) / 2);
      state.panY = Math.max(18, (vp.clientHeight - fh) / 2);
      applyTransform();
    });
    dom.btnZoomIn.addEventListener("click", () => zoomAt(1.18));
    dom.btnZoomOut.addEventListener("click", () => zoomAt(1 / 1.18));

    dom.btnToggleGrid.addEventListener("click", () => {
      state.showGrid = !state.showGrid;
      if (state.view === "focus") renderFocusView(false);
      else if (state.view === "diff") renderDiffView();
    });

    dom.btnToggleAuditBoxes.addEventListener("click", () => {
      state.showAuditBoxes = !state.showAuditBoxes;
      if (state.view === "focus") renderFocusView(false);
      else if (state.view === "diff") renderDiffView();
    });

    dom.btnExportSvg.addEventListener("click", () => {
      if (!activeSvg) return;
      const mon = getMonster(state.selectedCls);
      const variant = getActiveVariant(mon);
      const clone = activeSvg.cloneNode(true);
      clone.setAttribute("style", "background:#0f1420;font-family:'Noto Sans SC','Microsoft YaHei UI',sans-serif;");
      const xml = '<?xml version="1.0" encoding="UTF-8"?>\n' + new XMLSerializer().serializeToString(clone);
      downloadFile(`${mon.cls}_${variant.id}_${state.lang}_${state.mode}.svg`, xml, "image/svg+xml;charset=utf-8");
      showToast("已导出矢量 SVG");
    });

    // Pan & Zoom on Focus viewport
    let dragging = false;
    let dragStartX = 0;
    let dragStartY = 0;
    let startPanX = 0;
    let startPanY = 0;

    dom.canvasViewport.addEventListener("mousedown", (e) => {
      if (e.button !== 0) return;
      if (e.target.closest('[data-hit="label"]')) return;
      dragging = true;
      dragStartX = e.clientX;
      dragStartY = e.clientY;
      startPanX = state.panX;
      startPanY = state.panY;
      dom.canvasViewport.classList.add("dragging");
      hideTooltip();
    });

    window.addEventListener("mousemove", (e) => {
      if (dragging) {
        state.panX = startPanX + (e.clientX - dragStartX);
        state.panY = startPanY + (e.clientY - dragStartY);
        applyTransform();
        return;
      }
      // Update live Grid (x, y) coordinate readout on Focus SVG
      if (state.view === "focus" && activeSvg && activeSvg.__igViewBox) {
        const rect = activeSvg.getBoundingClientRect();
        if (
          e.clientX >= rect.left &&
          e.clientX <= rect.right &&
          e.clientY >= rect.top &&
          e.clientY <= rect.bottom
        ) {
          const vb = activeSvg.__igViewBox;
          const svgX = vb.x + ((e.clientX - rect.left) / rect.width) * vb.w;
          const svgY = vb.y + ((e.clientY - rect.top) / rect.height) * vb.h;
          const gx = (svgX / R.GRID).toFixed(2);
          const gy = (svgY / R.GRID).toFixed(2);
          dom.coordReadout.textContent = `Grid: (${gx}, ${gy})`;
        } else {
          dom.coordReadout.textContent = "Grid: —";
        }
      }
    });

    window.addEventListener("mouseup", () => {
      if (dragging) {
        dragging = false;
        dom.canvasViewport.classList.remove("dragging");
      }
    });

    dom.canvasViewport.addEventListener(
      "wheel",
      (e) => {
        e.preventDefault();
        const factor = e.deltaY < 0 ? 1.12 : 1 / 1.12;
        zoomAt(factor, e.clientX, e.clientY);
      },
      { passive: false }
    );

    dom.canvasViewport.addEventListener("dblclick", fitCanvas);

    // Delegated Hover & Click on SVG Icons & Labels (works in both Focus and Diff!)
    document.addEventListener("mousemove", (e) => {
      if (dragging) return;
      const hit = e.target.closest && e.target.closest("[data-hit]");
      if (!hit) {
        hideTooltip();
        return;
      }
      const kind = hit.getAttribute("data-hit");
      if (kind === "icon" && hit.__igIcon) {
        showIconTooltip(hit.__igIcon, hit.__igMove, e.clientX, e.clientY);
      } else if (kind === "label" && hit.__igLabel) {
        showLabelTooltip(hit.__igLabel, e.clientX, e.clientY);
      }
    });

    document.addEventListener("click", (e) => {
      const hit = e.target.closest && e.target.closest('[data-hit="label"]');
      if (hit && hit.__igLabel) {
        const l = hit.__igLabel;
        copyText(`"x": ${l.x}, "y": ${l.y}  // ${l.text.replace(/\n/g, "\\n")}`, "标签坐标");
      }
    });

    // Diff View controls
    dom.diffSubMode.addEventListener("click", (e) => {
      const b = e.target.closest("button[data-diff]");
      if (!b) return;
      state.diffSubMode = b.getAttribute("data-diff");
      renderDiffView();
    });
    dom.chkDiffOnlyChanged.addEventListener("change", () => {
      state.diffOnlyChanged = dom.chkDiffOnlyChanged.checked;
      renderDiffView();
    });
    dom.chkDiffIncludeOverview.addEventListener("change", () => {
      state.diffIncludeOverview = dom.chkDiffIncludeOverview.checked;
      renderDiffView();
    });
    if (dom.chkGallerySplitForms) {
      dom.chkGallerySplitForms.addEventListener("change", () => {
        state.gallerySplitForms = dom.chkGallerySplitForms.checked;
        renderGallery();
      });
    }
    dom.btnDiffBackFocus.addEventListener("click", () => setView("focus"));

    // Inspector Tabs
    dom.inspector.querySelector(".inspector-tabs").addEventListener("click", (e) => {
      const b = e.target.closest("button[data-tab]");
      if (!b) return;
      state.inspectorTab = b.getAttribute("data-tab");
      renderInspector();
    });

    // Export Modal
    const refreshExportText = () => {
      dom.exportTextarea.value = buildMarkdownTodo();
    };
    dom.btnOpenExport.addEventListener("click", () => {
      refreshExportText();
      dom.exportModal.classList.add("open");
    });
    dom.btnCloseExport.addEventListener("click", () => dom.exportModal.classList.remove("open"));
    [dom.expIncFix, dom.expIncNoted, dom.expIncAudit, dom.expIncSummary].forEach((c) =>
      c.addEventListener("change", refreshExportText)
    );
    dom.btnCopyMd.addEventListener("click", () => copyText(dom.exportTextarea.value, "改进清单 Markdown"));
    dom.btnDownloadMd.addEventListener("click", () => {
      downloadFile(
        `sts2_things_intentgraph_review_${new Date().toISOString().slice(0, 10)}.md`,
        dom.exportTextarea.value,
        "text/markdown;charset=utf-8"
      );
      showToast("已下载改进清单 .md");
    });

    // Backup Modal
    dom.btnOpenBackup.addEventListener("click", () => {
      dom.backupTextarea.value = JSON.stringify(state.reviews, null, 2);
      dom.backupModal.classList.add("open");
    });
    dom.btnCloseBackup.addEventListener("click", () => dom.backupModal.classList.remove("open"));
    dom.btnDownloadBackup.addEventListener("click", () => {
      downloadFile(
        `sts2_things_ig2_reviews_backup_${new Date().toISOString().slice(0, 10)}.json`,
        JSON.stringify(state.reviews, null, 2),
        "application/json;charset=utf-8"
      );
      showToast("已下载备份 JSON");
    });
    dom.btnApplyBackup.addEventListener("click", () => {
      try {
        const parsed = JSON.parse(dom.backupTextarea.value);
        if (!parsed || typeof parsed !== "object" || Array.isArray(parsed)) {
          throw new Error("Root must be a JSON object");
        }
        state.reviews = parsed;
        saveReviews();
        renderProgress();
        renderSidebarList();
        renderInspector();
        if (state.view === "gallery") renderGallery();
        dom.backupModal.classList.remove("open");
        showToast("已成功导入审核记录");
      } catch (err) {
        showToast("JSON 格式无效: " + err.message);
      }
    });
    dom.btnClearAllReviews.addEventListener("click", () => {
      if (!window.confirm("确定清空所有已保存的审核状态、标签和批注吗？建议先下载备份。")) return;
      state.reviews = {};
      saveReviews();
      renderProgress();
      renderSidebarList();
      renderInspector();
      if (state.view === "gallery") renderGallery();
      dom.backupModal.classList.remove("open");
      showToast("已清空全部审核记录");
    });

    // Backdrop click closes modals
    [dom.exportModal, dom.backupModal].forEach((m) => {
      m.addEventListener("click", (e) => {
        if (e.target === m) m.classList.remove("open");
      });
    });

    // Keyboard Shortcuts
    window.addEventListener("keydown", (e) => {
      const tag = (e.target && e.target.tagName) || "";
      const typing = tag === "INPUT" || tag === "TEXTAREA" || tag === "SELECT";

      if (e.key === "Escape") {
        dom.exportModal.classList.remove("open");
        dom.backupModal.classList.remove("open");
        if (typing) e.target.blur();
        return;
      }
      if (typing) return;

      if (e.key === "/") {
        e.preventDefault();
        dom.searchInput.focus();
        dom.searchInput.select();
      } else if (e.key === "j" || e.key === "J" || e.key === "ArrowDown") {
        e.preventDefault();
        stepMonster(1);
      } else if (e.key === "k" || e.key === "K" || e.key === "ArrowUp") {
        e.preventDefault();
        stepMonster(-1);
      } else if (e.key === "1") {
        state.mode = "a0";
        renderModeDiffDots();
        if (state.view === "focus") renderFocusView(false); else if (state.view === "diff") renderDiffView(); else renderGallery();
        renderInspector();
      } else if (e.key === "2") {
        state.mode = "a8";
        renderModeDiffDots();
        if (state.view === "focus") renderFocusView(false); else if (state.view === "diff") renderDiffView(); else renderGallery();
        renderInspector();
      } else if (e.key === "3") {
        state.mode = "a9";
        renderModeDiffDots();
        if (state.view === "focus") renderFocusView(false); else if (state.view === "diff") renderDiffView(); else renderGallery();
        renderInspector();
      } else if (e.key === "4") {
        state.mode = "dread";
        renderModeDiffDots();
        if (state.view === "focus") renderFocusView(false); else if (state.view === "diff") renderDiffView(); else renderGallery();
        renderInspector();
      } else if (e.key === "l" || e.key === "L") {
        state.lang = state.lang === "zhs" ? "eng" : "zhs";
        syncTopbarControls();
        renderSidebarList();
        if (state.view === "focus") renderFocusView(false); else if (state.view === "diff") renderDiffView(); else renderGallery();
        renderInspector();
      } else if (e.key === "g" || e.key === "G") {
        state.showGrid = !state.showGrid;
        if (state.view === "focus") renderFocusView(false); else if (state.view === "diff") renderDiffView();
      } else if (e.key === "v" || e.key === "V") {
        const order = ["focus", "diff", "gallery"];
        setView(order[(order.indexOf(state.view) + 1) % order.length]);
      } else if (e.key === "0") {
        if (state.view === "focus") fitCanvas();
      } else if (e.key === "p" || e.key === "P") {
        const cur = getReview(state.selectedCls);
        const next = cur.status === "pass" ? "pending" : "pass";
        updateReview(state.selectedCls, { status: next });
        renderInspector();
        showToast(next === "pass" ? "已标记为「已通过 ✓」" : "已重置为「待审」");
      } else if (e.key === "f" || e.key === "F") {
        const cur = getReview(state.selectedCls);
        const next = cur.status === "fix" ? "pending" : "fix";
        updateReview(state.selectedCls, { status: next });
        renderInspector();
        showToast(next === "fix" ? "已标记为「需改进 ⚠」" : "已重置为「待审」");
      }
    });

    window.addEventListener("resize", () => {
      if (state.view === "focus") fitCanvas();
    });
  }

  // =========================================================================
  // Boot
  // =========================================================================
  renderHeaderMeta();
  renderProgress();
  renderActPills();
  dom.btnToggleInspector.classList.add("active");
  syncTopbarControls();
  renderSidebarList();
  renderFocusView(true);
  renderInspector();
  bindEvents();
})();
