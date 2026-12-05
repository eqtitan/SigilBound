#!/usr/bin/env bash
# Publishes the "sharper hero art" 2048 px maps (unity/Tools~/models/hd2048: *.ktx2 + hd2048.txt) to the public
# pre-release "hero-hd-2048", which the game downloads from anonymously (Client/HdMaps2048.cs). Run by the
# publish-hd2048 job on main only, with the workflow's own token (GH_TOKEN = github.token): no repo secret.
# Order matters for a game reading the release while this runs: new files first, then the manifest that lists them,
# then stale files. Nothing happens when the release already holds this exact manifest.
set -euo pipefail
DIR="unity/Tools~/models/hd2048"; TAG="hero-hd-2048"; MAN="hd2048.txt"
retry() { for i in 1 2 3; do "$@" && return 0; sleep $((i * 10)); done; return 1; }
[ -f "$DIR/$MAN" ] || { echo "No $DIR/$MAN: nothing to publish."; exit 0; }
mapfile -t FILES < <(cd "$DIR" && ls SB_Hero_*_HD2048_*.ktx2 2>/dev/null | sort)
HAVE_RELEASE=0; gh release view "$TAG" >/dev/null 2>&1 && HAVE_RELEASE=1
if [ "${#FILES[@]}" -eq 0 ] && [ "$HAVE_RELEASE" -eq 0 ]; then echo "No 2048 maps yet and no release: nothing to publish."; exit 0; fi
if [ "$HAVE_RELEASE" -eq 1 ]; then
  rm -rf .hd2048-live && mkdir .hd2048-live
  if gh release download "$TAG" -p "$MAN" -D .hd2048-live >/dev/null 2>&1 && cmp -s ".hd2048-live/$MAN" "$DIR/$MAN"; then
    echo "The $TAG release already holds this manifest: nothing to publish."; exit 0
  fi
else
  gh release create "$TAG" --prerelease --title "Sigilbound sharper hero art (2048 px maps)" \
    --notes "Downloaded by the game itself (Settings > Sharper hero art). Not a build: nothing here to install."
fi
for f in "${FILES[@]}"; do retry gh release upload "$TAG" "$DIR/$f" --clobber; done
retry gh release upload "$TAG" "$DIR/$MAN" --clobber
for a in $(gh release view "$TAG" --json assets -q '.assets[].name'); do
  [ "$a" = "$MAN" ] && continue
  printf '%s\n' "${FILES[@]}" | grep -qxF "$a" || gh release delete-asset "$TAG" "$a" --yes || true
done
echo "Published ${#FILES[@]} file(s) and $MAN to $TAG."
