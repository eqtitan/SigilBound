# Putting Sigilbound on Google Play: your step-by-step walkthrough

_For the owner. One step per line. **Click** means a button or menu, **Type** or **Paste** means text you enter.
Everything to paste is in this repo (file and section named). You do every step yourself: Claude never signs in,
pays, accepts terms or holds your key. Google changes its screens now and then: if a button has moved, look for the
same word in the menu on the left. Written 2026-12-05; the launch checklist is `LAUNCH_PLAN.md`._

**Before you start, have ready:** your Google account, a payment card for the US$25 fee, a government photo ID
for the identity check, your Android phone, and the support email you chose for the listing.

---

## Part A. Create your developer account (day 1; Google then takes a few days)

1. Open https://play.google.com/console on your computer and sign in with the Google account that will own the game.
2. Click **Create account** (or **Get started**) and choose **Yourself** (a personal account).
3. Type your developer name as players will see it (for example "Sigilbound" or your own name).
4. Type your contact details: your legal name and address (Google keeps these private for a personal account) and the **public support email**.
5. Answer the questions about your Android experience and how many apps you plan to publish (any honest answer is fine).
6. Read and accept the **Developer Distribution Agreement** if you agree with it.
7. Pay the **US$25** registration fee with your card. This also creates your Google payments profile; you need nothing else for payments while the game sells nothing.
8. Start **identity verification** when asked: upload your photo ID as instructed. Google emails you when it's approved (usually a few days).
9. Verify your **email** and **phone number** from the links and codes Google sends.
10. On your Android phone, install the **Google Play Console** app, sign in with the same account and complete the **device verification** it asks for.
11. When Play Console asks about the **EU Digital Services Act**, choose **trader** or **non-trader**. A free game with no sales is usually non-trader; it's your call (OWNER_GO.md, Part 2 step 4).
12. Wait for the "account verified" email before Part C. Parts B and D can be done while you wait.

## Part B. Make your upload key (once, about 15 minutes, on your own computer)

The upload key proves the game files come from you. Keep it forever; never put it in the repo or a chat.

13. Install Java's key tool: open PowerShell and run `winget install Microsoft.OpenJDK.21` (accept its prompt), then close and reopen PowerShell.
14. Make a folder outside the repo, for example `C:\Keys\Sigilbound`, and go there: `cd C:\Keys\Sigilbound`.
15. Run: `keytool -genkeypair -v -keystore sigilbound-upload.keystore -alias upload -keyalg RSA -keysize 2048 -validity 10000`
16. When asked, type a **keystore password** (long; write it down), then your name and city (anything true), then type **yes**.
17. If asked for a separate **key password**, press Enter to use the same one.
18. Back up `sigilbound-upload.keystore` and the password in **two** safe places (for example a password manager and an encrypted USB stick).
19. Copy the key as text for GitHub: run `[Convert]::ToBase64String([IO.File]::ReadAllBytes("C:\Keys\Sigilbound\sigilbound-upload.keystore")) | Set-Clipboard`

## Part C. Add the key to GitHub (5 minutes)

20. Open https://github.com/eqtitan/SigilBound, click **Settings**, then **Secrets and variables**, then **Actions**.
21. Click **New repository secret**. Name: `ANDROID_UPLOAD_KEYSTORE_BASE64`. Secret: **Paste** (the text from step 19). Click **Add secret**.
22. New secret: `ANDROID_UPLOAD_KEYSTORE_PASS`, secret: your keystore password.
23. New secret: `ANDROID_UPLOAD_KEY_ALIAS`, secret: `upload`.
24. New secret: `ANDROID_UPLOAD_KEY_PASS`, secret: your key password (the same as step 22 if you pressed Enter at step 17).
25. Clear your clipboard (copy any other short text).
26. Tell the lead session "store secrets added". The Release Captain then builds the first store bundle (`sigilbound-store-aab`) and checks it.

## Part D. Choose the public details (5 minutes)

27. Decide the **support email** players will see (a separate address is fine).
28. Give it to the lead session so it can go into `PRIVACY.md` in place of `[developer contact email]`.
29. The privacy policy address is (owner GO 2026-12-05): `https://github.com/eqtitan/SigilBound/blob/main/docs/sigilbound/store/PRIVACY.md`

## Part E. Create the app in Play Console (after "account verified"; about 1 hour)

30. In Play Console click **Create app**.
31. App name: **Sigilbound**. Default language: **English (United States)**. App or game: **Game**. Free or paid: **Free**.
32. Tick the declarations (developer program policies, US export laws) if you agree, then click **Create app**.
33. On the app's **Dashboard**, open **Set up your app**; each task below is one of its items.
34. **Privacy policy:** **Paste** the address from step 29. **Save**.
35. **App access:** choose **All functionality is available without special access**. **Save**.
36. **Ads:** choose **No, my app does not contain ads**. **Save**.
37. **Content rating:** click **Start questionnaire**, type your email, category **Game**, then answer from `LISTING.md`, section "Content rating": fantasy violence (no blood), **mild suggestive themes** (Ashmira's costume), no gambling, no real-money purchases, users can't interact or share location. **Save**, then **Submit**. Expect PEGI 12 / ESRB Teen.
38. **Target audience and content:** ages **13-15, 16-17 and 18+** only (don't tick any age under 13). When asked whether the app could unintentionally appeal to children, answer honestly (LAUNCH_PLAN B6). **Save**.
39. **News apps:** **No**. **COVID-19 apps:** not one. **Government apps:** **No**. **Financial features:** none. **Health:** none.
40. **Data safety:** "Does your app collect or share any of the required user data types?" **No**. Then "Is all of the user data collected by your app encrypted in transit?" and the deletion question disappear or don't apply. **Save**, **Submit** (answers: READINESS item 8, owner GO 2026-12-05).
41. **Store settings:** category **Role Playing**; tags from `LISTING.md`; contact email from step 27. **Save**.
42. **Main store listing:** App name **Sigilbound**; Short description: **Paste** from `LISTING.md` "Short description"; Full description: **Paste** from `LISTING.md` "Full description" (the text between the heading and the note in brackets).
43. Upload the **icon** `docs/sigilbound/store/icon_512.png` and the **feature graphic** and **screenshots** once you've given them GO (the lead sends the final files). **Save**.

## Part F. Internal testing (the first install from Play)

44. Left menu: **Test and release** (or **Testing**), then **Internal testing**, then **Create new release**.
45. When asked about app signing, choose **Use Google-generated key** (Play App Signing) and continue.
46. **Upload** the `.aab` file the lead sends you (from the `sigilbound-store-aab` build).
47. Release name: leave the suggested number. Release notes: **Paste** the newest non-tester "What's new" entry the lead sends.
48. Click **Next**, then **Save and publish** (or **Start rollout to Internal testing**).
49. Open the **Testers** tab, click **Create email list**, name it "Sigilbound internal", add your own email (and a few trusted testers), **Save**.
50. Copy the **opt-in link**, open it on your phone, tap **Accept**, then **Download it on Google Play** and install.
51. If you still have the old web test app (also called Sigilbound, from 2026-11), uninstall it first.
52. Play for a day and tell the lead what you see; also run **Settings > Run phone check** once and send the report.

## Part G. Closed testing: the 14-day test Google requires (about 2-3 weeks)

53. Left menu: **Closed testing**, then **Create track** (or use the default **Closed testing - Alpha**), then **Create new release**.
54. **Upload** the newest `.aab` the lead sends; release notes as in step 47; **Save and publish**.
55. Make a **Google Group** for testers (groups.google.com, **Create group**, "Sigilbound testers"), or an email list.
56. On the track's **Testers** tab, add the group or list and **Save**.
57. Invite **at least 15 people** (12 must stay opted in for 14 days in a row; extra people cover drop-outs). Send them the **opt-in link**.
58. Each tester opens the link on their Android phone, taps **Become a tester**, then installs from Play.
59. Check the **Testers** count in Play Console every few days; keep it at 12 or more for 14 days straight.
60. When a new build arrives from the lead during the test, upload it to the same closed track (steps 53-54). That doesn't restart the 14 days.
61. After 14 days, go to the **Dashboard** and click **Apply for production**. Answer Google's questions about the test honestly (who tested, what you changed). Google's review takes up to about a week.

## Part H. Production launch

62. When Google approves, give the lead GO for the release candidate; it sends you the final `.aab`, notes, screenshots and trailer link.
63. Upload the trailer to your YouTube channel: **Create**, **Upload video**, set **Not made for kids**, visibility **Public** or **Unlisted**, no ads. Copy the link.
64. Main store listing: **Paste** the YouTube link in **Video**; check the screenshots and feature graphic are the approved ones. **Save**.
65. Left menu: **Production**, then **Countries / regions**: **Add countries** (all, or a few to start). **Save**.
66. **Create new release**, upload the `.aab`, release notes, then set **rollout percentage** to **20%**.
67. Click **Next**, then **Save and send for review**. When it's approved, press **Publish** (unless you turned on managed publishing, then press it when ready).
68. For 2-3 days, watch **Android vitals** (crashes and "app not responding"); send anything odd to the lead.
69. If it's quiet, open the production release and **Increase rollout** to **50%**, then **100%**.

## Part I. Afterwards

70. Register the tester app `com.sigilbound.unity` for Android developer verification in the same account when Play Console offers it (READINESS item 20).
71. Each update: the lead sends a new `.aab` and notes; upload to **Internal testing** first, then **Production** (steps 44-48 and 66-69).
72. Keep the upload key and passwords backed up; if the key is ever lost, Play Console > **App integrity** lets you ask Google to reset it.
