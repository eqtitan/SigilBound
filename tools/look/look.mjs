#!/usr/bin/env node
// See your change in the real game in about a minute, without a CI build. Usage and limits: tools/look/README.md
//   node tools/look/look.mjs home heroes battle:03-2 victory --out /tmp/look
import { execFileSync, spawn } from 'node:child_process';
import { createHash } from 'node:crypto';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { SHAPES, parseArgs, hookSource, resourceRewrite, commitOf, split } from './look-core.mjs';

const here = path.dirname(fileURLToPath(import.meta.url));
const o = parseArgs(process.argv.slice(2));
if (o.help || !o.stops.length) { console.log(fs.readFileSync(path.join(here, 'README.md'), 'utf8')); process.exit(o.help ? 0 : 2); }
const src = path.resolve(o.src ?? path.join(here, '../..'));
const cache = process.env.SB_LOOK_CACHE ?? path.join(os.homedir(), '.cache/sigilbound-look');
const out = path.resolve(o.out);
const sh = (cmd, args, opt = {}) => execFileSync(cmd, args, { encoding: 'utf8', maxBuffer: 1 << 28, ...opt });
const t0 = Date.now(); const say = m => console.log(`[${((Date.now() - t0) / 1000).toFixed(0)}s] ${m}`);
for (const [cmd, how] of [['dotnet', 'apt-get update && apt-get install -y dotnet-sdk-8.0'], ['xvfb-run', 'apt-get install -y xvfb'], ['unzip', 'apt-get install -y unzip'], ['ffmpeg', 'apt-get install -y ffmpeg']])
  try { sh('which', [cmd]); } catch { console.error(`${cmd} is missing: ${how}`); process.exit(2); }

// 1. The player: a released Linux build, kept per commit.
function player() {
  if (fs.existsSync(o.player)) return { dir: path.resolve(o.player), commit: o.playerCommit ?? null };
  const tag = `unity-${o.player}`, api = JSON.parse(sh('gh', ['api', `repos/eqtitan/SigilBound/releases/tags/${tag}`]));
  const asset = api.assets.find(a => a.name === 'Sigilbound-Linux.zip'), commit = commitOf(api.body);
  if (!asset || !commit) throw new Error(`${tag}: no Linux build or no commit in its notes: ${api.body}`);
  const dir = path.join(cache, 'players', `${commit}-${asset.id}`);
  if (!fs.existsSync(path.join(dir, 'ok'))) {
    say(`downloading the ${tag} player (${commit})`);
    fs.rmSync(dir, { recursive: true, force: true }); fs.mkdirSync(dir, { recursive: true });
    sh('curl', ['-fsSL', '-o', path.join(dir, 'p.zip'), asset.browser_download_url]);
    sh('unzip', ['-q', path.join(dir, 'p.zip'), '-d', dir]); fs.rmSync(path.join(dir, 'p.zip')); fs.writeFileSync(path.join(dir, 'ok'), '');
  }
  return { dir: path.join(dir, 'Sigilbound-Linux'), commit };
}

// 2. The branch's Core and Client, compiled against that player's own Unity, with Look.cs hooked in. Reused while no source changed.
function walk(d, f = []) { for (const e of fs.readdirSync(d, { withFileTypes: true })) { const p = path.join(d, e.name); e.isDirectory() ? walk(p, f) : f.push(p); } return f; }
function build(managed, playerKey) {
  const root = path.join(src, 'unity/Assets/Sigilbound'), files = ['Core', 'Client'].flatMap(d => walk(path.join(root, d))).filter(f => f.endsWith('.cs')).sort();
  const h = createHash('sha256').update(playerKey);
  for (const f of [...files, path.join(here, 'Look.cs'), path.join(here, 'look-core.mjs'), fileURLToPath(import.meta.url)]) h.update(path.relative(src, f)).update(fs.readFileSync(f));
  const dir = path.join(cache, 'dll', h.digest('hex').slice(0, 16)), done = path.join(dir, 'ok');
  if (fs.existsSync(done)) return dir;
  say('compiling Core and Client');
  fs.rmSync(dir, { recursive: true, force: true });
  for (const f of files) {
    const to = path.join(dir, 'src', path.relative(root, f)); fs.mkdirSync(path.dirname(to), { recursive: true });
    let s = fs.readFileSync(f, 'utf8');
    if (f.endsWith('Client/ShotsMode.cs')) s = hookSource(s);
    if (f.includes('/Client/')) s = resourceRewrite(s);
    fs.writeFileSync(to, s);
  }
  fs.copyFileSync(path.join(here, 'Look.cs'), path.join(dir, 'src/Client/Look.cs'));
  const proj = (name, extra, refs) => `<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>netstandard2.1</TargetFramework><LangVersion>9.0</LangVersion><AssemblyName>${name}</AssemblyName><EnableDefaultCompileItems>false</EnableDefaultCompileItems><GenerateAssemblyInfo>false</GenerateAssemblyInfo><Optimize>true</Optimize><DebugType>none</DebugType><AllowUnsafeBlocks>true</AllowUnsafeBlocks><NoWarn>CS0649;CS0414;CS0618;CS0169;CS1998;CS0436;CS0162;MSB3277</NoWarn><DefineConstants>UNITY_STANDALONE;UNITY_STANDALONE_LINUX;UNITY_6000_0_OR_NEWER;SB_URP;SB_GLTFAST;SB_KTX</DefineConstants></PropertyGroup><ItemGroup>${extra}</ItemGroup><ItemGroup>${refs}</ItemGroup></Project>`;
  const ref = p => `<Reference Include="${p}" Private="false" />`;
  const engine = fs.readdirSync(managed).filter(f => /^(UnityEngine.*|Unity\..*|glTFast|Ktx)\.dll$/.test(f)).map(f => ref(path.join(managed, f))).join('');
  for (const d of ['core', 'client']) fs.mkdirSync(path.join(dir, d));
  fs.writeFileSync(path.join(dir, 'core/core.csproj'), proj('Sigilbound.Core', '<Compile Include="../src/Core/**/*.cs" />', ''));
  fs.writeFileSync(path.join(dir, 'client/client.csproj'), proj('Sigilbound.Client', '<Compile Include="../src/Client/**/*.cs" />', engine + ref(path.join(dir, 'core/out/Sigilbound.Core.dll'))));
  for (const d of ['core', 'client'])
    try { sh('dotnet', ['build', path.join(dir, d, `${d}.csproj`), '-c', 'Release', '-o', path.join(dir, d, 'out'), '-v', 'q', '--nologo'], { env: { ...process.env, DOTNET_CLI_TELEMETRY_OPTOUT: '1', DOTNET_NOLOGO: '1' } }); }
    catch (e) { console.error([...new Set((e.stdout ?? '').split('\n').filter(l => / error /.test(l)))].slice(0, 20).join('\n') || e.stdout || e.message); process.exit(1); }
  fs.writeFileSync(done, '');
  return dir;
}

// 3. Pictures and text under Resources that differ from the player's commit are read from loose files.
function looseResources(commit) {
  const res = 'unity/Assets/Resources', none = { dir: null, note: '' };
  if (!commit) return none;
  const git = (...a) => sh('git', ['-C', src, ...a], { stdio: ['ignore', 'pipe', 'ignore'] });
  try { git('cat-file', '-e', `${commit}^{commit}`); } catch { try { git('fetch', '-q', '--depth=1', 'origin', git('ls-remote', 'origin').split('\n').find(l => l.startsWith(commit))?.slice(0, 40) ?? commit); } catch { return { dir: null, note: `the player's commit ${commit} is not in this clone: changed pictures and text are NOT shown` }; } }
  const names = [...git('diff', '--name-only', '--diff-filter=d', commit, '--', res, 'unity/Assets/StreamingAssets', 'unity/Assets/Sigilbound/Client/Shaders').split('\n'), ...git('ls-files', '-o', '--exclude-standard', '--', res).split('\n')].filter(Boolean);
  const loose = names.filter(n => n.startsWith(res) && /\.(png|jpg|txt|json|csv)$/.test(n)), missed = names.filter(n => !loose.includes(n) && !n.endsWith('.meta'));
  const dir = path.join(cache, 'res', `${process.pid}`);
  for (const n of loose) { const to = path.join(dir, path.relative(res, n)); fs.mkdirSync(path.dirname(to), { recursive: true }); fs.copyFileSync(path.join(src, n), to); }
  return { dir: loose.length ? dir : null, note: `${loose.length} changed pictures and text files loaded loose` + (missed.length ? `; NOT shown, they need a real build: ${missed.slice(0, 8).join(', ')}${missed.length > 8 ? ` and ${missed.length - 8} more` : ''}` : '') };
}

const p = player(), data = path.join(p.dir, 'Sigilbound_Data'), managed = path.join(data, 'Managed');
const dll = build(managed, p.commit ?? p.dir), res = looseResources(p.commit);
if (res.note) say(res.note);
const shape = SHAPES[o.shape]; if (!shape) { console.error(`no shape ${o.shape}: ${Object.keys(SHAPES).join(' ')}`); process.exit(2); }
const k = o.full ? 1 : shape.quick, W = Math.round(shape.w * k), H = Math.round(shape.h * k);
fs.rmSync(path.join(out, 'shots.log'), { force: true }); fs.mkdirSync(out, { recursive: true });

// 4. Run it. Each job is its own copy of the player (links, only the two DLLs are real) with its own settings folder.
async function job(stops, i) {
  const run = fs.mkdtempSync(path.join(os.tmpdir(), 'sblook-')), sub = path.join(run, 'shots');
  try {
    fs.mkdirSync(path.join(run, 'Sigilbound_Data/Managed'), { recursive: true }); fs.mkdirSync(path.join(run, 'home'));
    for (const f of fs.readdirSync(p.dir)) if (f !== 'Sigilbound_Data') f === 'Sigilbound.x86_64' ? fs.copyFileSync(path.join(p.dir, f), path.join(run, f)) : fs.symlinkSync(path.join(p.dir, f), path.join(run, f));
    for (const f of fs.readdirSync(data)) if (f !== 'Managed') fs.symlinkSync(path.join(data, f), path.join(run, 'Sigilbound_Data', f));
    for (const f of fs.readdirSync(managed)) fs.symlinkSync(path.join(managed, f), path.join(run, 'Sigilbound_Data/Managed', f));
    if (o.models) { const d = path.join(run, 'Sigilbound_Data/StreamingAssets'); fs.unlinkSync(d); fs.symlinkSync(path.join(src, 'unity/Assets/StreamingAssets'), d); }
    for (const d of ['core/out/Sigilbound.Core.dll', 'client/out/Sigilbound.Client.dll']) { const to = path.join(run, 'Sigilbound_Data/Managed', path.basename(d)); fs.rmSync(to, { force: true }); fs.copyFileSync(path.join(dll, d), to); }
    fs.chmodSync(path.join(run, 'Sigilbound.x86_64'), 0o755);
    const args = ['-a', '-s', `-screen 0 ${W}x${H}x24`, path.join(run, 'Sigilbound.x86_64'), '-screen-fullscreen', '0', '-screen-width', `${W}`, '-screen-height', `${H}`, '-force-glcore', '-logFile', path.join(run, 'player.log'),
      `-sbShots=${sub}`, `-lookStops=${stops.join(';')}`, `-lookTier=${o.tier}`, `-lookSave=${o.save}`, `-lookPhone=${shape.phone ? 1 : 0}`, `-lookInsetL=${(shape.insetL ?? 0) * k}`, `-lookInsetR=${(shape.insetR ?? 0) * k}`, `-lookDpi=${(shape.dpi ?? 0) * k}`,
      ...(o.team ? [`-lookTeam=${o.team}`] : []), ...(o.endTier ? [`-lookEndTier=${o.endTier}`] : []), ...(o.clock ? [`-lookClock=${o.clock}`] : []), ...(o.chapter ? [`-lookChapter=${o.chapter}`] : []), ...(o.settle ? [`-lookSettle=${o.settle}`] : []), ...(res.dir ? [`-lookRes=${res.dir}`] : [])];
    const code = await new Promise(r => {
      const c = spawn('timeout', ['-k', '5', `${o.timeout}`, 'xvfb-run', ...args], { stdio: 'ignore', env: { ...process.env, HOME: path.join(run, 'home'), XDG_CONFIG_HOME: path.join(run, 'home/.config'), LIBGL_ALWAYS_SOFTWARE: '1', MESA_SHADER_CACHE_DIR: path.join(cache, 'mesa') } });
      c.on('exit', r);
    });
    const log = fs.existsSync(path.join(sub, 'shots.log')) ? fs.readFileSync(path.join(sub, 'shots.log'), 'utf8') : '';
    const plog = fs.existsSync(path.join(run, 'player.log')) ? fs.readFileSync(path.join(run, 'player.log'), 'utf8') : '';
    fs.writeFileSync(path.join(out, `player-${i}.log`), plog); fs.appendFileSync(path.join(out, 'shots.log'), log);
    for (const f of fs.existsSync(sub) ? fs.readdirSync(sub) : []) if (f.endsWith('.png')) fs.copyFileSync(path.join(sub, f), path.join(out, f));
    const films = path.join(sub, 'film');
    for (const f of fs.existsSync(films) ? fs.readdirSync(films) : [])
      sh('ffmpeg', ['-y', '-v', 'error', '-framerate', '30', '-i', path.join(films, f, '%05d.jpg'), '-c:v', 'libx264', '-pix_fmt', 'yuv420p', '-crf', '20', '-vf', 'pad=ceil(iw/2)*2:ceil(ih/2)*2', path.join(out, `${f}.mp4`)]);
    for (const l of log.split('\n').filter(l => /^SBLOOK-(STOP|TOUR)|^SBSTALL/.test(l))) console.log('  ' + l);
    const ex = [...new Set(plog.split('\n').filter(l => /Exception/.test(l) && !/^\s*at /.test(l)))];
    if (ex.length) console.log(`  EXCEPTIONS (player-${i}.log): ${ex.slice(0, 5).join(' || ')}`);
    return /^DONE /m.test(log) && !/ FAILED /.test(log) && !ex.length ? 0 : (console.log(`  job ${i} did not finish cleanly (exit ${code})`), 1);
  } finally { fs.rmSync(run, { recursive: true, force: true }); }
}
say(`${o.stops.length} stops at ${W}x${H} (${o.shape}), ${o.tier}, ${o.save} save, player ${p.commit}`);
const bad = (await Promise.all(split(o.stops, o.jobs).map(job))).reduce((a, b) => a + b, 0);
if (res.dir) fs.rmSync(res.dir, { recursive: true, force: true });
say(`${bad ? 'FAILED' : 'done'}: ${out}`);
process.exit(bad ? 1 : 0);
