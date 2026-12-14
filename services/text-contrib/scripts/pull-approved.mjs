#!/usr/bin/env node
import fs from "node:fs";
import path from "node:path";
import {fileURLToPath} from "node:url";

const scriptDir = path.dirname(fileURLToPath(import.meta.url));
export const DEFAULT_BASE_URL = "https://text.adnermo.online";
export const DEFAULT_LOC_DIR = path.resolve(scriptDir, "../../../STS2_Things/localization/zhs");

export const ALLOWED_TABLES = new Set([
  "acts",
  "afflictions",
  "ascension",
  "card_reward_ui",
  "cards",
  "enchantments",
  "encounters",
  "events",
  "intentgraph",
  "intents",
  "merchant_room",
  "monsters",
  "potions",
  "powers",
  "relics",
  "rest_site_ui",
  "settings_ui",
]);

const FORBIDDEN_KEYS = new Set(["__proto__", "constructor", "prototype"]);

export function parseArgs(argv) {
  const opts = {
    url: DEFAULT_BASE_URL,
    token: "",
    dryRun: false,
    markMerged: false,
    allowNew: false,
    tables: null,
    locDir: DEFAULT_LOC_DIR,
    help: false,
  };

  for (let i = 0; i < argv.length; i++) {
    const arg = argv[i];
    if (arg === "--help" || arg === "-h") {
      opts.help = true;
    } else if (arg === "--dry-run") {
      opts.dryRun = true;
    } else if (arg === "--mark-merged") {
      opts.markMerged = true;
    } else if (arg === "--allow-new") {
      opts.allowNew = true;
    } else if (arg === "--url" && i + 1 < argv.length) {
      opts.url = argv[++i];
    } else if (arg.startsWith("--url=")) {
      opts.url = arg.slice("--url=".length);
    } else if (arg === "--token" && i + 1 < argv.length) {
      opts.token = argv[++i];
    } else if (arg.startsWith("--token=")) {
      opts.token = arg.slice("--token=".length);
    } else if (arg === "--tables" && i + 1 < argv.length) {
      opts.tables = argv[++i].split(",").map((s) => s.trim()).filter(Boolean);
    } else if (arg.startsWith("--tables=")) {
      opts.tables = arg.slice("--tables=".length).split(",").map((s) => s.trim()).filter(Boolean);
    } else if (arg === "--loc-dir" && i + 1 < argv.length) {
      opts.locDir = path.resolve(argv[++i]);
    } else if (arg.startsWith("--loc-dir=")) {
      opts.locDir = path.resolve(arg.slice("--loc-dir=".length));
    } else {
      throw new Error(`Unknown argument: ${arg}`);
    }
  }

  opts.url = opts.url.replace(/\/+$/, "");
  if (opts.tables) {
    for (const t of opts.tables) {
      if (!ALLOWED_TABLES.has(t)) {
        throw new Error(`Unsupported table in --tables: ${t}`);
      }
    }
  }
  return opts;
}

export function resolveToken({cliToken = "", env = process.env, secretsPath = null} = {}) {
  if (typeof cliToken === "string" && cliToken.trim()) return cliToken.trim();
  if (typeof env.CONTRIB_ADMIN_TOKEN === "string" && env.CONTRIB_ADMIN_TOKEN.trim()) {
    return env.CONTRIB_ADMIN_TOKEN.trim();
  }
  const candidate =
    secretsPath ||
    (env.LOCALAPPDATA
      ? path.join(env.LOCALAPPDATA, "STS2_Things", "private", "text-contrib-secrets.txt")
      : null);
  if (candidate && fs.existsSync(candidate)) {
    const raw = fs.readFileSync(candidate, "utf8");
    for (const line of raw.split(/\r?\n/)) {
      const trimmed = line.trim();
      if (!trimmed || trimmed.startsWith("#")) continue;
      const match = trimmed.match(/^ADMIN_API_TOKEN\s*=\s*(.+)$/);
      if (match) {
        return match[1].trim().replace(/^["']|["']$/g, "");
      }
    }
  }
  return "";
}

export function detectEol(rawText) {
  const crlfCount = (rawText.match(/\r\n/g) || []).length;
  const lfCount = (rawText.match(/(?<!\r)\n/g) || []).length;
  return crlfCount > 0 && crlfCount >= lfCount ? "\r\n" : "\n";
}

export function planAndApplyPatch({locDir, exportData, tablesFilter = null, allowNew = false, dryRun = false}) {
  if (!exportData || typeof exportData !== "object" || typeof exportData.tables !== "object") {
    throw new Error("Invalid export-patch payload: missing tables object");
  }

  const filterSet = tablesFilter && tablesFilter.length > 0 ? new Set(tablesFilter) : null;
  const tableNames = Object.keys(exportData.tables)
    .filter((t) => !filterSet || filterSet.has(t))
    .sort();

  const plans = [];
  const unknownKeys = [];

  // Phase 1: Read & validate every target table before writing anything.
  for (const tableName of tableNames) {
    if (!ALLOWED_TABLES.has(tableName)) {
      throw new Error(`Refusing unknown table name from server: ${tableName}`);
    }
    const patchMap = exportData.tables[tableName];
    if (!patchMap || typeof patchMap !== "object" || Array.isArray(patchMap)) continue;
    const keys = Object.keys(patchMap);
    if (keys.length === 0) continue;

    const filePath = path.join(locDir, `${tableName}.json`);
    if (!fs.existsSync(filePath)) {
      throw new Error(`Target localization file does not exist: ${filePath}`);
    }

    const rawBuf = fs.readFileSync(filePath);
    const hasBom = rawBuf.length >= 3 && rawBuf[0] === 0xef && rawBuf[1] === 0xbb && rawBuf[2] === 0xbf;
    const rawText = (hasBom ? rawBuf.subarray(3) : rawBuf).toString("utf8");
    const eol = detectEol(rawText);

    let parsed;
    try {
      parsed = JSON.parse(rawText);
    } catch (err) {
      throw new Error(`Failed to parse JSON in ${filePath}: ${err.message}`);
    }
    if (!parsed || typeof parsed !== "object" || Array.isArray(parsed)) {
      throw new Error(`Expected top-level JSON object in ${filePath}`);
    }

    const diffs = [];
    let unchanged = 0;

    for (const locKey of keys) {
      if (FORBIDDEN_KEYS.has(locKey)) {
        throw new Error(`Refusing forbidden property key: ${tableName}::${locKey}`);
      }
      const nextVal = patchMap[locKey];
      if (typeof nextVal !== "string") {
        throw new Error(`Expected string value for ${tableName}::${locKey}`);
      }
      const exists = Object.prototype.hasOwnProperty.call(parsed, locKey);
      if (!exists && !allowNew) {
        unknownKeys.push(`${tableName}::${locKey}`);
        continue;
      }
      const prevVal = exists ? parsed[locKey] : undefined;
      if (prevVal === nextVal) {
        unchanged++;
        continue;
      }
      parsed[locKey] = nextVal;
      diffs.push({
        table: tableName,
        key: locKey,
        oldValue: prevVal,
        newValue: nextVal,
        added: !exists,
      });
    }

    const serialized = JSON.stringify(parsed, null, 2).replace(/\n/g, eol) + eol;
    plans.push({
      tableName,
      filePath,
      eol,
      diffs,
      unchanged,
      changed: diffs.length > 0 || hasBom,
      serialized,
    });
  }

  if (unknownKeys.length > 0) {
    throw new Error(
      `Refusing unknown localization key(s) (pass --allow-new to permit additions):\n  - ${unknownKeys.join("\n  - ")}`
    );
  }

  // Phase 2: Write changed files (unless dry-run).
  const changedFiles = [];
  const allDiffs = [];
  let unchangedKeys = 0;

  for (const plan of plans) {
    unchangedKeys += plan.unchanged;
    allDiffs.push(...plan.diffs);
    if (plan.changed) {
      if (!dryRun) {
        fs.writeFileSync(plan.filePath, Buffer.from(plan.serialized, "utf8"));
      }
      changedFiles.push({
        table: plan.tableName,
        filePath: plan.filePath,
        eol: plan.eol === "\r\n" ? "CRLF" : "LF",
        updatedCount: plan.diffs.length,
      });
    }
  }

  // Compute submission IDs & contributor credits strictly for selected tables.
  let appliedSubmissionIds = [];
  const creditMap = new Map();
  if (Array.isArray(exportData.details) && exportData.details.length > 0) {
    for (const detail of exportData.details) {
      if (filterSet && !filterSet.has(detail.table_name)) continue;
      appliedSubmissionIds.push(detail.id);
      const name = detail.author_name || "匿名旅人";
      creditMap.set(name, (creditMap.get(name) || 0) + 1);
    }
  } else {
    appliedSubmissionIds = Array.isArray(exportData.submission_ids) ? [...exportData.submission_ids] : [];
    for (const c of exportData.credits || []) {
      creditMap.set(c.author_name, c.count);
    }
  }

  const credits = [...creditMap.entries()]
    .map(([author_name, count]) => ({author_name, count}))
    .sort((a, b) => (b.count - a.count) || a.author_name.localeCompare(b.author_name, "zh-CN"));

  return {
    dryRun,
    changedFiles,
    totalUpdatedKeys: allDiffs.length,
    unchangedKeys,
    diffs: allDiffs,
    appliedSubmissionIds,
    credits,
  };
}

function colorize(code, text) {
  if (!process.stdout.isTTY) return text;
  return `\x1b[${code}m${text}\x1b[0m`;
}

function formatSingleLinePreview(val) {
  if (val === undefined) return "(new key)";
  return JSON.stringify(val);
}

function printReport(report) {
  const modeLabel = report.dryRun ? colorize("33", "[DRY-RUN]") : colorize("32", "[APPLIED]");
  console.log(
    `${modeLabel} Files touched: ${report.changedFiles.length}, Updated keys: ${report.totalUpdatedKeys}, Already up-to-date: ${report.unchangedKeys}`
  );

  for (const file of report.changedFiles) {
    console.log(
      `\n${colorize("36", `== ${file.table}.json`)} (${file.eol}, ${file.updatedCount} change${file.updatedCount === 1 ? "" : "s"})`
    );
    for (const diff of report.diffs.filter((d) => d.table === file.table)) {
      console.log(`  ${colorize("1", diff.key)}`);
      console.log(`    ${colorize("31", "- " + formatSingleLinePreview(diff.oldValue))}`);
      console.log(`    ${colorize("32", "+ " + formatSingleLinePreview(diff.newValue))}`);
    }
  }

  if (report.credits.length > 0) {
    console.log(`\n${colorize("35", "Contributor Credits:")}`);
    for (const c of report.credits) {
      console.log(`  - ${c.author_name} (${c.count})`);
    }
  }
}

function printUsage() {
  console.log(`Usage: node scripts/pull-approved.mjs [options]

Options:
  --url <url>           Base URL of text-contrib service (default: ${DEFAULT_BASE_URL})
  --token <token>       Admin Bearer token (or CONTRIB_ADMIN_TOKEN env, or %LOCALAPPDATA%\\STS2_Things\\private\\text-contrib-secrets.txt)
  --tables <a,b>        Comma-separated whitelist of localization tables to apply
  --loc-dir <path>      Override local localization/zhs directory
  --dry-run             Preview changes without writing files or marking merged
  --mark-merged         Mark applied approved submissions as 'merged' on the server
  --allow-new           Allow inserting keys not yet present in target JSON files
  -h, --help            Show this help message`);
}

async function runCli() {
  const opts = parseArgs(process.argv.slice(2));
  if (opts.help) {
    printUsage();
    return;
  }

  const token = resolveToken({cliToken: opts.token});
  if (!token) {
    throw new Error(
      "Missing admin API token. Pass --token, set CONTRIB_ADMIN_TOKEN, or put ADMIN_API_TOKEN=... in %LOCALAPPDATA%\\STS2_Things\\private\\text-contrib-secrets.txt"
    );
  }

  const query = new URLSearchParams({status: "approved"});
  if (opts.tables && opts.tables.length > 0) {
    query.set("tables", opts.tables.join(","));
  }

  const exportUrl = `${opts.url}/api/admin/export-patch?${query.toString()}`;
  const res = await fetch(exportUrl, {
    headers: {
      authorization: `Bearer ${token}`,
      accept: "application/json",
    },
  });
  if (!res.ok) {
    const body = await res.text();
    throw new Error(`GET ${exportUrl} failed with HTTP ${res.status}: ${body.slice(0, 300)}`);
  }
  const exportData = await res.json();
  if (!exportData.ok) {
    throw new Error(`Export API returned error: ${exportData.error || "unknown"}`);
  }

  if (!exportData.count) {
    console.log("No approved submissions to pull.");
    return;
  }

  const report = planAndApplyPatch({
    locDir: opts.locDir,
    exportData,
    tablesFilter: opts.tables,
    allowNew: opts.allowNew,
    dryRun: opts.dryRun,
  });
  printReport(report);

  if (opts.markMerged) {
    if (opts.dryRun) {
      console.log("\n[DRY-RUN] Skipping --mark-merged.");
    } else if (report.appliedSubmissionIds.length > 0) {
      const mergeUrl = `${opts.url}/api/admin/submissions/batch-review`;
      const mergeRes = await fetch(mergeUrl, {
        method: "POST",
        headers: {
          authorization: `Bearer ${token}`,
          "content-type": "application/json",
        },
        body: JSON.stringify({
          ids: report.appliedSubmissionIds,
          status: "merged",
        }),
      });
      if (!mergeRes.ok) {
        const body = await mergeRes.text();
        throw new Error(`POST ${mergeUrl} failed with HTTP ${mergeRes.status}: ${body.slice(0, 300)}`);
      }
      const mergeJson = await mergeRes.json();
      console.log(`\nMarked ${mergeJson.updated} submission(s) as merged on ${opts.url}.`);
    }
  }
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  runCli().catch((err) => {
    console.error("Error:", err.message);
    process.exitCode = 1;
  });
}
