#!/usr/bin/env python3
"""Zero-dependency local HTTP server for STS2_Things Event Review UI.

Serves build/event-review/ on 127.0.0.1 and exposes:
  GET  /api/feedback -> returns saved feedback JSON (build/event-review/feedback.json)
  POST /api/feedback -> saves feedback.json and generates human/AI-ready feedback.md
"""

from __future__ import annotations

import argparse
import json
import sys
from datetime import datetime
from functools import partial
from http import HTTPStatus
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from typing import Any

REPO_ROOT = Path(__file__).resolve().parents[2]
SITE_DIR = REPO_ROOT / "build" / "event-review"
FEEDBACK_JSON = SITE_DIR / "feedback.json"
FEEDBACK_MD = SITE_DIR / "feedback.md"
EVENTS_JSON = SITE_DIR / "events-data.json"

STATUS_LABEL = {
    "approved": "✅ 通过",
    "changes": "🔧 需修改",
    "discuss": "💬 待讨论",
    "": "⬜ 未审",
}


def render_feedback_markdown(feedback: dict[str, Any]) -> str:
    events_meta: dict[str, dict[str, Any]] = {}
    events_order: list[str] = []
    if EVENTS_JSON.is_file():
        data = json.loads(EVENTS_JSON.read_text(encoding="utf-8"))
        for ev in data.get("events", []):
            events_meta[ev["slug"]] = ev
            events_order.append(ev["slug"])

    reviews: dict[str, dict[str, Any]] = feedback.get("reviews", {})
    counts = {"approved": 0, "changes": 0, "discuss": 0}
    for rv in reviews.values():
        st = rv.get("status", "")
        if st in counts:
            counts[st] += 1

    total = len(events_order) or len(reviews)
    reviewed = sum(counts.values())
    lines = [
        "# STS2_Things 全量事件审查修改意见",
        "",
        f"- 更新时间：`{datetime.now().strftime('%Y-%m-%d %H:%M:%S')}`",
        f"- 审查进度：**{reviewed} / {total}**（✅ 通过 `{counts['approved']}` · 🔧 需修改 `{counts['changes']}` · 💬 待讨论 `{counts['discuss']}`）",
        "",
    ]

    ordered_slugs = list(events_order) + [s for s in reviews if s not in events_meta]

    # Section 1: Items needing changes or having notes
    actionable: list[tuple[str, dict[str, Any]]] = []
    for slug in ordered_slugs:
        rv = reviews.get(slug)
        if not rv:
            continue
        st = rv.get("status", "")
        note = (rv.get("note") or "").strip()
        tags = rv.get("tags") or []
        if st in ("changes", "discuss") or note or tags:
            actionable.append((slug, rv))

    if not actionable:
        lines.append("> 暂无标记为「需修改 / 待讨论」或填写备注的事件。")
    else:
        lines.append(f"## 需处理与有备注事件（共 {len(actionable)} 项）")
        lines.append("")
        for slug, rv in actionable:
            ev = events_meta.get(slug, {})
            idx = ev.get("index", "?")
            tz = ev.get("title", {}).get("zhs", slug)
            te = ev.get("title", {}).get("eng", "")
            cls = ev.get("className", slug)
            act = ev.get("actGroupTitle", {}).get("zhs", "")
            st = STATUS_LABEL.get(rv.get("status", ""), "⬜ 未审")
            tags = rv.get("tags") or []
            note = (rv.get("note") or "").strip()

            lines.append(f"### #{idx} {tz}（{te} / `{cls}`）")
            meta_bits = [f"**状态**：{st}"]
            if act:
                meta_bits.append(f"**分组**：{act}")
            if tags:
                meta_bits.append("**标签**：" + "、".join(f"`{t}`" for t in tags))
            lines.append("- " + " ｜ ".join(meta_bits))
            if note:
                lines.append("- **修改意见**：")
                for nl in note.splitlines():
                    lines.append(f"  > {nl}" if nl.strip() else "  >")
            lines.append("")

    # Section 2: Compact approved list
    approved_names = []
    for slug in ordered_slugs:
        rv = reviews.get(slug)
        if rv and rv.get("status") == "approved" and not (rv.get("note") or "").strip():
            ev = events_meta.get(slug, {})
            approved_names.append(f"#{ev.get('index', '?')} {ev.get('title', {}).get('zhs', slug)}")
    if approved_names:
        lines.append(f"## 已通过且无备注事件（{len(approved_names)} 项）")
        lines.append("")
        lines.append("、".join(approved_names))
        lines.append("")

    return "\n".join(lines).rstrip() + "\n"


class ReviewRequestHandler(SimpleHTTPRequestHandler):
    def end_headers(self) -> None:
        self.send_header("Cache-Control", "no-store")
        super().end_headers()

    def _send_json(self, payload: Any, status: int = HTTPStatus.OK) -> None:
        body = json.dumps(payload, ensure_ascii=False).encode("utf-8")
        self.send_response(status)
        self.send_header("Content-Type", "application/json; charset=utf-8")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def do_GET(self) -> None:
        if self.path.split("?", 1)[0] == "/api/feedback":
            if FEEDBACK_JSON.is_file():
                try:
                    data = json.loads(FEEDBACK_JSON.read_text(encoding="utf-8"))
                except Exception:
                    data = {"version": 1, "reviews": {}}
            else:
                data = {"version": 1, "reviews": {}}
            data["serverPersistence"] = True
            data["feedbackMdPath"] = str(FEEDBACK_MD)
            data["feedbackJsonPath"] = str(FEEDBACK_JSON)
            self._send_json(data)
            return
        super().do_GET()

    def do_POST(self) -> None:
        if self.path.split("?", 1)[0] == "/api/feedback":
            try:
                length = int(self.headers.get("Content-Length", "0"))
                raw = self.rfile.read(length)
                data = json.loads(raw.decode("utf-8"))
                if not isinstance(data, dict) or not isinstance(data.get("reviews"), dict):
                    self._send_json({"ok": False, "error": "Invalid payload"}, HTTPStatus.BAD_REQUEST)
                    return
                saved = {
                    "version": 1,
                    "updatedAt": datetime.now().strftime("%Y-%m-%d %H:%M:%S"),
                    "reviews": data["reviews"],
                }
                SITE_DIR.mkdir(parents=True, exist_ok=True)
                tmp_json = FEEDBACK_JSON.with_suffix(".json.tmp")
                tmp_json.write_text(json.dumps(saved, ensure_ascii=False, indent=2) + "\n", encoding="utf-8", newline="\n")
                tmp_json.replace(FEEDBACK_JSON)

                md_text = render_feedback_markdown(saved)
                tmp_md = FEEDBACK_MD.with_suffix(".md.tmp")
                tmp_md.write_text(md_text, encoding="utf-8", newline="\n")
                tmp_md.replace(FEEDBACK_MD)

                self._send_json(
                    {
                        "ok": True,
                        "updatedAt": saved["updatedAt"],
                        "feedbackJsonPath": str(FEEDBACK_JSON),
                        "feedbackMdPath": str(FEEDBACK_MD),
                    }
                )
            except Exception as exc:
                self._send_json({"ok": False, "error": str(exc)}, HTTPStatus.INTERNAL_SERVER_ERROR)
            return
        self.send_error(HTTPStatus.NOT_FOUND)

    def log_message(self, format: str, *args: Any) -> None:
        # Keep stdout compact
        if args and "/api/feedback" in str(args[0]):
            sys.stdout.write(f"[EventReview] {format % args}\n")
            sys.stdout.flush()


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--host", default="127.0.0.1")
    parser.add_argument("--port", type=int, default=8765)
    args = parser.parse_args()

    if not (SITE_DIR / "index.html").is_file():
        print(f"Missing {SITE_DIR / 'index.html'}; run build_event_review.py first.", file=sys.stderr)
        return 1

    handler = partial(ReviewRequestHandler, directory=str(SITE_DIR))
    server = None
    bound_port = args.port
    for offset in range(10):
        try:
            bound_port = args.port + offset
            server = ThreadingHTTPServer((args.host, bound_port), handler)
            break
        except OSError:
            continue
    if server is None:
        print(f"Could not bind any port in {args.port}..{args.port + 9}", file=sys.stderr)
        return 1

    print(f"STS2_Things Event Review running at http://{args.host}:{bound_port}/", flush=True)
    print(f"Feedback auto-saves to: {FEEDBACK_MD}", flush=True)
    try:
        server.serve_forever()
    except KeyboardInterrupt:
        pass
    finally:
        server.server_close()
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
