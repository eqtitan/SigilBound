// Gemini image EDIT (images in, image out) through generateContent, ~4 US cents an image:
//   AR=1:1 node gemini_edit.mjs PROMPT.txt OUT.png IMAGE1 [IMAGE2 ...]   (project_paint.mjs uses it for detail passes)
// Key: GEMINI_API_KEY from the environment or %USERPROFILE%/.sigilbound/art-keys.env (tools/art-setup.ps1). Never printed.
import fs from "node:fs"; import path from "node:path"; import os from "node:os";
const [promptFile, out, ...imgs] = process.argv.slice(2);
const envFile = path.join(os.homedir(), ".sigilbound", "art-keys.env"), env = fs.existsSync(envFile) ? fs.readFileSync(envFile, "utf8") : "";
const key = process.env.GEMINI_API_KEY || (env.match(/^\s*GEMINI_API_KEY\s*=\s*"?([^"\r\n]+)"?/m) || [])[1];
if (!key) { console.error("no GEMINI_API_KEY"); process.exit(2); }
const parts = [{ text: fs.readFileSync(promptFile, "utf8") }, ...imgs.map((f) => ({ inline_data: { mime_type: f.endsWith(".jpg") ? "image/jpeg" : "image/png", data: fs.readFileSync(f).toString("base64") } }))];
const body = { contents: [{ role: "user", parts }], generationConfig: { responseModalities: ["IMAGE"], imageConfig: { aspectRatio: process.env.AR || "1:1" } } };
const r = await fetch("https://generativelanguage.googleapis.com/v1beta/models/gemini-2.5-flash-image:generateContent", { method: "POST", headers: { "Content-Type": "application/json", "x-goog-api-key": key }, body: JSON.stringify(body) });
const j = await r.json();
if (!r.ok) { console.error("HTTP", r.status, JSON.stringify(j).slice(0, 500)); process.exit(1); }
const ps = j.candidates?.[0]?.content?.parts || []; let n = 0;
for (const p of ps) { const d = p.inline_data || p.inlineData; if (d?.data) { fs.writeFileSync(out, Buffer.from(d.data, "base64")); n++; console.log("saved", out, (d.mime_type || d.mimeType)); } else if (p.text) console.log("text:", p.text.slice(0, 200)); }
console.log("usage", JSON.stringify(j.usageMetadata || {}));
if (!n) process.exit(1);
