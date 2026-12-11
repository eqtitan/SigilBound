#!/bin/bash
# run.sh WORKDIR [physics]: WORKDIR/glb/ID.glb (or ID@label.glb) in, WORKDIR/out/*.json out (leg_check.mjs --poses WORKDIR/out).
# Builds a throwaway Unity project in WORKDIR from the game's own files. UNITY overrides the editor path.
set -e; HERE=$(cd "$(dirname "$0")" && pwd); W=$(cd "$1" && pwd); A=$HERE/../../Assets/Sigilbound; U=${UNITY:-/c/Program Files/Unity/Hub/Editor/6000.0.58f1/Editor/Unity.exe}
mkdir -p "$W/Assets/Editor" "$W/Packages" "$W/out"; rm -rf "$W/Assets/Core"; cp -r "$A/Core" "$W/Assets/Core"; find "$W/Assets/Core" -name "*.asmdef*" -delete
cp "$A/Client/HumanoidRig.cs" "$A/Client/BodyPhysics.cs" "$A/Client/LegFloorRig.cs" "$HERE/Assets/Stubs.cs" "$W/Assets/"; cp "$HERE/Assets/Editor/PoseBox.cs" "$A/Editor/HumanoidClipBaker.cs" "$W/Assets/Editor/"
echo '{"dependencies":{"com.unity.modules.animation":"1.0.0","com.unity.modules.physics":"1.0.0","com.unity.modules.jsonserialize":"1.0.0"}}' > "$W/Packages/manifest.json"
[ "$2" = physics ] && node "$HERE/mesh.mjs" "$W/glb" && export PB_PHYSICS=1
"$U" -batchmode -nographics -projectPath "$(cygpath -w "$W" 2>/dev/null || echo "$W")" -executeMethod PoseBox.Run -logFile "$(cygpath -w "$W" 2>/dev/null || echo "$W")/log.txt" || true
grep -E "POSEBOX|SBPHYS|error CS" "$W/log.txt" | sort -u
