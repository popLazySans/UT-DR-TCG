// UtcgPixelFontBuilder.cs — builds the pixel font of the UI: Assets/Fonts/UTCG Pixel SDF.asset,
// a static TextMeshPro font asset with Latin and Thai. Editor only; the game just uses the asset.
//
// Where the shapes come from
//   Latin     letters, digits and punctuation: Determination Mono, the font file kept in
//             Tools/Fonts/DeterminationMono (its info.txt holds the licence it was downloaded
//             under). It is a pixel font on a grid of 16 pixels per em, so the font engine draws
//             it at exactly that size as a 1-bit bitmap and every pixel of the design comes out
//             as one pixel here. Its own spacing is kept: every character in a cell 8 wide.
//             Only when that file is missing: a font installed on this machine (Tahoma Bold),
//             drawn 11 pixels high.
//   Thai      the table in UtcgThaiGlyphs.cs: the Thai letters of the font of the DELTARUNE Thai
//             translation project (that file says how it is made) — made for the same grid as
//             the Latin font: consonants as high as its small letters (7 pixels), stems 2 wide,
//             13 pixels above the baseline and 3 below. Thai the table does not have (ฤ ฦ ฯ, the
//             Thai digits ...) and the few Latin-1 signs the Latin font lacks are drawn from a
//             font installed on this machine (Tahoma Bold).
//             TextMeshPro neither substitutes nor stacks Thai marks by itself, so every sequence
//             that needs a shape of its own is a glyph here, listed as a ligature: a tone on an
//             upper vowel, a tone on a sara am, and a consonant with marks that do not stand at
//             their usual place (raised over ช ซ ศ ส ฮ, beside the stroke of ป ฝ ฬ, under ญ ฐ).
//             Marks on ณ น ฟ ... get a record that moves them sideways.
//             Texts need the "liga" and "mark" font features for this (UiFactory.Text turns them on).
//   symbols   drawn by hand below (Symbols): sword, heart, pips, the icons of the piles ...
//             They sit on the code points the views already print, so no view prints anything new.
//
// How it stays sharp
//   Each font pixel becomes TexelsPerPixel x TexelsPerPixel texels of a distance field computed
//   exactly from the bitmap, so the squares keep hard edges at any size and screen resolution.
//   The material has Sharpness 1: an edge that falls on the screen's pixel grid is not blurred.
//   Font size 22 on the 1600x900 canvas = one font pixel is 2x2 canvas units.
//
// The asset is only created when it is missing — delete it and run UTCG > Rebuild UI to get a
// new one. The Latin shapes belong to the makers of Determination Mono (licence in its info.txt:
// attribution, non-commercial, no derivatives) and the Thai shapes to whoever drew the Thai mod's
// font: settle both (or replace the asset) before giving a build to other people.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore;
using UnityEngine.TextCore.LowLevel;

namespace UTCG.EditorTools
{
    public static class UtcgPixelFontBuilder
    {
        public const string FontPath = UtcgUiBuilder.FontDir + "/UTCG Pixel SDF.asset";

        /// <summary>Height in pixels the source font is drawn at; one em of the pixel font.</summary>
        public const int PixelSize = 11;
        /// <summary>Texels of the distance field per font pixel.</summary>
        public const int TexelsPerPixel = 4;
        /// <summary>Texels of distance field around every glyph in the atlas.</summary>
        public const int AtlasPadding = 6;
        /// <summary>Point size of the font asset: glyph metrics are in texels.</summary>
        public const int PointSize = PixelSize * TexelsPerPixel;

        /// <summary>The font the Latin comes from, from the project folder (outside Assets: it is a source, not an asset of the game).</summary>
        public const string LatinFontFile = "Tools/Fonts/DeterminationMono/DeterminationMonoWebRegular-Z5oq.ttf";
        /// <summary>The grid that font is drawn on: pixels per em. Drawn at this size it comes out pixel for pixel.</summary>
        public const int LatinFontPixels = 16;
        /// <summary>The width of the cell every character of the Latin font sits in.</summary>
        public const int LatinCellPixels = 8;

        // Line metrics in font pixels: those of the Latin font, which are also what the Thai table
        // is made for — 13 rows above the baseline (the ascenders; a tone on a vowel, the hooks of
        // โ ใ ไ) and 3 below (the descenders; the lower vowels), capitals and digits 9 high,
        // small letters and Thai consonants 7. A label of capitals and digits sits low in a box
        // when it is centred on the line; such labels are centred on the capitals instead (the
        // Capline alignments).
        public const int AscentPixels = 13, DescentPixels = 3, CapPixels = 9, MeanPixels = 7;
        public const int LinePixels = AscentPixels + DescentPixels;

        // installed fonts for what the Latin font and the Thai table lack, tried in this order, the bold style of each first
        private static readonly string[] SourceFamilies = { "Tahoma", "Microsoft Sans Serif", "Leelawadee UI" };
        private static readonly string[] SourceStyles = { "Bold", "Regular" };

        private const int AtlasWidth = 1024;
        private const uint FirstOwnGlyphIndex = 60000;   // glyph indices must stay below 65536 (mark records pack two into 32 bits)

        // ---------------------------------------------------------------------
        // glyph bitmaps
        // ---------------------------------------------------------------------
        internal sealed class PixelGlyph
        {
            public uint Index;
            public int Width, Height;     // ink box in font pixels
            public int BearingX;          // left edge of the ink box, from the origin
            public int BearingY;          // top edge of the ink box, above the baseline
            public int Advance;
            public bool[] Ink;            // Width * Height, row 0 = top
            public GlyphRect Rect;        // where the ink box is in the atlas

            public int Left => BearingX;
            public int Right => BearingX + Width;
            public int Top => BearingY;
            public int Bottom => BearingY - Height;

            /// <summary>Is the pixel whose lower-left corner is (x, y) inked? x from the origin, y up from the baseline.</summary>
            public bool At(int x, int y)
            {
                int col = x - BearingX, row = BearingY - 1 - y;
                return col >= 0 && row >= 0 && col < Width && row < Height && Ink[row * Width + col];
            }

            /// <summary>The same shape as text: '#' ink, '.' empty, with the baseline marked.</summary>
            public string Describe()
            {
                var sb = new StringBuilder();
                sb.Append("glyph ").Append(Index).Append("  ").Append(Width).Append('x').Append(Height)
                    .Append("  x ").Append(Left).Append("..").Append(Right).Append("  y ").Append(Bottom).Append("..").Append(Top)
                    .Append("  advance ").Append(Advance).Append('\n');
                for (int y = Math.Max(Top, 1) - 1; y >= Math.Min(Bottom, 0); y--)
                {
                    sb.Append(y.ToString().PadLeft(4)).Append(' ');
                    for (int x = Math.Min(Left, 0); x < Math.Max(Right, Advance); x++) sb.Append(At(x, y) ? '#' : (x == 0 || x == Advance ? ':' : '.'));
                    sb.Append('\n');
                }
                return sb.ToString();
            }
        }

        /// <summary>A glyph from the set of inked pixels of others: each part is drawn at its own place plus an offset.</summary>
        private static PixelGlyph Compose(int advance, params (PixelGlyph glyph, int dx, int dy, int clipBelow)[] parts)
        {
            int left = int.MaxValue, right = int.MinValue, top = int.MinValue, bottom = int.MaxValue;
            foreach (var p in parts)
                for (int y = p.glyph.Bottom; y < p.glyph.Top; y++)
                    for (int x = p.glyph.Left; x < p.glyph.Right; x++)
                    {
                        if (!p.glyph.At(x, y) || y < p.clipBelow) continue;
                        left = Math.Min(left, x + p.dx); right = Math.Max(right, x + p.dx + 1);
                        bottom = Math.Min(bottom, y + p.dy); top = Math.Max(top, y + p.dy + 1);
                    }
            var g = new PixelGlyph { Advance = advance };
            if (left == int.MaxValue) { g.Ink = new bool[0]; return g; }
            g.Width = right - left; g.Height = top - bottom; g.BearingX = left; g.BearingY = top;
            g.Ink = new bool[g.Width * g.Height];
            foreach (var p in parts)
                for (int y = p.glyph.Bottom; y < p.glyph.Top; y++)
                    for (int x = p.glyph.Left; x < p.glyph.Right; x++)
                        if (p.glyph.At(x, y) && y >= p.clipBelow)
                            g.Ink[(g.BearingY - 1 - (y + p.dy)) * g.Width + (x + p.dx - g.BearingX)] = true;
            return g;
        }

        /// <summary>A hand-drawn glyph: rows from the top, '#' = ink; <paramref name="bottom"/> is where the last row sits (0 = on the baseline).</summary>
        private static PixelGlyph Drawn(int bearingX, int bottom, int advance, params string[] rows)
        {
            int width = 0;
            foreach (var r in rows) width = Math.Max(width, r.Length);
            var g = new PixelGlyph { Width = width, Height = rows.Length, BearingX = bearingX, BearingY = bottom + rows.Length, Advance = advance, Ink = new bool[width * rows.Length] };
            for (int r = 0; r < rows.Length; r++)
                for (int c = 0; c < rows[r].Length; c++)
                    g.Ink[r * width + c] = rows[r][c] == '#';
            return g;
        }

        // ---------------------------------------------------------------------
        // hand-drawn symbols (capitals and digits are 9 pixels high, the line reaches from -3 to 13)
        // ---------------------------------------------------------------------
        private static IEnumerable<(uint unicode, PixelGlyph glyph)> Symbols()
        {
            // D pips of the turn panel: full and empty
            yield return (0x25A0, Drawn(1, 1, 9,
                "#######", "#######", "#######", "#######", "#######", "#######", "#######"));
            yield return (0x25A1, Drawn(1, 1, 9,
                "#######", "#.....#", "#.....#", "#.....#", "#.....#", "#.....#", "#######"));
            // marker in front of a log line (one cell, as wide as the space of an unmarked line)
            yield return (0x258C, Drawn(0, -2, LatinCellPixels,
                "###", "###", "###", "###", "###", "###", "###", "###", "###", "###", "###"));
            // ATK: a sword. Like the heart it has its empty pixel in front: the digit that follows
            // brings its own, and "⚔2♥10" is 44 pixels with one free at each end (a unit tile)
            yield return (0x2694, Drawn(1, -1, 10,
                ".......##",
                "......###",
                ".....###.",
                ".#..###..",
                ".##.##...",
                "..###....",
                "..####...",
                ".#..##...",
                "#........"));
            // HP: a heart (both code points the project uses)
            var heart = new[]
            {
                ".##...##.",
                "####.####",
                "#########",
                "#########",
                ".#######.",
                "..#####..",
                "...###...",
                "....#....",
            };
            yield return (0x2665, Drawn(1, 0, 10, heart));
            yield return (0x2764, Drawn(1, 0, 10, heart));
            // "has acted" tick on a unit
            yield return (0x2713, Drawn(0, 0, 9,
                ".......#",
                "......##",
                ".....##.",
                "#...##..",
                "##.##...",
                ".###....",
                "..#....."));
            // arrow of the play log
            yield return (0x2192, Drawn(0, 1, 9,
                ".....#..",
                "......#.",
                "########",
                "......#.",
                ".....#.."));
            // minus sign
            yield return (0x2212, Drawn(1, 3, 7, "#####"));
            // the mark of a boss on the board: a crown
            yield return (0x265B, Drawn(0, 0, 10,
                "#...#...#",
                "#..###..#",
                "##.###.##",
                "#########",
                "#########",
                ".........",
                "#########"));

            // icons of the piles on the left: as high as a line
            yield return (0x1F0CF, Drawn(0, -3, 14,          // deck: two cards
                "...###########",
                "...#.........#",
                "...#.........#",
                "############.#",
                "#..........#.#",
                "#..........#.#",
                "#...####...#.#",
                "#..##..##..#.#",
                "#..##..##..#.#",
                "#...####...#.#",
                "#..........#.#",
                "#..........#.#",
                "#..........###",
                "#..........#..",
                "#..........#..",
                "############.."));
            yield return (0x1F392, Drawn(0, -3, 14,          // item deck: a bag
                "....######....",
                "...##....##...",
                "...#......#...",
                ".############.",
                "##..........##",
                "#............#",
                "#.##########.#",
                "#.#........#.#",
                "#.#...##...#.#",
                "#.#...##...#.#",
                "#.##########.#",
                "#............#",
                "#............#",
                "#............#",
                "##..........##",
                ".############."));
            yield return (0x2753, Drawn(0, -3, 12,           // face-down boss: a card with a question mark
                "############",
                "#..........#",
                "#..........#",
                "#...####...#",
                "#..##..##..#",
                "#..##..##..#",
                "#......##..#",
                "#.....##...#",
                "#....##....#",
                "#....##....#",
                "#..........#",
                "#....##....#",
                "#....##....#",
                "#..........#",
                "#..........#",
                "############"));
        }

        private static string SourceCharacters()
        {
            var sb = new StringBuilder();
            for (int c = 0x20; c <= 0x7E; c++) sb.Append((char)c);
            for (int c = 0xA1; c <= 0xFF; c++) if (c != 0xAD) sb.Append((char)c);
            for (int c = 0x0E01; c <= 0x0E3A; c++) sb.Append((char)c);
            for (int c = 0x0E3F; c <= 0x0E5B; c++) sb.Append((char)c);
            sb.Append("–—‘’“”•…‹›€™");
            return sb.ToString();
        }

        // ---------------------------------------------------------------------
        // build
        // ---------------------------------------------------------------------
        internal sealed class Result
        {
            public TMP_FontAsset Font;
            public string Source;                 // "Determination Mono Web (….ttf) + Tahoma Bold (tahomabd.ttf)"
            public string Latin;                  // the Latin font's name, null when its file is missing
            public string LatinMissing = "";      // characters asked of the Latin font that it does not have
            public string Missing = "";           // characters the source font does not have
            public readonly Dictionary<uint, PixelGlyph> ByUnicode = new Dictionary<uint, PixelGlyph>();
            public readonly List<PixelGlyph> Glyphs = new List<PixelGlyph>();
            public readonly List<(string name, PixelGlyph glyph)> Stacks = new List<(string, PixelGlyph)>();
            public readonly List<string> Notes = new List<string>();
            public int AtlasHeight;
        }

        /// <summary>The pixel font asset, created when it is missing. Null when no source font is installed.</summary>
        public static TMP_FontAsset EnsureFont(IEnumerable<TMP_FontAsset> fallbacks)
        {
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (existing != null) return existing;   // never overwrite a font that is already there

            var result = Build();
            if (result == null)
            {
                Debug.LogWarning("UTCG: none of the fonts the pixel font is drawn from is installed (" + string.Join(", ", SourceFamilies) +
                    "); the UI keeps the smooth font. Put a pixel font asset with Thai at " + FontPath + " and rebuild.");
                return null;
            }
            var fa = result.Font;
            var list = new List<TMP_FontAsset>();
            if (fallbacks != null)
                foreach (var f in fallbacks)
                    if (f != null && f != fa && !list.Contains(f)) list.Add(f);
            fa.fallbackFontAssetTable = list;       // characters the pixel font lacks are drawn with the smooth font

            string dir = Path.GetDirectoryName(FontPath).Replace('\\', '/');
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(Path.GetDirectoryName(dir).Replace('\\', '/'), Path.GetFileName(dir));
            AssetDatabase.CreateAsset(fa, FontPath);
            foreach (var tex in fa.atlasTextures) AssetDatabase.AddObjectToAsset(tex, fa);
            AssetDatabase.AddObjectToAsset(fa.material, fa);
            EditorUtility.SetDirty(fa);
            AssetDatabase.SaveAssets();
            Debug.Log("UTCG: pixel font built from " + result.Source + " — " + result.Glyphs.Count + " glyphs, atlas " + AtlasWidth + "x" + result.AtlasHeight +
                (result.Missing.Length > 0 ? ", not in the source font: " + result.Missing : ""));
            return fa;
        }

        /// <summary>Builds the font asset in memory (nothing is saved).</summary>
        internal static Result Build()
        {
            foreach (var family in SourceFamilies)
                foreach (var style in SourceStyles)
                {
                    if (!FindFontFile(family, style, out string file, out int face)) continue;
                    var result = BuildFrom(file, face);
                    if (result == null) continue;
                    result.Source = (result.Latin != null ? result.Latin + " + " : "") + family + " " + style + " (" + Path.GetFileName(file) + ")";
                    if (result.Latin == null)
                        Debug.LogWarning("UTCG: " + LatinFontFile + " is missing, so the Latin letters of the pixel font are drawn from " + family + " " + style + " instead.");
                    return result;
                }
            return null;
        }

        private static Result BuildFrom(string fontFile, int faceIndex)
        {
            var result = new Result();
            var src = TMP_FontAsset.CreateFontAsset(fontFile, faceIndex, PixelSize, 1, GlyphRenderMode.RASTER_HINTED, 1024, 1024);
            if (src == null) return null;
            try
            {
                src.TryAddCharacters(SourceCharacters(), out string missing, false);
                result.Missing = missing ?? "";
                if (!src.HasCharacter((char)0x0E01)) return null;   // no Thai in this font

                ReadSource(src, result);
                EvenOutLetters(result);
                uint next = FirstOwnGlyphIndex;
                ReadLatin(result, ref next);
                foreach (var s in Symbols())
                {
                    s.glyph.Index = next++;
                    result.Glyphs.Add(s.glyph);
                    result.ByUnicode[s.unicode] = s.glyph;   // also replaces the source font's own, if it has one
                }

                var ligatures = new List<LigatureSubstitutionRecord>();
                var markToBase = new List<MarkToBaseAdjustmentRecord>();
                ShapeThai(result, ligatures, markToBase, ref next);

                var tex = BuildAtlas(result);
                result.Font = CreateAsset(result, src.faceInfo, tex, ligatures, markToBase);
                return result;
            }
            finally
            {
                foreach (var t in src.atlasTextures) if (t != null) UnityEngine.Object.DestroyImmediate(t);
                if (src.material != null) UnityEngine.Object.DestroyImmediate(src.material);
                UnityEngine.Object.DestroyImmediate(src);
            }
        }

        /// <summary>The 1-bit glyphs the font engine drew into the source asset's atlas.</summary>
        private static void ReadSource(TMP_FontAsset src, Result result)
        {
            var pixels = new Dictionary<int, Color32[]>();
            var byIndex = new Dictionary<uint, PixelGlyph>();
            foreach (var g in src.glyphTable)
            {
                var r = g.glyphRect;
                var m = g.metrics;
                var pg = new PixelGlyph
                {
                    Index = g.index, Width = r.width, Height = r.height,
                    BearingX = Mathf.RoundToInt(m.horizontalBearingX), BearingY = Mathf.RoundToInt(m.horizontalBearingY),
                    Advance = Mathf.RoundToInt(m.horizontalAdvance), Ink = new bool[r.width * r.height],
                };
                if (r.width > 0 && r.height > 0)
                {
                    var tex = src.atlasTextures[g.atlasIndex];
                    if (!pixels.TryGetValue(g.atlasIndex, out var px)) pixels[g.atlasIndex] = px = tex.GetPixels32();
                    for (int row = 0; row < r.height; row++)
                        for (int col = 0; col < r.width; col++)
                            pg.Ink[row * r.width + col] = px[(r.y + r.height - 1 - row) * tex.width + r.x + col].a > 127;
                }
                if (Array.IndexOf(pg.Ink, true) < 0)   // a space: some fonts give it a box of one empty pixel
                {
                    pg.Width = 0; pg.Height = 0; pg.BearingX = 0; pg.BearingY = 0; pg.Ink = new bool[0];
                }
                if (g.index >= FirstOwnGlyphIndex) throw new InvalidOperationException("source font has glyph index " + g.index);
                byIndex[g.index] = pg;
                result.Glyphs.Add(pg);
            }
            foreach (var c in src.characterTable)
                if (byIndex.TryGetValue(c.glyphIndex, out var pg)) result.ByUnicode[c.unicode] = pg;
        }

        private static string LatinCharacters()
        {
            var sb = new StringBuilder();
            for (int c = 0x20; c <= 0x7E; c++) sb.Append((char)c);
            for (int c = 0xA1; c <= 0xFF; c++) if (c != 0xAD) sb.Append((char)c);
            sb.Append("–—‘’“”•…‹›€™");
            return sb.ToString();
        }

        /// <summary>
        /// Puts the Latin font's glyphs in the place of what the installed font drew, each with
        /// the bearing and advance the font gives it (the cell 8 wide). A character the font does
        /// not have keeps the installed font's glyph. Does nothing when the file is missing.
        /// </summary>
        private static void ReadLatin(Result result, ref uint next)
        {
            string file = Path.GetFullPath(Path.Combine(Application.dataPath, "..", LatinFontFile));
            if (!File.Exists(file)) return;
            var src = TMP_FontAsset.CreateFontAsset(file, 0, LatinFontPixels, 1, GlyphRenderMode.RASTER_HINTED, 1024, 1024);
            if (src == null) return;
            try
            {
                src.TryAddCharacters(LatinCharacters(), out string missing, false);
                var read = new Result();
                ReadSource(src, read);
                if (!read.ByUnicode.ContainsKey('A')) return;
                // the font's glyph indices mean nothing next to the installed font's: number them anew
                var renumbered = new HashSet<PixelGlyph>();
                foreach (var pair in read.ByUnicode)
                {
                    if (renumbered.Add(pair.Value)) { pair.Value.Index = next++; result.Glyphs.Add(pair.Value); }
                    result.ByUnicode[pair.Key] = pair.Value;
                }
                result.Latin = src.faceInfo.familyName + " (" + Path.GetFileName(file) + ")";
                result.LatinMissing = missing ?? "";
            }
            finally
            {
                foreach (var t in src.atlasTextures) if (t != null) UnityEngine.Object.DestroyImmediate(t);
                if (src.material != null) UnityEngine.Object.DestroyImmediate(src.material);
                UnityEngine.Object.DestroyImmediate(src);
            }
        }

        /// <summary>
        /// Only matters for letters the installed font still draws (all of them when the Latin
        /// font's file is missing): they get one clear pixel column between any two of them. The
        /// side bearings of an outline font round to one or two pixels from letter to letter, which
        /// at this size reads as gaps inside a word ("A nnoy ing").
        /// </summary>
        private static void EvenOutLetters(Result result)
        {
            foreach (var pair in result.ByUnicode)
            {
                uint u = pair.Key;
                bool letter = (u >= 0x41 && u <= 0x5A) || (u >= 0x61 && u <= 0x7A) || (u >= 0xC0 && u <= 0xFF && u != 0xD7 && u != 0xF7);
                if (!letter || pair.Value.Width == 0) continue;
                pair.Value.BearingX = 0;
                pair.Value.Advance = pair.Value.Width + 1;
            }
        }

        // ---------------------------------------------------------------------
        // Thai
        // ---------------------------------------------------------------------
        /// <summary>
        /// Puts the Thai of UtcgThaiGlyphs in place of what the source font drew and tells
        /// TextMeshPro how to set it: a sequence with a glyph of its own becomes a ligature, and
        /// the marks of the consonants in MarkShifts get a record that moves them sideways.
        /// </summary>
        private static void ShapeThai(Result result, List<LigatureSubstitutionRecord> ligatures, List<MarkToBaseAdjustmentRecord> markToBase, ref uint next)
        {
            var by = result.ByUnicode;
            PixelGlyph Make(UtcgThaiGlyphs.Shape s, ref uint index)
            {
                var g = Drawn(s.BearingX, s.Top - s.Rows.Length, s.Advance, s.Rows);
                g.Index = index++;
                result.Glyphs.Add(g);
                return g;
            }
            string Name(string sequence)
            {
                var sb = new StringBuilder();
                foreach (char c in sequence) sb.Append("U+").Append(((int)c).ToString("X4")).Append(' ');
                return sb.ToString().TrimEnd();
            }

            foreach (var s in UtcgThaiGlyphs.Letters) by[s.Sequence[0]] = Make(s, ref next);
            foreach (var s in UtcgThaiGlyphs.Marks) by[s.Sequence[0]] = Make(s, ref next);

            foreach (var table in new[] { UtcgThaiGlyphs.Clusters, UtcgThaiGlyphs.Stacks })
                foreach (var s in table)
                {
                    var ids = new uint[s.Sequence.Length];
                    for (int i = 0; i < ids.Length; i++) ids[i] = by[s.Sequence[i]].Index;
                    var g = Make(s, ref next);
                    result.Stacks.Add((Name(s.Sequence), g));
                    ligatures.Add(new LigatureSubstitutionRecord { componentGlyphIDs = ids, ligatureGlyphID = g.Index });
                }
            // of the records that start with the same glyph TextMeshPro takes the first that fits: longest first
            ligatures.Sort((a, b) => b.componentGlyphIDs.Length.CompareTo(a.componentGlyphIDs.Length));

            // The record is looked up by the glyph of the first character of what follows the
            // consonant, also when a ligature is drawn in its place: one record per mark is enough.
            foreach (var shift in UtcgThaiGlyphs.MarkShifts)
            {
                var consonant = by[shift.Consonant];
                foreach (var m in UtcgThaiGlyphs.Marks)
                    markToBase.Add(new MarkToBaseAdjustmentRecord
                    {
                        baseGlyphID = consonant.Index,
                        baseGlyphAnchorPoint = new GlyphAnchorPoint { xCoordinate = (consonant.Advance + shift.Pixels) * TexelsPerPixel, yCoordinate = 0 },
                        markGlyphID = by[m.Sequence[0]].Index,
                        markPositionAdjustment = new MarkPositionAdjustment { xPositionAdjustment = 0, yPositionAdjustment = 0 },
                    });
                result.Notes.Add("marks on U+" + ((int)shift.Consonant).ToString("X4") + ": " + shift.Pixels + " px");
            }

            // the glyphs the source font drew for the characters replaced above are not used any more
            var used = new HashSet<PixelGlyph>(by.Values);
            foreach (var s in result.Stacks) used.Add(s.glyph);
            result.Glyphs.RemoveAll(g => !used.Contains(g));
        }

        // ---------------------------------------------------------------------
        // atlas: every glyph as a distance field
        // ---------------------------------------------------------------------
        private static Texture2D BuildAtlas(Result result)
        {
            const int k = TexelsPerPixel, pad = AtlasPadding;
            var order = new List<PixelGlyph>();
            foreach (var g in result.Glyphs) if (g.Width > 0 && g.Height > 0) order.Add(g);
            order.Sort((a, b) => b.Height != a.Height ? b.Height.CompareTo(a.Height) : a.Index.CompareTo(b.Index));

            // shelves, tallest glyphs first
            var cells = new List<(PixelGlyph g, int x, int y)>();
            int penX = 1, penY = 1, shelf = 0;
            foreach (var g in order)
            {
                int w = g.Width * k + 2 * pad, h = g.Height * k + 2 * pad;
                if (penX + w + 1 > AtlasWidth) { penX = 1; penY += shelf + 1; shelf = 0; }
                cells.Add((g, penX, penY));
                penX += w + 1;
                shelf = Math.Max(shelf, h);
            }
            int height = Mathf.NextPowerOfTwo(penY + shelf + 1);
            result.AtlasHeight = height;

            var data = new byte[AtlasWidth * height];
            foreach (var c in cells)
            {
                WriteDistanceField(c.g, data, c.x, c.y);
                c.g.Rect = new GlyphRect(c.x + pad, c.y + pad, c.g.Width * k, c.g.Height * k);
            }

            var tex = new Texture2D(AtlasWidth, height, TextureFormat.Alpha8, false, true)
            {
                name = "UTCG Pixel SDF Atlas", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp,
            };
            tex.LoadRawTextureData(data);
            tex.Apply(false, false);
            return tex;
        }

        /// <summary>
        /// Writes one glyph cell (ink box plus padding) at (x0, y0), row 0 = bottom. A texel holds
        /// 0.5 + d / (2 * (padding + 1)), d = distance in texels from the texel centre to the edge
        /// of the shape, positive inside — the encoding TextMeshPro's own SDF atlases use.
        /// </summary>
        private static void WriteDistanceField(PixelGlyph g, byte[] atlas, int x0, int y0)
        {
            const int k = TexelsPerPixel, pad = AtlasPadding;
            int w = g.Width * k + 2 * pad, h = g.Height * k + 2 * pad;
            int reach = (pad + k - 1) / k + 1;          // font pixels around a texel that can be the nearest edge
            float spread = 2f * (pad + 1);
            for (int ty = 0; ty < h; ty++)
                for (int tx = 0; tx < w; tx++)
                {
                    // texel centre in font pixels, origin = lower-left corner of the ink box
                    float px = (tx - pad + 0.5f) / k, py = (ty - pad + 0.5f) / k;
                    int cx = Mathf.FloorToInt(px), cy = Mathf.FloorToInt(py);
                    bool inside = g.At(cx + g.Left, cy + g.Bottom);
                    float best = float.MaxValue;
                    for (int j = cy - reach; j <= cy + reach; j++)
                        for (int i = cx - reach; i <= cx + reach; i++)
                        {
                            if (g.At(i + g.Left, j + g.Bottom) == inside) continue;
                            float dx = Mathf.Max(i - px, 0f, px - (i + 1));
                            float dy = Mathf.Max(j - py, 0f, py - (j + 1));
                            float d2 = dx * dx + dy * dy;
                            if (d2 < best) best = d2;
                        }
                    float texels = (best == float.MaxValue ? reach : Mathf.Sqrt(best)) * k;
                    float a = 0.5f + (inside ? texels : -texels) / spread;
                    atlas[(y0 + ty) * AtlasWidth + x0 + tx] = (byte)Mathf.Clamp(Mathf.RoundToInt(a * 255f), 0, 255);
                }
        }

        // ---------------------------------------------------------------------
        // the font asset
        // ---------------------------------------------------------------------
        private static TMP_FontAsset CreateAsset(Result result, FaceInfo sourceFace, Texture2D tex,
            List<LigatureSubstitutionRecord> ligatures, List<MarkToBaseAdjustmentRecord> markToBase)
        {
            const int k = TexelsPerPixel;
            var fa = ScriptableObject.CreateInstance<TMP_FontAsset>();
            fa.name = Path.GetFileNameWithoutExtension(FontPath);

            var face = sourceFace;
            face.familyName = "UTCG Pixel";
            face.styleName = "Regular";
            face.pointSize = PointSize;
            face.scale = 1f;
            face.lineHeight = LinePixels * k;
            face.ascentLine = AscentPixels * k;
            face.capLine = CapPixels * k;
            face.meanLine = MeanPixels * k;
            face.baseline = 0;
            face.descentLine = -DescentPixels * k;
            face.underlineOffset = -2 * k;
            face.underlineThickness = k;
            face.strikethroughOffset = 3 * k;
            face.strikethroughThickness = k;
            face.superscriptOffset = AscentPixels * k;
            face.superscriptSize = 0.5f;
            face.subscriptOffset = -DescentPixels * k;
            face.subscriptSize = 0.5f;
            face.tabWidth = (result.Latin != null ? LatinCellPixels : Mathf.Round(sourceFace.tabWidth)) * k;
            fa.faceInfo = face;

            var glyphs = new Dictionary<uint, Glyph>();
            foreach (var g in result.Glyphs)
            {
                var metrics = new GlyphMetrics(g.Width * k, g.Height * k, g.BearingX * k, g.BearingY * k, g.Advance * k);
                var glyph = new Glyph(g.Index, metrics, g.Width > 0 && g.Height > 0 ? g.Rect : GlyphRect.zero, 1f, 0);
                glyphs[g.Index] = glyph;
                fa.glyphTable.Add(glyph);
            }
            var unicodes = new List<uint>(result.ByUnicode.Keys);
            unicodes.Sort();
            foreach (var u in unicodes)
                fa.characterTable.Add(new TMP_Character(u, fa, glyphs[result.ByUnicode[u].Index]));

            fa.fontFeatureTable.ligatureRecords = ligatures;
            fa.fontFeatureTable.MarkToBaseAdjustmentRecords = markToBase;

            // one weight only: bold and italic text is drawn with the same pixels
            fa.normalStyle = 0; fa.normalSpacingOffset = 0;
            fa.boldStyle = 0; fa.boldSpacing = 0;
            fa.italicStyle = 0;

            var mat = new Material(Shader.Find("TextMeshPro/Mobile/Distance Field")) { name = fa.name + " Atlas Material" };
            mat.SetTexture(ShaderUtilities.ID_MainTex, tex);
            mat.SetFloat(ShaderUtilities.ID_TextureWidth, tex.width);
            mat.SetFloat(ShaderUtilities.ID_TextureHeight, tex.height);
            mat.SetFloat(ShaderUtilities.ID_GradientScale, AtlasPadding + 1);
            mat.SetFloat(ShaderUtilities.ID_WeightNormal, 0f);
            mat.SetFloat(ShaderUtilities.ID_WeightBold, 0f);
            if (mat.HasProperty("_Sharpness")) mat.SetFloat("_Sharpness", 1f);
            fa.material = mat;
            fa.atlasTextures = new[] { tex };
            fa.atlasPopulationMode = AtlasPopulationMode.Static;

            var settings = fa.creationSettings;
            settings.sourceFontFileName = ""; settings.sourceFontFileGUID = "";
            settings.pointSize = PointSize; settings.padding = AtlasPadding;
            settings.atlasWidth = tex.width; settings.atlasHeight = tex.height;
            settings.characterSequence = ""; settings.referencedFontAssetGUID = ""; settings.referencedTextAssetGUID = "";
            settings.renderMode = (int)GlyphRenderMode.SDFAA;
            fa.creationSettings = settings;

            var so = new SerializedObject(fa);
            Set(so, "m_Version", p => p.stringValue = "1.1.0");
            Set(so, "m_AtlasWidth", p => p.intValue = tex.width);
            Set(so, "m_AtlasHeight", p => p.intValue = tex.height);
            Set(so, "m_AtlasPadding", p => p.intValue = AtlasPadding);
            Set(so, "m_AtlasRenderMode", p => p.intValue = (int)GlyphRenderMode.SDFAA);
            Set(so, "m_IsMultiAtlasTexturesEnabled", p => p.boolValue = false);
            so.ApplyModifiedPropertiesWithoutUndo();

            fa.ReadFontAssetDefinition();
            return fa;
        }

        private static void Set(SerializedObject so, string path, Action<SerializedProperty> assign)
        {
            var p = so.FindProperty(path);
            if (p == null) throw new InvalidOperationException("TMP_FontAsset has no serialized field " + path);
            assign(p);
        }

        /// <summary>The file and face index of an installed font, by family and style name.</summary>
        internal static bool FindFontFile(string family, string style, out string filePath, out int faceIndex)
        {
            FontEngine.InitializeFontEngine();
            string hint = family.Replace(" ", "");
            hint = hint.Substring(0, Math.Min(4, hint.Length)).ToLowerInvariant();
            var paths = Font.GetPathsToOSFonts();
            // files whose name starts like the family first: opening every installed font takes long
            for (int pass = 0; pass < 2; pass++)
                foreach (var path in paths)
                {
                    bool hinted = Path.GetFileName(path).ToLowerInvariant().StartsWith(hint);
                    if (hinted != (pass == 0)) continue;
                    for (int face = 0; face < 8; face++)
                    {
                        if (FontEngine.LoadFontFace(path, 16, face) != FontEngineError.Success) break;
                        var fi = FontEngine.GetFaceInfo();
                        if (fi.familyName == family && fi.styleName == style) { filePath = path; faceIndex = face; return true; }
                    }
                }
            filePath = null; faceIndex = 0;
            return false;
        }
    }
}
