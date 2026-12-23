#!/usr/bin/env bash
# Where do linux-build and linux-preview run? Used by the pick-runner job of .github/workflows/sigilbound-unity.yml.
# Writes labels=<JSON for runs-on> and where=hosted|laptop to $GITHUB_OUTPUT. Never fails: any doubt means GitHub's runners.
#   PROOF=yes    only a workflow_dispatch with task=proof may use the laptop; push, PR, build-apk, release and publish
#                runs always get ubuntu-latest
#   CHOICE       the dispatch input "runner": auto (default) | hosted | laptop
#   GH_TOKEN     the RUNNER_STATUS_TOKEN secret (fine-grained, this repo, Administration: read-only). The workflow token
#                cannot list runners, so without it "auto" means GitHub's runners.
# The laptop runner carries the labels self-hosted, linux, x64 and sigilbound-proof (tools/runner/README.md).
set -uo pipefail
OUT="${GITHUB_OUTPUT:-/dev/stdout}"
REPO="${GITHUB_REPOSITORY:-eqtitan/SigilBound}"
LAPTOP='["self-hosted","linux","x64","sigilbound-proof"]'
say() { echo "linux-build and linux-preview run on $1"; [ -z "${GITHUB_STEP_SUMMARY:-}" ] || echo "linux-build and linux-preview run on $1" >> "$GITHUB_STEP_SUMMARY"; }
hosted() { echo 'labels="ubuntu-latest"' >> "$OUT"; echo "where=hosted" >> "$OUT"; say "GitHub's runner (ubuntu-latest): $1"; exit 0; }
laptop() { echo "labels=$LAPTOP" >> "$OUT"; echo "where=laptop" >> "$OUT"; say "the owner's laptop: $1"; exit 0; }

[ "${PROOF:-}" = yes ] || hosted "not a proof run (release, push and PR runs always use GitHub's runners)"
case "${CHOICE:-auto}" in
  hosted) hosted "asked for" ;;
  laptop) laptop "asked for (the job waits until the laptop runner is online)" ;;
esac
[ -n "${GH_TOKEN:-}" ] || hosted "no RUNNER_STATUS_TOKEN secret, so the laptop's state is unknown"
STATE=$(gh api "repos/$REPO/actions/runners?per_page=100" \
  --jq '.runners[] | select(any(.labels[]; .name == "sigilbound-proof")) | "\(.status) \(.busy)"' 2>/dev/null) \
  || hosted "could not read the runner list (token expired or without Administration read?)"
grep -qx 'online false' <<< "$STATE" && laptop "online and idle"
grep -qx 'online true' <<< "$STATE" && hosted "the laptop is busy with another proof"
hosted "the laptop runner is offline${STATE:+ ($(tr '\n' ' ' <<< "$STATE"))}"
