// make-thai-glyphs.js — writes Assets/Editor/UtcgThaiGlyphs.cs for the UT card game.
//
//   node make-thai-glyphs.js <folder with the exported mod fonts> <output .cs>
//   e.g. node make-thai-glyphs.js ../deltarune_translation/font_tools/fonts_mod_ch1 Assets/Editor/UtcgThaiGlyphs.cs
//
// Input: fnt_main.json as exportfonts.csx of the Thai translation project writes it. Only the Thai
// letters and marks are read; the Latin glyphs in that file are not used.
// The composition rules are those of that project's thaifont.py (same marks, same places): a mark
// goes up while it touches the consonant, marks on ป ฝ ฟ ฬ stand left of the tall stroke, ญ ฐ lose
// their foot over a lower vowel. One difference: a mark pixel left of the consonant's first column
// stays where it belongs (thaifont.py's atlas writer wraps it to the row above).
//
// Output, per glyph: the characters it stands for, the left edge of its ink from the pen, the top
// edge above the baseline, the advance, and the pixel rows. Letters are spaced by their ink plus
// one pixel; in the translation they sit in fixed 8-pixel cells instead.
const fs = require("fs"), path = require("path");
const [inDir, outFile] = process.argv.slice(2);
if (!inDir || !outFile) { console.error("usage: node make-thai-glyphs.js <mod font folder> <output .cs>"); process.exit(1); }

const CONS = []; for (let c = 0x0E01; c < 0x0E2F; c++) CONS.push(String.fromCharCode(c));
const UPPER = "ัิีึื็ํ", TONES = "่้๊๋์", LOWER = "ฺุู", TALL = "ปฝฟฬ", DROP_TAIL = "ญฐ";
const MOD_VOWELS = {0x414: "า", 0x433: "ะ", 0x431: "เ", 0x412: "แ", 0x411: "โ", 0x430: "ใ", 0x410: "ไ", 0x432: "ๆ"};
const MAIN_SHAPES = {
  "่": [[3,0],[4,0]], "้": [[3,0],[3,1],[3,3],[4,1],[4,2]], "๊": [[3,0],[3,1],[3,3],[4,0],[4,2]],
  "๋": [[2,1],[3,0],[3,1],[3,2],[4,1]], "์": [[2,1],[3,0],[4,0],[4,1]],
  "็": [[1,4],[2,1],[2,2],[2,3],[3,0],[3,2],[3,4],[4,1],[4,3],[4,4]],
  "ํ": [[3,0],[3,1],[3,2],[4,0],[4,1],[4,2]], "ั": [[3,0],[3,1],[3,4],[4,0],[4,1],[4,2],[4,3]],
  "ิ": [[4,0],[4,1],[4,2],[4,3],[4,4]], "ี": [[3,4],[4,0],[4,1],[4,2],[4,3],[4,4]],
  "ื": [[3,2],[3,4],[4,0],[4,1],[4,2],[4,3],[4,4]], "ึ": [[3,1],[3,2],[3,3],[3,5],[4,0],[4,1],[4,2],[4,3],[4,4]],
  "ุ": [[14,0],[14,1],[15,1]], "ู": [[14,0],[14,2],[15,1],[15,2]],
};
// a pixel is one number: row * 1000 + column + 500 (columns may be negative)
const K = (y, x) => y * 1000 + x + 500, Y = k => Math.floor(k / 1000), X = k => (k % 1000) - 500;
const subset = (a, b) => { for (const k of a) if (!b.has(k)) return false; return true; };
const same = (a, b) => a.size === b.size && subset(a, b);
const minus = (a, b) => new Set([...a].filter(k => !b.has(k)));
const union = (...sets) => { const s = new Set(); for (const a of sets) for (const k of a) s.add(k); return s; };
const move = (px, dy, dx) => new Set([...px].map(k => K(Y(k) + dy, X(k) + dx)));
const rowsOf = (px, y0, y1) => new Set([...px].filter(k => Y(k) >= y0 && Y(k) < y1));
const minX = px => Math.min(...[...px].map(X)), maxX = px => Math.max(...[...px].map(X));
const minY = px => Math.min(...[...px].map(Y)), maxY = px => Math.max(...[...px].map(Y));
function norm(px) { if (!px.size) return ""; const x0 = minX(px), y0 = minY(px); return [...px].map(k => K(Y(k) - y0, X(k) - x0)).sort((a, b) => a - b).join(","); }
const normShape = m => norm(new Set(MAIN_SHAPES[m].map(([y, x]) => K(y, x))));

function loadFont(file) {
  const meta = JSON.parse(fs.readFileSync(file, "utf8")); const g = new Map();
  for (const gl of meta.glyphs) {
    const a = Buffer.from(gl.a, "hex"); const px = new Set();
    for (let y = 0; y < gl.h; y++) for (let x = 0; x < gl.w; x++) if (a[y * gl.w + x] > 127) px.add(K(y, x));
    g.set(gl.c, {px});
  }
  return {g, has: ch => g.has(ch.charCodeAt(0)), pixels: ch => g.get(typeof ch === "number" ? ch : ch.charCodeAt(0)).px};
}
function splitMarks(res) {
  if (!res.size) return "";
  const up = rowsOf(res, -99, 6), lo = rowsOf(res, 13, 99); let s = "";
  if (lo.size) { const m = [...LOWER].filter(k => MAIN_SHAPES[k] && norm(lo) === normShape(k)); if (!m.length) return null; s += m[0]; }
  if (up.size) {
    const whole = norm(up);
    for (const k of Object.keys(MAIN_SHAPES)) if ((UPPER + TONES).includes(k) && whole === normShape(k)) return s + k;
    const hi = rowsOf(up, -99, 3), rest = minus(up, hi);
    const a = [...UPPER].filter(k => norm(rest) === normShape(k)), b = [...TONES].filter(k => hi.size && norm(hi) === normShape(k));
    return a.length && b.length ? s + a[0] + b[0] : null;
  }
  return s;
}
function decodeClusters(font) {
  const cons = CONS.filter(c => font.has(c)).map(c => [c, font.pixels(c)]); const out = new Map();
  for (const [cp, gl] of font.g) {
    if (cp < 128 || (0x0E01 <= cp && cp <= 0x0E2E) || MOD_VOWELS[cp]) continue;
    let found = null;
    for (const [c, bp] of cons) {
      for (const dx of [0, 1, -1]) {
        const sb = move(bp, 0, dx);
        if (!subset(sb, gl.px) || !same(rowsOf(gl.px, 6, 13), rowsOf(sb, 6, 13))) continue;
        const marks = splitMarks(minus(gl.px, sb));
        if (marks !== null) { found = c + marks; break; }
      }
      if (found) break;
    }
    if (found) out.set(cp, found);
  }
  return out;
}
const mostCommon = counter => { let best = null, n = -1; for (const [k, v] of counter) if (v > n) { best = k; n = v; } return best; };
const ser = px => [...px].sort((a, b) => a - b).join(","), de = s => new Set(s ? s.split(",").map(Number) : []);
function learnMarks(font, mapping) {
  const vote = (m, key, val) => { if (!m.has(key)) m.set(key, new Map()); const c = m.get(key); c.set(val, (c.get(val) || 0) + 1); };
  const plain = s => CONS.includes(s[0]) && !(TALL + DROP_TAIL).includes(s[0]) && font.has(s[0]);
  const votes = new Map();
  for (const [cp, s] of mapping) {
    if (s.length !== 2 || !plain(s)) continue;
    const bp = font.pixels(s[0]), cpx = font.pixels(cp); if (!subset(bp, cpx)) continue;
    vote(votes, s[1] + "|" + (TONES.includes(s[1]) ? "lo" : ""), ser(move(minus(cpx, bp), 0, -maxX(bp))));
  }
  const prim = {}; for (const [k, v] of votes) prim[k] = de(mostCommon(v));
  const votes2 = new Map();
  for (const [cp, s] of mapping) {
    if (s.length !== 3 || !plain(s) || !UPPER.includes(s[1]) || !TONES.includes(s[2]) || !prim[s[1] + "|"]) continue;
    const bp = font.pixels(s[0]), cpx = font.pixels(cp); if (!subset(bp, cpx)) continue;
    vote(votes2, s[2] + "|hi", ser(minus(move(minus(cpx, bp), 0, -maxX(bp)), prim[s[1] + "|"])));
  }
  for (const [k, v] of votes2) prim[k] = de(mostCommon(v));
  let lift = null;
  for (const t of TONES) if (prim[t + "|hi"] && prim[t + "|lo"]) { lift = minY(prim[t + "|lo"]) - minY(prim[t + "|hi"]); break; }
  for (const t of TONES) if (prim[t + "|lo"] && !prim[t + "|hi"]) prim[t + "|hi"] = move(prim[t + "|lo"], -(lift || 3), 0);
  const nv = new Map();
  for (const [cp, s] of mapping) {
    if (s.length < 2 || !CONS.includes(s[0]) || !font.has(s[0])) continue;
    for (const d of [0, -1, -2, 1]) {
      let r; try { r = compose(font, prim, s, {[s[0]]: d}); } catch (e) { break; }
      if (same(r, font.pixels(cp))) { vote(nv, s[0], d); break; }
    }
  }
  prim._nudge = {}; for (const [c, v] of nv) prim._nudge[c] = mostCommon(v);
  return prim;
}
/** thaifont.py render_cluster: the pixels of consonant + marks, in the consonant's own columns. */
function compose(font, prim, cluster, nudgeArg) {
  const base = cluster[0], marks = [...cluster.slice(1)]; let bp = new Set(font.pixels(base));
  const ko = font.pixels("ก"), bodyTop = minY(ko), bodyBot = maxY(ko) + 1;
  if (marks.some(m => LOWER.includes(m)) && DROP_TAIL.includes(base)) bp = rowsOf(bp, -99, bodyBot);
  const nudge = nudgeArg || prim._nudge || {};
  let r = maxX(bp) + (nudge[base] || 0);
  if (TALL.includes(base)) r = minX(rowsOf(bp, -99, bodyTop)) - 1 + (nudge[base] || 0);
  const px = new Set(bp), hasUpper = marks.some(m => UPPER.includes(m));
  const touches = (mk, others) => { for (const k of mk) for (let dy = -1; dy <= 1; dy++) for (let dx = -1; dx <= 1; dx++) if (others.has(K(Y(k) + dy, X(k) + dx))) return true; return false; };
  const order = marks.filter(m => LOWER.includes(m)).concat(marks.filter(m => UPPER.includes(m)), marks.filter(m => TONES.includes(m)));
  for (const m of order) {
    const key = TONES.includes(m) ? m + "|" + (hasUpper ? "hi" : "lo") : m + "|";
    if (!prim[key]) throw new Error("no shape for " + key);
    let mk = move(prim[key], 0, r);
    if (LOWER.includes(m)) { for (let i = 0; i < 4 && touches(mk, px); i++) mk = move(mk, 1, 0); }
    else { for (let i = 0; i < 3 && touches(mk, px) && minY(mk) !== 0; i++) mk = move(mk, -1, 0); }
    for (const k of mk) if (Y(k) >= 0) px.add(k);
  }
  return px;
}

// ---------------------------------------------------------------------------------------------
const font = loadFont(path.join(inDir, "fnt_main.json"));
const prim = learnMarks(font, decodeClusters(font));
const BASELINE = 13;                       // rows 0..12 are above the baseline
const GAP = 1;                             // clear columns between two letters
const consonants = CONS.filter(c => font.has(c));
const letterPx = {}; for (const c of consonants) letterPx[c] = font.pixels(c);
for (const [cp, v] of Object.entries(MOD_VOWELS)) if (font.g.has(+cp)) letterPx[v] = font.pixels(+cp);
const advanceOf = ch => maxX(letterPx[ch]) - minX(letterPx[ch]) + 1 + GAP;

// the marks as TextMeshPro places them when nothing special applies: from the pen after the consonant
const NEUTRAL = "ก", nPen = maxX(letterPx[NEUTRAL]) - minX(letterPx[NEUTRAL]) + 1 + GAP, nOff = minX(letterPx[NEUTRAL]);
const fromPen = marks => move(minus(compose(font, prim, NEUTRAL + marks), letterPx[NEUTRAL]), 0, -nOff - nPen);
const SARA_AA = move(letterPx["า"], 0, -minX(letterPx["า"]));

const singles = [..."ัิีึื็ํ่้๊๋์ุู"];
const upperTone = []; for (const u of "ัิีึื") for (const t of "่้๊๋์") upperTone.push(u + t);
const toneAm = [..."่้๊๋"];
const shapes = {letters: [], marks: [], stacks: [], clusters: []}, shifts = [];
const emit = (list, seq, px, advance) => list.push({seq, bearingX: minX(px), top: BASELINE - minY(px), advance, px});

for (const ch of Object.keys(letterPx)) emit(shapes.letters, ch, move(letterPx[ch], 0, -minX(letterPx[ch])), advanceOf(ch));
for (const m of singles) emit(shapes.marks, m, fromPen(m), 0);
const AM = union(fromPen("ํ"), SARA_AA);
emit(shapes.letters, "ำ", AM, advanceOf("า"));
for (const s of upperTone) emit(shapes.stacks, s, fromPen(s), 0);
for (const t of toneAm) emit(shapes.stacks, t + "ำ", union(fromPen(t + "ํ"), SARA_AA), advanceOf("า"));

// what a reader types after a consonant -> the marks of the cluster and whether a sara aa follows
const typed = [];
for (const m of "ัิีึื็") typed.push([m, m, false]);
for (const t of TONES) typed.push([t, t, false]);
for (const u of "ัิีึื") for (const t of "่้๊๋") typed.push([u + t, u + t, false]);
typed.push(["ิ์", "ิ์", false]);
typed.push(["ำ", "ํ", true]); for (const t of toneAm) typed.push([t + "ำ", t + "ํ", true]);
for (const l of "ุู") typed.push([l, l, false]);
for (const l of "ุู") for (const t of "่้๊๋") typed.push([l + t, l + t, false]);

// sequences not worth a glyph of their own: tones a consonant of that class does not take
const MID = "กจฎฏดตบปอ";
const wanted = (c, t) => {
  if (/[๊๋]/.test(t) && !MID.includes(c)) return false;
  if ("ญฎฏฐ".includes(c)) return t === "ุ" || t === "ู";
  return true;
};
let skipped = 0;
for (const c of consonants) {
  const bp = letterPx[c], off = minX(bp), pen = advanceOf(c);
  let shift = prim._nudge[c] || 0;
  if (TALL.includes(c)) shift = minX(rowsOf(bp, -99, 6)) - 1 + (prim._nudge[c] || 0) - maxX(bp);
  if (shift) shifts.push([c, shift]);
  for (const [t, marks, aa] of typed) {
    const real = union(move(compose(font, prim, c + marks), 0, -off), aa ? move(SARA_AA, 0, pen) : new Set());
    // the plain path: the consonant, then mark glyphs at the pen (+ the consonant's shift, which a
    // sara am alone does not get and a tone + sara am gets as a whole)
    let plain = move(bp, 0, -off);
    if (t === "ำ") plain = union(plain, move(AM, 0, pen));
    else if (aa) plain = union(plain, move(union(fromPen(marks), SARA_AA), 0, pen + shift));
    else if (LOWER.includes(marks[0]) && marks.length === 2) plain = union(plain, move(fromPen(marks[0]), 0, pen + shift), move(fromPen(marks[1]), 0, pen + shift));
    else plain = union(plain, move(fromPen(marks), 0, pen + shift));
    if (same(real, plain)) continue;
    if (!wanted(c, t)) { skipped++; continue; }
    emit(shapes.clusters, c + t, real, pen + (aa ? advanceOf("า") : 0));
  }
}

// ---------------------------------------------------------------------------------------------
const esc = s => [...s].map(ch => "\\u" + ch.charCodeAt(0).toString(16).toUpperCase().padStart(4, "0")).join("");
function line(g) {
  const x0 = minX(g.px), x1 = maxX(g.px), y0 = minY(g.px), y1 = maxY(g.px), rows = [];
  for (let y = y0; y <= y1; y++) { let r = ""; for (let x = x0; x <= x1; x++) r += g.px.has(K(y, x)) ? "#" : "."; rows.push('"' + r + '"'); }
  const shown = /^[\u0E31\u0E34-\u0E3A\u0E47-\u0E4E]/.test(g.seq) ? "\u25CC" + g.seq : g.seq;   // marks on a dotted circle
  return `            S("${esc(g.seq)}", ${g.bearingX}, ${g.top}, ${g.advance}, ${rows.join(", ")}),   // ${shown}`;
}
const block = (name, doc, list) => `        /// <summary>${doc}</summary>\n        public static readonly Shape[] ${name} =\n        {\n${list.map(line).join("\n")}\n        };\n`;
const out = `// UtcgThaiGlyphs.cs — the Thai letters of the pixel font, as pixels. Editor only.
//
// GENERATED by Tools/ThaiGlyphs/make-thai-glyphs.js — change that script (or its input) and run it
// again instead of editing this file.
//
// Where the shapes come from: the Thai glyphs of the font of the DELTARUNE Thai translation
// project kept next to this one (font_tools/fonts_mod_ch1/fnt_main.json), whose own notes say
// they were taken apart from the font of the chapter 1 Thai mod. Only Thai is taken — the Latin
// letters, digits and punctuation of that font are the game's and are not in here; the pixel font
// draws those from an installed font (see UtcgPixelFontBuilder).
//
// The clusters are put together by the rules of that project's thaifont.py: a mark goes up while
// it touches the consonant, marks on ป ฝ ฟ ฬ stand left of the tall stroke, ญ ฐ lose their foot
// over a lower vowel. In the translation every letter sits in a fixed 8-pixel cell; here letters
// are spaced by their ink plus one pixel, like the Latin letters of the pixel font.
//
// A shape: the characters it stands for; the left edge of its ink, in pixels from the pen; the
// top edge above the baseline; the advance; the rows from the top, '#' = ink.
namespace UTCG.EditorTools
{
    internal static class UtcgThaiGlyphs
    {
        internal struct Shape
        {
            public string Sequence;
            public int BearingX, Top, Advance;
            public string[] Rows;
        }

        private static Shape S(string sequence, int bearingX, int top, int advance, params string[] rows) =>
            new Shape { Sequence = sequence, BearingX = bearingX, Top = top, Advance = advance, Rows = rows };

${block("Letters", "Consonants and the vowels that stand on the line; sara am carries its ring left of the pen.", shapes.letters)}
${block("Marks", "Upper vowels, tone marks and lower vowels on their own: drawn from the pen after the consonant, no advance.", shapes.marks)}
${block("Stacks", "Two marks typed one after the other, as one glyph: a tone on an upper vowel, a tone on the ring of a sara am.", shapes.stacks)}
${block("Clusters", "A consonant with its marks as one glyph, where the marks do not stand at their usual place: raised over ช ซ ศ ส ฮ, beside the stroke of ป ฝ ฬ, in the foot's place under ญ ฐ, and sara am after a consonant whose marks are moved.", shapes.clusters)}
        /// <summary>Consonants whose marks stand this many pixels to the side of the usual place (negative = left).</summary>
        public static readonly (char Consonant, int Pixels)[] MarkShifts =
        {
${shifts.map(([c, d]) => `            ('\\u${c.charCodeAt(0).toString(16).toUpperCase().padStart(4, "0")}', ${d}),   // ${c}`).join("\n")}
        };
    }
}
`;
fs.writeFileSync(outFile, out.replace(/\r\n/g, "\n"), "utf8");
const all = [...shapes.letters, ...shapes.marks, ...shapes.stacks, ...shapes.clusters];
console.log(`letters ${shapes.letters.length}, marks ${shapes.marks.length}, stacks ${shapes.stacks.length}, clusters ${shapes.clusters.length} (${skipped} unusual ones left to the plain path), shifts ${shifts.map(s => s.join("")).join(" ")}`);
console.log(`highest row above the baseline ${Math.max(...all.map(g => g.top))}, lowest below ${Math.max(...all.map(g => maxY(g.px) + 1 - BASELINE))}, widest advance ${Math.max(...all.map(g => g.advance))}`);
const area = all.reduce((s, g) => s + ((maxX(g.px) - minX(g.px) + 1) * 4 + 12 + 1) * ((maxY(g.px) - minY(g.px) + 1) * 4 + 12 + 1), 0);
console.log(`atlas texels for these glyphs: about ${area} (${(area / 1048576).toFixed(2)} x 1024^2)`);
