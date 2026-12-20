# Art intake

Where ChatGPT Codex (or a person) drops models, textures and animations for Claude to integrate.
The full rules are in `docs/sigilbound/studio/CODEX_WORKFLOW.md`; CI checks them (`tools/intake/check-intake.mjs`).

One folder per asset, named in lower snake_case with a type prefix (`hero_kael`, `prop_brazier`, `anim_kael_attack`):

```
hero_kael/
  manifest.json              copy TEMPLATE.manifest.json and fill it in (licence is required)
  hero_kael.glb              the game format: glTF 2.0 binary, metres, Y up, faces +Z
  hero_kael_BaseColor.png    2048 x 2048, sRGB
  hero_kael_Normal.png       2048 x 2048, OpenGL (+Y green), PNG only
  hero_kael_ORM.png          2048 x 2048, R = occlusion, G = roughness, B = metallic (glTF order)
  hero_kael_Emissive.png     optional
  preview.png                optional render for review (any size)
  source/                    optional .blend .fbx .psd .spp ... (Git LFS; never read by the build)
```

Unity does not import anything here (`Tools~` is hidden from the editor). Claude moves an accepted drop into the
pipeline (`unity/Tools~/artgen/sources/<hero>/`, `unity/Tools~/models/...`), rigs it, adds credits, and proves it in
a real build. The drop folder is deleted in that same PR.
