# Sigilbound privacy policy

_Last updated: 5 December 2026. Applies to the Sigilbound app for Android and Windows ("Sigilbound (Unity)")._

Sigilbound is a single-player fantasy hero game. This page explains what the game stores and sends.

**The Google Play version has no friends, chat or online account, and sends nothing about you.** Everything below under "What stays on your device" applies to it. The optional Friends feature described further down exists only in test builds downloaded from our GitHub page.

## What stays on your device

- **Your game save**: heroes, progress, currencies, gear and settings. It is stored only on your device (the app's local storage). We never receive it.
- **Device settings**: graphics quality, frame rate, screen shake, camera view, tutorial progress and which "What's new" notes you have seen.
- **Phone check reports**: if you use *Settings → Run phone check*, the game measures its own smoothness, memory use, battery level and heat for one minute and shows the result. The report (with your device model, operating system and graphics chip) is saved on your device (`phone-check.txt`) and copied to your clipboard; it is only sent if **you** paste it to us, or attach it to a feedback report.
- **Feedback reports**: if you use *Settings → Send feedback*, the report (and, if you choose, a screenshot of the game) is saved on your device and copied to your clipboard. On Android, *Share* opens your phone's share sheet and sends it only where you pick; the screenshot is shared from the game's own storage and is not saved to your photos or gallery. It contains your note, the game build, your device model, operating system, graphics settings and recent error messages from the game. Nothing is sent unless you send it.
- **Play log (test builds only)**: test builds downloaded from our GitHub page have an optional *Settings → Play log*, off unless you turn it on. It records battles, summons and errors on your device only (no names or messages), so you can attach it to a feedback report. Turning it off deletes it. The Google Play version doesn't include it.

## Test builds only: what is sent if you use Friends

The Google Play version doesn't include Friends or chat. In test builds downloaded from our GitHub page, Friends and chat are optional. If you open **Friends** and choose a player name, the game talks to our server (`sigilbound.pages.dev`) and stores there:

- your **player name** and a random **friend code** and account token (no email, phone number or real name);
- a small **public profile** shown to your friends: stages cleared, team power, best Titan damage, number of heroes and your top heroes;
- your **friend list**, friend requests and **blocked players**;
- **chat messages** you send to friends, and any **reports** you file about a message.

You can **delete your Friends account** at any time in the Friends screen; this removes your name, profile, friends, blocks and messages from the server.

## Updates (versions installed outside an app store)

Builds downloaded from our GitHub page check `api.github.com` for a newer version and download it from GitHub. This sends no personal information beyond what any web request includes (your IP address, seen by GitHub). Store builds update through the store instead.

## What we don't do

- No advertising, no analytics or tracking SDKs, no in-app purchases.
- We don't sell or share data with third parties. The server runs on Cloudflare, which processes requests on our behalf.
- The game doesn't use your contacts, camera, microphone or files.
- **Approximate location, optional.** On Android the game may ask once for your approximate location so the sky can show the real sun and moon where you are. It reads one rough position, rounds it to about 10 km, keeps it on your device and never sends it anywhere. You can say no, turn it off in Settings > Sky, or uninstall the game to remove it. Without it, the game guesses from your time zone.

## Children

Sigilbound is not directed at children under 13. The Google Play version has no chat. In test builds, chat is between friends who add each other by code, and every message can be reported and its sender blocked.

## Contact

Questions or deletion requests: **[developer contact email]**.
