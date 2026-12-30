// UtcgCardAssetBuilder.cs — creates the card assets the game reads, where they are missing:
//   Assets/Cards/<Card Name>.asset   one CardDefinition per starter card (CardDatabase.CreateDefault)
//   Assets/Cards/Card Library.asset  the list of cards the Game scene plays with
//   Assets/Art/Cards/<Card Name>.png a placeholder picture for each card it creates
// The pictures of the Souls are not made or looked up here: they are what the Soul Library
// asset (Assets/Souls) has assigned (only Redraw Placeholder Art below still writes a heart
// drawing to Assets/Art/Soul.png, which nothing reads unless it is assigned there).
//
// Menu: UTCG > Create Missing Card Assets. It only adds what is not there. A card asset, a
// picture or a library entry that exists is never changed, so cards edited by hand are safe
// and a placeholder replaced by real art stays replaced.
//
// The placeholder pictures are small pixel drawings (16 x 16, written below as text) saved
// as PNG files. Replace one by assigning another sprite to Art on the card asset.
// Menu: UTCG > Redraw Placeholder Art writes these files again — the only command here that
// overwrites pictures, and only the eight files it made itself.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UTCG.Core;

namespace UTCG.EditorTools
{
    public static class UtcgCardAssetBuilder
    {
        public const string CardDir = "Assets/Cards";
        public const string LibraryPath = CardDir + "/Card Library.asset";
        public const string ArtDir = "Assets/Art";
        public const string CardArtDir = ArtDir + "/Cards";
        public const string SoulArtPath = ArtDir + "/Soul.png";

        /// <summary>Side of a placeholder drawing, in its own pixels.</summary>
        public const int ArtPixels = 16;
        // Each drawn pixel is saved as 4x4 texels and the texture is sampled smoothly: the squares
        // keep hard edges where the picture is shown at a whole multiple of its size (48 on a
        // board cell, 64 on a hand card) and get even, slightly soft edges at any other scale.
        private const int TexelsPerPixel = 4;

        // ---------------------------------------------------------------------
        // the drawings: one character per pixel, '.' = nothing
        // ---------------------------------------------------------------------
        private static readonly Dictionary<char, Color32> Palette = new Dictionary<char, Color32>
        {
            { 'w', new Color32(0xf3, 0xf3, 0xf6, 255) },   // white
            { 'g', new Color32(0xb4, 0xb4, 0xc6, 255) },   // light grey
            { 'd', new Color32(0x6c, 0x6c, 0x86, 255) },   // grey
            { 'k', new Color32(0x10, 0x10, 0x16, 255) },   // black
            { 'r', new Color32(0xff, 0x2a, 0x2a, 255) },   // red
            { 'p', new Color32(0xff, 0x9a, 0xa8, 255) },   // pink
            { 'y', new Color32(0xff, 0xd9, 0x4a, 255) },   // yellow
            { 'o', new Color32(0xd9, 0x8e, 0x3f, 255) },   // orange-brown
            { 'b', new Color32(0x8a, 0x55, 0x2a, 255) },   // brown
            { 'G', new Color32(0x4f, 0xc0, 0x6a, 255) },   // green
            { 'h', new Color32(0x25, 0x7d, 0x45, 255) },   // dark green
        };

        private static readonly string[] DogArt =
        {
            "................",
            "................",
            "................",
            "..w...w.........",
            ".wwwwwww........",
            ".wkwwwkw.....ww.",
            ".wwwwwww....ww..",
            ".wwwkwww...ww...",
            ".wkwwwkwwwwww...",
            "..wkkkwwwwwwww..",
            "...wwwwwwwwwww..",
            "...wwwwwwwwwww..",
            "...wwwwwwwwwww..",
            "...ww.ww..ww.ww.",
            "...ww.ww..ww.ww.",
            "................",
        };

        private static readonly string[] BigDogArt =
        {
            ".ww..........ww.",
            "wwww........wwww",
            "wwwwwwwwwwwwwwww",
            "wwwwwwwwwwwwwwww",
            "wwwkkwwwwwwkkwww",
            "wwwkkwwwwwwkkwww",
            "wwwwwwwwwwwwwwww",
            "wwwwwwwkkwwwwwww",
            "wwwwwwwkkwwwwwww",
            "wwwkwwwwwwwwkwww",
            "wwwwkkkkkkkkwwww",
            ".wwwwwwwwwwwwww.",
            ".wwwwwwwwwwwwww.",
            "..wwwwwwwwwwww..",
            "..www.wwww.www..",
            "..www.wwww.www..",
        };

        private static readonly string[] MaskArt =
        {
            "................",
            "..yyyyyyyyyyyy..",
            ".yyyyyyyyyyyyyy.",
            ".yyyyyyyyyyyyyy.",
            ".yykkkyyyykkkyy.",
            ".yykkkyyyykkkyy.",
            ".yyyyyyyyyyyyyy.",
            ".yyyyyyyyyyyyyy.",
            ".yykyyyyyyyykyy.",
            ".yykkyyyyyykkyy.",
            ".yyykkkkkkkkyyy.",
            "..yyykkkkkkyyy..",
            "..yyyyyyyyyyyy..",
            "...yyyyyyyyyy...",
            ".....yyyyyy.....",
            "................",
        };

        private static readonly string[] ForestArt =
        {
            "....GG..........",
            "...GGGG.........",
            "...GhGG.....GG..",
            "..GGGGGG....GG..",
            "..GGhGGG...GGGG.",
            ".GGGGGGGG..GhGG.",
            ".GhGGGGhG..GGGG.",
            "GGGGhGGGGGGGhGGG",
            "GGhGGGGGGGGGGGhG",
            "....bb......bb..",
            "....bb......bb..",
            "....bb......bb..",
            "...hbbh....hbbh.",
            "hhhhhhhhhhhhhhhh",
            "................",
            "................",
        };

        private static readonly string[] PieArt =
        {
            "................",
            "................",
            "....w.....w.....",
            "...w.....w......",
            "....w.....w.....",
            "................",
            "....oooooooo....",
            "..ooyoyoyoyooo..",
            ".ooyoyoyoyoyooo.",
            "oooooooooooooooo",
            "gbbbbbbbbbbbbbbg",
            ".gbbbbbbbbbbbbg.",
            "..gggggggggggg..",
            "................",
            "................",
            "................",
        };

        private static readonly string[] BoneArt =
        {
            "................",
            "................",
            "................",
            "................",
            ".ww..........ww.",
            "wwww........wwww",
            "wwwwwwwwwwwwwwww",
            ".wwwwwwwwwwwwww.",
            ".wwwwwwwwwwwwww.",
            "wwwwggggggggwwww",
            "wwww........wwww",
            ".ww..........ww.",
            "................",
            "................",
            "................",
            "................",
        };

        private static readonly string[] BlankArt =
        {
            "................",
            "................",
            "...dddddddddd...",
            "...d........d...",
            "...d........d...",
            "...d........d...",
            "...d........d...",
            "...d...gg...d...",
            "...d...gg...d...",
            "...d........d...",
            "...d........d...",
            "...d........d...",
            "...d........d...",
            "...dddddddddd...",
            "................",
            "................",
        };

        private static readonly string[] SoulArt =
        {
            "................",
            "..rrrr....rrrr..",
            ".rrrrrr..rrrrrr.",
            "rrpprrrrrrrrrrrr",
            "rrprrrrrrrrrrrrr",
            "rrrrrrrrrrrrrrrr",
            "rrrrrrrrrrrrrrrr",
            "rrrrrrrrrrrrrrrr",
            ".rrrrrrrrrrrrrr.",
            "..rrrrrrrrrrrr..",
            "...rrrrrrrrrr...",
            "....rrrrrrrr....",
            ".....rrrrrr.....",
            "......rrrr......",
            ".......rr.......",
            "................",
        };

        // the drawing of each starter card
        private static readonly Dictionary<float, string[]> StarterArt = new Dictionary<float, string[]>
        {
            { CardDatabase.AnnoyingDog, DogArt },
            { CardDatabase.JustActing, MaskArt },
            { CardDatabase.StrangeForest, ForestArt },
            { CardDatabase.Blank, BlankArt },
            { CardDatabase.Pie, PieArt },
            { CardDatabase.DogBone, BoneArt },
            { CardDatabase.BiggerAnnoyingDog, BigDogArt },
        };

        [MenuItem("UTCG/Create Missing Card Assets")]
        public static void CreateMissingMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("UTCG", "Leave Play mode first.", "OK");
                return;
            }
            var library = EnsureCards();
            UnityEditor.Selection.activeObject = library;   // (UTCG.Presentation has a Selection of its own)
            EditorGUIUtility.PingObject(library);
        }

        [MenuItem("UTCG/Redraw Placeholder Art (overwrites pictures)")]
        public static void RedrawPlaceholderMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("UTCG", "Leave Play mode first.", "OK");
                return;
            }
            bool ok = EditorUtility.DisplayDialog("Redraw placeholder art",
                "This writes the placeholder drawings of the starter cards and the Soul again:\n\n" +
                CardArtDir + "/<starter card name>.png\n" + SoulArtPath + "\n\n" +
                "A picture you saved under one of those names is overwritten. Other pictures are not touched.", "Redraw", "Cancel");
            if (ok) RedrawPlaceholderArt();
        }

        /// <summary>
        /// Writes the placeholder files of the starter cards and the Soul again, also where a file is
        /// there already. The files keep their place, so cards that show them need no change.
        /// </summary>
        public static void RedrawPlaceholderArt()
        {
            var written = new List<string>();
            foreach (var def in CardDatabase.CreateDefault().All)
            {
                if (StarterArt.TryGetValue(def.cardId, out var rows))
                {
                    string path = CardArtDir + "/" + def.cardName + ".png";
                    WriteSprite(path, rows);
                    written.Add(path);
                }
                Object.DestroyImmediate(def);
            }
            WriteSprite(SoulArtPath, SoulArt);
            written.Add(SoulArtPath);
            AssetDatabase.SaveAssets();
            Debug.Log("UTCG: placeholder art redrawn: " + string.Join(", ", written));
        }

        /// <summary>The Card Library asset, or null when the project has none yet.</summary>
        public static CardLibrary LoadLibrary() => AssetDatabase.LoadAssetAtPath<CardLibrary>(LibraryPath);

        /// <summary>Every CardDefinition asset of the project.</summary>
        public static List<CardDefinition> FindCardAssets()
        {
            var found = new List<CardDefinition>();
            foreach (var guid in AssetDatabase.FindAssets("t:" + nameof(CardDefinition)))
            {
                var card = AssetDatabase.LoadAssetAtPath<CardDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (card != null) found.Add(card);
            }
            return found;
        }

        /// <summary>
        /// Makes sure the starter cards and the Card Library exist as assets and returns the library.
        /// Creates only what is missing: a starter card counts as present when an asset has its
        /// Card ID or sits at its path.
        /// </summary>
        public static CardLibrary EnsureCards()
        {
            EnsureFolder(CardDir);
            var library = LoadLibrary();
            bool newLibrary = library == null;
            if (newLibrary)
            {
                library = ScriptableObject.CreateInstance<CardLibrary>();
                AssetDatabase.CreateAsset(library, LibraryPath);
            }

            var byId = new Dictionary<float, CardDefinition>();
            foreach (var card in FindCardAssets())
                if (!byId.ContainsKey(card.cardId)) byId[card.cardId] = card;

            // the starter set in memory; a card of it that refers to another one does so by object,
            // which has to become a reference to that card's asset
            var defaults = new List<CardDefinition>(CardDatabase.CreateDefault().All);
            var requiredId = new Dictionary<CardDefinition, float>();
            foreach (var def in defaults)
                if (def.requirementCard != null) requiredId[def] = def.requirementCard.cardId;
            // the same for Effect Card and for the Card of an entry of the Effects list (Set Field, Gain Item)
            var effectCardId = new Dictionary<CardDefinition, float>();
            var doCardId = new Dictionary<EffectDo, float>();
            foreach (var def in defaults)
            {
                if (def.effectCard != null) effectCardId[def] = def.effectCard.cardId;
                if (def.effects == null) continue;
                foreach (var e in def.effects)
                    if (e != null && e.does != null)
                        foreach (var d in e.does)
                            if (d != null && d.card != null) doCardId[d] = d.card.cardId;
            }

            var created = new List<string>();
            var starter = new List<CardDefinition>();
            var unused = new List<CardDefinition>();
            foreach (var def in defaults)
            {
                string path = CardDir + "/" + def.cardName + ".asset";
                if (!byId.TryGetValue(def.cardId, out var asset)) asset = AssetDatabase.LoadAssetAtPath<CardDefinition>(path);
                if (asset != null) { starter.Add(asset); unused.Add(def); continue; }
                if (File.Exists(path))
                {
                    Debug.LogWarning("UTCG: " + path + " exists but is not a card asset; the starter card \"" + def.cardName + "\" was not created.");
                    unused.Add(def);
                    continue;
                }

                if (requiredId.TryGetValue(def, out float neededId))
                {
                    byId.TryGetValue(neededId, out var needed);
                    if (needed == null) Debug.LogWarning("UTCG: \"" + def.cardName + "\" needs the card with Card ID "
                        + CardDefinition.FormatId(neededId) + ", which has no asset; assign Requirement Card by hand.");
                    def.requirementCard = needed;
                }
                if (effectCardId.TryGetValue(def, out float effectId))
                {
                    byId.TryGetValue(effectId, out var other);
                    if (other == null) Debug.LogWarning("UTCG: \"" + def.cardName + "\" needs the card with Card ID "
                        + CardDefinition.FormatId(effectId) + ", which has no asset; assign Effect Card by hand.");
                    def.effectCard = other;
                }
                if (def.effects != null)
                    foreach (var e in def.effects)
                        if (e != null && e.does != null)
                            foreach (var d in e.does)
                            {
                                if (d == null || !doCardId.TryGetValue(d, out float cardId)) continue;
                                byId.TryGetValue(cardId, out var other);
                                if (other == null) Debug.LogWarning("UTCG: \"" + def.cardName + "\" needs the card with Card ID "
                                    + CardDefinition.FormatId(cardId) + ", which has no asset; assign the Card of its Effects entry by hand.");
                                d.card = other;
                            }
                if (StarterArt.TryGetValue(def.cardId, out var rows))
                    def.art = EnsureSprite(CardArtDir + "/" + def.cardName + ".png", rows);
                AssetDatabase.CreateAsset(def, path);
                byId[def.cardId] = def;
                starter.Add(def);
                created.Add(def.cardName);
                if (!newLibrary && !library.cards.Contains(def)) library.cards.Add(def);
            }
            if (newLibrary) library.cards.AddRange(starter);
            foreach (var def in unused) Object.DestroyImmediate(def);   // in-memory copies of cards that have an asset already

            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            if (newLibrary || created.Count > 0)
                Debug.Log("UTCG: card assets in " + CardDir + ": created " + (created.Count == 0 ? "no card" : string.Join(", ", created))
                    + (newLibrary ? " and the Card Library" : "") + ". The library lists " + library.cards.Count + " card(s).");
            return library;
        }

        // =====================================================================
        // placeholder pictures
        // =====================================================================

        /// <summary>The sprite at <paramref name="path"/>; when no file is there, the drawing saved as one.</summary>
        private static Sprite EnsureSprite(string path, string[] rows)
        {
            if (File.Exists(path)) return AssetDatabase.LoadAssetAtPath<Sprite>(path);   // never replace a picture that is there
            return WriteSprite(path, rows);
        }

        /// <summary>Saves the drawing as a PNG at <paramref name="path"/> (replacing the file) and imports it as a sprite.</summary>
        private static Sprite WriteSprite(string path, string[] rows)
        {
            EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
            var texture = Draw(rows);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.spritePixelsPerUnit = 100f;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        /// <summary>The drawing as a texture: every character a square of TexelsPerPixel texels.</summary>
        private static Texture2D Draw(string[] rows)
        {
            int size = ArtPixels * TexelsPerPixel;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                // texture row 0 is the bottom, the first row of the drawing is the top
                int row = ArtPixels - 1 - y / TexelsPerPixel;
                string line = row < rows.Length ? rows[row] : "";
                for (int x = 0; x < size; x++)
                {
                    int col = x / TexelsPerPixel;
                    char c = col < line.Length ? line[col] : '.';
                    pixels[y * size + x] = Palette.TryGetValue(c, out var colour) ? colour : new Color32(0, 0, 0, 0);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
