// Draws the moving card paintings offline: the maths of Client/Shaders/SigilLivingArt.shader (between LIVING ART BEGIN and END) run
// as GLSL in a headless browser, with the same linear colours as the game. For tuning only: a look is proven in a real build (L004).
//   node living_preview.mjs OUT_DIR [--at 0,2,4] [--seconds 10 --fps 30] [--size 300x745] [--only hard] [--flash 1] [--hero zephyrine] [--tint 5fd6b0]
// Writes OUT_DIR/00000.jpg...: the six cards side by side. Needs playwright (in the cloud session: already there).
import { readFileSync, mkdirSync, writeFileSync } from "node:fs";
import { createRequire } from "node:module";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";
const { chromium } = createRequire(import.meta.url)("playwright");
const here = dirname(fileURLToPath(import.meta.url)), res = join(here, "../../Assets/Resources"), out = process.argv[2];
const arg = (k, d) => { const i = process.argv.indexOf("--" + k); return i < 0 ? d : process.argv[i + 1]; };
const [W, H] = arg("size", "300x745").split("x").map(Number), fps = +arg("fps", 30), secs = +arg("seconds", 0);
const times = secs ? Array.from({ length: Math.round(secs * fps) }, (_, i) => i / fps + +arg("from", 0)) : arg("at", "0,2,4").split(",").map(Number);
const src = readFileSync(join(here, "../../Assets/Sigilbound/Client/Shaders/SigilLivingArt.shader"), "utf8");
const body = src.split("// LIVING ART BEGIN")[1].split("// LIVING ART END")[0];
const names = ["Campaign", "Hard", "Dungeons", "Arena", "TitanLives", "Portrait"], files = ["campaign", "hard", "dungeons", "arena", "titan"];
const url = f => `data:image/${f.endsWith("png") ? "png" : "jpeg"};base64,` + readFileSync(join(res, f)).toString("base64");
const hero = arg("hero", "zephyrine"), tint = arg("tint", "5fd6b0").match(/../g).map(x => (parseInt(x, 16) / 255) ** 2.2);
let portrait; for (const e of ["jpg", "png", "webp"]) try { portrait = url(`Portraits/portrait_${hero}.${e}`); break; } catch { }
const cards = names.map((n, i) => ({ n, main: i < 5 ? url(`Skin/mode_${files[i]}.jpg`) : portrait, mask: i < 5 ? url(`Skin/mode_${files[i]}_live.png`) : null, sky: [0, 1, 4].includes(i) ? url(`Skin/mode_${files[i]}_sky.jpg`) : null }))
  .filter(c => !arg("only") || arg("only").split(",").some(o => c.n.toLowerCase().startsWith(o)));
mkdirSync(out, { recursive: true });
const b = await chromium.launch({ args: ["--use-gl=angle", "--use-angle=swiftshader", "--enable-unsafe-swiftshader"] }), page = await b.newPage();
page.on("console", m => console.log(m.text()));
await page.evaluate(async ({ cards, body, W, H, tint, flash }) => {
  const cv = document.createElement("canvas"); cv.width = W * cards.length; cv.height = H;
  const gl = cv.getContext("webgl2", { preserveDrawingBuffer: true, premultipliedAlpha: false });
  const load = async (u, srgb) => {
    const bmp = await createImageBitmap(await (await fetch(u)).blob(), { imageOrientation: "flipY", premultiplyAlpha: "none", colorSpaceConversion: "none" });
    const t = gl.createTexture(); gl.bindTexture(gl.TEXTURE_2D, t);
    gl.texImage2D(gl.TEXTURE_2D, 0, srgb ? gl.SRGB8_ALPHA8 : gl.RGBA8, gl.RGBA, gl.UNSIGNED_BYTE, bmp); gl.generateMipmap(gl.TEXTURE_2D);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR_MIPMAP_LINEAR);
    for (const w of [gl.TEXTURE_WRAP_S, gl.TEXTURE_WRAP_T]) gl.texParameteri(gl.TEXTURE_2D, w, gl.CLAMP_TO_EDGE);
    return { t, w: bmp.width, h: bmp.height };
  };
  const sh = (type, s) => { const o = gl.createShader(type); gl.shaderSource(o, s); gl.compileShader(o); if (!gl.getShaderParameter(o, gl.COMPILE_STATUS)) console.log(gl.getShaderInfoLog(o)); return o; };
  const blank = gl.createTexture(), glsl = body.replace(/\bmix\b/g, "blend").replace(/\b(\d+)\b(?![.\w])(?=\s*[,)])/g, (m, d, o, s) => /[.\w]/.test(s[o - 1]) ? m : m + ".0");
  const list = [];
  for (const c of cards) {
    const p = gl.createProgram();
    gl.attachShader(p, sh(gl.VERTEX_SHADER, `#version 300 es
      uniform vec4 _Crop; out vec2 p; void main(){ vec2 u = vec2(gl_VertexID & 1, gl_VertexID >> 1); gl_Position = vec4(u * 2. - 1., 0, 1); vec2 q = _Crop.xy + u * _Crop.zw; p = vec2(q.x, 1. - q.y); }`));
    gl.attachShader(p, sh(gl.FRAGMENT_SHADER, `#version 300 es
      precision highp float; precision highp int;
      #define float2 vec2
      #define float3 vec3
      #define float4 vec4
      #define frac fract
      #define lerp mix
      #define saturate(x) clamp(x, 0., 1.)
      #define atan2 atan
      #define TEX(t, p, dx, dy) textureGrad(t, vec2((p).x, 1. - (p).y), dx * vec2(1, -1), dy * vec2(1, -1)).rgb
      #define MASK(p) texture(_Mask, vec2((p).x, 1. - (p).y))
      uniform sampler2D _MainTex, _Mask, _Sky; uniform vec4 _Tint; uniform float _T, _Flash; in vec2 p; out vec4 o;
      ${glsl}
      void main(){ vec3 c = clamp(${c.n}(p, dFdx(p), dFdy(p)), 0., 1.); o = vec4(mix(c * 12.92, 1.055 * pow(c, vec3(1. / 2.4)) - .055, step(.0031308, c)), 1); }`));
    gl.linkProgram(p); if (!gl.getProgramParameter(p, gl.LINK_STATUS)) console.log(c.n, gl.getProgramInfoLog(p));
    const main = await load(c.main, true), mask = c.mask ? (await load(c.mask, false)).t : blank, sky = c.sky ? (await load(c.sky, true)).t : blank;
    const share = c.mask ? 1 : 0.96; let h = share, w = h * main.h * W / H / main.w; if (w > 1) { h /= w; w = 1; }
    const x = Math.max(0, Math.min(1 - w, 0.5 - w / 2)), top = Math.max(0, Math.min(1 - h, 0.4 - h / 2));
    list.push({ p, main: main.t, mask, sky, crop: [x, 1 - top - h, w, h] });
  }
  window.draw = t => {
    list.forEach((c, i) => {
      gl.useProgram(c.p); gl.viewport(i * W, 0, W, H); const u = n => gl.getUniformLocation(c.p, n);
      [c.main, c.mask, c.sky].forEach((x, k) => { gl.activeTexture(gl.TEXTURE0 + k); gl.bindTexture(gl.TEXTURE_2D, x); });
      gl.uniform1i(u("_MainTex"), 0); gl.uniform1i(u("_Mask"), 1); gl.uniform1i(u("_Sky"), 2);
      gl.uniform4f(u("_Crop"), ...c.crop); gl.uniform4f(u("_Tint"), ...tint, 1); gl.uniform1f(u("_T"), t); gl.uniform1f(u("_Flash"), flash);
      gl.drawArrays(gl.TRIANGLE_STRIP, 0, 4);
    });
    return cv.toDataURL("image/jpeg", 0.93);
  };
}, { cards, body, W, H, tint, flash: +arg("flash", 1) });
for (let i = 0; i < times.length; i++) writeFileSync(join(out, String(i).padStart(5, "0") + ".jpg"), Buffer.from((await page.evaluate(t => window.draw(t), times[i])).split(",")[1], "base64"));
await b.close(); console.log(times.length + " frames in " + out);
