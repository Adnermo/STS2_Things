(() => {
  "use strict";

  const DATA = window.STS2_EVENTS_DATA;
  if (!DATA || !Array.isArray(DATA.events)) {
    document.body.innerHTML = "<p style='padding:24px;color:#ef8584'>未能加载 events-data.js，请先运行 build_event_review.py。</p>";
    return;
  }

  const STORAGE_KEY = "sts2_things_event_review_v1";
  const ISSUE_TAGS = [
    "机制/选项",
    "数值/平衡",
    "文案/文风",
    "插画/排版",
    "章节归属",
    "联机体验",
    "衍生遗物/牌/药",
    "Bug/逻辑",
  ];
  const STATUS_META = {
    approved: { label: "✅ 通过", short: "通过" },
    changes: { label: "🔧 需修改", short: "需修改" },
    discuss: { label: "💬 待讨论", short: "待讨论" },
    "": { label: "⬜ 未审", short: "未审" },
  };
  const DERIV_KIND_LABEL = {
    relic: "遗物",
    potion: "药水",
    card: "卡牌",
    enchantment: "附魔",
  };

  const state = {
    mode: "single", // single | grid
    lang: "zhs", // zhs | eng | both
    artMode: "ingame", // ingame | raw
    showRawPlaceholders: false,
    showLockedOptions: true,
    showFallbackOptions: false,
    showAllPages: false,
    search: "",
    actFilter: "all",
    statusFilter: "all",
    flagMinigame: false,
    flagCoop: false,
    flagShared: false,
    flagDeriv: false,
    selectedSlug: DATA.events[0]?.slug || "",
    activePageId: "INITIAL",
    reviews: {}, // slug -> { status, tags[], note, updatedAt }
    serverAvailable: false,
    feedbackMdPath: "",
    saveTimer: null,
  };

  const eventsBySlug = new Map(DATA.events.map((e) => [e.slug, e]));

  // DOM refs
  const $ = (id) => document.getElementById(id);
  const el = {
    generatedMeta: $("generatedMeta"),
    progressStats: $("progressStats"),
    progApproved: $("progApproved"),
    progChanges: $("progChanges"),
    progDiscuss: $("progDiscuss"),
    actionableCount: $("actionableCount"),
    saveStatus: $("saveStatus"),
    workbench: $("workbench"),
    searchInput: $("searchInput"),
    actFilter: $("actFilter"),
    statusFilterPills: $("statusFilterPills"),
    flagMinigame: $("flagMinigame"),
    flagCoop: $("flagCoop"),
    flagShared: $("flagShared"),
    flagDeriv: $("flagDeriv"),
    filteredCountText: $("filteredCountText"),
    resetFiltersBtn: $("resetFiltersBtn"),
    eventList: $("eventList"),
    mainPane: $("mainPane"),
    singleView: $("singleView"),
    gridView: $("gridView"),
    galleryGrid: $("galleryGrid"),
    prevBtn: $("prevBtn"),
    nextBtn: $("nextBtn"),
    nextUnreviewedBtn: $("nextUnreviewedBtn"),
    navPosition: $("navPosition"),
    showRawPlaceholders: $("showRawPlaceholders"),
    showLockedOptions: $("showLockedOptions"),
    showFallbackOptions: $("showFallbackOptions"),
    eventStage: $("eventStage"),
    pageBar: $("pageBar"),
    pageSummaryHint: $("pageSummaryHint"),
    toggleAllPagesBtn: $("toggleAllPagesBtn"),
    currentPageDetail: $("currentPageDetail"),
    allPagesDetail: $("allPagesDetail"),
    derivativesPanel: $("derivativesPanel"),
    derivativesCount: $("derivativesCount"),
    derivativesGrid: $("derivativesGrid"),
    sourcePathText: $("sourcePathText"),
    metaBadges: $("metaBadges"),
    metaSummary: $("metaSummary"),
    metaGrid: $("metaGrid"),
    dockIndex: $("dockIndex"),
    dockTitle: $("dockTitle"),
    dockSub: $("dockSub"),
    verdictButtons: $("verdictButtons"),
    issueTagGrid: $("issueTagGrid"),
    feedbackNote: $("feedbackNote"),
    noteSavedStamp: $("noteSavedStamp"),
    saveAndNextBtn: $("saveAndNextBtn"),
    dockPrevBtn: $("dockPrevBtn"),
    dockNextBtn: $("dockNextBtn"),
    persistInfo: $("persistInfo"),
    openSummaryBtn: $("openSummaryBtn"),
    summaryModal: $("summaryModal"),
    summaryModalSub: $("summaryModalSub"),
    summaryCardsView: $("summaryCardsView"),
    summaryMarkdownView: $("summaryMarkdownView"),
    exportJsonBtn: $("exportJsonBtn"),
    importJsonInput: $("importJsonInput"),
    clearAllFeedbackBtn: $("clearAllFeedbackBtn"),
    downloadMdBtn: $("downloadMdBtn"),
    copyMdBtn: $("copyMdBtn"),
    toast: $("toast"),
  };

  function escHtml(str) {
    return String(str ?? "")
      .replace(/&/g, "&amp;")
      .replace(/</g, "&lt;")
      .replace(/>/g, "&gt;")
      .replace(/"/g, "&quot;");
  }

  function showToast(msg) {
    el.toast.textContent = msg;
    el.toast.classList.remove("hidden");
    clearTimeout(showToast._t);
    showToast._t = setTimeout(() => el.toast.classList.add("hidden"), 2200);
  }

  function formatBBCode(rawText, ev, lang) {
    let text = String(rawText ?? "");
    if (!state.showRawPlaceholders && ev) {
      // Handle {IsMultiplayer:a|b}
      text = text.replace(/\{IsMultiplayer:([^{}|]*)\|([^{}]*)\}/g, (_, a, b) => (ev.isShared || ev.isCoopOnly ? a : b));
      // Handle SmartFormat energyIcons / starIcons and plurals gracefully
      const vars = (ev.vars && ev.vars[lang]) || {};
      text = text.replace(/\{([A-Za-z0-9_]+)(?::([^{}]*))?\}/g, (whole, key, fmt) => {
        const hasVal = Object.prototype.hasOwnProperty.call(vars, key);
        const val = hasVal ? vars[key] : undefined;
        if (fmt && /^energyIcons\(/i.test(fmt)) {
          const argM = fmt.match(/\(\s*(\d+)\s*\)/);
          const count = hasVal ? Math.max(1, Number(val) || 1) : argM ? Math.max(1, Number(argM[1]) || 1) : 1;
          return "⚡".repeat(Math.min(count, 6));
        }
        if (fmt && /^starIcons\(/i.test(fmt)) {
          const count = hasVal ? Math.max(1, Number(val) || 1) : 1;
          return "★".repeat(Math.min(count, 6));
        }
        if (hasVal) {
          if (fmt && fmt.includes("|")) {
            const parts = fmt.split("|");
            const num = Number(val);
            if (!Number.isNaN(num) && parts.length >= 2) {
              return (num === 1 ? parts[0] : parts[1]).replace(/\{\}/g, String(val));
            }
          }
          return String(val);
        }
        return whole;
      });
    }

    const allowed = new Set(["gold", "red", "green", "blue", "purple", "orange", "aqua", "b", "i", "sine", "jitter"]);
    const tokens = text.split(/(\[\/?[a-zA-Z0-9_= ]+\])/g);
    const openStack = [];
    let html = "";

    for (const tok of tokens) {
      if (!tok) continue;
      if (tok.startsWith("[") && tok.endsWith("]")) {
        const inner = tok.slice(1, -1).trim();
        if (inner.startsWith("/")) {
          const tag = inner.slice(1).split(/[= ]/)[0].toLowerCase();
          if (openStack.length && openStack[openStack.length - 1] === tag) {
            openStack.pop();
            html += "</span>";
          } else if (openStack.includes(tag)) {
            while (openStack.length) {
              const popped = openStack.pop();
              html += "</span>";
              if (popped === tag) break;
            }
          }
          continue;
        }
        const tag = inner.split(/[= ]/)[0].toLowerCase();
        if (allowed.has(tag)) {
          openStack.push(tag);
          html += `<span class="bb-${tag}">`;
          continue;
        }
        // Ignore unknown BBCode formatting tags cleanly
        continue;
      }
      html += escHtml(tok);
    }
    while (openStack.length) {
      openStack.pop();
      html += "</span>";
    }
    return html;
  }

  function getReview(slug) {
    return state.reviews[slug] || { status: "", tags: [], note: "", updatedAt: "" };
  }

  function setReview(slug, patch) {
    const prev = getReview(slug);
    const next = {
      status: patch.status !== undefined ? patch.status : prev.status,
      tags: patch.tags !== undefined ? patch.tags : prev.tags,
      note: patch.note !== undefined ? patch.note : prev.note,
      updatedAt: new Date().toLocaleTimeString("zh-CN", { hour12: false }),
    };
    if (!next.status && (!next.tags || next.tags.length === 0) && !next.note.trim()) {
      delete state.reviews[slug];
    } else {
      state.reviews[slug] = next;
    }
    schedulePersist();
  }

  function loadLocalStorage() {
    try {
      const raw = localStorage.getItem(STORAGE_KEY);
      if (raw) {
        const parsed = JSON.parse(raw);
        if (parsed && typeof parsed.reviews === "object") {
          state.reviews = parsed.reviews;
        }
      }
    } catch {
      // ignore
    }
  }

  function saveLocalStorage() {
    try {
      localStorage.setItem(
        STORAGE_KEY,
        JSON.stringify({ version: 1, updatedAt: new Date().toISOString(), reviews: state.reviews })
      );
    } catch {
      // ignore
    }
  }

  async function initPersistence() {
    loadLocalStorage();
    if (window.location.protocol.startsWith("http")) {
      try {
        const resp = await fetch("/api/feedback", { cache: "no-store" });
        if (resp.ok) {
          const data = await resp.json();
          if (data && data.serverPersistence) {
            state.serverAvailable = true;
            state.feedbackMdPath = data.feedbackMdPath || "build/event-review/feedback.md";
            // Merge: prefer server data if non-empty, else keep local and push to server
            const serverReviews = data.reviews || {};
            if (Object.keys(serverReviews).length > 0) {
              state.reviews = { ...state.reviews, ...serverReviews };
              saveLocalStorage();
            } else if (Object.keys(state.reviews).length > 0) {
              await pushToServer();
            }
          }
        }
      } catch {
        state.serverAvailable = false;
      }
    }
    updateSaveIndicator("saved");
  }

  async function pushToServer() {
    if (!state.serverAvailable) return;
    const resp = await fetch("/api/feedback", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ version: 1, reviews: state.reviews }),
    });
    if (!resp.ok) throw new Error("Server save failed");
  }

  function schedulePersist() {
    saveLocalStorage();
    updateProgress();
    updateSidebarRow(state.selectedSlug);
    updateSaveIndicator("saving");
    clearTimeout(state.saveTimer);
    state.saveTimer = setTimeout(async () => {
      if (state.serverAvailable) {
        try {
          await pushToServer();
          updateSaveIndicator("saved");
        } catch {
          updateSaveIndicator("local");
        }
      } else {
        updateSaveIndicator("saved");
      }
    }, 320);
  }

  function updateSaveIndicator(phase) {
    if (phase === "saving") {
      el.saveStatus.textContent = "⏳ 保存中…";
      el.saveStatus.className = "save-pill saving";
      return;
    }
    if (state.serverAvailable) {
      el.saveStatus.textContent = "💾 已实时写入本地文件";
      el.saveStatus.className = "save-pill";
      el.persistInfo.textContent = `自动实时落盘：${state.feedbackMdPath}`;
    } else {
      el.saveStatus.textContent = "🌐 浏览器本地保存";
      el.saveStatus.className = "save-pill local";
      el.persistInfo.textContent = "当前为纯静态 file:// 模式，数据保存于浏览器 localStorage；点右上角「汇总修改意见」可一键复制或导出。";
    }
    const rv = getReview(state.selectedSlug);
    el.noteSavedStamp.textContent = rv.updatedAt ? `已保存 ${rv.updatedAt}` : "";
  }

  function getFilteredEvents() {
    const q = state.search.trim().toLowerCase();
    return DATA.events.filter((ev) => {
      if (state.actFilter !== "all" && ev.actGroupKey !== state.actFilter && !ev.acts.includes(state.actFilter)) {
        return false;
      }
      const rv = getReview(ev.slug);
      if (state.statusFilter === "unreviewed" && rv.status) return false;
      if (["approved", "changes", "discuss"].includes(state.statusFilter) && rv.status !== state.statusFilter) return false;
      if (state.statusFilter === "has_note" && !(rv.note && rv.note.trim()) && !(rv.tags && rv.tags.length)) return false;

      if (state.flagMinigame && !ev.isMinigame) return false;
      if (state.flagCoop && !ev.isCoopOnly) return false;
      if (state.flagShared && !ev.isShared) return false;
      if (state.flagDeriv && ev.derivatives.length === 0) return false;

      if (q) {
        const hay = [
          String(ev.index),
          ev.slug,
          ev.eventId,
          ev.className,
          ev.title.zhs,
          ev.title.eng,
          ev.actGroupTitle.zhs,
          ev.actGroupTitle.eng,
          ev.summary,
          rv.note || "",
          ...(rv.tags || []),
          ...ev.derivatives.map((d) => `${d.title.zhs} ${d.title.eng} ${d.slug}`),
          ...ev.pages.map((p) => `${p.description.zhs} ${p.options.map((o) => `${o.title.zhs} ${o.description.zhs}`).join(" ")}`),
        ]
          .join(" ")
          .toLowerCase();
        if (!hay.includes(q)) return false;
      }
      return true;
    });
  }

  function updateProgress() {
    const total = DATA.events.length;
    let approved = 0, changes = 0, discuss = 0, actionable = 0;
    for (const ev of DATA.events) {
      const rv = getReview(ev.slug);
      if (rv.status === "approved") approved++;
      else if (rv.status === "changes") changes++;
      else if (rv.status === "discuss") discuss++;
      if (rv.status === "changes" || rv.status === "discuss" || (rv.note && rv.note.trim()) || (rv.tags && rv.tags.length)) {
        actionable++;
      }
    }
    const reviewed = approved + changes + discuss;
    el.progressStats.innerHTML =
      `已审 <strong>${reviewed} / ${total}</strong> · ✅ ${approved} · 🔧 ${changes} · 💬 ${discuss}`;
    el.progApproved.style.width = `${(approved / total) * 100}%`;
    el.progChanges.style.width = `${(changes / total) * 100}%`;
    el.progDiscuss.style.width = `${(discuss / total) * 100}%`;
    el.actionableCount.textContent = String(actionable);
  }

  function populateActFilter() {
    const frag = document.createDocumentFragment();
    for (const g of DATA.actGroups) {
      const count = DATA.events.filter((e) => e.actGroupKey === g.key).length;
      const opt = document.createElement("option");
      opt.value = g.key;
      opt.textContent = `${g.title.zhs}（${count}）`;
      frag.appendChild(opt);
    }
    el.actFilter.appendChild(frag);
  }

  function renderSidebar() {
    const list = getFilteredEvents();
    el.filteredCountText.textContent = `显示 ${list.length} / ${DATA.events.length}`;
    if (list.length === 0) {
      el.eventList.innerHTML = `<div style="padding:20px;text-align:center;color:var(--text-muted)">没有符合筛选条件的事件</div>`;
      return;
    }

    const groups = new Map();
    for (const ev of list) {
      if (!groups.has(ev.actGroupKey)) {
        groups.set(ev.actGroupKey, { title: ev.actGroupTitle.zhs, items: [] });
      }
      groups.get(ev.actGroupKey).items.push(ev);
    }

    let html = "";
    for (const [, grp] of groups) {
      html += `<div class="group-header"><span>${escHtml(grp.title)}</span><span>${grp.items.length}</span></div>`;
      for (const ev of grp.items) {
        const rv = getReview(ev.slug);
        const isActive = ev.slug === state.selectedSlug;
        const thumbHtml = ev.art.thumb
          ? `<img class="row-thumb" src="${escHtml(ev.art.thumb)}" alt="" loading="lazy" />`
          : `<div class="row-thumb-fallback">⚔</div>`;
        const hasNote = Boolean((rv.note && rv.note.trim()) || (rv.tags && rv.tags.length));
        const subBits = [ev.title.eng];
        if (ev.isMinigame) subBits.unshift("小游戏");
        if (ev.isCoopOnly) subBits.unshift("多人");
        html += `
          <div class="event-row ${isActive ? "active" : ""}" data-slug="${escHtml(ev.slug)}" role="option" aria-selected="${isActive}">
            ${thumbHtml}
            <div class="row-body">
              <div class="row-title"><span class="row-idx">#${ev.index}</span>${escHtml(ev.title.zhs)}</div>
              <div class="row-sub">${escHtml(subBits.join(" · "))}</div>
            </div>
            <div class="row-status">
              ${hasNote ? `<span class="note-pin" title="已填写意见">✎</span>` : ""}
              <span class="status-dot ${escHtml(rv.status)}" title="${escHtml((STATUS_META[rv.status] || STATUS_META[""]).label)}"></span>
            </div>
          </div>`;
      }
    }
    el.eventList.innerHTML = html;
  }

  function updateSidebarRow(slug) {
    const row = el.eventList.querySelector(`.event-row[data-slug="${CSS.escape(slug)}"]`);
    if (!row) return;
    const rv = getReview(slug);
    const hasNote = Boolean((rv.note && rv.note.trim()) || (rv.tags && rv.tags.length));
    const stBox = row.querySelector(".row-status");
    if (stBox) {
      stBox.innerHTML = `${hasNote ? `<span class="note-pin" title="已填写意见">✎</span>` : ""}<span class="status-dot ${escHtml(rv.status)}"></span>`;
    }
  }

  function renderGallery() {
    const list = getFilteredEvents();
    if (!list.length) {
      el.galleryGrid.innerHTML = `<div style="padding:30px;color:var(--text-muted)">无匹配事件</div>`;
      return;
    }
    el.galleryGrid.innerHTML = list
      .map((ev) => {
        const rv = getReview(ev.slug);
        const stMeta = STATUS_META[rv.status] || STATUS_META[""];
        const img = ev.art.thumb
          ? `<img src="${escHtml(ev.art.thumb)}" alt="${escHtml(ev.title.zhs)}" loading="lazy" />`
          : `<div style="height:100%;display:flex;align-items:center;justify-content:center;color:var(--red)">⚔ 战斗排版事件</div>`;
        return `
          <div class="gal-card status-${escHtml(rv.status || "none")}" data-slug="${escHtml(ev.slug)}">
            <div class="gal-img-wrap">
              ${img}
              <span class="gal-status-tag">${escHtml(stMeta.label)}</span>
            </div>
            <div class="gal-body">
              <div class="gal-title">#${ev.index} ${escHtml(ev.title.zhs)}</div>
              <div class="gal-sub">${escHtml(ev.actGroupTitle.zhs)} · ${escHtml(ev.title.eng)}</div>
              ${rv.note && rv.note.trim() ? `<div class="gal-note">${escHtml(rv.note.trim())}</div>` : ""}
            </div>
          </div>`;
      })
      .join("");
  }

  function getActivePortraitInfo(ev, pageId) {
    if (ev.art.altPortraits && ev.art.altPortraits[pageId]) {
      const alt = ev.art.altPortraits[pageId];
      return {
        full: alt.full,
        width: alt.width || ev.art.origWidth,
        height: alt.height || ev.art.origHeight,
        sourcePath: alt.sourcePath || `images/events/${alt.slug}.png`,
      };
    }
    return {
      full: ev.art.full,
      width: ev.art.origWidth,
      height: ev.art.origHeight,
      sourcePath: ev.art.sourcePath,
    };
  }

  function renderEventStage(ev) {
    const page = ev.pages.find((p) => p.id === state.activePageId) || ev.pages[0];
    const portraitInfo = getActivePortraitInfo(ev, page ? page.id : "INITIAL");
    const portraitSrc = portraitInfo.full;
    const displayLang = state.lang === "eng" ? "eng" : "zhs";

    el.eventStage.className = `event-stage mode-${state.artMode}`;

    if (state.artMode === "raw") {
      if (!portraitSrc) {
        el.eventStage.innerHTML = `
          <div class="combat-backdrop">
            <div class="combat-placeholder">
              <div class="big-icon">⚔️</div>
              <div><strong>战斗排版事件（EventLayoutType.Combat）</strong></div>
              <div class="muted-note" style="margin-top:6px">该事件直接在战斗场景中展示选项，无独立 3440×1616 事件插画。</div>
            </div>
          </div>`;
        return;
      }
      el.eventStage.innerHTML = `
        <img class="stage-art-raw" src="${escHtml(portraitSrc)}" alt="${escHtml(ev.title.zhs)}" />
        <div class="raw-guides">
          <div class="guide-16x9"></div>
          <div class="guide-line guide-safe-right"></div>
          <div class="guide-line guide-ui-start"></div>
          <div class="guide-legend">
            <span><strong style="color:#40e0f0">■</strong> 16:9 实机视口 (13.94%..86.06%)</span>
            <span><strong style="color:#ffdc46">┆</strong> 主体右缘红线 (47.2%)</span>
            <span><strong style="color:#ff9128">│</strong> 右侧 UI 起点 (48.6%)</span>
            <span>原图：${portraitInfo.width}×${portraitInfo.height} · ${escHtml(portraitInfo.sourcePath)}</span>
          </div>
        </div>`;
      return;
    }

    // In-game 16:9 DefaultEventLayout simulation
    const artHtml = portraitSrc
      ? `<img class="stage-art-ingame" src="${escHtml(portraitSrc)}" alt="${escHtml(ev.title.zhs)}" />`
      : `<div class="combat-backdrop"><div class="combat-placeholder"><div class="big-icon">⚔️</div><div>Combat 战斗排版事件</div><div class="muted-note" style="margin-top:4px">${escHtml(ev.className)}</div></div></div>`;

    const visibleOpts = (page?.options || []).filter(
      (o) => (state.showLockedOptions || !o.isLocked) && (state.showFallbackOptions || !o.isFallback)
    );
    const titleHtml =
      state.lang === "both"
        ? `${escHtml(ev.title.zhs)} <span style="font-size:0.62em;opacity:0.75">/ ${escHtml(ev.title.eng)}</span>`
        : escHtml(ev.title[displayLang]);

    const descHtml = page ? formatBBCode(page.description[displayLang], ev, displayLang) : "";
    const sharedHtml =
      ev.isShared && page?.id === "INITIAL"
        ? `<div class="sts-shared-banner">${
            displayLang === "eng"
              ? "This is a collaborative event. Vote on a path everyone will take."
              : "这是一个合作事件。请投票决定接下来的行动。"
          }</div>`
        : "";

    const pageIds = new Set(ev.pages.map((p) => p.id));
    const optsHtml = visibleOpts
      .map((opt) => {
        const targetPage = pageIds.has(opt.key) ? opt.key : "";
        return `
          <button type="button" class="sts-opt-btn ${opt.isLocked ? "is-locked" : ""}" data-jump-page="${escHtml(targetPage)}" title="${targetPage ? `点击预览结果页 ${targetPage}` : opt.key}">
            <div class="sts-opt-title">
              <span>${formatBBCode(opt.title[displayLang], ev, displayLang)}</span>
              <span class="sts-opt-key">${escHtml(opt.key)}${opt.isFallback ? " · 防软锁兜底" : ""}${targetPage ? " ↗" : ""}</span>
            </div>
            <div class="sts-opt-desc">${formatBBCode(opt.description[displayLang], ev, displayLang)}</div>
          </button>`;
      })
      .join("");

    const backToInitialHtml =
      page && page.id !== "INITIAL" && visibleOpts.length === 0
        ? `<button type="button" class="sts-opt-btn" data-jump-page="INITIAL"><div class="sts-opt-title"><span>← 返回初始页 (INITIAL)</span><span class="sts-opt-key">结果页预览</span></div></button>`
        : "";

    const compactCls = visibleOpts.length >= 5 ? " compact" : "";
    el.eventStage.innerHTML = `
      ${artHtml}
      <div class="stage-corner-tag">#${ev.index} · ${escHtml(ev.actGroupTitle.zhs)} · 页面：${escHtml(page?.id || "INITIAL")}</div>
      <div class="sts-ui-overlay">
        <div class="sts-ui-inner">
          <h2 class="sts-title">${titleHtml}</h2>
          <div class="sts-desc">${descHtml}</div>
          ${sharedHtml}
          <div class="sts-options${compactCls}">${optsHtml}${backToInitialHtml}</div>
        </div>
      </div>`;
  }

  function renderPageBar(ev) {
    const tabs = ev.pages
      .map((p) => {
        const active = p.id === state.activePageId ? "active" : "";
        const hasOpts = p.hasOptions ? "has-opts" : "";
        return `<button type="button" class="page-tab ${active} ${hasOpts}" data-page="${escHtml(p.id)}">${escHtml(p.id)}${p.hasOptions ? ` (${p.options.length})` : ""}</button>`;
      })
      .join("");
    el.pageBar.innerHTML = `<span class="page-bar-label">切换页面 (${ev.pages.length})：</span>${tabs}`;
  }

  function renderPageBlockHtml(ev, page) {
    const showBoth = state.lang === "both";
    const singleLang = state.lang === "eng" ? "eng" : "zhs";

    const descBlock = showBoth
      ? `<div class="bilingual-pair">
           <div class="text-box">${formatBBCode(page.description.zhs, ev, "zhs")}</div>
           <div class="text-box eng">${formatBBCode(page.description.eng, ev, "eng")}</div>
         </div>`
      : `<div class="text-box ${singleLang === "eng" ? "eng" : ""}">${formatBBCode(page.description[singleLang], ev, singleLang)}</div>`;

    const opts = page.options.filter(
      (o) => (state.showLockedOptions || !o.isLocked) && (state.showFallbackOptions || !o.isFallback)
    );
    const optsBlock = opts.length
      ? `<div class="opt-table">${opts
          .map((o) => {
            const tagSuffix = `${o.isLocked ? " · 锁定态" : ""}${o.isFallback ? " · 仅全锁防软锁兜底" : ""}`;
            const body = showBoth
              ? `<div class="bilingual-pair">
                   <div><div class="opt-card-title">${formatBBCode(o.title.zhs, ev, "zhs")}</div><div class="text-box">${formatBBCode(o.description.zhs, ev, "zhs")}</div></div>
                   <div><div class="opt-card-title">${formatBBCode(o.title.eng, ev, "eng")}</div><div class="text-box eng">${formatBBCode(o.description.eng, ev, "eng")}</div></div>
                 </div>`
              : `<div class="opt-card-head">
                   <span class="opt-card-title">${formatBBCode(o.title[singleLang], ev, singleLang)}</span>
                   <span class="opt-card-key">${escHtml(o.key)}${tagSuffix}</span>
                 </div>
                 <div class="text-box ${singleLang === "eng" ? "eng" : ""}">${formatBBCode(o.description[singleLang], ev, singleLang)}</div>`;
            return `<div class="opt-card ${o.isLocked ? "locked" : ""}">${showBoth ? `<div class="opt-card-head"><span class="opt-card-key">${escHtml(o.key)}${tagSuffix}</span></div>` : ""}${body}</div>`;
          })
          .join("")}</div>`
      : "";

    const lossText = page.loss && (page.loss.zhs || page.loss.eng);
    const lossBlock = lossText
      ? `<div class="loss-banner"><strong>死亡文案 (.loss)：</strong>${
          showBoth
            ? `${formatBBCode(page.loss.zhs, ev, "zhs")} / ${formatBBCode(page.loss.eng, ev, "eng")}`
            : formatBBCode(page.loss[singleLang], ev, singleLang)
        }</div>`
      : "";

    return `
      <div class="page-block">
        <div class="page-block-head">
          <span class="page-block-id">PAGE: ${escHtml(page.id)}</span>
          <span class="muted-note">${page.hasOptions ? `${page.options.length} 个选项` : "结果页"}</span>
        </div>
        ${descBlock}
        ${optsBlock}
        ${lossBlock}
      </div>`;
  }

  function renderTextDetails(ev) {
    const activePage = ev.pages.find((p) => p.id === state.activePageId) || ev.pages[0];
    const totalOpts = ev.pages.reduce((acc, p) => acc + p.options.length, 0);
    el.pageSummaryHint.textContent = `共 ${ev.pages.length} 页 · ${totalOpts} 个选项词条 · ${ev.extraKeys.length} 条附带提示`;
    el.toggleAllPagesBtn.textContent = state.showAllPages ? "仅看当前页" : "展开全部页";

    if (state.showAllPages) {
      el.currentPageDetail.classList.add("hidden");
      el.allPagesDetail.classList.remove("hidden");
      let html = ev.pages.map((p) => renderPageBlockHtml(ev, p)).join("");
      if (ev.loss.zhs || ev.loss.eng) {
        html += `<div class="loss-banner"><strong>全局死亡通告 (.loss)：</strong>${formatBBCode(ev.loss.zhs, ev, "zhs")} / ${formatBBCode(ev.loss.eng, ev, "eng")}</div>`;
      }
      if (ev.extraKeys.length) {
        html += `<div class="page-block"><div class="page-block-head"><span class="page-block-id">附加词条 / 选牌提示语</span></div>${ev.extraKeys
          .map((ek) => `<div style="margin-bottom:4px"><code class="opt-card-key">${escHtml(ek.key)}</code>：${formatBBCode(ek.zhs, ev, "zhs")} <span class="muted-note">/ ${formatBBCode(ek.eng, ev, "eng")}</span></div>`)
          .join("")}</div>`;
      }
      el.allPagesDetail.innerHTML = html;
    } else {
      el.currentPageDetail.classList.remove("hidden");
      el.allPagesDetail.classList.add("hidden");
      el.currentPageDetail.innerHTML = activePage ? renderPageBlockHtml(ev, activePage) : "";
    }
  }

  function renderDerivatives(ev) {
    if (!ev.derivatives || ev.derivatives.length === 0) {
      el.derivativesPanel.classList.add("hidden");
      return;
    }
    el.derivativesPanel.classList.remove("hidden");
    el.derivativesCount.textContent = `${ev.derivatives.length} 项`;
    const lang = state.lang === "eng" ? "eng" : "zhs";
    el.derivativesGrid.innerHTML = ev.derivatives
      .map(
        (d) => `
        <div class="deriv-card">
          ${d.icon ? `<img class="deriv-icon" src="${escHtml(d.icon)}" alt="${escHtml(d.title.zhs)}" loading="lazy" />` : `<div class="deriv-icon" style="display:flex;align-items:center;justify-content:center;color:var(--text-muted)">?</div>`}
          <div>
            <span class="deriv-kind ${escHtml(d.kind)}">${escHtml(DERIV_KIND_LABEL[d.kind] || d.kind)}</span>
            <div class="deriv-title">${escHtml(d.title[lang])}${state.lang === "both" ? ` / ${escHtml(d.title.eng)}` : ""}</div>
            <div class="deriv-desc">${formatBBCode(d.description[lang], d.vars ? { ...ev, vars: { zhs: { ...(ev.vars?.zhs || {}), ...(d.vars.zhs || {}) }, eng: { ...(ev.vars?.eng || {}), ...(d.vars.eng || {}) } } } : ev, lang)}</div>
            ${d.flavor[lang] ? `<div class="deriv-flavor">${escHtml(d.flavor[lang])}</div>` : ""}
          </div>
        </div>`
      )
      .join("");
  }

  function renderMetadata(ev) {
    el.sourcePathText.textContent = ev.sourcePath;
    const badges = [
      `<span class="meta-badge accent-gold">分组：${escHtml(ev.actGroupTitle.zhs)}</span>`,
      ...ev.actLabels.zhs.map((a) => `<span class="meta-badge">${escHtml(a)}</span>`),
      ev.isShared
        ? `<span class="meta-badge accent-blue">IsShared=true（多人共享投票）</span>`
        : `<span class="meta-badge">IsShared=false（各自独立选择）</span>`,
    ];
    if (ev.isCoopOnly) badges.push(`<span class="meta-badge accent-purple">仅多人联机出现</span>`);
    if (ev.isMinigame) badges.push(`<span class="meta-badge accent-gold">含互动小游戏</span>`);
    if (ev.layoutType !== "Default") badges.push(`<span class="meta-badge accent-red">LayoutType: ${escHtml(ev.layoutType)}</span>`);
    el.metaBadges.innerHTML = badges.join("");

    if (ev.summary) {
      el.metaSummary.classList.remove("hidden");
      el.metaSummary.textContent = ev.summary;
    } else {
      el.metaSummary.classList.add("hidden");
    }

    const kvItems = [
      ["内部 ID / 类名", `${ev.eventId} · ${ev.className}`],
      ["插画资源", ev.art.sourcePath ? `${ev.art.sourcePath} (${ev.art.origWidth}×${ev.art.origHeight})` : "无（战斗排版）"],
    ];
    if (ev.isAllowed) {
      kvItems.push(["出现条件 IsAllowed", ev.isAllowed]);
    }
    const constEntries = Object.entries(ev.constants || {});
    if (constEntries.length) {
      kvItems.push(["C# 数值常量", constEntries.map(([k, v]) => `${k}=${v}`).join(", ")]);
    }
    const varEntries = Object.entries(ev.vars?.zhs || {});
    if (varEntries.length) {
      kvItems.push(["解析动态变量", varEntries.map(([k, v]) => `{${k}}=${v}`).join(", ")]);
    }

    el.metaGrid.innerHTML = kvItems
      .map(
        ([k, v]) => `
        <div class="meta-kv">
          <div class="meta-kv-label">${escHtml(k)}</div>
          <div class="meta-kv-val">${escHtml(v)}</div>
        </div>`
      )
      .join("");
  }

  function renderFeedbackDock(ev) {
    const rv = getReview(ev.slug);
    el.dockIndex.textContent = `#${ev.index} / ${DATA.events.length} · ${ev.slug}`;
    el.dockTitle.textContent = ev.title.zhs;
    el.dockSub.textContent = `${ev.title.eng} · ${ev.actGroupTitle.zhs}`;

    for (const btn of el.verdictButtons.querySelectorAll(".verdict-btn")) {
      btn.classList.toggle("active", btn.dataset.verdict === rv.status && rv.status !== "");
    }
    for (const chip of el.issueTagGrid.querySelectorAll(".tag-chip")) {
      chip.classList.toggle("active", (rv.tags || []).includes(chip.dataset.tag));
    }
    if (document.activeElement !== el.feedbackNote) {
      el.feedbackNote.value = rv.note || "";
    }
    el.noteSavedStamp.textContent = rv.updatedAt ? `已保存 ${rv.updatedAt}` : "";
  }

  function updateNavBar(ev) {
    if (!ev) return;
    const list = getFilteredEvents();
    const posInFiltered = list.findIndex((e) => e.slug === ev.slug);
    if (posInFiltered >= 0) {
      el.navPosition.textContent = `${posInFiltered + 1} / ${list.length}（总 #${ev.index}）`;
      el.prevBtn.disabled = posInFiltered <= 0;
      el.dockPrevBtn.disabled = posInFiltered <= 0;
      el.nextBtn.disabled = posInFiltered >= list.length - 1;
      el.dockNextBtn.disabled = posInFiltered >= list.length - 1;
    } else {
      el.navPosition.textContent = `总 #${ev.index} / ${DATA.events.length}`;
      el.prevBtn.disabled = ev.index <= 1;
      el.dockPrevBtn.disabled = ev.index <= 1;
      el.nextBtn.disabled = ev.index >= DATA.events.length;
      el.dockNextBtn.disabled = ev.index >= DATA.events.length;
    }
  }

  function renderSingle() {
    const list = getFilteredEvents();
    let ev = eventsBySlug.get(state.selectedSlug);
    if (!ev && list.length) {
      ev = list[0];
      state.selectedSlug = ev.slug;
    }
    if (!ev) return;

    updateNavBar(ev);

    renderEventStage(ev);
    renderPageBar(ev);
    renderTextDetails(ev);
    renderDerivatives(ev);
    renderMetadata(ev);
    renderFeedbackDock(ev);
  }

  function selectEvent(slug, scrollSidebar = true) {
    const ev = eventsBySlug.get(slug);
    if (!ev) return;
    state.selectedSlug = slug;
    state.activePageId = ev.pages[0]?.id || "INITIAL";
    el.feedbackNote.value = getReview(slug).note || "";
    if (state.mode === "grid") {
      setMode("single");
    } else {
      renderSingle();
    }
    // Update active class in sidebar
    for (const row of el.eventList.querySelectorAll(".event-row")) {
      const isMe = row.dataset.slug === slug;
      row.classList.toggle("active", isMe);
      row.setAttribute("aria-selected", String(isMe));
      if (isMe && scrollSidebar) {
        row.scrollIntoView({ block: "nearest" });
      }
    }
    if (el.mainPane) el.mainPane.scrollTop = 0;
  }

  function stepEvent(delta) {
    const list = getFilteredEvents();
    const pool = list.length ? list : DATA.events;
    let idx = pool.findIndex((e) => e.slug === state.selectedSlug);
    if (idx < 0) idx = 0;
    const nextIdx = Math.max(0, Math.min(pool.length - 1, idx + delta));
    selectEvent(pool[nextIdx].slug, true);
  }

  function jumpToNextUnreviewed() {
    const list = getFilteredEvents();
    const pool = list.length ? list : DATA.events;
    const cur = pool.findIndex((e) => e.slug === state.selectedSlug);
    for (let offset = 1; offset <= pool.length; offset++) {
      const cand = pool[(cur + offset) % pool.length];
      if (!getReview(cand.slug).status) {
        selectEvent(cand.slug, true);
        return;
      }
    }
    showToast("当前筛选列表中的事件已全部审查完毕！");
  }

  function setMode(mode) {
    state.mode = mode;
    el.workbench.classList.toggle("grid-mode", mode === "grid");
    el.singleView.classList.toggle("hidden", mode !== "single");
    el.gridView.classList.toggle("hidden", mode !== "grid");
    for (const btn of document.querySelectorAll("[data-mode]")) {
      btn.classList.toggle("active", btn.dataset.mode === mode);
    }
    if (mode === "grid") renderGallery();
    else renderSingle();
  }

  function buildMarkdownReport() {
    let approved = 0, changes = 0, discuss = 0;
    const actionable = [];
    const approvedClean = [];
    for (const ev of DATA.events) {
      const rv = getReview(ev.slug);
      if (rv.status === "approved") approved++;
      else if (rv.status === "changes") changes++;
      else if (rv.status === "discuss") discuss++;

      const note = (rv.note || "").trim();
      const tags = rv.tags || [];
      if (rv.status === "changes" || rv.status === "discuss" || note || tags.length) {
        actionable.push({ ev, rv, note, tags });
      } else if (rv.status === "approved") {
        approvedClean.push(`#${ev.index} ${ev.title.zhs}`);
      }
    }
    const reviewed = approved + changes + discuss;
    const lines = [
      "# STS2_Things 全量事件审查修改意见",
      "",
      `- 生成时间：\`${new Date().toLocaleString("zh-CN", { hour12: false })}\``,
      `- 审查进度：**${reviewed} / ${DATA.events.length}**（✅ 通过 \`${approved}\` · 🔧 需修改 \`${changes}\` · 💬 待讨论 \`${discuss}\`）`,
      "",
    ];
    if (!actionable.length) {
      lines.push("> 暂无标记为「需修改 / 待讨论」或填写备注的事件。");
    } else {
      lines.push(`## 需处理与有备注事件（共 ${actionable.length} 项）`, "");
      for (const { ev, rv, note, tags } of actionable) {
        const st = (STATUS_META[rv.status] || STATUS_META[""]).label;
        lines.push(`### #${ev.index} ${ev.title.zhs}（${ev.title.eng} / \`${ev.className}\`）`);
        const meta = [`**状态**：${st}`, `**分组**：${ev.actGroupTitle.zhs}`];
        if (tags.length) meta.push(`**标签**：${tags.map((t) => `\`${t}\``).join("、")}`);
        lines.push(`- ${meta.join(" ｜ ")}`);
        if (note) {
          lines.push("- **修改意见**：");
          for (const nl of note.split(/\r?\n/)) {
            lines.push(nl.trim() ? `  > ${nl}` : "  >");
          }
        }
        lines.push("");
      }
    }
    if (approvedClean.length) {
      lines.push(`## 已通过且无备注事件（${approvedClean.length} 项）`, "", approvedClean.join("、"), "");
    }
    return lines.join("\n").trim() + "\n";
  }

  function openSummaryModal() {
    const md = buildMarkdownReport();
    el.summaryMarkdownView.value = md;
    const actionable = DATA.events
      .map((ev) => ({ ev, rv: getReview(ev.slug) }))
      .filter(({ rv }) => rv.status === "changes" || rv.status === "discuss" || (rv.note && rv.note.trim()) || (rv.tags && rv.tags.length));

    el.summaryModalSub.textContent = `共 ${actionable.length} 项需处理或有备注事件` + (state.serverAvailable ? ` · 已同步落盘至 ${state.feedbackMdPath}` : "");

    if (!actionable.length) {
      el.summaryCardsView.innerHTML = `<div style="padding:28px;text-align:center;color:var(--text-muted)">目前还没有标记「需修改 / 待讨论」或填写修改意见的事件。</div>`;
    } else {
      el.summaryCardsView.innerHTML = actionable
        .map(({ ev, rv }) => {
          const st = (STATUS_META[rv.status] || STATUS_META[""]).label;
          const tags = (rv.tags || []).map((t) => `<span class="meta-badge accent-gold">${escHtml(t)}</span>`).join(" ");
          return `
            <div class="sum-item" data-jump-slug="${escHtml(ev.slug)}">
              <div class="sum-item-head">
                <span class="sum-item-title">#${ev.index} ${escHtml(ev.title.zhs)} <span class="muted-note">(${escHtml(ev.className)})</span></span>
                <span>${escHtml(st)}</span>
              </div>
              ${tags ? `<div style="display:flex;gap:5px;flex-wrap:wrap;margin-bottom:4px">${tags}</div>` : ""}
              ${rv.note && rv.note.trim() ? `<div class="sum-item-note">${escHtml(rv.note.trim())}</div>` : ""}
            </div>`;
        })
        .join("");
    }
    el.summaryModal.classList.remove("hidden");
  }

  function closeSummaryModal() {
    el.summaryModal.classList.add("hidden");
  }

  function downloadText(filename, content, mime) {
    const blob = new Blob([content], { type: mime });
    const url = URL.createObjectURL(blob);
    const a = document.createElement("a");
    a.href = url;
    a.download = filename;
    a.click();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  }

  function bindEvents() {
    // Build issue tags
    el.issueTagGrid.innerHTML = ISSUE_TAGS.map(
      (t) => `<button type="button" class="tag-chip" data-tag="${escHtml(t)}">${escHtml(t)}</button>`
    ).join("");

    // Topbar modes & lang
    document.querySelectorAll("[data-mode]").forEach((btn) =>
      btn.addEventListener("click", () => setMode(btn.dataset.mode))
    );
    document.querySelectorAll("[data-lang]").forEach((btn) =>
      btn.addEventListener("click", () => {
        state.lang = btn.dataset.lang;
        document.querySelectorAll("[data-lang]").forEach((b) => b.classList.toggle("active", b === btn));
        renderSingle();
      })
    );
    document.querySelectorAll("[data-artmode]").forEach((btn) =>
      btn.addEventListener("click", () => {
        state.artMode = btn.dataset.artmode;
        document.querySelectorAll("[data-artmode]").forEach((b) => b.classList.toggle("active", b === btn));
        const ev = eventsBySlug.get(state.selectedSlug);
        if (ev) renderEventStage(ev);
      })
    );

    // Filters
    el.searchInput.addEventListener("input", () => {
      state.search = el.searchInput.value;
      renderSidebar();
      if (state.mode === "grid") renderGallery();
      else updateNavBar(eventsBySlug.get(state.selectedSlug));
    });
    el.actFilter.addEventListener("change", () => {
      state.actFilter = el.actFilter.value;
      renderSidebar();
      if (state.mode === "grid") renderGallery();
      else renderSingle();
    });
    el.statusFilterPills.addEventListener("click", (e) => {
      const btn = e.target.closest(".pill");
      if (!btn) return;
      state.statusFilter = btn.dataset.status;
      el.statusFilterPills.querySelectorAll(".pill").forEach((p) => p.classList.toggle("active", p === btn));
      renderSidebar();
      if (state.mode === "grid") renderGallery();
      else renderSingle();
    });
    for (const [key, box] of [
      ["flagMinigame", el.flagMinigame],
      ["flagCoop", el.flagCoop],
      ["flagShared", el.flagShared],
      ["flagDeriv", el.flagDeriv],
    ]) {
      box.addEventListener("change", () => {
        state[key] = box.checked;
        renderSidebar();
        if (state.mode === "grid") renderGallery();
        else renderSingle();
      });
    }
    el.resetFiltersBtn.addEventListener("click", () => {
      state.search = "";
      state.actFilter = "all";
      state.statusFilter = "all";
      state.flagMinigame = false;
      state.flagCoop = false;
      state.flagShared = false;
      state.flagDeriv = false;
      el.searchInput.value = "";
      el.actFilter.value = "all";
      el.flagMinigame.checked = false;
      el.flagCoop.checked = false;
      el.flagShared.checked = false;
      el.flagDeriv.checked = false;
      el.statusFilterPills.querySelectorAll(".pill").forEach((p) => p.classList.toggle("active", p.dataset.status === "all"));
      renderSidebar();
      if (state.mode === "grid") renderGallery();
      else renderSingle();
    });

    // Sidebar click
    el.eventList.addEventListener("click", (e) => {
      const row = e.target.closest(".event-row");
      if (row) selectEvent(row.dataset.slug, false);
    });
    el.galleryGrid.addEventListener("click", (e) => {
      const card = e.target.closest(".gal-card");
      if (card) selectEvent(card.dataset.slug, true);
    });

    // Stage navigation & option jump
    el.prevBtn.addEventListener("click", () => stepEvent(-1));
    el.nextBtn.addEventListener("click", () => stepEvent(1));
    el.dockPrevBtn.addEventListener("click", () => stepEvent(-1));
    el.dockNextBtn.addEventListener("click", () => stepEvent(1));
    el.nextUnreviewedBtn.addEventListener("click", jumpToNextUnreviewed);
    el.saveAndNextBtn.addEventListener("click", () => {
      const rv = getReview(state.selectedSlug);
      if (!rv.status && rv.note && rv.note.trim()) {
        setReview(state.selectedSlug, { status: "changes" });
      }
      jumpToNextUnreviewed();
    });

    el.showRawPlaceholders.addEventListener("change", () => {
      state.showRawPlaceholders = el.showRawPlaceholders.checked;
      renderSingle();
    });
    el.showLockedOptions.addEventListener("change", () => {
      state.showLockedOptions = el.showLockedOptions.checked;
      renderSingle();
    });
    el.showFallbackOptions.addEventListener("change", () => {
      state.showFallbackOptions = el.showFallbackOptions.checked;
      renderSingle();
    });
    el.toggleAllPagesBtn.addEventListener("click", () => {
      state.showAllPages = !state.showAllPages;
      const ev = eventsBySlug.get(state.selectedSlug);
      if (ev) renderTextDetails(ev);
    });

    el.pageBar.addEventListener("click", (e) => {
      const tab = e.target.closest(".page-tab");
      if (!tab) return;
      state.activePageId = tab.dataset.page;
      const ev = eventsBySlug.get(state.selectedSlug);
      if (ev) {
        renderEventStage(ev);
        renderPageBar(ev);
        renderTextDetails(ev);
      }
    });
    el.eventStage.addEventListener("click", (e) => {
      const btn = e.target.closest("[data-jump-page]");
      if (!btn || !btn.dataset.jumpPage) return;
      state.activePageId = btn.dataset.jumpPage;
      const ev = eventsBySlug.get(state.selectedSlug);
      if (ev) {
        renderEventStage(ev);
        renderPageBar(ev);
        renderTextDetails(ev);
      }
    });

    // Feedback dock controls
    el.verdictButtons.addEventListener("click", (e) => {
      const btn = e.target.closest(".verdict-btn");
      if (!btn) return;
      setReview(state.selectedSlug, { status: btn.dataset.verdict });
      const ev = eventsBySlug.get(state.selectedSlug);
      if (ev) renderFeedbackDock(ev);
    });
    el.issueTagGrid.addEventListener("click", (e) => {
      const chip = e.target.closest(".tag-chip");
      if (!chip) return;
      const tag = chip.dataset.tag;
      const rv = getReview(state.selectedSlug);
      const nextTags = rv.tags.includes(tag) ? rv.tags.filter((t) => t !== tag) : [...rv.tags, tag];
      setReview(state.selectedSlug, { tags: nextTags });
      const ev = eventsBySlug.get(state.selectedSlug);
      if (ev) renderFeedbackDock(ev);
    });
    el.feedbackNote.addEventListener("input", () => {
      setReview(state.selectedSlug, { note: el.feedbackNote.value });
    });

    // Summary modal
    el.openSummaryBtn.addEventListener("click", openSummaryModal);
    el.summaryModal.addEventListener("click", (e) => {
      if (e.target.dataset.closeModal) closeSummaryModal();
      const item = e.target.closest("[data-jump-slug]");
      if (item) {
        closeSummaryModal();
        selectEvent(item.dataset.jumpSlug, true);
      }
    });
    document.querySelectorAll("[data-sumtab]").forEach((btn) =>
      btn.addEventListener("click", () => {
        document.querySelectorAll("[data-sumtab]").forEach((b) => b.classList.toggle("active", b === btn));
        const isMd = btn.dataset.sumtab === "markdown";
        el.summaryCardsView.classList.toggle("hidden", isMd);
        el.summaryMarkdownView.classList.toggle("hidden", !isMd);
      })
    );
    el.copyMdBtn.addEventListener("click", async () => {
      const md = buildMarkdownReport();
      try {
        await navigator.clipboard.writeText(md);
        showToast("已复制全部修改意见（Markdown）到剪贴板");
      } catch {
        el.summaryMarkdownView.classList.remove("hidden");
        el.summaryCardsView.classList.add("hidden");
        el.summaryMarkdownView.select();
        document.execCommand("copy");
        showToast("已复制 Markdown 文本");
      }
    });
    el.downloadMdBtn.addEventListener("click", () => {
      downloadText("sts2-things-event-feedback.md", buildMarkdownReport(), "text/markdown;charset=utf-8");
    });
    el.exportJsonBtn.addEventListener("click", () => {
      downloadText(
        "sts2-things-event-feedback.json",
        JSON.stringify({ version: 1, updatedAt: new Date().toISOString(), reviews: state.reviews }, null, 2) + "\n",
        "application/json;charset=utf-8"
      );
    });
    el.importJsonInput.addEventListener("change", async () => {
      const file = el.importJsonInput.files?.[0];
      if (!file) return;
      try {
        const parsed = JSON.parse(await file.text());
        if (!parsed || typeof parsed.reviews !== "object") throw new Error("格式不正确");
        state.reviews = { ...state.reviews, ...parsed.reviews };
        schedulePersist();
        renderSidebar();
        renderSingle();
        openSummaryModal();
        showToast("已导入修改意见 JSON");
      } catch (err) {
        showToast(`导入失败：${err.message}`);
      } finally {
        el.importJsonInput.value = "";
      }
    });
    el.clearAllFeedbackBtn.addEventListener("click", () => {
      if (!window.confirm("确定清空所有事件的审查状态和修改意见吗？（不可撤销，建议先导出 JSON 备份）")) return;
      state.reviews = {};
      schedulePersist();
      renderSidebar();
      renderSingle();
      openSummaryModal();
      showToast("已清空全部修改意见");
    });

    // Keyboard shortcuts
    document.addEventListener("keydown", (e) => {
      if (e.key === "Escape" && !el.summaryModal.classList.contains("hidden")) {
        closeSummaryModal();
        return;
      }
      if ((e.ctrlKey || e.metaKey) && e.key === "Enter" && el.summaryModal.classList.contains("hidden")) {
        e.preventDefault();
        el.saveAndNextBtn.click();
        return;
      }
      const inInput = ["INPUT", "TEXTAREA", "SELECT"].includes(document.activeElement?.tagName);
      if (inInput) return;

      if (e.key === "/") {
        e.preventDefault();
        el.searchInput.focus();
      } else if (e.key === "ArrowLeft" || e.key === "a" || e.key === "A") {
        stepEvent(-1);
      } else if (e.key === "ArrowRight" || e.key === "d" || e.key === "D") {
        stepEvent(1);
      } else if (e.key === "n" || e.key === "N") {
        jumpToNextUnreviewed();
      } else if (e.key === "e" || e.key === "E") {
        e.preventDefault();
        el.feedbackNote.focus();
      } else if (e.key === "1") {
        setReview(state.selectedSlug, { status: "approved" });
        renderFeedbackDock(eventsBySlug.get(state.selectedSlug));
      } else if (e.key === "2") {
        setReview(state.selectedSlug, { status: "changes" });
        renderFeedbackDock(eventsBySlug.get(state.selectedSlug));
      } else if (e.key === "3") {
        setReview(state.selectedSlug, { status: "discuss" });
        renderFeedbackDock(eventsBySlug.get(state.selectedSlug));
      } else if (e.key === "0") {
        setReview(state.selectedSlug, { status: "" });
        renderFeedbackDock(eventsBySlug.get(state.selectedSlug));
      }
    });
  }

  async function boot() {
    el.generatedMeta.textContent = `共 ${DATA.totalEvents} 个事件 · 构建于 ${DATA.generatedAt}`;
    populateActFilter();
    bindEvents();
    await initPersistence();
    updateProgress();
    renderSidebar();
    renderSingle();
  }

  boot();
})();
