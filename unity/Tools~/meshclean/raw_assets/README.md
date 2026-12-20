# raw_assets

Put downloaded or AI-generated models here (.glb .gltf .obj .fbx, with their textures), then run
`batch_clean.ps1` / `batch_clean.py` from the folder above. Cleaned FBX files go to `unity/Assets/Models/Cleaned/`.

Everything in this folder except this README is git-ignored: raw downloads are working files. Record each model's
licence and source URL in `public/game/models/CREDITS.md` when its cleaned version is committed. A raw source that must
be kept in git belongs in a Codex intake folder's `source/` (`unity/Tools~/artgen/intake/<id>/source/`, Git LFS).
