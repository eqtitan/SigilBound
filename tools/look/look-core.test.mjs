// node --test tools/look/*.test.mjs : the parts of the fast look that need no player.
import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import { CLOCKS, HOOK, SHAPES, commitOf, hookSource, parseArgs, resourceRewrite, split } from './look-core.mjs';

test('stops and options', () => {
  const o = parseArgs(['home;heroes', 'victory@0.5,1', '--shape=tablet', '--jobs', '2', '--full']);
  assert.deepEqual(o.stops, ['home', 'heroes', 'victory@0.5,1']);
  assert.equal(o.shape, 'tablet'); assert.equal(o.jobs, 2); assert.equal(o.full, true);
  assert.equal(parseArgs(['home']).shape, 'owner');
  assert.equal(parseArgs(['home', '--clock', 'night']).clock, CLOCKS.night); assert.equal(parseArgs(['home', '--clock=6:30']).clock, '6:30');
  assert.throws(() => parseArgs(['home', '--clock', 'late']), /HH:MM/);
  assert.throws(() => parseArgs(['--shpe', 'x']), /unknown option/);
  assert.throws(() => parseArgs(['home', '--out']), /needs a value/);
});

test("the default shape is the owner's phone with its camera hole", () => {
  assert.equal(SHAPES.owner.w, 2340); assert.equal(SHAPES.owner.h, 1080); assert.ok(SHAPES.owner.insetL > 0);
});

test('the hook still fits the game', () => {
  const s = hookSource(fs.readFileSync(new URL('../../unity/Assets/Sigilbound/Client/ShotsMode.cs', import.meta.url), 'utf8'));
  assert.ok(s.indexOf('LookTour()') < s.indexOf(HOOK));
  assert.throws(() => hookSource('nothing here'), /update HOOK/);
});

test('only pictures and text are read loose', () => {
  assert.equal(resourceRewrite('Resources.Load<Texture2D>("a")'), 'LookRes.Load<Texture2D>("a")');
  assert.equal(resourceRewrite('UnityEngine.Resources.Load<TextAsset>("a")'), 'LookRes.Load<TextAsset>("a")');
  for (const same of ['Resources.Load<AudioClip>("a")', 'MyResources.Load<Texture2D>("a")']) assert.equal(resourceRewrite(same), same);
});

test('the player commit and the split over jobs', () => {
  assert.equal(commitOf('Preview of commit c1fcf9b6 (run 1)'), 'c1fcf9b6'); assert.equal(commitOf(null), null);
  assert.deepEqual(split(['a', 'b', 'c'], 2), [['a', 'c'], ['b']]); assert.deepEqual(split(['a'], 4), [['a']]);
});
