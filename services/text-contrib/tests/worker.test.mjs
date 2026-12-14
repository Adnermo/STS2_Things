import assert from "node:assert/strict";
import fs from "node:fs/promises";
import os from "node:os";
import path from "node:path";
import {createRequire} from "node:module";
import {test, before, after} from "node:test";
import {fileURLToPath} from "node:url";
import {
  BACKFILL_COUNTERS_SQL,
  BASE_TABLES_DDL,
  INDEX_DDL,
  missingColumns,
  missingVoteColumns,
} from "../migrate.mjs";
import worker, {detectVarWarning, extractDynamicVars} from "../worker.js";
import {detectEol, parseArgs, planAndApplyPatch, resolveToken} from "../scripts/pull-approved.mjs";

// Prefer project dependencies; fall back to the already installed Wrangler Miniflare runtime.
const require = createRequire(import.meta.url);
let Miniflare;
try {
  ({Miniflare} = require("miniflare"));
} catch {
  ({Miniflare} = require(path.join(process.env.APPDATA, "npm/node_modules/wrangler/node_modules/miniflare")));
}

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..");
const fixturePassword = "local-fixture-contrib-password";
const fixtureSessionSecret = "local-fixture-contrib-session-secret";
const fixtureBearer = "local-fixture-contrib-bearer-token";
const fixturePepper = "local-fixture-vote-pepper";

let mf;
let db;

before(async () => {
  mf = new Miniflare({
    scriptPath: path.join(root, "worker.js"),
    modules: true,
    modulesRules: [{type: "ESModule", include: ["**/*.js"]}],
    // Installed workerd supports up to 2026-08-08; production keeps its configured compatibility date.
    compatibilityDate: "2026-08-01",
    d1Databases: {DB: "text-contrib-test"},
    bindings: {
      ADMIN_PASSWORD: fixturePassword,
      SESSION_SECRET: fixtureSessionSecret,
      ADMIN_API_TOKEN: fixtureBearer,
      VOTE_PEPPER: fixturePepper,
    },
  });
  db = await mf.getD1Database("DB");
  const schema = await fs.readFile(path.join(root, "schema.sql"), "utf8");
  await db.exec(schema.replace(/\r?\n/g, " "));
});

after(async () => {
  await mf?.dispose();
});

async function clearDb() {
  await db.batch([
    db.prepare("DELETE FROM submission_comments"),
    db.prepare("DELETE FROM entry_endorsements"),
    db.prepare("DELETE FROM submission_votes"),
    db.prepare("DELETE FROM submissions"),
    db.prepare("DELETE FROM rate_limits"),
  ]);
}

function makeSubPayload(overrides = {}) {
  const table_name = overrides.table_name ?? "powers";
  const loc_key = overrides.loc_key ?? "THINGS_REUSE_POWER.description";
  return {
    entry_id: `${table_name}::${loc_key}`,
    table_name,
    loc_key,
    zone_id: "zone_powers",
    base_zhs: "每回合你第一次抽到状态牌时，将其[gold]变化[/gold]为[gold]燃料[/gold]。",
    proposed_zhs: "每回合首次抽到状态牌时，将其[gold]变化[/gold]为[gold]燃料[/gold]。",
    rationale: "措辞更紧凑自然",
    author_name: "尖塔行者",
    ...overrides,
  };
}

function submitReq(payload, {ip = crypto.randomUUID(), voterToken = ""} = {}) {
  const headers = {
    "content-type": "application/json",
    "cf-connecting-ip": ip,
  };
  if (voterToken) headers["x-voter-token"] = voterToken;
  return mf.dispatchFetch("https://text.test.invalid/api/submissions", {
    method: "POST",
    headers,
    body: JSON.stringify(payload),
  });
}

function bearerHeaders(extra = {}) {
  return {authorization: `Bearer ${fixtureBearer}`, ...extra};
}

async function loginCookie(ip = crypto.randomUUID()) {
  const res = await mf.dispatchFetch("https://text.test.invalid/api/admin/login", {
    method: "POST",
    headers: {
      "content-type": "application/json",
      origin: "https://text.test.invalid",
      "cf-connecting-ip": ip,
    },
    body: JSON.stringify({password: fixturePassword}),
  });
  assert.equal(res.status, 200);
  const setCookie = res.headers.get("set-cookie");
  assert.ok(setCookie);
  assert.match(setCookie, /^spire_contrib_admin=/);
  assert.match(setCookie, /HttpOnly/i);
  assert.match(setCookie, /Secure/i);
  assert.match(setCookie, /SameSite=Strict/i);
  assert.match(setCookie, /Max-Age=43200/i);
  return setCookie.split(";")[0];
}

test("schema idempotency, migrate helpers, /api/health, and empty /api/stats", async () => {
  await clearDb();

  // Re-running schema & migrate DDL is 100% idempotent
  for (const ddl of [...BASE_TABLES_DDL, ...INDEX_DDL]) {
    await db.exec(ddl.replace(/\r?\n/g, " "));
  }
  assert.equal(missingColumns(["id", "entry_id"]).length, 9);
  assert.deepEqual(
    missingColumns([
      "id",
      "rationale",
      "status",
      "reviewer_note",
      "votes_count",
      "upvotes_count",
      "downvotes_count",
      "comments_count",
      "has_var_warning",
      "updated_at",
    ]),
    []
  );
  assert.equal(missingVoteColumns(["submission_id", "voter_hash", "created_at"]).length, 1);
  assert.deepEqual(missingVoteColumns(["submission_id", "voter_hash", "vote", "created_at"]), []);

  const healthRes = await mf.dispatchFetch("https://text.test.invalid/api/health");
  assert.equal(healthRes.status, 200);
  assert.equal(healthRes.headers.get("x-content-type-options"), "nosniff");
  assert.equal(healthRes.headers.get("referrer-policy"), "same-origin");
  assert.match(healthRes.headers.get("cache-control"), /no-store/);
  const health = await healthRes.json();
  assert.deepEqual(health, {
    ok: true,
    service: "sts2-things-text-contrib",
    version: "2.0.0",
    counts: {
      total: 0,
      pending: 0,
      approved: 0,
      merged: 0,
      rejected: 0,
      votes: 0,
      endorsements: 0,
      comments: 0,
    },
  });

  const statsRes = await mf.dispatchFetch("https://text.test.invalid/api/stats");
  assert.equal(statsRes.status, 200);
  const stats = await statsRes.json();
  assert.equal(stats.ok, true);
  assert.deepEqual(stats.totals, {
    submissions: 0,
    pending: 0,
    approved: 0,
    merged: 0,
    rejected: 0,
    votes: 0,
    endorsements: 0,
    comments: 0,
    unique_entries: 0,
    contributors: 0,
  });
  assert.deepEqual(stats.zones, {});
  assert.deepEqual(stats.entries, {});
  assert.deepEqual(stats.endorsements, {counts: {}, by_zone: {}, viewer_endorsed: []});
  assert.deepEqual(stats.leaderboard, []);
  assert.deepEqual(stats.recent, []);
});

test("POST /api/submissions: validation, DynamicVar warning, dedup auto-upvote, no author_hash leak", async () => {
  await clearDb();

  // Direct unit checks on extractDynamicVars / detectVarWarning with real STS2 SmartFormat patterns
  const nestedBase = "每回合你{Amount:choose(1):第一|前[blue]{}[/blue]}次抽到状态牌时，变为{UpgradeFuel:choose(0):燃料|燃料+}。";
  assert.deepEqual([...extractDynamicVars(nestedBase).vars].sort(), ["Amount", "UpgradeFuel"]);
  assert.equal(
    detectVarWarning(
      nestedBase,
      "每回合{Amount:choose(1):首次|前[blue]{}[/blue]}抽到状态牌时，变为{UpgradeFuel:choose(0):燃料|燃料+}。"
    ),
    false
  );
  assert.equal(detectVarWarning("造成{Damage:diff()}点伤害。", "造成10点伤害。"), true);
  assert.equal(detectVarWarning("造成{Damage:diff()}点伤害。", "造成{Damge:diff()}点伤害。"), true);
  assert.equal(detectVarWarning("造成{Damage:diff()}点伤害。", "造成{Damage:diff()点伤害。"), true);
  assert.equal(detectVarWarning("已导入 {0} 项自定义（跳过 {1} 项未知）", "共导入 {0} 项配置（忽略 {1} 项未知）"), false);
  assert.equal(detectVarWarning("已导入 {0} 项自定义（跳过 {1} 项未知）", "共导入 {0} 项配置"), true);

  // Validation rejections
  assert.equal((await submitReq(makeSubPayload({table_name: "not_a_table", entry_id: "not_a_table::K"}))).status, 422);
  assert.equal((await submitReq(makeSubPayload({entry_id: "cards::WRONG_KEY"}))).status, 422);
  assert.equal((await submitReq(makeSubPayload({proposed_zhs: "   "}))).status, 422);
  const unchangedRes = await submitReq(
    makeSubPayload({
      base_zhs: "完全相同的文本",
      proposed_zhs: "完全相同的文本",
    })
  );
  assert.equal(unchangedRes.status, 422);
  assert.equal((await unchangedRes.json()).error, "unchanged_text");
  assert.equal((await submitReq(makeSubPayload({rationale: "x".repeat(301)}))).status, 422);
  assert.equal((await submitReq(makeSubPayload({author_name: "a".repeat(33)}))).status, 422);

  // Wrong content-type -> 415
  const badCt = await mf.dispatchFetch("https://text.test.invalid/api/submissions", {
    method: "POST",
    headers: {"content-type": "text/plain"},
    body: "{}",
  });
  assert.equal(badCt.status, 415);

  // Create valid submission with blank author_name -> defaults to 匿名旅人
  const ip1 = "198.51.100.10";
  const createRes = await submitReq(
    makeSubPayload({
      author_name: "   ",
      base_zhs: "造成{Damage:diff()}点伤害。",
      proposed_zhs: "对目标造成{Damage:diff()}点伤害。",
    }),
    {ip: ip1, voterToken: "voter-1"}
  );
  assert.equal(createRes.status, 201);
  const created = await createRes.json();
  assert.equal(created.ok, true);
  assert.equal(created.duplicate, false);
  assert.match(created.item.id, /^SUB-[0-9a-f]{10}$/);
  assert.equal(created.item.author_name, "匿名旅人");
  assert.equal(created.item.votes_count, 1);
  assert.equal(created.item.viewer_voted, true);
  assert.equal(created.item.has_var_warning, 0);
  assert.equal("author_hash" in created.item, false);

  // Missing {DynamicVar} sets has_var_warning = 1
  const warnRes = await submitReq(
    makeSubPayload({
      loc_key: "THINGS_COLLISION.description",
      table_name: "cards",
      entry_id: "cards::THINGS_COLLISION.description",
      base_zhs: "造成{Damage:diff()}点伤害。\n敌人失去{StrengthLoss:diff()}点[gold]力量[/gold]。",
      proposed_zhs: "造成{Damage:diff()}点伤害。\n敌人失去力量。",
      author_name: "粗心旅人",
    }),
    {ip: ip1, voterToken: "voter-1"}
  );
  assert.equal(warnRes.status, 201);
  const warned = await warnRes.json();
  assert.equal(warned.item.has_var_warning, 1);

  // Exact duplicate by same voter -> 200 duplicate:true, votes_count remains 1
  const dupSameRes = await submitReq(
    makeSubPayload({
      base_zhs: "造成{Damage:diff()}点伤害。",
      proposed_zhs: "对目标造成{Damage:diff()}点伤害。",
    }),
    {ip: ip1, voterToken: "voter-1"}
  );
  assert.equal(dupSameRes.status, 200);
  const dupSame = await dupSameRes.json();
  assert.equal(dupSame.duplicate, true);
  assert.equal(dupSame.item.id, created.item.id);
  assert.equal(dupSame.item.votes_count, 1);
  assert.equal(dupSame.item.viewer_voted, true);
  assert.equal("author_hash" in dupSame.item, false);

  // Exact duplicate by a second voter -> 200 duplicate:true, auto-upvotes to 2!
  const dupOtherRes = await submitReq(
    makeSubPayload({
      base_zhs: "造成{Damage:diff()}点伤害。",
      proposed_zhs: "对目标造成{Damage:diff()}点伤害。",
      author_name: "第二位旅人",
    }),
    {ip: "198.51.100.20", voterToken: "voter-2"}
  );
  assert.equal(dupOtherRes.status, 200);
  const dupOther = await dupOtherRes.json();
  assert.equal(dupOther.duplicate, true);
  assert.equal(dupOther.item.id, created.item.id);
  assert.equal(dupOther.item.votes_count, 2);
  assert.equal(dupOther.item.viewer_voted, true);
});

test("POST /api/submissions/batch handles mixed new, duplicate, and invalid items", async () => {
  await clearDb();

  const ip = "198.51.100.30";
  const first = makeSubPayload({
    table_name: "relics",
    loc_key: "THINGS_TEST_RELIC.description",
    entry_id: "relics::THINGS_TEST_RELIC.description",
    zone_id: "zone_relics",
    base_zhs: "旧遗物描述",
    proposed_zhs: "新遗物描述 A",
    author_name: undefined,
  });
  const second = makeSubPayload({
    table_name: "potions",
    loc_key: "THINGS_TEST_POTION.description",
    entry_id: "potions::THINGS_TEST_POTION.description",
    zone_id: "zone_potions",
    base_zhs: "旧药水描述",
    proposed_zhs: "新药水描述 B",
    author_name: undefined,
  });
  const invalidItem = makeSubPayload({
    table_name: "cards",
    loc_key: "THINGS_UNCHANGED.title",
    entry_id: "cards::THINGS_UNCHANGED.title",
    base_zhs: "原样",
    proposed_zhs: "原样",
  });

  const batchRes = await mf.dispatchFetch("https://text.test.invalid/api/submissions/batch", {
    method: "POST",
    headers: {
      "content-type": "application/json",
      "cf-connecting-ip": ip,
      "x-voter-token": "batch-voter-1",
    },
    body: JSON.stringify({
      author_name: "批量润色师",
      items: [first, second, {...first}, invalidItem],
    }),
  });

  assert.equal(batchRes.status, 200);
  const body = await batchRes.json();
  assert.equal(body.ok, true);
  assert.equal(body.created, 2);
  assert.equal(body.duplicates, 1);
  assert.equal(body.failed, 1);
  assert.equal(body.items.length, 3);
  assert.equal(body.errors.length, 1);
  assert.equal(body.errors[0].index, 3);
  assert.equal(body.errors[0].error, "unchanged_text");
  assert.ok(body.items.every((it) => it.author_name === "批量润色师" && !("author_hash" in it)));

  // Empty batch rejected with 422
  const emptyRes = await mf.dispatchFetch("https://text.test.invalid/api/submissions/batch", {
    method: "POST",
    headers: {"content-type": "application/json", "cf-connecting-ip": ip},
    body: JSON.stringify({items: []}),
  });
  assert.equal(emptyRes.status, 422);
});

test("voting toggle, viewer_voted accuracy, GET /api/submissions filters/sorts, and /api/stats", async () => {
  await clearDb();

  const voter1 = {ip: "203.0.113.1", voterToken: "v1"};
  const voter2 = {ip: "203.0.113.2", voterToken: "v2"};
  const voter3 = {ip: "203.0.113.3", voterToken: "v3"};

  const rA = await submitReq(
    makeSubPayload({
      table_name: "powers",
      loc_key: "THINGS_ALPHA_POWER.title",
      entry_id: "powers::THINGS_ALPHA_POWER.title",
      zone_id: "act_1",
      base_zhs: "旧名甲",
      proposed_zhs: "新名甲",
      author_name: "作者A",
    }),
    voter1
  );
  const subA = (await rA.json()).item;

  // Small timestamp gap by direct update so sort=newest is deterministic
  await db.prepare("UPDATE submissions SET created_at = '2026-12-08T01:00:00.000Z' WHERE id = ?").bind(subA.id).run();

  const rB = await submitReq(
    makeSubPayload({
      table_name: "events",
      loc_key: "THINGS_BETA_EVENT.title",
      entry_id: "events::THINGS_BETA_EVENT.title",
      zone_id: "act_2",
      base_zhs: "旧事件标题",
      proposed_zhs: "新事件标题",
      author_name: "作者B",
    }),
    voter2
  );
  const subB = (await rB.json()).item;
  await db.prepare("UPDATE submissions SET created_at = '2026-12-08T02:00:00.000Z' WHERE id = ?").bind(subB.id).run();

  // Voter 1 toggles vote OFF on subA -> 0 (empty body backwards-compat v1 call)
  const vOff = await mf.dispatchFetch(`https://text.test.invalid/api/submissions/${subA.id}/vote`, {
    method: "POST",
    headers: {"cf-connecting-ip": voter1.ip, "x-voter-token": voter1.voterToken},
  });
  assert.equal(vOff.status, 200);
  assert.deepEqual(await vOff.json(), {
    ok: true,
    id: subA.id,
    voted: false,
    viewer_vote: 0,
    votes_count: 0,
    upvotes_count: 0,
    downvotes_count: 0,
  });

  // Voter 1 toggles vote ON -> 1
  const vOn1 = await mf.dispatchFetch(`https://text.test.invalid/api/submissions/${subA.id}/vote`, {
    method: "POST",
    headers: {"cf-connecting-ip": voter1.ip, "x-voter-token": voter1.voterToken},
  });
  assert.deepEqual(await vOn1.json(), {
    ok: true,
    id: subA.id,
    voted: true,
    viewer_vote: 1,
    votes_count: 1,
    upvotes_count: 1,
    downvotes_count: 0,
  });

  // Voter 2 votes on subA -> 2
  const vOn2 = await mf.dispatchFetch(`https://text.test.invalid/api/submissions/${subA.id}/vote`, {
    method: "POST",
    headers: {"cf-connecting-ip": voter2.ip, "x-voter-token": voter2.voterToken},
  });
  assert.deepEqual(await vOn2.json(), {
    ok: true,
    id: subA.id,
    voted: true,
    viewer_vote: 1,
    votes_count: 2,
    upvotes_count: 2,
    downvotes_count: 0,
  });

  // Non-existent submission returns 404
  assert.equal(
    (await mf.dispatchFetch("https://text.test.invalid/api/submissions/SUB-0000000000/vote", {method: "POST"})).status,
    404
  );

  // sort=votes -> subA (2 votes) before subB (1 vote); viewer_voted accurate per caller
  const listV1 = await (
    await mf.dispatchFetch("https://text.test.invalid/api/submissions?sort=votes", {
      headers: {"cf-connecting-ip": voter1.ip, "x-voter-token": voter1.voterToken},
    })
  ).json();
  assert.equal(listV1.total, 2);
  assert.deepEqual(
    listV1.items.map((x) => [x.id, x.votes_count, x.viewer_voted]),
    [
      [subA.id, 2, true],
      [subB.id, 1, false],
    ]
  );
  assert.ok(listV1.items.every((x) => !("author_hash" in x)));

  const listV3 = await (
    await mf.dispatchFetch("https://text.test.invalid/api/submissions?sort=newest", {
      headers: {"cf-connecting-ip": voter3.ip, "x-voter-token": voter3.voterToken},
    })
  ).json();
  assert.deepEqual(
    listV3.items.map((x) => [x.id, x.viewer_voted]),
    [
      [subB.id, false],
      [subA.id, false],
    ]
  );

  // Filters: zone_id, entry_id, author, q (with underscore escape)
  const byZone = await (await mf.dispatchFetch("https://text.test.invalid/api/submissions?zone_id=act_2")).json();
  assert.equal(byZone.total, 1);
  assert.equal(byZone.items[0].id, subB.id);

  const byEntry = await (
    await mf.dispatchFetch(`https://text.test.invalid/api/submissions?entry_id=${encodeURIComponent(subA.entry_id)}`)
  ).json();
  assert.equal(byEntry.total, 1);
  assert.equal(byEntry.items[0].id, subA.id);

  const bySearch = await (
    await mf.dispatchFetch("https://text.test.invalid/api/submissions?q=ALPHA_POWER")
  ).json();
  assert.equal(bySearch.total, 1);
  assert.equal(bySearch.items[0].id, subA.id);

  // Stats check
  const stats = await (await mf.dispatchFetch("https://text.test.invalid/api/stats")).json();
  assert.equal(stats.totals.submissions, 2);
  assert.equal(stats.totals.pending, 2);
  assert.equal(stats.totals.votes, 3);
  assert.equal(stats.totals.unique_entries, 2);
  assert.equal(stats.totals.contributors, 2);
  assert.equal(stats.zones.act_1.total, 1);
  assert.equal(stats.zones.act_1.votes, 2);
  assert.equal(stats.entries[subA.entry_id].top_votes, 2);
  assert.equal(stats.leaderboard[0].author_name, "作者A");
  assert.equal(stats.leaderboard[0].votes, 2);
  assert.equal(stats.recent.length, 2);
  assert.ok(stats.recent.every((x) => !("author_hash" in x)));
});

test("admin auth, CSRF origin, exclusive approval, batch-review, delete, and export endpoints", async () => {
  await clearDb();

  // /api/admin/me ALWAYS returns 200 with authenticated: false when unauthenticated
  const meAnonRes = await mf.dispatchFetch("https://text.test.invalid/api/admin/me");
  assert.equal(meAnonRes.status, 200);
  assert.deepEqual(await meAnonRes.json(), {ok: true, authenticated: false});

  // Wrong password -> 401
  const badLogin = await mf.dispatchFetch("https://text.test.invalid/api/admin/login", {
    method: "POST",
    headers: {
      "content-type": "application/json",
      origin: "https://text.test.invalid",
      "cf-connecting-ip": "198.51.100.55",
    },
    body: JSON.stringify({password: "wrong-password"}),
  });
  assert.equal(badLogin.status, 401);

  // Missing Origin on login -> 403
  const noOriginLogin = await mf.dispatchFetch("https://text.test.invalid/api/admin/login", {
    method: "POST",
    headers: {"content-type": "application/json", "cf-connecting-ip": "198.51.100.55"},
    body: JSON.stringify({password: fixturePassword}),
  });
  assert.equal(noOriginLogin.status, 403);

  const cookie = await loginCookie();

  const meCookie = await (
    await mf.dispatchFetch("https://text.test.invalid/api/admin/me", {headers: {cookie}})
  ).json();
  assert.deepEqual(meCookie, {ok: true, authenticated: true, mode: "cookie"});

  const meBearer = await (
    await mf.dispatchFetch("https://text.test.invalid/api/admin/me", {headers: bearerHeaders()})
  ).json();
  assert.deepEqual(meBearer, {ok: true, authenticated: true, mode: "bearer"});

  // Invalid Bearer token rejected even with valid cookie
  assert.equal(
    (
      await mf.dispatchFetch("https://text.test.invalid/api/admin/export-patch", {
        headers: {authorization: "Bearer bad-token", cookie},
      })
    ).status,
    401
  );

  // Create two competing proposals for the SAME entry_id, plus one for another table
  const entryA = "powers::THINGS_REUSE_POWER.title";
  const sub1 = (
    await (
      await submitReq(
        makeSubPayload({
          table_name: "powers",
          loc_key: "THINGS_REUSE_POWER.title",
          entry_id: entryA,
          base_zhs: "再利用",
          proposed_zhs: "循环利用",
          author_name: "译者一",
        })
      )
    ).json()
  ).item;

  const sub2 = (
    await (
      await submitReq(
        makeSubPayload({
          table_name: "powers",
          loc_key: "THINGS_REUSE_POWER.title",
          entry_id: entryA,
          base_zhs: "再利用",
          proposed_zhs: "二次利用",
          author_name: "译者二",
        })
      )
    ).json()
  ).item;

  const sub3 = (
    await (
      await submitReq(
        makeSubPayload({
          table_name: "acts",
          loc_key: "THINGS_ACT_TEST.title",
          entry_id: "acts::THINGS_ACT_TEST.title",
          zone_id: "acts",
          base_zhs: "旧章节名",
          proposed_zhs: "新章节名",
          author_name: "译者一",
        })
      )
    ).json()
  ).item;

  // Cookie PATCH without Origin or wrong Origin -> 403
  assert.equal(
    (
      await mf.dispatchFetch(`https://text.test.invalid/api/admin/submissions/${sub1.id}`, {
        method: "PATCH",
        headers: {cookie, "content-type": "application/json"},
        body: JSON.stringify({status: "approved"}),
      })
    ).status,
    403
  );
  assert.equal(
    (
      await mf.dispatchFetch(`https://text.test.invalid/api/admin/submissions/${sub1.id}`, {
        method: "PATCH",
        headers: {cookie, "content-type": "application/json", origin: "https://evil.invalid"},
        body: JSON.stringify({status: "approved"}),
      })
    ).status,
    403
  );

  // Cookie PATCH with matching Origin approves sub1
  const approve1Res = await mf.dispatchFetch(`https://text.test.invalid/api/admin/submissions/${sub1.id}`, {
    method: "PATCH",
    headers: {cookie, "content-type": "application/json", origin: "https://text.test.invalid"},
    body: JSON.stringify({status: "approved", reviewer_note: "先采纳版本一"}),
  });
  assert.equal(approve1Res.status, 200);
  const approve1 = await approve1Res.json();
  assert.equal(approve1.item.status, "approved");
  assert.equal(approve1.item.reviewer_note, "先采纳版本一");
  assert.equal(approve1.demoted, 0);

  // Bearer PATCH (no Origin header!) approves competing sub2 -> automatically demotes sub1 back to pending!
  const approve2Res = await mf.dispatchFetch(`https://text.test.invalid/api/admin/submissions/${sub2.id}`, {
    method: "PATCH",
    headers: bearerHeaders({"content-type": "application/json"}),
    body: JSON.stringify({status: "approved", reviewer_note: "版本二更贴切"}),
  });
  assert.equal(approve2Res.status, 200);
  const approve2 = await approve2Res.json();
  assert.equal(approve2.item.status, "approved");
  assert.equal(approve2.demoted, 1);

  const sub1After = await db.prepare("SELECT status FROM submissions WHERE id = ?").bind(sub1.id).first();
  assert.equal(sub1After.status, "pending");

  // Approve sub3 as well
  assert.equal(
    (
      await mf.dispatchFetch(`https://text.test.invalid/api/admin/submissions/${sub3.id}`, {
        method: "PATCH",
        headers: bearerHeaders({"content-type": "application/json"}),
        body: JSON.stringify({status: "approved"}),
      })
    ).status,
    200
  );

  // Public /api/export/approved returns approved entries & credits without private fields
  const pubExport = await (await mf.dispatchFetch("https://text.test.invalid/api/export/approved")).json();
  assert.equal(pubExport.ok, true);
  assert.equal(pubExport.count, 2);
  assert.deepEqual(pubExport.tables, {
    acts: {"THINGS_ACT_TEST.title": "新章节名"},
    powers: {"THINGS_REUSE_POWER.title": "二次利用"},
  });
  assert.equal(pubExport.credits.length, 2);

  // Admin /api/admin/export-patch includes submission_ids & sanitized details
  const adminExport = await (
    await mf.dispatchFetch("https://text.test.invalid/api/admin/export-patch?status=approved", {
      headers: bearerHeaders(),
    })
  ).json();
  assert.equal(adminExport.ok, true);
  assert.equal(adminExport.count, 2);
  assert.deepEqual(adminExport.submission_ids.sort(), [sub2.id, sub3.id].sort());
  assert.ok(adminExport.details.every((d) => !("author_hash" in d)));

  // Batch-review marks approved IDs as merged
  const mergeRes = await mf.dispatchFetch("https://text.test.invalid/api/admin/submissions/batch-review", {
    method: "POST",
    headers: bearerHeaders({"content-type": "application/json"}),
    body: JSON.stringify({ids: [sub2.id, sub3.id], status: "merged", reviewer_note: "已合入 v2.1"}),
  });
  assert.equal(mergeRes.status, 200);
  assert.deepEqual(await mergeRes.json(), {ok: true, updated: 2});

  // After merging, approved export is empty
  const emptyExport = await (await mf.dispatchFetch("https://text.test.invalid/api/export/approved")).json();
  assert.equal(emptyExport.count, 0);
  assert.deepEqual(emptyExport.tables, {});

  // Delete sub1 removes both submissions and submission_votes rows
  const delRes = await mf.dispatchFetch(`https://text.test.invalid/api/admin/submissions/${sub1.id}`, {
    method: "DELETE",
    headers: bearerHeaders(),
  });
  assert.equal(delRes.status, 200);
  assert.deepEqual(await delRes.json(), {ok: true, deleted: sub1.id});
  const remainingVotes = await db.prepare("SELECT COUNT(*) AS n FROM submission_votes WHERE submission_id = ?").bind(sub1.id).first();
  assert.equal(remainingVotes.n, 0);

  // Logout clears cookie
  const logoutRes = await mf.dispatchFetch("https://text.test.invalid/api/admin/logout", {
    method: "POST",
    headers: {cookie, origin: "https://text.test.invalid"},
  });
  assert.equal(logoutRes.status, 200);
  assert.match(logoutRes.headers.get("set-cookie"), /Max-Age=0/i);
});

test("rate limiting enforces submit/login limits and prunes expired rate_limits rows", async () => {
  await clearDb();

  // Seed an expired rate_limits bucket to verify cleanup
  await db.prepare("INSERT INTO rate_limits (bucket, count, updated_at) VALUES ('expired:abc:2020-01-01T00', 5, '2020-01-01T00:00:00.000Z')").run();

  // Login limit: 20/hour per IP hash -> 21st returns 429
  const loginIp = "198.51.100.99";
  for (let i = 0; i < 20; i++) {
    const r = await mf.dispatchFetch("https://text.test.invalid/api/admin/login", {
      method: "POST",
      headers: {
        "content-type": "application/json",
        origin: "https://text.test.invalid",
        "cf-connecting-ip": loginIp,
      },
      body: JSON.stringify({password: "nope"}),
    });
    assert.equal(r.status, 401);
  }
  const blockedLogin = await mf.dispatchFetch("https://text.test.invalid/api/admin/login", {
    method: "POST",
    headers: {
      "content-type": "application/json",
      origin: "https://text.test.invalid",
      "cf-connecting-ip": loginIp,
    },
    body: JSON.stringify({password: fixturePassword}),
  });
  assert.equal(blockedLogin.status, 429);
  assert.equal((await blockedLogin.json()).error, "rate_limited");
  assert.equal(blockedLogin.headers.get("retry-after"), "3600");

  // Expired bucket was pruned
  const expiredRow = await db.prepare("SELECT bucket FROM rate_limits WHERE bucket = 'expired:abc:2020-01-01T00'").first();
  assert.equal(expiredRow, null);

  // Submit limit: 80/hour per IP hash (2 batches of 40 = 80 allowed, next submit -> 429)
  const submitIp = "198.51.100.123";
  for (let b = 0; b < 2; b++) {
    const items = Array.from({length: 40}, (_, idx) =>
      makeSubPayload({
        table_name: "cards",
        loc_key: `CARD_RATE_${b}_${idx}.title`,
        entry_id: `cards::CARD_RATE_${b}_${idx}.title`,
        base_zhs: `原${b}_${idx}`,
        proposed_zhs: `改${b}_${idx}`,
      })
    );
    const res = await mf.dispatchFetch("https://text.test.invalid/api/submissions/batch", {
      method: "POST",
      headers: {"content-type": "application/json", "cf-connecting-ip": submitIp},
      body: JSON.stringify({items}),
    });
    assert.equal(res.status, 200);
  }

  const blockedSubmit = await submitReq(
    makeSubPayload({
      table_name: "cards",
      loc_key: "CARD_RATE_OVERFLOW.title",
      entry_id: "cards::CARD_RATE_OVERFLOW.title",
      base_zhs: "原81",
      proposed_zhs: "改81",
    }),
    {ip: submitIp}
  );
  assert.equal(blockedSubmit.status, 429);
  assert.equal((await blockedSubmit.json()).error, "rate_limited");
});

test("static asset proxy attaches strict CSP on HTML and serves SPA /index.html for /admin", async () => {
  const seenPaths = [];
  const mockEnv = {
    DB: db,
    ASSETS: {
      async fetch(req) {
        const u = new URL(req.url);
        seenPaths.push(u.pathname);
        if (u.pathname === "/" || u.pathname === "/index.html") {
          return new Response("<!doctype html><html><body>SPA</body></html>", {
            status: 200,
            headers: {"content-type": "text/html; charset=utf-8"},
          });
        }
        return new Response("console.log('ok');", {
          status: 200,
          headers: {"content-type": "application/javascript; charset=utf-8"},
        });
      },
    },
  };

  const adminRes = await worker.fetch(new Request("https://text.test.invalid/admin"), mockEnv);
  assert.equal(adminRes.status, 200);
  assert.match(adminRes.headers.get("content-security-policy"), /default-src 'self'/);
  assert.match(adminRes.headers.get("content-security-policy"), /frame-ancestors 'none'/);
  assert.equal(adminRes.headers.get("x-content-type-options"), "nosniff");
  assert.equal(adminRes.headers.get("x-frame-options"), "DENY");
  assert.equal(await adminRes.text(), "<!doctype html><html><body>SPA</body></html>");
  assert.equal(seenPaths[0], "/");

  const jsRes = await worker.fetch(new Request("https://text.test.invalid/app.js"), mockEnv);
  assert.equal(jsRes.status, 200);
  assert.equal(jsRes.headers.get("x-content-type-options"), "nosniff");
  assert.equal(jsRes.headers.get("content-security-policy"), null);
});

test("pull-approved.mjs preserves exact CRLF vs LF, key order, NO BOM, and refuses unknown keys", async () => {
  const tmpDir = await fs.mkdtemp(path.join(os.tmpdir(), "sts2-pull-approved-"));
  try {
    // 1. CRLF acts.json & LF powers.json
    const actsPath = path.join(tmpDir, "acts.json");
    const powersPath = path.join(tmpDir, "powers.json");

    const actsOriginal =
      '{\r\n  "Z_FIRST.title": "第一",\r\n  "A_SECOND.title": "旧第二",\r\n  "M_THIRD.title": "第三"\r\n}\r\n';
    const powersOriginal =
      '{\n  "P_ONE.title": "旧一",\n  "P_TWO.title": "旧二"\n}\n';

    await fs.writeFile(actsPath, Buffer.from(actsOriginal, "utf8"));
    await fs.writeFile(powersPath, Buffer.from(powersOriginal, "utf8"));

    assert.equal(detectEol(actsOriginal), "\r\n");
    assert.equal(detectEol(powersOriginal), "\n");

    const exportData = {
      ok: true,
      count: 2,
      tables: {
        acts: {"A_SECOND.title": "新第二"},
        powers: {"P_ONE.title": "新一"},
      },
      submission_ids: ["SUB-1111111111", "SUB-2222222222"],
      details: [
        {id: "SUB-1111111111", table_name: "acts", loc_key: "A_SECOND.title", author_name: "润色甲"},
        {id: "SUB-2222222222", table_name: "powers", loc_key: "P_ONE.title", author_name: "润色乙"},
      ],
    };

    // Dry-run does NOT modify files on disk
    const dryReport = planAndApplyPatch({locDir: tmpDir, exportData, dryRun: true});
    assert.equal(dryReport.totalUpdatedKeys, 2);
    assert.equal(await fs.readFile(actsPath, "utf8"), actsOriginal);
    assert.equal(await fs.readFile(powersPath, "utf8"), powersOriginal);

    // Real apply updates values while preserving exact CRLF vs LF, key order, single trailing EOL, NO BOM
    const report = planAndApplyPatch({locDir: tmpDir, exportData, dryRun: false});
    assert.equal(report.changedFiles.length, 2);
    assert.equal(report.totalUpdatedKeys, 2);
    assert.deepEqual(report.appliedSubmissionIds, ["SUB-1111111111", "SUB-2222222222"]);

    const actsBuf = await fs.readFile(actsPath);
    const powersBuf = await fs.readFile(powersPath);
    // Verify NO UTF-8 BOM
    assert.notEqual(actsBuf[0], 0xef);
    assert.notEqual(powersBuf[0], 0xef);

    const actsAfter = actsBuf.toString("utf8");
    const powersAfter = powersBuf.toString("utf8");
    assert.equal(
      actsAfter,
      '{\r\n  "Z_FIRST.title": "第一",\r\n  "A_SECOND.title": "新第二",\r\n  "M_THIRD.title": "第三"\r\n}\r\n'
    );
    assert.equal(
      powersAfter,
      '{\n  "P_ONE.title": "新一",\n  "P_TWO.title": "旧二"\n}\n'
    );

    // Unknown key is refused by default and leaves files untouched
    const badExport = {
      ok: true,
      count: 1,
      tables: {
        powers: {
          "P_TWO.title": "不应写入",
          "UNKNOWN_KEY.title": "未知键",
        },
      },
      submission_ids: ["SUB-3333333333"],
    };
    assert.throws(
      () => planAndApplyPatch({locDir: tmpDir, exportData: badExport, allowNew: false, dryRun: false}),
      /UNKNOWN_KEY\.title/
    );
    assert.equal(await fs.readFile(powersPath, "utf8"), powersAfter);

    // With allowNew: true, unknown key is inserted
    const allowReport = planAndApplyPatch({locDir: tmpDir, exportData: badExport, allowNew: true, dryRun: false});
    assert.equal(allowReport.totalUpdatedKeys, 2);
    const powersWithNew = await fs.readFile(powersPath, "utf8");
    assert.equal(detectEol(powersWithNew), "\n");
    assert.equal(JSON.parse(powersWithNew)["UNKNOWN_KEY.title"], "未知键");

    // Secrets file token parser & CLI argument parser checks
    const secretsPath = path.join(tmpDir, "text-contrib-secrets.txt");
    await fs.writeFile(secretsPath, "# comment\nADMIN_PASSWORD=foo\nADMIN_API_TOKEN=secret-token-xyz\n", "utf8");
    assert.equal(resolveToken({env: {}, secretsPath}), "secret-token-xyz");
    assert.equal(resolveToken({cliToken: "cli-wins", env: {CONTRIB_ADMIN_TOKEN: "env-tok"}, secretsPath}), "cli-wins");

    const parsed = parseArgs(["--url", "https://text.adnermo.online/", "--dry-run", "--mark-merged", "--tables", "powers,acts"]);
    assert.equal(parsed.url, "https://text.adnermo.online");
    assert.equal(parsed.dryRun, true);
    assert.equal(parsed.markMerged, true);
    assert.deepEqual(parsed.tables, ["powers", "acts"]);
  } finally {
    await fs.rm(tmpDir, {recursive: true, force: true});
  }
});

test("v1-to-v2 schema migration upgrades existing v1 database idempotently and backfills counters", async () => {
  const mfV1 = new Miniflare({
    scriptPath: path.join(root, "worker.js"),
    modules: true,
    modulesRules: [{type: "ESModule", include: ["**/*.js"]}],
    compatibilityDate: "2026-08-01",
    d1Databases: {DB: "text-contrib-v1-upgrade-test"},
    bindings: {
      ADMIN_PASSWORD: fixturePassword,
      SESSION_SECRET: fixtureSessionSecret,
      ADMIN_API_TOKEN: fixtureBearer,
      VOTE_PEPPER: fixturePepper,
    },
  });

  try {
    const v1Db = await mfV1.getD1Database("DB");

    // Seed an authentic v1 database (without v2 columns or tables)
    await v1Db.exec(
      `CREATE TABLE submissions (
        id TEXT PRIMARY KEY,
        entry_id TEXT NOT NULL,
        table_name TEXT NOT NULL,
        loc_key TEXT NOT NULL,
        zone_id TEXT NOT NULL,
        base_zhs TEXT NOT NULL,
        proposed_zhs TEXT NOT NULL,
        rationale TEXT NOT NULL DEFAULT '',
        author_name TEXT NOT NULL,
        author_hash TEXT NOT NULL,
        status TEXT NOT NULL DEFAULT 'pending',
        reviewer_note TEXT NOT NULL DEFAULT '',
        votes_count INTEGER NOT NULL DEFAULT 1,
        has_var_warning INTEGER NOT NULL DEFAULT 0,
        created_at TEXT NOT NULL,
        updated_at TEXT NOT NULL
      );
      CREATE TABLE submission_votes (
        submission_id TEXT NOT NULL,
        voter_hash TEXT NOT NULL,
        created_at TEXT NOT NULL,
        PRIMARY KEY (submission_id, voter_hash)
      );
      CREATE TABLE rate_limits (
        bucket TEXT PRIMARY KEY,
        count INTEGER NOT NULL,
        updated_at TEXT NOT NULL
      );`.replace(/\r?\n/g, " ")
    );

    // Insert a legacy v1 submission with 2 upvotes
    await v1Db.batch([
      v1Db.prepare(
        `INSERT INTO submissions (
          id, entry_id, table_name, loc_key, zone_id, base_zhs, proposed_zhs,
          rationale, author_name, author_hash, status, reviewer_note,
          votes_count, has_var_warning, created_at, updated_at
        ) VALUES (
          'SUB-aaaa111122', 'powers::LEGACY.title', 'powers', 'LEGACY.title', 'zone_legacy',
          '旧标题', '新标题', '历史润色', '老玩家', 'legacyhash', 'pending', '',
          2, 0, '2026-12-01T00:00:00.000Z', '2026-12-01T00:00:00.000Z'
        )`
      ),
      v1Db.prepare(
        "INSERT INTO submission_votes (submission_id, voter_hash, created_at) VALUES ('SUB-aaaa111122', 'voter_a', '2026-12-01T00:00:00.000Z')"
      ),
      v1Db.prepare(
        "INSERT INTO submission_votes (submission_id, voter_hash, created_at) VALUES ('SUB-aaaa111122', 'voter_b', '2026-12-01T00:01:00.000Z')"
      ),
    ]);

    // Execute the exact migrate.mjs v1 -> v2 upgrade algorithm
    for (const ddl of BASE_TABLES_DDL) {
      await v1Db.exec(ddl.replace(/\r?\n/g, " "));
    }

    const subInfo1 = await v1Db.prepare("PRAGMA table_info(submissions)").all();
    const subCols1 = (subInfo1.results || []).map((r) => r.name);
    const addedSub = missingColumns(subCols1);
    assert.equal(addedSub.length, 3);
    for (const sql of addedSub) {
      await v1Db.exec(sql);
    }

    const voteInfo1 = await v1Db.prepare("PRAGMA table_info(submission_votes)").all();
    const voteCols1 = (voteInfo1.results || []).map((r) => r.name);
    const addedVote = missingVoteColumns(voteCols1);
    assert.equal(addedVote.length, 1);
    for (const sql of addedVote) {
      await v1Db.exec(sql);
    }

    await v1Db.exec(BACKFILL_COUNTERS_SQL.replace(/\r?\n/g, " "));
    for (const ddl of INDEX_DDL) {
      await v1Db.exec(ddl);
    }

    // Re-running migration is 100% reentrant (0 missing columns on both tables)
    const subInfo2 = await v1Db.prepare("PRAGMA table_info(submissions)").all();
    const voteInfo2 = await v1Db.prepare("PRAGMA table_info(submission_votes)").all();
    assert.deepEqual(missingColumns((subInfo2.results || []).map((r) => r.name)), []);
    assert.deepEqual(missingVoteColumns((voteInfo2.results || []).map((r) => r.name)), []);

    // Legacy submission counters and legacy vote rows are accurately upgraded
    const migrated = await v1Db
      .prepare("SELECT votes_count, upvotes_count, downvotes_count, comments_count FROM submissions WHERE id = 'SUB-aaaa111122'")
      .first();
    assert.deepEqual(migrated, {
      votes_count: 2,
      upvotes_count: 2,
      downvotes_count: 0,
      comments_count: 0,
    });

    const migratedVotes = await v1Db
      .prepare("SELECT vote FROM submission_votes WHERE submission_id = 'SUB-aaaa111122'")
      .all();
    assert.deepEqual((migratedVotes.results || []).map((r) => r.vote), [1, 1]);

    // Worker v2 API operates cleanly against the migrated DB
    const health = await (await mfV1.dispatchFetch("https://text.test.invalid/api/health")).json();
    assert.equal(health.ok, true);
    assert.equal(health.version, "2.0.0");
    assert.equal(health.counts.total, 1);
    assert.equal(health.counts.votes, 2);
    assert.equal(health.counts.endorsements, 0);
    assert.equal(health.counts.comments, 0);

    // A new voter can downvote the legacy v1 submission cleanly (2 up, 1 down => net 1)
    const dvRes = await mfV1.dispatchFetch("https://text.test.invalid/api/submissions/SUB-aaaa111122/vote", {
      method: "POST",
      headers: {
        "content-type": "application/json",
        "cf-connecting-ip": "198.51.100.200",
        "x-voter-token": "v2-downvoter",
      },
      body: JSON.stringify({direction: -1}),
    });
    assert.equal(dvRes.status, 200);
    assert.deepEqual(await dvRes.json(), {
      ok: true,
      id: "SUB-aaaa111122",
      voted: false,
      viewer_vote: -1,
      votes_count: 1,
      upvotes_count: 2,
      downvotes_count: 1,
    });
  } finally {
    await mfV1.dispose();
  }
});

test("upvote, downvote, switch, clear (+1 -> -1 -> 0 -> +1), tie-breaking, and dedup downvote flip", async () => {
  await clearDb();

  const v1 = {ip: "203.0.113.11", voterToken: "ud-v1"};
  const v2 = {ip: "203.0.113.12", voterToken: "ud-v2"};
  const v3 = {ip: "203.0.113.13", voterToken: "ud-v3"};

  function voteReq(id, body, voter, contentType = "application/json") {
    const headers = {"cf-connecting-ip": voter.ip, "x-voter-token": voter.voterToken};
    if (contentType) headers["content-type"] = contentType;
    return mf.dispatchFetch(`https://text.test.invalid/api/submissions/${id}/vote`, {
      method: "POST",
      headers,
      body: body === undefined ? undefined : (typeof body === "string" ? body : JSON.stringify(body)),
    });
  }

  const sub1 = (
    await (
      await submitReq(
        makeSubPayload({
          table_name: "cards",
          loc_key: "THINGS_VOTE_A.title",
          entry_id: "cards::THINGS_VOTE_A.title",
          zone_id: "cards-playable-event",
          base_zhs: "原牌甲",
          proposed_zhs: "改牌甲",
        }),
        v1
      )
    ).json()
  ).item;
  assert.equal(sub1.votes_count, 1);
  assert.equal(sub1.upvotes_count, 1);
  assert.equal(sub1.downvotes_count, 0);
  assert.equal(sub1.comments_count, 0);
  assert.equal(sub1.viewer_vote, 1);
  assert.equal(sub1.viewer_voted, true);

  // Invalid direction -> 422; non-JSON non-empty -> 415; malformed JSON -> 400
  assert.equal((await voteReq(sub1.id, {direction: 2}, v2)).status, 422);
  assert.equal((await voteReq(sub1.id, {direction: "sideways"}, v2)).status, 422);
  assert.equal((await voteReq(sub1.id, {direction: null}, v2)).status, 422);
  assert.equal((await voteReq(sub1.id, "not-json", v2, "text/plain")).status, 415);
  assert.equal((await voteReq(sub1.id, "{bad", v2, "application/json")).status, 400);

  // Creator v1 switches +1 -> -1 using "down"
  const s1Down = await voteReq(sub1.id, {direction: "down"}, v1);
  assert.equal(s1Down.status, 200);
  assert.deepEqual(await s1Down.json(), {
    ok: true,
    id: sub1.id,
    voted: false,
    viewer_vote: -1,
    votes_count: -1,
    upvotes_count: 0,
    downvotes_count: 1,
  });

  // Creator v1 sends -1 again -> toggles off to 0
  const s1ToggleOff = await voteReq(sub1.id, {direction: -1}, v1);
  assert.deepEqual(await s1ToggleOff.json(), {
    ok: true,
    id: sub1.id,
    voted: false,
    viewer_vote: 0,
    votes_count: 0,
    upvotes_count: 0,
    downvotes_count: 0,
  });

  // Creator v1 upvotes with "up" -> +1
  const s1Up = await voteReq(sub1.id, {direction: "up"}, v1);
  assert.deepEqual(await s1Up.json(), {
    ok: true,
    id: sub1.id,
    voted: true,
    viewer_vote: 1,
    votes_count: 1,
    upvotes_count: 1,
    downvotes_count: 0,
  });

  // Explicit clear using direction: 0 and "clear"
  const s1Clear = await voteReq(sub1.id, {direction: 0}, v1);
  assert.deepEqual(await s1Clear.json(), {
    ok: true,
    id: sub1.id,
    voted: false,
    viewer_vote: 0,
    votes_count: 0,
    upvotes_count: 0,
    downvotes_count: 0,
  });

  // Put v1 = +1, v2 = -1 (net 0, upvotes 1, downvotes 1)
  await voteReq(sub1.id, {direction: 1}, v1);
  const v2Down = await voteReq(sub1.id, {direction: -1}, v2);
  assert.deepEqual(await v2Down.json(), {
    ok: true,
    id: sub1.id,
    voted: false,
    viewer_vote: -1,
    votes_count: 0,
    upvotes_count: 1,
    downvotes_count: 1,
  });

  // Create sub2 and clear its creator vote (net 0, upvotes 0, downvotes 0)
  const sub2 = (
    await (
      await submitReq(
        makeSubPayload({
          table_name: "cards",
          loc_key: "THINGS_VOTE_B.title",
          entry_id: "cards::THINGS_VOTE_B.title",
          zone_id: "cards-playable-event",
          base_zhs: "原牌乙",
          proposed_zhs: "改牌乙",
        }),
        v3
      )
    ).json()
  ).item;
  await voteReq(sub2.id, {direction: "clear"}, v3);

  // sort=votes tie-breaks net 0 by upvotes_count DESC -> sub1 (1 up, 1 down) ahead of sub2 (0 up, 0 down)
  const listForV2 = await (
    await mf.dispatchFetch("https://text.test.invalid/api/submissions?sort=votes", {
      headers: {"cf-connecting-ip": v2.ip, "x-voter-token": v2.voterToken},
    })
  ).json();
  assert.deepEqual(
    listForV2.items.map((x) => [x.id, x.votes_count, x.upvotes_count, x.downvotes_count, x.viewer_vote, x.viewer_voted]),
    [
      [sub1.id, 0, 1, 1, -1, false],
      [sub2.id, 0, 0, 0, 0, false],
    ]
  );

  // /api/stats recent also reports viewer_vote accurately for downvoter v2
  const statsV2 = await (
    await mf.dispatchFetch("https://text.test.invalid/api/stats", {
      headers: {"cf-connecting-ip": v2.ip, "x-voter-token": v2.voterToken},
    })
  ).json();
  const recentSub1 = statsV2.recent.find((x) => x.id === sub1.id);
  assert.equal(recentSub1.viewer_vote, -1);
  assert.equal(recentSub1.viewer_voted, false);
  assert.equal(recentSub1.upvotes_count, 1);
  assert.equal(recentSub1.downvotes_count, 1);

  // If v2 (who downvoted sub1) submits the exact same text, dedup auto-upvote flips v2 from -1 to +1!
  const dedupFlipRes = await submitReq(
    makeSubPayload({
      table_name: "cards",
      loc_key: "THINGS_VOTE_A.title",
      entry_id: "cards::THINGS_VOTE_A.title",
      zone_id: "cards-playable-event",
      base_zhs: "原牌甲",
      proposed_zhs: "改牌甲",
    }),
    v2
  );
  assert.equal(dedupFlipRes.status, 200);
  const dedupFlip = await dedupFlipRes.json();
  assert.equal(dedupFlip.duplicate, true);
  assert.equal(dedupFlip.item.id, sub1.id);
  assert.equal(dedupFlip.item.upvotes_count, 2);
  assert.equal(dedupFlip.item.downvotes_count, 0);
  assert.equal(dedupFlip.item.votes_count, 2);
  assert.equal(dedupFlip.item.viewer_vote, 1);
  assert.equal(dedupFlip.item.viewer_voted, true);
});

test("POST /api/endorsements/toggle, GET /api/endorsements, and /api/stats endorsement hydration", async () => {
  await clearDb();

  const v1 = {ip: "203.0.113.21", voterToken: "end-v1"};
  const v2 = {ip: "203.0.113.22", voterToken: "end-v2"};

  function toggleEndorse(payload, voter) {
    return mf.dispatchFetch("https://text.test.invalid/api/endorsements/toggle", {
      method: "POST",
      headers: {
        "content-type": "application/json",
        "cf-connecting-ip": voter.ip,
        "x-voter-token": voter.voterToken,
      },
      body: JSON.stringify(payload),
    });
  }

  // Validation rejections
  assert.equal((await toggleEndorse({entry_id: "unknown_table::FOO", zone_id: "z1"}, v1)).status, 422);
  assert.equal((await toggleEndorse({entry_id: "cards_no_sep", zone_id: "z1"}, v1)).status, 422);
  assert.equal((await toggleEndorse({entry_id: "cards::   ", zone_id: "z1"}, v1)).status, 422);
  assert.equal((await toggleEndorse({entry_id: "cards::BAD\nKEY", zone_id: "z1"}, v1)).status, 422);
  assert.equal((await toggleEndorse({entry_id: "cards::OK", zone_id: ""}, v1)).status, 422);
  assert.equal((await toggleEndorse({entry_id: "cards::OK", zone_id: "bad zone!"}, v1)).status, 422);
  assert.equal((await toggleEndorse({entry_id: "cards::OK", zone_id: "z".repeat(81)}, v1)).status, 422);

  // Create a submission in zone-with-sub so we can test both mixed zone & endorse-only zone
  await submitReq(
    makeSubPayload({
      table_name: "relics",
      loc_key: "THINGS_SUB_RELIC.title",
      entry_id: "relics::THINGS_SUB_RELIC.title",
      zone_id: "relics-all",
      base_zhs: "旧遗物",
      proposed_zhs: "新遗物",
    }),
    v1
  );

  // v1 & v2 endorse an entry in an endorse-only zone (0 submissions!)
  const e1 = await (
    await toggleEndorse({entry_id: "events::THINGS_GOOD_EVENT.title", zone_id: "events-act1"}, v1)
  ).json();
  assert.deepEqual(e1, {
    ok: true,
    entry_id: "events::THINGS_GOOD_EVENT.title",
    zone_id: "events-act1",
    endorsed: true,
    count: 1,
  });

  const e2 = await (
    await toggleEndorse({entry_id: "events::THINGS_GOOD_EVENT.title", zone_id: "events-act1"}, v2)
  ).json();
  assert.deepEqual(e2, {
    ok: true,
    entry_id: "events::THINGS_GOOD_EVENT.title",
    zone_id: "events-act1",
    endorsed: true,
    count: 2,
  });

  // v1 also endorses an entry in relics-all
  await toggleEndorse({entry_id: "relics::THINGS_SUB_RELIC.title", zone_id: "relics-all"}, v1);

  // GET /api/endorsements with filters & per-viewer viewer_endorsed
  const allForV1 = await (
    await mf.dispatchFetch("https://text.test.invalid/api/endorsements", {
      headers: {"cf-connecting-ip": v1.ip, "x-voter-token": v1.voterToken},
    })
  ).json();
  assert.deepEqual(allForV1, {
    ok: true,
    counts: {
      "events::THINGS_GOOD_EVENT.title": 2,
      "relics::THINGS_SUB_RELIC.title": 1,
    },
    viewer_endorsed: ["events::THINGS_GOOD_EVENT.title", "relics::THINGS_SUB_RELIC.title"],
  });

  const byZoneForV2 = await (
    await mf.dispatchFetch("https://text.test.invalid/api/endorsements?zone_id=events-act1", {
      headers: {"cf-connecting-ip": v2.ip, "x-voter-token": v2.voterToken},
    })
  ).json();
  assert.deepEqual(byZoneForV2, {
    ok: true,
    counts: {"events::THINGS_GOOD_EVENT.title": 2},
    viewer_endorsed: ["events::THINGS_GOOD_EVENT.title"],
  });

  const byEntryForV2 = await (
    await mf.dispatchFetch("https://text.test.invalid/api/endorsements?entry_id=relics%3A%3ATHINGS_SUB_RELIC.title", {
      headers: {"cf-connecting-ip": v2.ip, "x-voter-token": v2.voterToken},
    })
  ).json();
  assert.deepEqual(byEntryForV2, {
    ok: true,
    counts: {"relics::THINGS_SUB_RELIC.title": 1},
    viewer_endorsed: [],
  });

  // /api/stats hydrates endorsements globally AND populates endorse-only zone in zones[]
  const stats = await (
    await mf.dispatchFetch("https://text.test.invalid/api/stats", {
      headers: {"cf-connecting-ip": v2.ip, "x-voter-token": v2.voterToken},
    })
  ).json();
  assert.equal(stats.totals.endorsements, 3);
  assert.deepEqual(stats.endorsements, {
    counts: {
      "events::THINGS_GOOD_EVENT.title": 2,
      "relics::THINGS_SUB_RELIC.title": 1,
    },
    by_zone: {
      "events-act1": 2,
      "relics-all": 1,
    },
    viewer_endorsed: ["events::THINGS_GOOD_EVENT.title"],
  });
  assert.deepEqual(stats.zones["events-act1"], {
    total: 0,
    pending: 0,
    approved: 0,
    merged: 0,
    votes: 0,
    comments: 0,
    endorsements: 2,
  });
  assert.equal(stats.zones["relics-all"].total, 1);
  assert.equal(stats.zones["relics-all"].endorsements, 1);

  // Toggle OFF for v1 on events::THINGS_GOOD_EVENT.title -> count drops to 1
  const eOff = await (
    await toggleEndorse({entry_id: "events::THINGS_GOOD_EVENT.title", zone_id: "events-act1"}, v1)
  ).json();
  assert.deepEqual(eOff, {
    ok: true,
    entry_id: "events::THINGS_GOOD_EVENT.title",
    zone_id: "events-act1",
    endorsed: false,
    count: 1,
  });

  const health = await (await mf.dispatchFetch("https://text.test.invalid/api/health")).json();
  assert.equal(health.counts.endorsements, 2);
});

test("comments CRUD, sort=discussed, admin comment delete with CSRF, and cascade delete on submission", async () => {
  await clearDb();

  const u1 = {ip: "203.0.113.31", voterToken: "cmt-u1"};
  const u2 = {ip: "203.0.113.32", voterToken: "cmt-u2"};

  const subA = (
    await (
      await submitReq(
        makeSubPayload({
          table_name: "events",
          loc_key: "THINGS_DISCUSS_A.description",
          entry_id: "events::THINGS_DISCUSS_A.description",
          zone_id: "events-act2",
          base_zhs: "事件甲原文",
          proposed_zhs: "事件甲改文",
        }),
        u1
      )
    ).json()
  ).item;

  const subB = (
    await (
      await submitReq(
        makeSubPayload({
          table_name: "events",
          loc_key: "THINGS_DISCUSS_B.description",
          entry_id: "events::THINGS_DISCUSS_B.description",
          zone_id: "events-act2",
          base_zhs: "事件乙原文",
          proposed_zhs: "事件乙改文",
        }),
        u2
      )
    ).json()
  ).item;

  // Give subA an extra upvote so subA has 2 votes vs subB's 1 vote
  await mf.dispatchFetch(`https://text.test.invalid/api/submissions/${subA.id}/vote`, {
    method: "POST",
    headers: {"cf-connecting-ip": u2.ip, "x-voter-token": u2.voterToken},
  });

  function postComment(subId, payload, user = u1) {
    return mf.dispatchFetch(`https://text.test.invalid/api/submissions/${subId}/comments`, {
      method: "POST",
      headers: {
        "content-type": "application/json",
        "cf-connecting-ip": user.ip,
        "x-voter-token": user.voterToken,
      },
      body: JSON.stringify(payload),
    });
  }

  // 404 on non-existent submission
  assert.equal((await mf.dispatchFetch("https://text.test.invalid/api/submissions/SUB-0000000000/comments")).status, 404);
  assert.equal((await postComment("SUB-0000000000", {body: "hi"})).status, 404);

  // Validation rejections
  assert.equal((await postComment(subB.id, {body: "   "})).status, 422);
  assert.equal((await postComment(subB.id, {body: "x".repeat(601)})).status, 422);
  assert.equal((await postComment(subB.id, {body: "bad\u0007char"})).status, 422);
  assert.equal((await postComment(subB.id, {body: "ok", author_name: "a".repeat(33)})).status, 422);

  // Create 2 comments on subB (newline preserved, blank author -> 匿名旅人)
  const c1Res = await postComment(subB.id, {body: "第一行\r\n第二行", author_name: "   "}, u1);
  assert.equal(c1Res.status, 201);
  const c1 = await c1Res.json();
  assert.equal(c1.ok, true);
  assert.match(c1.item.id, /^CMT-[0-9a-f]{8,16}$/i);
  assert.equal(c1.item.submission_id, subB.id);
  assert.equal(c1.item.author_name, "匿名旅人");
  assert.equal(c1.item.body, "第一行\n第二行");
  assert.equal(c1.comments_count, 1);
  assert.equal("author_hash" in c1.item, false);

  // Deterministic timestamps for ordering check
  await db.prepare("UPDATE submission_comments SET created_at = '2026-12-08T10:00:00.000Z' WHERE id = ?").bind(c1.item.id).run();

  const c2Res = await postComment(subB.id, {body: "我觉得这里可以保留原词。", author_name: "校对员"}, u2);
  assert.equal(c2Res.status, 201);
  const c2 = await c2Res.json();
  assert.equal(c2.item.author_name, "校对员");
  assert.equal(c2.comments_count, 2);
  assert.equal("author_hash" in c2.item, false);
  await db.prepare("UPDATE submission_comments SET created_at = '2026-12-08T11:00:00.000Z' WHERE id = ?").bind(c2.item.id).run();

  // Create 1 comment on subA
  const cA = await (await postComment(subA.id, {body: "支持修改！", author_name: "路人"}, u1)).json();
  assert.equal(cA.comments_count, 1);

  // GET /api/submissions/:id/comments ordered ASC, no author_hash
  const listB = await (await mf.dispatchFetch(`https://text.test.invalid/api/submissions/${subB.id}/comments`)).json();
  assert.equal(listB.ok, true);
  assert.equal(listB.submission_id, subB.id);
  assert.equal(listB.total, 2);
  assert.deepEqual(
    listB.items.map((x) => [x.id, x.author_name, x.body]),
    [
      [c1.item.id, "匿名旅人", "第一行\n第二行"],
      [c2.item.id, "校对员", "我觉得这里可以保留原词。"],
    ]
  );
  assert.ok(listB.items.every((x) => !("author_hash" in x)));

  // sort=discussed places subB (2 comments, 1 vote) ahead of subA (1 comment, 2 votes)
  const discussed = await (await mf.dispatchFetch("https://text.test.invalid/api/submissions?sort=discussed")).json();
  assert.deepEqual(
    discussed.items.map((x) => [x.id, x.comments_count, x.votes_count]),
    [
      [subB.id, 2, 1],
      [subA.id, 1, 2],
    ]
  );

  // /api/stats and /api/health reflect comment totals
  const stats = await (await mf.dispatchFetch("https://text.test.invalid/api/stats")).json();
  assert.equal(stats.totals.comments, 3);
  assert.equal(stats.zones["events-act2"].comments, 3);
  const health = await (await mf.dispatchFetch("https://text.test.invalid/api/health")).json();
  assert.equal(health.counts.comments, 3);

  // DELETE /api/admin/comments/:id auth & CSRF checks
  assert.equal(
    (await mf.dispatchFetch(`https://text.test.invalid/api/admin/comments/${c1.item.id}`, {method: "DELETE"})).status,
    401
  );

  const cookie = await loginCookie();
  assert.equal(
    (
      await mf.dispatchFetch(`https://text.test.invalid/api/admin/comments/${c1.item.id}`, {
        method: "DELETE",
        headers: {cookie},
      })
    ).status,
    403
  );
  assert.equal(
    (
      await mf.dispatchFetch(`https://text.test.invalid/api/admin/comments/${c1.item.id}`, {
        method: "DELETE",
        headers: {cookie, origin: "https://evil.invalid"},
      })
    ).status,
    403
  );

  // Cookie DELETE with matching Origin succeeds and decrements parent comments_count atomically
  const delC1Res = await mf.dispatchFetch(`https://text.test.invalid/api/admin/comments/${c1.item.id}`, {
    method: "DELETE",
    headers: {cookie, origin: "https://text.test.invalid"},
  });
  assert.equal(delC1Res.status, 200);
  assert.deepEqual(await delC1Res.json(), {
    ok: true,
    deleted: c1.item.id,
    submission_id: subB.id,
    comments_count: 1,
  });

  // Deleting same comment again returns 404
  assert.equal(
    (
      await mf.dispatchFetch(`https://text.test.invalid/api/admin/comments/${c1.item.id}`, {
        method: "DELETE",
        headers: bearerHeaders(),
      })
    ).status,
    404
  );

  // Deleting parent submission subB cascades to BOTH submission_comments AND submission_votes
  const delSubBRes = await mf.dispatchFetch(`https://text.test.invalid/api/admin/submissions/${subB.id}`, {
    method: "DELETE",
    headers: bearerHeaders(),
  });
  assert.equal(delSubBRes.status, 200);
  assert.deepEqual(await delSubBRes.json(), {ok: true, deleted: subB.id});

  const remComments = await db
    .prepare("SELECT COUNT(*) AS n FROM submission_comments WHERE submission_id = ?")
    .bind(subB.id)
    .first();
  const remVotes = await db
    .prepare("SELECT COUNT(*) AS n FROM submission_votes WHERE submission_id = ?")
    .bind(subB.id)
    .first();
  assert.equal(remComments.n, 0);
  assert.equal(remVotes.n, 0);

  // Only subA's 1 comment remains in the database
  const healthAfter = await (await mf.dispatchFetch("https://text.test.invalid/api/health")).json();
  assert.equal(healthAfter.counts.comments, 1);
  assert.equal(healthAfter.counts.total, 1);
});
