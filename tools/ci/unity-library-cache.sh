#!/usr/bin/env bash
# Unity Library cache helpers for the android, linux-preview and windows jobs of .github/workflows/sigilbound-unity.yml
# (L079, L219). The Library is Unity's import cache: a stale one only costs import time (Unity reimports what changed),
# so every restore may fall back to an older Library, and a missing one just means a cold import.
#
#   key <platform>          writes base=unity-library-<platform>-v2-<unity version + packages> and key=<base>-<asset tree>
#                           to $GITHUB_OUTPUT. Computed BEFORE Unity runs: a key from hashFiles() at save time drifted
#                           because Unity rewrites project files during a build, so the next restore never matched it.
#   mark                    after a restore: writes unity/Library/.sb-restored. tools/ci/unity-build-why.sh empties a
#                           Library that Unity touched and then died on, so the retry imports from scratch.
#   prune <platform> <key>  deletes main's other unity-library-<platform>- entries: one Library per platform (about
#                           2.6 GB Android + 0.9 GB Linux + 0.8 GB Windows of the 10 GB repo limit). Needs GH_TOKEN with
#                           actions: write. A failure is a warning: the next save prunes again.
#   laptop-in <platform>    self-hosted runner: moves $SB_LIBRARY_HOME/<platform> (default ~/sigilbound-library) into
#                           unity/Library and writes restored=true|false. The laptop keeps its own Library between runs
#                           (outside the workspace, because checkout cleans ignored files) and never uses actions/cache.
#   laptop-out <platform>   self-hosted runner: moves unity/Library back when the build worked (BUILT=yes) or failed with
#                           a real build error (unity/Builds/build-errors.txt); otherwise (Unity crashed) it is deleted, so
#                           the next laptop run starts clean.
set -uo pipefail
OUT="${GITHUB_OUTPUT:-/dev/stdout}"
LIB=unity/Library
HOME_LIB="${SB_LIBRARY_HOME:-$HOME/sigilbound-library}"
cmd="${1:-}" plat="${2:-}"
wipe() { rm -rf "$1" 2>/dev/null || sudo rm -rf "$1" 2>/dev/null || true; }
need_plat() { [[ "$plat" =~ ^[a-z]+$ ]] || { echo "::error::unity-library-cache.sh $cmd: platform must be a lower-case word"; exit 2; }; }

case "$cmd" in
  key)
    need_plat
    unity=$(cat unity/ProjectSettings/ProjectVersion.txt unity/Packages/manifest.json unity/Packages/packages-lock.json 2>/dev/null | sha256sum | cut -c1-20)
    # git's blob ids of every tracked file under Assets, ProjectSettings and Packages: content-exact and instant, and
    # untouched by the prepared models (StreamingAssets is not imported and the models are not tracked).
    assets=$(git ls-tree -r HEAD -- unity/Assets unity/ProjectSettings unity/Packages | sha256sum | cut -c1-20)
    base="unity-library-$plat-v2-$unity"
    echo "base=$base" >> "$OUT"
    echo "key=$base-$assets" >> "$OUT"
    echo "Library cache key: $base-$assets" ;;
  mark)
    mkdir -p "$LIB" && date -u +%FT%TZ > "$LIB/.sb-restored"
    echo "Restored Library marked ($(du -sh "$LIB" 2>/dev/null | cut -f1))." ;;
  prune)
    need_plat
    keep="${3:-}"; [ -n "$keep" ] || { echo "::error::prune needs the key to keep"; exit 2; }
    list=$(gh cache list --ref refs/heads/main --key "unity-library-$plat-" --limit 100 --json id,key --jq '.[] | "\(.id) \(.key)"') \
      || { echo "::warning::Could not list the Library caches (they are pruned at the next save)."; exit 0; }
    n=0
    while read -r id k; do
      [ -n "$id" ] && [ "$k" != "$keep" ] || continue
      if gh cache delete "$id" >/dev/null; then echo "deleted $k"; n=$((n + 1)); else echo "::warning::Could not delete cache $k"; fi
    done <<< "$list"
    echo "Kept $keep; deleted $n older $plat Library cache(s)." ;;
  laptop-in)
    need_plat
    if [ -d "$HOME_LIB/$plat" ]; then
      wipe "$LIB"; mkdir -p unity && mv "$HOME_LIB/$plat" "$LIB" && echo "restored=true" >> "$OUT"
      echo "Using the laptop's Library ($(du -sh "$LIB" 2>/dev/null | cut -f1))."
    else
      echo "restored=false" >> "$OUT"; echo "No laptop Library yet: this run imports from scratch."
    fi ;;
  laptop-out)
    need_plat
    mkdir -p "$HOME_LIB"; wipe "$HOME_LIB/$plat"
    sudo chown -R "$(id -u):$(id -g)" "$LIB" 2>/dev/null || true
    if [ -d "$LIB" ] && { [ "${BUILT:-}" = yes ] || [ -f unity/Builds/build-errors.txt ]; }; then
      rm -f "$LIB/.sb-restored"; mv "$LIB" "$HOME_LIB/$plat" && echo "Kept the Library for the next laptop run."
    else
      wipe "$LIB"; echo "Unity did not finish cleanly: the Library is dropped, the next laptop run imports from scratch."
    fi ;;
  *)
    echo "usage: $0 key|mark|prune|laptop-in|laptop-out <platform> [key]"; exit 2 ;;
esac
