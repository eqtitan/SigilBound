// Retention and economy model for docs/sigilbound/design/RETENTION.md (PLAN step 156).
// Run: node docs/sigilbound/design/retention-econ.mjs
// Today's numbers are copied from unity/Assets/Sigilbound/Core (GameData.cs, Game.cs, Extras.cs, Trials.cs) on main aa53c8f.
// The proposed numbers are the design's. Everything is an engaged free player's expected income; assumptions are in PROFILES.
// No game code reads this file; when the design is built, Tests~ gets a C# copy of the totals as a guard.

import { fileURLToPath } from 'node:url';
import { resolve as resolvePath } from 'node:path';

const CUR = ['gold', 'essence', 'worn', 'mystic', 'radiant', 'tome'];
const z = () => Object.fromEntries(CUR.map(c => [c, 0]));
const add = (a, b, k = 1) => { for (const c of CUR) a[c] += (b[c] || 0) * k; return a; };
const R = o => Object.assign(z(), o);

// ---------- today (main) ----------
const stageLevel = idx => Math.min(60, Math.round(2 + idx * 0.95));
const stageGold = idx => { const grow = 1 + 0.02 * Math.max(0, idx - 61); return Math.round((200 + stageLevel(idx) * 60) * grow); };
const DAILY_QUESTS = R({ gold: 2000 + 1500 + 3000, worn: 2, mystic: 1 + 1 }); // win, summon, upgrade, titan, all
const LOGIN_CYCLE = [R({ gold: 2000 }), R({ worn: 3 }), R({ gold: 4000 }), R({ mystic: 1 }), R({ gold: 6000, worn: 3 }), R({ mystic: 2 }), R({ radiant: 1 })];
const TITAN = { 0: R({ gold: 500, worn: 1 }), 15000: R({ gold: 1500, worn: 2, mystic: 1 }), 40000: R({ gold: 3000, worn: 3, mystic: 1 }), 80000: R({ gold: 6000, worn: 3, mystic: 2 }), 140000: R({ gold: 10000, worn: 4, mystic: 3, radiant: 1 }) };
const ARENA_WEEK = { none: z(), Bronze: R({ gold: 5000, worn: 1 }), Silver: R({ gold: 10000, worn: 2 }), Gold: R({ gold: 18000, worn: 2, mystic: 1, tome: 1 }), Platinum: R({ gold: 30000, worn: 3, mystic: 2, tome: 2 }) };
const vaultGold = f => Math.round(1500 * Math.pow(f + 1, 1.5));
const trialEssence = f => 5 + f * 3;

// Reference players (assumptions, not measurements: the game has no telemetry). "wins" = campaign/Hard replays per day.
const PROFILES = {
  'Week 1 (day 1-7)': { stage: 15, titan: 0, vault: 1, trial: 1, dungeonRuns: 2, arena: 'none', wins: 25, firstClears: 6, hardClears: 0, renownDay: 3, weeklyDone: 5, monthlyDone: 0 },
  'Month 1 (day 30)': { stage: 45, titan: 15000, vault: 5, trial: 5, dungeonRuns: 3, arena: 'Silver', wins: 30, firstClears: 1, hardClears: 1, renownDay: 30, weeklyDone: 8, monthlyDone: 7 },
  'Month 3 (day 90)': { stage: 80, titan: 80000, vault: 9, trial: 9, dungeonRuns: 3, arena: 'Gold', wins: 30, firstClears: 0.2, hardClears: 0.5, renownDay: 90, weeklyDone: 8, monthlyDone: 7 },
};

function todayDaily(p) {
  const d = z();
  add(d, DAILY_QUESTS);
  for (const r of LOGIN_CYCLE) add(d, r, 1 / 7);
  add(d, TITAN[p.titan], 3);
  d.gold += vaultGold(p.vault) * p.dungeonRuns;
  d.essence += trialEssence(p.trial) * p.dungeonRuns;
  add(d, ARENA_WEEK[p.arena], 1 / 7);
  d.gold += stageGold(p.stage) * p.wins;
  // first clears: 1 Worn each, boss (1 in 6) 1 Mystic and triple gold; every 18th stage 1 Radiant
  d.worn += p.firstClears; d.mystic += p.firstClears / 6; d.radiant += p.firstClears / 18;
  d.worn += p.hardClears; d.mystic += p.hardClears / 6; d.tome += p.hardClears / 6;
  return d;
}

// ---------- proposed ----------
// 1. Weekly quests (reset Monday 00:00 UTC, Js.WeekKey, same as the arena week)
const WEEKLY = [
  { id: 'w_daily5', name: 'Finish all daily quests on 5 days', goal: 5, r: R({ mystic: 2, gold: 10000 }) },
  { id: 'w_win50', name: 'Win 50 battles', goal: 50, r: R({ gold: 15000, worn: 3 }) },
  { id: 'w_summon15', name: 'Summon 15 heroes', goal: 15, r: R({ worn: 3, mystic: 1 }) },
  { id: 'w_gear15', name: 'Upgrade gear 15 times', goal: 15, r: R({ gold: 15000 }) },
  { id: 'w_titan10', name: 'Challenge the Titan 10 times', goal: 10, r: R({ mystic: 1 }) },
  { id: 'w_dungeon9', name: 'Win 9 dungeon runs', goal: 9, r: R({ tome: 1 }), unlock: 'stage 6' },
  { id: 'w_arena15', name: 'Fight 15 arena battles', goal: 15, r: R({ mystic: 1, gold: 10000 }), unlock: 'stage 12' },
  { id: 'w_all', name: 'Finish all weekly quests', goal: 7, r: R({ mystic: 2, tome: 1, gold: 20000 }) },
];
// 2. Monthly quests (reset on the 1st, 00:00 UTC)
const MONTHLY = [
  { id: 'm_daily20', name: 'Finish all daily quests on 20 days', goal: 20, r: R({ radiant: 1, mystic: 2 }) },
  { id: 'm_weekly3', name: 'Finish all weekly quests 3 times', goal: 3, r: R({ mystic: 2, tome: 2 }) },
  { id: 'm_win200', name: 'Win 200 battles', goal: 200, r: R({ gold: 50000, mystic: 2 }) },
  { id: 'm_summon60', name: 'Summon 60 heroes', goal: 60, r: R({ mystic: 3 }) },
  { id: 'm_rankup3', name: 'Rank up heroes 3 times', goal: 3, r: R({ tome: 2 }) },
  { id: 'm_dungeon30', name: 'Win 30 dungeon runs', goal: 30, r: R({ tome: 2, essence: 150 }) },
  { id: 'm_all', name: 'Finish all monthly quests', goal: 6, r: R({ radiant: 1, tome: 2 }) },
];
// 3. Login calendar: counts days logged in (not a streak), pages of 30. Base page below; milestone heroes replace the cell.
const WEEK_ROW = [R({ gold: 3000 }), R({ worn: 3 }), R({ gold: 5000 }), R({ mystic: 1 }), R({ gold: 6000, worn: 2 }), R({ mystic: 2 }), R({ radiant: 1 })];
const PAGE = [...WEEK_ROW, ...WEEK_ROW, ...WEEK_ROW, ...WEEK_ROW, R({ tome: 1, gold: 10000 }), R({ radiant: 1, tome: 1 })];
const MILESTONES = [ // day -> hero (rarity, natural stars = rarity + 1)
  { day: 7, hero: 'selene', name: 'Selene Tidewhisper', rarity: 'Epic' },
  { day: 30, hero: 'lucan', name: 'Lucan Brightshield', rarity: 'Epic' },
  { day: 60, hero: 'seraphine', name: 'Seraphine of the Seventh Bell', rarity: 'Legendary' },
  { day: 90, hero: 'ulfgar', name: 'Ulfgar Stormwall', rarity: 'Legendary' },
  { day: 120, hero: 'azura', name: 'Azura Deepstar', rarity: 'Legendary' },
];
// 4a. Renown (account level). XP to the next level = 150 + 25 * level. A reward every 5 levels.
const renownToNext = L => 150 + 25 * L;
const RENOWN_SRC = { dailyQuest: 10, dailyAll: 20, login: 10, weeklyQuest: 25, weeklyAll: 50, monthlyQuest: 60, monthlyAll: 120, firstClear: 15, firstClearBoss: 40, hardClear: 20, win: 2, winCapPerDay: 30 };
const RENOWN_REWARDS = {
  5: R({ worn: 5 }), 10: R({ tome: 1, gold: 10000 }), 15: R({ mystic: 2 }), 20: R({ tome: 1, worn: 5 }), 25: R({ radiant: 1 }),
  30: R({ mystic: 3 }), 35: R({ tome: 2 }), 40: R({ gold: 30000, mystic: 3 }), 45: R({ tome: 2 }), 50: R({ radiant: 2 }),
  55: R({ mystic: 4 }), 60: R({ tome: 2, gold: 40000 }), 65: R({ mystic: 4 }), 70: R({ tome: 3 }), 75: R({ radiant: 2 }),
  80: R({ mystic: 5 }), 85: R({ tome: 3 }), 90: R({ gold: 60000, mystic: 5 }), 95: R({ tome: 3 }), 100: R({ radiant: 3, tome: 3 }),
};
const RENOWN_AFTER_100 = R({ mystic: 2, tome: 1 }); // every 5 levels past 100, forever
// 4b. Market: 6 slots, refreshed at 00:00, 08:00 and 16:00 UTC, plus 1 free refresh a day (more refreshes cost gold:
// 10k, 20k, 40k... reset daily). Each slot rolls one offer by weight; each offer can be bought once.
const MARKET = [
  { id: 'worn2', item: '2 Worn Shards', price: { gold: 10000 }, w: 28, give: R({ worn: 2 }) },
  { id: 'mystic', item: '1 Mystic Shard', price: { gold: 75000 }, w: 6, give: R({ mystic: 1 }) },
  { id: 'tome', item: '1 Skill Tome', price: { gold: 80000 }, w: 2, give: R({ tome: 1 }) },
  { id: 'radiant', item: '1 Radiant Shard', price: { essence: 1000 }, w: 1, give: R({ radiant: 1 }) },
  { id: 'gear4', item: 'Heroic gear (random slot and set)', price: { gold: 20000 }, w: 25, give: z() },
  { id: 'gear5', item: 'Mythic gear (random slot and set)', price: { gold: 60000 }, w: 8, give: z() },
  { id: 'rare', item: 'A random Rare hero', price: { gold: 15000 }, w: 23, give: z(), heroes: { rare: 1 } },
  { id: 'epic', item: 'A random Epic hero', price: { essence: 150 }, w: 3, give: z(), heroes: { epic: 1 } },
  { id: 'essence', item: '40 Essence', price: { gold: 25000 }, w: 5, give: R({ essence: 40 }) },
];
const MARKET_VIEWS_PER_DAY = 4, MARKET_SLOTS = 6;
// 5. Limited event ("Hunt"), one every 28 days. Phase 1: 7 login days in a 21-day window gives the featured Legendary.
const HUNT_PHASE1 = [R({ gold: 10000 }), R({ worn: 3 }), R({ mystic: 1 }), R({ gold: 20000 }), R({ mystic: 2 }), R({ tome: 1 })]; // day 7 = the hero
// Phase 2: a points track over 21 days. Hunt Sigils and Hunt Tomes work on the featured hero only.
const HUNT_POINTS = [ // per day for an engaged player, with caps
  { what: 'Win a battle with the featured hero in the team', pts: 2, cap: 40, perDay: 20 },
  { what: 'Finish all daily quests', pts: 20, cap: 20, perDay: 1 },
  { what: 'Summon a hero', pts: 2, cap: 20, perDay: 4 },
  { what: 'Titan try with the featured hero', pts: 10, cap: 30, perDay: 3 },
  { what: 'Win a dungeon run with the featured hero', pts: 5, cap: 45, perDay: 9 },
  { what: 'Win an arena fight with the featured hero', pts: 5, cap: 25, perDay: 3 },
  { what: 'Upgrade gear', pts: 1, cap: 10, perDay: 5 },
];
const HUNT_TRACK = [ // points -> reward
  [100, { gold: 20000 }], [250, { huntTome: 2 }], [450, { huntSigil: 2 }], [700, { gold: 40000, worn: 5 }],
  [950, { huntSigil: 2 }], [1200, { huntTome: 3 }], [1500, { mystic: 3 }], [1800, { huntTome: 3 }],
  [2100, { huntSigil: 2 }], [2400, { huntTome: 2, gold: 60000 }], [2700, { huntSigil: 3 }], [3000, { radiant: 1, huntTome: 2 }],
];

// ---------- helpers ----------
const ratio = (a, b) => (b <= 1e-9 ? (a > 0 ? 'new' : '-') : fmt(a / b) + 'x');
const fmt = n => !isFinite(n) ? 'never' : (Math.abs(n) >= 1000 ? Math.round(n).toLocaleString('en-US') : (Math.round(n * 100) / 100).toString());
const row = (label, o) => `| ${label} | ${CUR.map(c => fmt(o[c])).join(' | ')} |`;
const head = first => `| ${first} | Gold | Essence | Worn | Mystic | Radiant | Tome |\n|---|---|---|---|---|---|---|`;
const sum = list => list.reduce((a, q) => add(a, q.r), z());

function renownPerDay(p) {
  const wins = Math.min(RENOWN_SRC.winCapPerDay, p.wins) * RENOWN_SRC.win;
  const clears = p.firstClears * (5 / 6 * RENOWN_SRC.firstClear + 1 / 6 * RENOWN_SRC.firstClearBoss) + p.hardClears * RENOWN_SRC.hardClear;
  const daily = 4 * RENOWN_SRC.dailyQuest + RENOWN_SRC.dailyAll + RENOWN_SRC.login;
  const weekly = (Math.min(7, p.weeklyDone) * RENOWN_SRC.weeklyQuest + (p.weeklyDone >= 8 ? RENOWN_SRC.weeklyAll : 0)) / 7;
  const monthly = (Math.min(6, p.monthlyDone) * RENOWN_SRC.monthlyQuest + (p.monthlyDone >= 7 ? RENOWN_SRC.monthlyAll : 0)) / 30;
  return wins + clears + daily + weekly + monthly;
}
const renownTotal = L => { let t = 0; for (let l = 1; l < L; l++) t += renownToNext(l); return t; };
function renownRewardsBetween(a, b) { const r = z(); for (let L = a + 1; L <= b; L++) if (L % 5 === 0) add(r, L <= 100 ? RENOWN_REWARDS[L] : RENOWN_AFTER_100); return r; }

function marketDaily(p, todayIncome) {
  // Expected offers seen per day; the player buys every shard/tome/hero offer they can afford, spending at most 60% of
  // their gold income and all their essence income. Gear and 40-essence offers are skipped in the model.
  const totalW = MARKET.reduce((a, m) => a + m.w, 0), seen = MARKET_VIEWS_PER_DAY * MARKET_SLOTS;
  let goldBudget = todayIncome.gold * 0.6, essBudget = todayIncome.essence;
  const got = z(), spent = z(), heroes = { rare: 0, epic: 0 };
  for (const id of ['mystic', 'tome', 'radiant', 'epic', 'worn2', 'rare']) {
    const m = MARKET.find(x => x.id === id); let n = seen * m.w / totalW;
    if (m.price.gold) { n = Math.min(n, goldBudget / m.price.gold); goldBudget -= n * m.price.gold; spent.gold += n * m.price.gold; }
    if (m.price.essence) { n = Math.min(n, essBudget / m.price.essence); essBudget -= n * m.price.essence; spent.essence += n * m.price.essence; }
    add(got, m.give, n); if (m.heroes) for (const k in m.heroes) heroes[k] += n * m.heroes[k];
  }
  return { got, spent, heroes };
}

// Expected shards per Legendary (rate p, hard pity n): sum_{k<n} (1-p)^k
const perLeg = (p, n) => (1 - Math.pow(1 - p, n)) / p;
const legPerDay = d => d.mystic / perLeg(0.025, 60) + d.radiant / perLeg(0.15, 10);
// Rare-equivalent fodder (one 2-star hero) per shard: a Common needs a second Common to reach 2 stars; an Epic is 3 rare-eq.
const fodderPerDay = (d, heroes = { rare: 0, epic: 0 }) => d.worn * (0.70 / 2 + 0.27 + 0.03 * 3) + d.mystic * (0.825 + 0.15 * 3) + d.radiant * (0.85 * 3) + heroes.rare + heroes.epic * 3;

// Full upgrade of a Legendary (4 stars, level 1) to 6 stars, level 60, three skills at Lv 5.
const xpTo = L => { let t = 0; for (let l = 1; l < L; l++) t += 50 + l * l * 12; return t; };
function fodderCost() { // gold and rare-eq to make one s-star fodder from 2-star heroes
  const G = { 2: 0 }, H = { 2: 1 };
  for (let s = 3; s <= 5; s++) { G[s] = G[s - 1] * s + xpTo(10 * (s - 1)) / 2 + 2000 * (s - 1); H[s] = H[s - 1] * s; }
  return { G, H };
}
function fullUpgrade() {
  const { G, H } = fodderCost();
  const train = xpTo(40) / 2 + (xpTo(50) - xpTo(40)) / 2 + (xpTo(60) - xpTo(50)) / 2;
  const rankGold = 2000 * 4 + 2000 * 5;
  return { train, rankGold, fodderGold: 4 * G[4] + 5 * G[5], fodderHeroes: 4 * H[4] + 5 * H[5], tomes: 3 * (1 + 2 + 3 + 4) };
}

// ---------- report ----------
const out = [];
const P = s => out.push(s);
P('# Retention economy model output\n');
P('Generated by `node docs/sigilbound/design/retention-econ.mjs`. Expected values for an engaged free player.\n');

const weeklySum = sum(WEEKLY), monthlySum = sum(MONTHLY), pageSum = PAGE.reduce((a, r) => add(a, r), z());
P('## Reward table totals\n');
P(head('Block'));
P(row('Daily quests (today, per day)', DAILY_QUESTS));
P(row('Login cycle (today, per 7 days)', LOGIN_CYCLE.reduce((a, r) => add(a, r), z())));
P(row('Weekly quests (all 8, per week)', weeklySum));
P(row('Monthly quests (all 7, per month)', monthlySum));
P(row('Login calendar page (30 days, no hero)', pageSum));
P(row('Renown rewards, levels 5-100', renownRewardsBetween(0, 100)));
P(row('Hunt phase 1 (days 1-6; day 7 = hero)', HUNT_PHASE1.reduce((a, r) => add(a, r), z())));
const trackGeneric = z(); let sig = 0, htome = 0;
for (const [, r] of HUNT_TRACK) { add(trackGeneric, r); sig += r.huntSigil || 0; htome += r.huntTome || 0; }
P(row(`Hunt phase 2 track (+ ${sig} Hunt Sigils, ${htome} Hunt Tomes)`, trackGeneric));
P('');

const huntPtsDay = HUNT_POINTS.reduce((a, h) => a + Math.min(h.cap, h.pts * h.perDay), 0);
const huntPtsMax = HUNT_POINTS.reduce((a, h) => a + h.cap, 0);

const fu = fullUpgrade();
P('## Income per currency, today vs with the retention layer\n');
const summary = [];
for (const [name, p] of Object.entries(PROFILES)) {
  const today = todayDaily(p);
  const after = add(z(), today);
  // swap the 7-day login cycle for the calendar page
  for (const r of LOGIN_CYCLE) add(after, r, -1 / 7);
  add(after, pageSum, 1 / 30);
  // weekly / monthly (week 1 players finish 5 of 8 weekly quests: no arena, no all-bonus)
  const wk = p.weeklyDone >= 8 ? weeklySum : WEEKLY.filter(q => !['w_arena15', 'w_all', 'w_dungeon9'].includes(q.id)).slice(0, p.weeklyDone).reduce((a, q) => add(a, q.r), z());
  add(after, wk, 1 / 7);
  if (p.monthlyDone >= 7) add(after, monthlySum, 1 / 30);
  // renown: rewards earned per day around this point of the game
  const rd = renownPerDay(p);
  let L = 1; while (renownTotal(L + 1) <= rd * p.renownDay * 1.0 + (p.renownDay < 8 ? 0 : 0)) L++;
  const L30 = (() => { let l = 1; while (renownTotal(l + 1) <= rd * (p.renownDay + 30)) l++; return l; })();
  add(after, renownRewardsBetween(L, L30), 1 / 30);
  // market
  const income = add(z(), after); // before the market and the Hunt
  const mk = marketDaily(p, after);
  add(after, mk.got); after.gold -= mk.spent.gold; after.essence -= mk.spent.essence;
  // hunt: one event per 28 days; phase 2 by points per day over 21 days
  const huntPts = huntPtsDay * 21; const huntGot = z(); let hs = 0, ht = 0;
  for (const [pts, r] of HUNT_TRACK) if (pts <= huntPts) { add(huntGot, r); hs += r.huntSigil || 0; ht += r.huntTome || 0; }
  add(huntGot, HUNT_PHASE1.reduce((a, r) => add(a, r), z()));
  add(after, huntGot, 1 / 28);
  P(`### ${name}\n`);
  P(`Assumes stage ${p.stage} (level ${stageLevel(p.stage)}), Titan tier ${p.titan.toLocaleString('en-US')}+, dungeon floor ${p.vault + 1}, arena ${p.arena}, ${p.wins} wins a day. Renown about ${Math.round(rd)} a day (account level ${L} at this point). Market spend: ${fmt(mk.spent.gold)} gold and ${fmt(mk.spent.essence)} essence a day.\n`);
  P(head('Per day / week / month'));
  const huntDay = add(z(), huntGot, 1 / 28);
  P(row('Today, per day', today)); P(row('With retention, income per day (no market)', add(add(z(), income), huntDay)));
  P(row('Market: bought per day', mk.got)); P(row('Market: paid per day', add(z(), mk.spent, -1)));
  P(row('With retention, net per day', after));
  P(row('Today, per week', add(z(), today, 7))); P(row('With retention, per week', add(z(), after, 7)));
  P(row('Today, per month (30 d)', add(z(), today, 30))); P(row('With retention, per month', add(z(), after, 30)));
  P('');
  const lt = legPerDay(today), la = legPerDay(after), ft = fodderPerDay(today), fa = fodderPerDay(after, mk.heroes);
  P(`- Legendaries from shards: ${fmt(lt * 30)} a month today, ${fmt(la * 30)} with retention (plus ${fmt(30 / 28)} Hunt hero a month and calendar heroes).`);
  P(`- Rank-up fodder (2-star hero equivalents): ${fmt(ft)} a day today, ${fmt(fa)} with retention (market Rare heroes ${fmt(mk.heroes.rare)}/day).`);
  P(`- Skill Tomes: ${fmt(today.tome * 30)} a month today, ${fmt(after.tome * 30)} with retention (plus ${ht} Hunt Tomes a Hunt).`);
  P(`- Hunt phase 2: about ${huntPtsDay} points a day (cap ${huntPtsMax}), ${huntPts} over 21 days: ${hs} of ${sig} Hunt Sigils, ${ht} of ${htome} Hunt Tomes.\n`);
  summary.push({ name, today, after, ft, fa, lt, la, mk });
}

P('## Time to a fully upgraded Legendary (4-star L1 to 6-star L60, three skills at Lv 5)\n');
P(`Needs ${fmt(fu.train)} gold of training, ${fmt(fu.rankGold)} rank-up gold, ${fu.fodderHeroes} two-star fodder heroes plus ${fmt(fu.fodderGold)} gold to raise them, and ${fu.tomes} Skill Tomes.\n`);
P('| Player | Today: days (fodder / gold / tomes) | With retention, any hero | Hunt hero with the full track |\n|---|---|---|---|');
for (const s of summary) {
  const goldNeed = fu.train + fu.rankGold + fu.fodderGold;
  const dT = [fu.fodderHeroes / s.ft, goldNeed / s.today.gold, s.today.tome > 0 ? fu.tomes / s.today.tome : Infinity];
  const dA = [fu.fodderHeroes / s.fa, goldNeed / Math.max(1, s.after.gold), fu.tomes / Math.max(1e-9, s.after.tome)];
  // Hunt: 9 sigils replace all fodder; 14 Hunt Tomes cover 14 of 30 skill levels; training and rank gold remain
  const huntDays = Math.max(21, (fu.train + fu.rankGold) / Math.max(1, s.after.gold), (fu.tomes - htome) / Math.max(1e-9, s.after.tome));
  P(`| ${s.name} | ${fmt(Math.max(...dT))} (${dT.map(fmt).join(' / ')}) | ${fmt(Math.max(...dA))} (${dA.map(fmt).join(' / ')}) | ${fmt(huntDays)} |`);
}
P('');

P('## Time to each calendar milestone hero\n');
P('The calendar counts days logged in, not a streak. Days below are "logged in on N different days".\n');
P('| Day | Hero | Rarity | Daily player | Player who logs in 5 days a week |\n|---|---|---|---|---|');
for (const m of MILESTONES) P(`| ${m.day} | ${m.name} | ${m.rarity} | day ${m.day} | about day ${Math.ceil(m.day * 7 / 5)} |`);
P('');

P('## Renown (account level) pace\n');
P('| Level | Renown needed (total) | Days at 300/day (week 1 pace) | Days at the month-1 pace |\n|---|---|---|---|');
const mid = renownPerDay(PROFILES['Month 1 (day 30)']);
for (const L of [5, 10, 20, 30, 50, 75, 100]) P(`| ${L} | ${fmt(renownTotal(L))} | ${fmt(renownTotal(L) / 300)} | ${fmt(renownTotal(L) / mid)} |`);
P('');

// ---------- build stages: before and after (each stage quotes its own change; RETENTION.md section 8) ----------
// R1 adds the weekly and monthly quests; R2 swaps the 7-day login cycle for the calendar page and adds Renown level
// rewards (calendar heroes are counted apart: 5 heroes over 120 login days). Market and Hunts (R3, R4) are left out.
function stageDaily(p, stage) {
  const d = todayDaily(p);
  if (stage >= 1) {
    const wk = p.weeklyDone >= 8 ? weeklySum : WEEKLY.filter(q => !['w_arena15', 'w_all', 'w_dungeon9'].includes(q.id)).slice(0, p.weeklyDone).reduce((a, q) => add(a, q.r), z());
    add(d, wk, 1 / 7);
    if (p.monthlyDone >= 7) add(d, monthlySum, 1 / 30);
  }
  if (stage >= 2) {
    for (const r of LOGIN_CYCLE) add(d, r, -1 / 7);
    add(d, pageSum, 1 / 30);
    const rd = renownPerDay(p);
    let L = 1; while (renownTotal(L + 1) <= rd * p.renownDay) L++;
    let L30 = 1; while (renownTotal(L30 + 1) <= rd * (p.renownDay + 30)) L30++;
    add(d, renownRewardsBetween(L, L30), 1 / 30);
  }
  return d;
}
// Pillar 4 (ORG.md: "the economy sim shows a free player a power step every session"; proposed ECONOMY_STANDARD 2):
// steps a free player can afford per session, 3 sessions a day. Gold buys hero levels (training, 2 XP a gold, at the
// stage level); Tomes buy skill levels (2.5 Tomes each on average); shards buy new Rare-or-better heroes (a Mystic or
// Radiant summon always is; a Worn summon 30% of the time). Gold steps always pass, so the scarce steps are shown too.
const SESSIONS = 3;
function powerSteps(p, d) {
  const L = stageLevel(p.stage), levelGold = (50 + L * L * 12) / 2;
  const scarce = d.tome / 2.5 + d.mystic + d.radiant + d.worn * 0.3;
  return { all: (d.gold / levelGold + scarce) / SESSIONS, scarce: scarce / SESSIONS };
}
P('## Build stages: before and after (per day, market and Hunts left out)\n');
P('Stage R2 (login calendar and Renown) against the build before it (R1: weekly and monthly quests on top of today). Calendar heroes come on top: Selene and Lucan in the first 30 login days, three Legendaries by day 120.\n');
P('| Player | Build | Gold | Essence | Worn | Mystic | Radiant | Tome | Power steps a session (scarce only) |\n|---|---|---|---|---|---|---|---|---|');
for (const [name, p] of Object.entries(PROFILES)) {
  for (const [label, st] of [['today (no retention)', 0], ['before R2 (R1 built)', 1], ['after R2', 2]]) {
    const d = stageDaily(p, st), ps = powerSteps(p, d);
    P(`| ${st === 0 ? name : ''} | ${label} | ${CUR.map(c => fmt(d[c])).join(' | ')} | ${fmt(ps.all)} (${fmt(ps.scarce)}) |`);
  }
  const b = stageDaily(p, 1), a = stageDaily(p, 2);
  P(`| | R2 change | ${CUR.map(c => (a[c] - b[c] >= 0 ? '+' : '') + fmt(a[c] - b[c])).join(' | ')} | Mystic ${ratio(a.mystic, b.mystic)}, Radiant ${ratio(a.radiant, b.radiant)}, Tome ${ratio(a.tome, b.tome)} |`);
}
P('');
const p4 = Object.entries(PROFILES).map(([n, p]) => [n, powerSteps(p, stageDaily(p, 2))]);
P(`Pillar 4 check (after R2): ${p4.every(([, s]) => s.all >= 1) ? 'PASS' : 'FAIL'}, every reference player affords at least one power step a session (${p4.map(([n, s]) => `${n.split(' (')[0]} ${fmt(s.all)}`).join(', ')}); scarce-currency steps a session: ${p4.map(([, s]) => fmt(s.scarce)).join(' / ')}.\n`);

P('## Pace check: scarce-currency income ratio (with retention / today)\n');
P('| Player | Mystic | Radiant | Tome | Fodder | Legendaries |\n|---|---|---|---|---|---|');
for (const s of summary) P(`| ${s.name} | ${ratio(s.after.mystic, s.today.mystic)} | ${ratio(s.after.radiant, s.today.radiant)} | ${ratio(s.after.tome, s.today.tome)} | ${ratio(s.fa, s.ft)} | ${ratio(s.la, s.lt)} |`);
P('');
// liveops-econ.mjs imports the per-profile results; run directly, this prints the report as before.
export const SUMMARY = summary;
export { PROFILES };
if (process.argv[1] && fileURLToPath(import.meta.url) === resolvePath(process.argv[1])) console.log(out.join('\n'));
