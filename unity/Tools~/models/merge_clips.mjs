// Merges hand-authored hero clips (blenderforge/make_hero_clips.py output) into the shared clip file, leaving every other
// clip's data exactly as it was (no Blender round trip of the shared clips; L-numbered lesson in the brain).
//
//   node merge_clips.mjs BASE.glb CLIPS.glb OUT.glb [prefix=Sig_]
//
// Animations in BASE whose names start with the prefix are replaced by CLIPS' animations with that prefix; channels are
// re-targeted to BASE's nodes by name. Key values are copied as they are.
import { NodeIO } from '@gltf-transform/core';

const [base, clips, out, pre = 'prefix=Sig_'] = process.argv.slice(2);
const prefix = pre.replace(/^prefix=/, '');
if (!base || !clips || !out) { console.error('usage: node merge_clips.mjs BASE.glb CLIPS.glb OUT.glb [prefix=Sig_]'); process.exit(2); }
const io = new NodeIO();
const doc = await io.read(base), src = await io.read(clips);
const root = doc.getRoot(), buf = root.listBuffers()[0];
const nodes = new Map(root.listNodes().map((n) => [n.getName(), n]));
let removed = 0, added = 0, channels = 0;
for (const a of root.listAnimations()) if (a.getName().startsWith(prefix)) {
  for (const s of a.listSamplers()) { s.getInput()?.dispose(); s.getOutput()?.dispose(); }
  a.dispose(); removed++;
}
const copyAcc = (acc) => doc.createAccessor().setType(acc.getType()).setArray(acc.getArray().slice()).setBuffer(buf);
for (const a of src.getRoot().listAnimations()) {
  const name = a.getName().replace(/_Armature$/, '');
  if (!name.startsWith(prefix)) continue;
  const na = doc.createAnimation(name); const inputs = new Map();
  for (const ch of a.listChannels()) {
    const target = nodes.get(ch.getTargetNode()?.getName());
    if (!target) continue;
    const s = ch.getSampler(), inAcc = s.getInput();
    if (!inputs.has(inAcc)) inputs.set(inAcc, copyAcc(inAcc));
    const ns = doc.createAnimationSampler().setInput(inputs.get(inAcc)).setOutput(copyAcc(s.getOutput())).setInterpolation(s.getInterpolation());
    na.addSampler(ns).addChannel(doc.createAnimationChannel().setTargetNode(target).setTargetPath(ch.getTargetPath()).setSampler(ns));
    channels++;
  }
  added++;
}
await io.write(out, doc);
console.log(`[merge] ${base} + ${clips}: removed ${removed}, added ${added} ${prefix}* clips (${channels} channels) -> ${out}`);
