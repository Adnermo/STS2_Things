// Vector SVG renderer replicating IntentGraph2's NIntentGraphCanvas._Draw() geometry.
// Loaded via classic <script src="renderer.js"> for 100% file:// compatibility.
(function (global) {
  "use strict";

  const SVG_NS = "http://www.w3.org/2000/svg";
  const GRID = 80;
  const ARROW_END = 15;

  function el(tag, attrs, parent) {
    const node = document.createElementNS(SVG_NS, tag);
    if (attrs) {
      for (const k in attrs) {
        if (attrs[k] !== undefined && attrs[k] !== null) {
          node.setAttribute(k, String(attrs[k]));
        }
      }
    }
    if (parent) parent.appendChild(node);
    return node;
  }

  function resolveIconUrl(data, resPath) {
    if (!resPath) return "";
    return (data.icons && data.icons[resPath]) || "";
  }

  /**
   * Decodes IntentGraph2 Arrow.Path ([dirFlag, startX, startY, coord1, coord2, ...])
   * into exact pixel vertices and final direction (0=Up, 1=Right, 2=Down, 3=Left).
   */
  function decodeArrow(path) {
    if (!path || path.length <= 3) return null;
    let horiz = path[0] === 0;
    let cx = path[1];
    let cy = path[2];
    const pts = [{ x: cx * GRID, y: cy * GRID }];
    let lastDir = -1;

    for (let i = 3; i < path.length; i++) {
      const nx = horiz ? path[i] : cx;
      const ny = horiz ? cy : path[i];
      if (horiz) {
        lastDir = nx > cx ? 1 : 3;
      } else {
        lastDir = ny > cy ? 2 : 0;
      }
      pts.push({ x: nx * GRID, y: ny * GRID });
      horiz = !horiz;
      cx = nx;
      cy = ny;
    }

    if (pts.length < 2 || lastDir < 0) return null;

    // Tip is at exact last vertex; shaft stops 12px short so arrowhead overlaps cleanly.
    const tip = { x: pts[pts.length - 1].x, y: pts[pts.length - 1].y };
    const shaftPts = pts.map((p) => ({ x: p.x, y: p.y }));
    const last = shaftPts[shaftPts.length - 1];
    const prev = shaftPts[shaftPts.length - 2];
    const shrink = ARROW_END - 2;
    if (lastDir === 1) last.x = Math.max(prev.x, last.x - shrink);
    else if (lastDir === 3) last.x = Math.min(prev.x, last.x + shrink);
    else if (lastDir === 2) last.y = Math.max(prev.y, last.y - shrink);
    else if (lastDir === 0) last.y = Math.min(prev.y, last.y + shrink);

    return { shaftPts, tip, dir: lastDir };
  }

  function arrowHeadPoints(tip, dir) {
    // Matches ArrowU/D/L/R dimensions (20px wide, 15px long) from NIntentGraphCanvas.
    const x = tip.x;
    const y = tip.y;
    const hw = 10;
    const len = ARROW_END;
    if (dir === 1) return `${x},${y} ${x - len},${y - hw} ${x - len},${y + hw}`; // Right
    if (dir === 3) return `${x},${y} ${x + len},${y - hw} ${x + len},${y + hw}`; // Left
    if (dir === 2) return `${x},${y} ${x - hw},${y - len} ${x + hw},${y - len}`; // Down
    return `${x},${y} ${x - hw},${y + len} ${x + hw},${y + len}`; // Up (0)
  }

  function renderIcon(parent, data, icon, opts) {
    const g = el("g", { class: "ig-icon-group" }, parent);
    const cellX = icon.x * GRID;
    const cellY = icon.y * GRID;

    const isDetailed = icon.detailType && icon.detailType !== "None" && icon.imgRes;
    const detailUrl = isDetailed ? resolveIconUrl(data, icon.imgRes) : "";
    const baseUrl = resolveIconUrl(data, icon.baseRes);

    if (opts.interactive) {
      el("rect", {
        class: "ig-icon-hover-ring",
        x: cellX + 2,
        y: cellY + 2,
        width: GRID - 4,
        height: GRID - 4,
      }, g);
    }

    if (isDetailed && detailUrl) {
      const size = 44.2;
      const off = (GRID - size) / 2;
      const dx = cellX + off;
      const dy = cellY + off;

      if (icon.detailType === "Card") {
        // Center-crop cover matching NIntentGraphCanvas.DrawTextureCover
        const clipId = `clip_card_${opts.uid}_${opts.clipCounter++}`;
        const cp = el("clipPath", { id: clipId }, opts.defs);
        el("rect", { x: dx, y: dy, width: size, height: size, rx: 4, ry: 4 }, cp);

        el("rect", {
          x: dx - 1,
          y: dy - 1,
          width: size + 2,
          height: size + 2,
          rx: 5,
          ry: 5,
          fill: "#141a26",
          stroke: "#6f86ab",
          "stroke-width": 1.2,
        }, g);

        el("image", {
          href: detailUrl,
          x: dx,
          y: dy,
          width: size,
          height: size,
          preserveAspectRatio: "xMidYMid slice",
          "clip-path": `url(#${clipId})`,
        }, g);
      } else {
        el("image", {
          href: detailUrl,
          x: dx,
          y: dy,
          width: size,
          height: size,
          preserveAspectRatio: "xMidYMid meet",
        }, g);
      }

      // Original intent badge bottom-right (36x36 at +36,+36)
      if (baseUrl) {
        el("image", {
          href: baseUrl,
          x: cellX + GRID - 36 - 8,
          y: cellY + GRID - 36 - 8,
          width: 36,
          height: 36,
          preserveAspectRatio: "xMidYMid meet",
        }, g);
      }
    } else if (baseUrl) {
      const iy = icon.intentId === 0 ? cellY + 4 : cellY;
      el("image", {
        href: baseUrl,
        x: cellX + 4,
        y: iy,
        width: 72,
        height: 72,
        preserveAspectRatio: "xMidYMid meet",
      }, g);
    }

    if (icon.text) {
      const txt = el("text", {
        class: "ig-value-text",
        x: cellX + 12,
        y: cellY + 71,
      }, g);
      txt.textContent = icon.text;
    }

    if (opts.interactive) {
      const hit = el("rect", {
        class: "ig-icon-hit",
        x: cellX + 2,
        y: cellY + 2,
        width: GRID - 4,
        height: GRID - 4,
      }, g);
      hit.__igIcon = icon;
      hit.__igMove = opts.currentMove || null;
      hit.setAttribute("data-hit", "icon");
    }
  }

  /**
   * Renders a Graph object from IG2_WEB_DATA.graphs into a standalone <svg>.
   * options: { interactive: bool, showGrid: bool, showAudit: bool, mini: bool }
   */
  function renderGraphSvg(data, graph, options) {
    const opts = Object.assign(
      { interactive: true, showGrid: false, showAudit: true, mini: false },
      options || {}
    );
    opts.uid = Math.random().toString(36).slice(2, 8);
    opts.clipCounter = 0;

    // Calculate visual bounds including labels that may extend slightly outside [0..w, 0..h]
    const baseW = Math.max(1, graph.w || 1) * GRID;
    const baseH = Math.max(1, graph.h || 1) * GRID;

    let minX = 0;
    let minY = 0;
    let maxX = baseW;
    let maxY = baseH;

    for (const lbl of graph.labels || []) {
      const lx = lbl.x * GRID;
      const ly = lbl.y * GRID;
      const fs = lbl.fs || 18;
      const lines = (lbl.text || "").split("\n");
      const w = lbl.estW || (Math.max(...lines.map((l) => l.length)) * fs * 0.65);
      const x0 = lbl.align === "right" ? lx - w : lbl.align === "left" ? lx : lx - w / 2;
      const x1 = x0 + w;
      const y0 = ly - fs;
      const y1 = ly + (lines.length - 1) * (fs + 2) + fs * 0.4;
      if (x0 < minX) minX = x0;
      if (x1 > maxX) maxX = x1;
      if (y0 < minY) minY = y0;
      if (y1 > maxY) maxY = y1;
    }

    const padL = opts.showGrid ? 34 : 14;
    const padT = opts.showGrid ? 28 : 14;
    const padR = 18;
    const padB = 18;

    const vbX = Math.floor(Math.min(0, minX) - padL);
    const vbY = Math.floor(Math.min(0, minY) - padT);
    const vbW = Math.ceil(Math.max(baseW, maxX) - Math.min(0, minX) + padL + padR);
    const vbH = Math.ceil(Math.max(baseH, maxY) - Math.min(0, minY) + padT + padB);

    const svg = el("svg", {
      class: "ig-svg",
      viewBox: `${vbX} ${vbY} ${vbW} ${vbH}`,
      width: opts.mini ? undefined : vbW,
      height: opts.mini ? undefined : vbH,
      xmlns: SVG_NS,
    });
    svg.__igViewBox = { x: vbX, y: vbY, w: vbW, h: vbH, baseW, baseH };

    const defs = el("defs", null, svg);
    opts.defs = defs;

    // 1. Optional 80px Coordinate Grid & Rulers
    if (opts.showGrid) {
      const gridLayer = el("g", { class: "ig-grid-layer" }, svg);
      const gxEnd = Math.ceil(Math.max(baseW, maxX) / GRID);
      const gyEnd = Math.ceil(Math.max(baseH, maxY) / GRID);
      const gxStart = Math.floor(Math.min(0, minX) / GRID);
      const gyStart = Math.floor(Math.min(0, minY) / GRID);

      // Graph declared canvas box [0..w, 0..h]
      el("rect", {
        x: 0,
        y: 0,
        width: baseW,
        height: baseH,
        fill: "rgba(103, 184, 255, 0.03)",
        stroke: "rgba(103, 184, 255, 0.35)",
        "stroke-width": 1.2,
        "stroke-dasharray": "6 4",
      }, gridLayer);

      // Half-unit minor lines
      for (let gx = gxStart; gx <= gxEnd; gx++) {
        const xHalf = (gx + 0.5) * GRID;
        if (gx < gxEnd) {
          el("line", {
            x1: xHalf, y1: gyStart * GRID, x2: xHalf, y2: gyEnd * GRID,
            stroke: "rgba(103, 184, 255, 0.08)", "stroke-width": 1, "stroke-dasharray": "2 4",
          }, gridLayer);
        }
        const x = gx * GRID;
        el("line", {
          x1: x, y1: gyStart * GRID, x2: x, y2: gyEnd * GRID,
          stroke: gx === 0 ? "rgba(240, 194, 75, 0.4)" : "rgba(103, 184, 255, 0.18)",
          "stroke-width": gx === 0 ? 1.5 : 1,
        }, gridLayer);
        const tick = el("text", {
          x: x,
          y: gyStart * GRID - 8,
          "text-anchor": "middle",
          fill: "#7fa4d4",
          "font-family": "Consolas, monospace",
          "font-size": 11,
        }, gridLayer);
        tick.textContent = String(gx);
      }

      for (let gy = gyStart; gy <= gyEnd; gy++) {
        const yHalf = (gy + 0.5) * GRID;
        if (gy < gyEnd) {
          el("line", {
            x1: gxStart * GRID, y1: yHalf, x2: gxEnd * GRID, y2: yHalf,
            stroke: "rgba(103, 184, 255, 0.08)", "stroke-width": 1, "stroke-dasharray": "2 4",
          }, gridLayer);
        }
        const y = gy * GRID;
        el("line", {
          x1: gxStart * GRID, y1: y, x2: gxEnd * GRID, y2: y,
          stroke: gy === 0 ? "rgba(240, 194, 75, 0.4)" : "rgba(103, 184, 255, 0.18)",
          "stroke-width": gy === 0 ? 1.5 : 1,
        }, gridLayer);
        const tick = el("text", {
          x: gxStart * GRID - 10,
          y: y + 4,
          "text-anchor": "end",
          fill: "#7fa4d4",
          "font-family": "Consolas, monospace",
          "font-size": 11,
        }, gridLayer);
        tick.textContent = String(gy);
      }
    }

    // 2. IconGroups (matching groupborder_0f0e7e.png icy-blue beveled frame)
    const groupsLayer = el("g", { class: "ig-groups-layer" }, svg);
    for (const grp of graph.groups || []) {
      const gx = grp.x * GRID;
      const gy = grp.y * GRID;
      const gw = grp.w * GRID;
      const gh = grp.h * GRID;
      el("rect", {
        x: gx,
        y: gy,
        width: gw,
        height: gh,
        rx: 3,
        ry: 3,
        fill: "rgba(116, 184, 255, 0.045)",
        stroke: "#3c7c92",
        "stroke-width": 4,
      }, groupsLayer);
      el("rect", {
        x: gx + 0.5,
        y: gy + 0.5,
        width: Math.max(0, gw - 1),
        height: Math.max(0, gh - 1),
        rx: 2.5,
        ry: 2.5,
        fill: "none",
        stroke: "#98ccff",
        "stroke-width": 2,
      }, groupsLayer);
    }

    // 3. Loose Icons
    const looseLayer = el("g", { class: "ig-loose-icons-layer" }, svg);
    for (const ic of graph.icons || []) {
      opts.currentMove = null;
      renderIcon(looseLayer, data, ic, opts);
    }

    // 4. Moves & Move Icons
    const movesLayer = el("g", { class: "ig-moves-layer" }, svg);
    for (const mv of graph.moves || []) {
      const mg = el("g", { class: "ig-move" }, movesLayer);
      const icons = mv.icons || [];
      if (icons.length > 0 && opts.interactive) {
        const mw = (icons.length + (icons.length - 1) * -0.33) * GRID;
        el("rect", {
          class: "ig-move-hit",
          x: mv.x * GRID + 2,
          y: mv.y * GRID + 2,
          width: mw - 4,
          height: GRID - 4,
        }, mg);
      }
      opts.currentMove = mv;
      for (const ic of icons) {
        renderIcon(mg, data, ic, opts);
      }
      if (opts.showGrid && icons.length > 0) {
        const mw = (icons.length + (icons.length - 1) * -0.33) * GRID;
        el("rect", {
          x: mv.x * GRID + 6,
          y: mv.y * GRID + 16,
          width: Math.max(10, mw - 12),
          height: GRID - 20,
          fill: "none",
          stroke: "rgba(52, 211, 153, 0.65)",
          "stroke-width": 1.2,
          "stroke-dasharray": "4 2",
          "pointer-events": "none",
        }, mg);
        const tagText = `${mv.id} (${mv.x},${mv.y})`;
        const tagW = Math.max(48, tagText.length * 5.6 + 8);
        el("rect", {
          x: mv.x * GRID + 4,
          y: mv.y * GRID + 78,
          width: tagW,
          height: 13,
          rx: 3,
          fill: "rgba(9, 14, 24, 0.88)",
          stroke: "rgba(52, 211, 153, 0.45)",
          "stroke-width": 0.8,
          "pointer-events": "none",
        }, mg);
        const idTag = el("text", {
          x: mv.x * GRID + 8,
          y: mv.y * GRID + 87.5,
          fill: "#6ee7b7",
          "font-family": "Consolas, monospace",
          "font-size": 9,
          "pointer-events": "none",
        }, mg);
        idTag.textContent = tagText;
      }
    }

    // 5. Arrows (crisp golden-yellow beveled arrows matching arrow_14fb9c.png)
    const arrowsLayer = el("g", { class: "ig-arrows-layer" }, svg);
    for (const arr of graph.arrows || []) {
      const dec = decodeArrow(arr.path);
      if (!dec) continue;
      const ptsAttr = dec.shaftPts.map((p) => `${p.x.toFixed(1)},${p.y.toFixed(1)}`).join(" ");
      const headPts = arrowHeadPoints(dec.tip, dec.dir);

      // Shadow/bevel outer border
      el("polyline", {
        points: ptsAttr,
        fill: "none",
        stroke: "#8c7400",
        "stroke-width": 10,
        "stroke-linejoin": "miter",
        "stroke-linecap": "butt",
      }, arrowsLayer);
      // Main bright gold fill
      el("polyline", {
        points: ptsAttr,
        fill: "none",
        stroke: "#ffe000",
        "stroke-width": 7,
        "stroke-linejoin": "miter",
        "stroke-linecap": "butt",
      }, arrowsLayer);
      // Inner top specular sheen
      el("polyline", {
        points: ptsAttr,
        fill: "none",
        stroke: "#fff58c",
        "stroke-width": 2,
        "stroke-linejoin": "miter",
        "stroke-linecap": "butt",
        opacity: 0.75,
      }, arrowsLayer);
      // Arrowhead
      el("polygon", {
        points: headPts,
        fill: "#ffe000",
        stroke: "#8c7400",
        "stroke-width": 1.6,
        "stroke-linejoin": "miter",
      }, arrowsLayer);
    }

    // 6. Labels
    const labelsLayer = el("g", { class: "ig-labels-layer" }, svg);
    for (const lbl of graph.labels || []) {
      if (!lbl.text) continue;
      const lx = lbl.x * GRID;
      const ly = lbl.y * GRID;
      const fs = lbl.fs || 18;
      const anchor = lbl.align === "right" ? "end" : lbl.align === "left" ? "start" : "middle";
      const lines = lbl.text.split("\n");

      const lg = el("g", { class: "ig-label-group" }, labelsLayer);
      lines.forEach((line, idx) => {
        const t = el("text", {
          class: "ig-label-text",
          x: lx,
          y: ly + idx * (fs + 2),
          "font-size": fs,
          "text-anchor": anchor,
        }, lg);
        t.textContent = line;
        if (opts.interactive) {
          t.__igLabel = lbl;
          t.setAttribute("data-hit", "label");
        }
      });

      if (opts.showGrid) {
        const w = lbl.estW || (Math.max(...lines.map((l) => l.length)) * fs * 0.65);
        const x0 = lbl.align === "right" ? lx - w : lbl.align === "left" ? lx : lx - w / 2;
        const y0 = ly - fs * 0.85;
        const h = (lines.length - 1) * (fs + 2) + fs * 1.1;
        el("rect", {
          x: x0,
          y: y0,
          width: w,
          height: h,
          fill: "none",
          stroke: "rgba(183, 148, 244, 0.55)",
          "stroke-width": 1,
          "stroke-dasharray": "3 2",
          "pointer-events": "none",
        }, lg);
        el("circle", {
          cx: lx,
          cy: ly,
          r: 2.5,
          fill: "#d8b4fe",
          "pointer-events": "none",
        }, lg);
      }
    }

    // 7. Auto-Audit Issue Highlights
    if (opts.showAudit && graph.audit && graph.audit.length > 0 && !opts.mini) {
      const auditLayer = el("g", { class: "ig-audit-layer", "pointer-events": "none" }, svg);
      for (const item of graph.audit) {
        if (!item.box || item.box.length !== 4) continue;
        const [x0, y0, x1, y1] = item.box;
        const isErr = item.severity === "error";
        el("rect", {
          class: isErr ? "ig-audit-box-error" : "ig-audit-box-warn",
          x: x0 - 3,
          y: y0 - 3,
          width: Math.max(12, x1 - x0 + 6),
          height: Math.max(12, y1 - y0 + 6),
          rx: 4,
        }, auditLayer);
        const tag = el("text", {
          x: x0 - 2,
          y: y0 - 6,
          fill: isErr ? "#fca5a5" : "#fde68a",
          "font-family": "Consolas, monospace",
          "font-size": 10,
          "font-weight": 700,
        }, auditLayer);
        tag.textContent = item.code;
      }
    }

    return svg;
  }

  /** Converts STS2 BBCode tags ([gold]...[/gold] etc.) into safe HTML spans. */
  function formatSts2Text(raw) {
    if (!raw) return "";
    const esc = String(raw)
      .replace(/&/g, "&amp;")
      .replace(/</g, "&lt;")
      .replace(/>/g, "&gt;");
    return esc
      .replace(/\[gold\]([\s\S]*?)\[\/gold\]/gi, '<span class="bb-gold">$1</span>')
      .replace(/\[blue\]([\s\S]*?)\[\/blue\]/gi, '<span class="bb-blue">$1</span>')
      .replace(/\[red\]([\s\S]*?)\[\/red\]/gi, '<span class="bb-red">$1</span>')
      .replace(/\[green\]([\s\S]*?)\[\/green\]/gi, '<span class="bb-green">$1</span>')
      .replace(/\[orange\]([\s\S]*?)\[\/orange\]/gi, '<span class="bb-orange">$1</span>')
      .replace(/\[purple\]([\s\S]*?)\[\/purple\]/gi, '<span class="bb-purple">$1</span>')
      .replace(/\[b\]([\s\S]*?)\[\/b\]/gi, "<strong>$1</strong>")
      .replace(/\[\/?(?:sine|jitter|aqua|center|left|right|font_size=[^\]]+|color=[^\]]+)\]/gi, "");
  }

  /** Lightweight syntax highlighter for JSON strings. */
  function highlightJson(obj) {
    const json = JSON.stringify(obj, null, 2);
    const esc = json
      .replace(/&/g, "&amp;")
      .replace(/</g, "&lt;")
      .replace(/>/g, "&gt;");
    return esc.replace(
      /("(\\u[a-zA-Z0-9]{4}|\\[^u]|[^\\"])*"(\s*:)?|\b(true|false|null)\b|-?\d+(?:\.\d*)?(?:[eE][+\-]?\d+)?)/g,
      function (match) {
        let cls = "j-num";
        if (/^"/.test(match)) {
          cls = /:$/.test(match) ? "j-key" : "j-str";
        } else if (/true|false|null/.test(match)) {
          cls = "j-bool";
        }
        return `<span class="${cls}">${match}</span>`;
      }
    );
  }

  global.IG2Renderer = {
    GRID,
    renderGraphSvg,
    formatSts2Text,
    highlightJson,
    resolveIconUrl,
  };
})(window);
