// UtcgGifToSpriteSheet.cs — menu UTCG > GIF to Sprite Sheet...
// Unity shows only the first frame of a .gif. This tool turns every frame of a GIF into
//   <name>_sheet.png   one picture with all frames side by side, cut into sprites <name>_0, <name>_1, ...
//   <name>_anim.asset  a Frame Animation (Assets/Scripts/Core/FrameAnimation.cs): the sprites in
//                      order, each with the time the GIF gives that frame, and whether it loops
// Both are saved in the folder chosen in the window (empty = next to the GIF). The .gif file
// is only read: it is not changed, and the game does not need it afterwards.
// With several GIFs selected in the Project window, the window offers to convert them all.
//
// Converting the same GIF again draws the sheet again and refills the same animation asset,
// so whatever refers to them keeps working. Import settings changed on the sheet by hand
// (filter mode, compression, pixels per unit) are kept; only the cuts are redone.
//
// From code: UtcgGifToSpriteSheet.Convert(gifPath, outputFolder), or ConvertAll for several.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UTCG.Core;
using Object = UnityEngine.Object;

namespace UTCG.EditorTools
{
    public static class UtcgGifToSpriteSheet
    {
        /// <summary>Empty pixels between two frames on the sheet, so a smoothed picture never picks up its neighbour's edge.</summary>
        public const int Gap = 2;
        /// <summary>A sheet wider or taller than this is refused: Unity would shrink it.</summary>
        public const int MaxSheetSize = 8192;
        public const string SheetSuffix = "_sheet";
        public const string AnimationSuffix = "_anim";

        /// <summary>How the frames are laid out on the sheet: left to right, top row first.</summary>
        public struct SheetLayout
        {
            public int FrameWidth, FrameHeight, Columns, Rows, Width, Height;

            /// <summary>Where frame <paramref name="index"/> is, in Unity's texture coordinates (y counts from the bottom).</summary>
            public RectInt RectOf(int index)
            {
                int col = index % Columns, row = index / Columns;
                int top = row * (FrameHeight + Gap);
                return new RectInt(col * (FrameWidth + Gap), Height - top - FrameHeight, FrameWidth, FrameHeight);
            }
        }

        /// <summary>The most square sheet that holds <paramref name="frameCount"/> frames of that size.</summary>
        public static SheetLayout Layout(int frameWidth, int frameHeight, int frameCount)
        {
            var best = new SheetLayout();
            long bestSide = long.MaxValue, bestArea = long.MaxValue;
            for (int columns = 1; columns <= frameCount; columns++)
            {
                int rows = (frameCount + columns - 1) / columns;
                int width = columns * frameWidth + (columns - 1) * Gap;
                int height = rows * frameHeight + (rows - 1) * Gap;
                long side = Math.Max(width, height), area = (long)width * height;
                if (side > bestSide || (side == bestSide && area >= bestArea)) continue;
                bestSide = side;
                bestArea = area;
                best = new SheetLayout { FrameWidth = frameWidth, FrameHeight = frameHeight, Columns = columns, Rows = rows, Width = width, Height = height };
            }
            return best;
        }

        /// <summary>
        /// Seconds a frame stays on screen. A GIF states it in 1/100 s; 0 or 1 means "as fast as
        /// possible", which browsers show as 0.1 s, and so does this.
        /// </summary>
        public static float SecondsOf(int delayCentiseconds) => (delayCentiseconds <= 1 ? 10 : delayCentiseconds) / 100f;

        public static bool IsGifPath(string path) =>
            !string.IsNullOrEmpty(path) && path.EndsWith(".gif", StringComparison.OrdinalIgnoreCase);

        public static string SheetPath(string gifPath, string outputFolder) =>
            outputFolder.TrimEnd('/') + "/" + Path.GetFileNameWithoutExtension(gifPath) + SheetSuffix + ".png";

        public static string AnimationPath(string gifPath, string outputFolder) =>
            outputFolder.TrimEnd('/') + "/" + Path.GetFileNameWithoutExtension(gifPath) + AnimationSuffix + ".asset";

        /// <summary>Where the files of a GIF go: the chosen folder, or the folder of the GIF when none is chosen.</summary>
        public static string FolderFor(string gifPath, string outputFolder) =>
            string.IsNullOrEmpty(outputFolder) ? Path.GetDirectoryName(gifPath).Replace('\\', '/') : outputFolder;

        /// <summary>
        /// Converts several GIFs, each as <see cref="Convert"/> does. <paramref name="outputFolder"/>
        /// empty: every GIF is saved next to itself. One that cannot be converted does not stop the
        /// others: its path and the reason go into <paramref name="failures"/>. Returns how many were converted.
        /// </summary>
        public static int ConvertAll(IReadOnlyList<string> gifPaths, string outputFolder, List<string> failures, Action<int, string> progress = null)
        {
            var saved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int converted = 0;
            for (int i = 0; i < gifPaths.Count; i++)
            {
                string path = gifPaths[i];
                progress?.Invoke(i, path);
                try
                {
                    string folder = FolderFor(path, outputFolder);
                    // two GIFs of the same name going to one folder would overwrite each other
                    if (!saved.Add(SheetPath(path, folder)))
                        throw new InvalidOperationException("another GIF of the same name was just saved in " + folder + ".");
                    Convert(path, folder);
                    converted++;
                }
                catch (Exception e)
                {
                    failures.Add(path + ": " + e.Message);
                }
            }
            return converted;
        }

        /// <summary>
        /// Reads the GIF at <paramref name="gifPath"/> and saves its sprite sheet and its Frame
        /// Animation in <paramref name="outputFolder"/> (a folder of the project, "Assets/...").
        /// Files of the same name are replaced. Returns the animation asset.
        /// Throws when the file is not a readable GIF or the result cannot be saved.
        /// </summary>
        public static FrameAnimation Convert(string gifPath, string outputFolder)
        {
            if (!IsGifPath(gifPath)) throw new ArgumentException("'" + gifPath + "' is not a .gif file.");
            if (!AssetDatabase.IsValidFolder(outputFolder)) throw new ArgumentException("'" + outputFolder + "' is not a folder of this project.");
            var gif = UtcgGifDecoder.Decode(File.ReadAllBytes(gifPath));
            return Save(gif, Path.GetFileNameWithoutExtension(gifPath), SheetPath(gifPath, outputFolder), AnimationPath(gifPath, outputFolder));
        }

        internal static FrameAnimation Save(GifImage gif, string name, string sheetPath, string animationPath)
        {
            var layout = Layout(gif.Width, gif.Height, gif.Frames.Count);
            if (layout.Width > MaxSheetSize || layout.Height > MaxSheetSize)
                throw new InvalidOperationException("The sprite sheet would be " + layout.Width + " x " + layout.Height
                    + " px, more than the " + MaxSheetSize + " px a texture can be. Use a smaller GIF or one with fewer frames.");
            // looked at before anything is written, so a refusal leaves no half-made sheet behind
            bool animationExists = File.Exists(animationPath);
            var animation = animationExists ? AssetDatabase.LoadAssetAtPath<FrameAnimation>(animationPath) : null;
            if (animationExists && animation == null)
                throw new InvalidOperationException("'" + animationPath + "' is there already and is not a Frame Animation. Move or rename it first.");

            bool newSheet = !File.Exists(sheetPath);
            var texture = BuildSheet(gif, layout);
            try { File.WriteAllBytes(sheetPath, texture.EncodeToPNG()); }
            finally { Object.DestroyImmediate(texture); }
            AssetDatabase.ImportAsset(sheetPath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);

            var importer = (TextureImporter)AssetImporter.GetAtPath(sheetPath);
            if (newSheet)
            {
                // the same settings the card pictures of the project have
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
            }
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            int needed = Mathf.NextPowerOfTwo(Mathf.Max(layout.Width, layout.Height));
            if (importer.maxTextureSize < needed) importer.maxTextureSize = needed;   // otherwise Unity shrinks the sheet

            var cuts = new SpriteMetaData[gif.Frames.Count];
            for (int i = 0; i < cuts.Length; i++)
            {
                var rect = layout.RectOf(i);
                cuts[i] = new SpriteMetaData
                {
                    name = name + "_" + i,
                    rect = new Rect(rect.x, rect.y, rect.width, rect.height),
                    alignment = (int)SpriteAlignment.Center,
                    pivot = new Vector2(0.5f, 0.5f),
                    border = Vector4.zero,
                };
            }
            // The replacement Unity names for this property (ISpriteEditorDataProvider) is part of the
            // 2D Sprite package, which this project does not have.
#pragma warning disable CS0618
            importer.spritesheet = cuts;
#pragma warning restore CS0618
            importer.SaveAndReimport();

            var sprites = new Dictionary<string, Sprite>();
            foreach (var o in AssetDatabase.LoadAllAssetRepresentationsAtPath(sheetPath))
                if (o is Sprite s) sprites[s.name] = s;

            if (animation == null)
            {
                animation = ScriptableObject.CreateInstance<FrameAnimation>();
                AssetDatabase.CreateAsset(animation, animationPath);
            }
            animation.frames.Clear();
            for (int i = 0; i < cuts.Length; i++)
            {
                if (!sprites.TryGetValue(cuts[i].name, out var sprite))
                    throw new InvalidOperationException("Unity did not make the sprite '" + cuts[i].name + "' from " + sheetPath + ".");
                animation.frames.Add(new FrameAnimation.Frame { sprite = sprite, seconds = SecondsOf(gif.Frames[i].DelayCentiseconds) });
            }
            animation.loop = gif.LoopsForever;
            EditorUtility.SetDirty(animation);
            AssetDatabase.SaveAssetIfDirty(animation);

            Debug.Log("UTCG: " + name + ".gif -> " + sheetPath + " (" + cuts.Length + " frames of " + gif.Width + " x " + gif.Height
                + " px, sheet " + layout.Width + " x " + layout.Height + ") and " + animationPath
                + " (" + animation.TotalSeconds.ToString("0.00") + " s, " + (animation.loop ? "loops" : "plays once") + ").", animation);
            return animation;
        }

        /// <summary>All frames on one texture, laid out as <paramref name="layout"/> says. The caller destroys it.</summary>
        public static Texture2D BuildSheet(GifImage gif, SheetLayout layout)
        {
            var pixels = new Color32[layout.Width * layout.Height];   // transparent
            for (int i = 0; i < gif.Frames.Count; i++)
            {
                var rect = layout.RectOf(i);
                var frame = gif.Frames[i].Pixels;
                for (int y = 0; y < gif.Height; y++)
                {
                    // a GIF counts rows from the top, a texture from the bottom
                    int targetRow = rect.y + gif.Height - 1 - y;
                    Array.Copy(frame, y * gif.Width, pixels, targetRow * layout.Width + rect.x, gif.Width);
                }
            }
            var texture = new Texture2D(layout.Width, layout.Height, TextureFormat.RGBA32, false);
            texture.SetPixels32(pixels);
            texture.Apply(false);
            return texture;
        }
    }

    /// <summary>
    /// The window of the tool: choose a GIF, see it move, convert. When several GIFs are
    /// selected in the Project window, one more button converts all of them.
    /// </summary>
    public sealed class UtcgGifToSpriteSheetWindow : EditorWindow
    {
        [SerializeField] private Texture2D _gif;
        [SerializeField] private DefaultAsset _folder;   // empty = the folder of each GIF

        // what was read from the chosen file; rebuilt whenever the choice changes
        private GifImage _decoded;
        private string _error;
        private Texture2D _preview;          // the sheet, only in memory
        private FrameAnimation _timing;      // frame times only, so the preview counts time the way the game will
        private UtcgGifToSpriteSheet.SheetLayout _layout;
        private double _previewStart;
        private bool _loaded;
        private List<string> _selected;      // the .gif files selected in the Project window; null = look again

        [MenuItem("UTCG/GIF to Sprite Sheet...")]
        public static void Open()
        {
            var window = GetWindow<UtcgGifToSpriteSheetWindow>(true, "GIF to Sprite Sheet");
            window.minSize = new Vector2(400f, 460f);
            // opened with a GIF selected in the Project window: start with that one
            if (Selection.activeObject is Texture2D selected && UtcgGifToSpriteSheet.IsGifPath(AssetDatabase.GetAssetPath(selected)))
            {
                window._gif = selected;
                window.Load();
            }
        }

        private string GifPath => _gif != null ? AssetDatabase.GetAssetPath(_gif) : null;

        /// <summary>The folder chosen in the window; null while the field is empty.</summary>
        private string ChosenFolder => _folder != null ? AssetDatabase.GetAssetPath(_folder) : null;

        private List<string> SelectedGifs
        {
            get
            {
                if (_selected != null) return _selected;
                _selected = new List<string>();
                foreach (var texture in Selection.GetFiltered<Texture2D>(SelectionMode.Assets))
                {
                    string path = AssetDatabase.GetAssetPath(texture);
                    if (UtcgGifToSpriteSheet.IsGifPath(path) && !_selected.Contains(path)) _selected.Add(path);
                }
                _selected.Sort(StringComparer.OrdinalIgnoreCase);
                return _selected;
            }
        }

        private void OnSelectionChange() { _selected = null; Repaint(); }
        private void OnProjectChange() { _selected = null; Repaint(); }
        private void OnDisable() => Unload();

        private void Unload()
        {
            if (_preview != null) DestroyImmediate(_preview);
            if (_timing != null) DestroyImmediate(_timing);
            _preview = null;
            _timing = null;
            _decoded = null;
            _error = null;
            _loaded = false;
        }

        /// <summary>Reads the chosen file and prepares the preview; on failure <see cref="_error"/> says why.</summary>
        private void Load()
        {
            Unload();
            _loaded = true;
            string path = GifPath;
            if (string.IsNullOrEmpty(path)) return;
            if (!UtcgGifToSpriteSheet.IsGifPath(path)) { _error = "'" + path + "' is not a .gif file."; return; }
            try
            {
                var gif = UtcgGifDecoder.Decode(File.ReadAllBytes(path));
                _layout = UtcgGifToSpriteSheet.Layout(gif.Width, gif.Height, gif.Frames.Count);
                if (_layout.Width > UtcgGifToSpriteSheet.MaxSheetSize || _layout.Height > UtcgGifToSpriteSheet.MaxSheetSize)
                {
                    _error = "The sprite sheet would be " + _layout.Width + " x " + _layout.Height + " px, more than the "
                        + UtcgGifToSpriteSheet.MaxSheetSize + " px a texture can be. Use a smaller GIF or one with fewer frames.";
                    return;
                }
                _preview = UtcgGifToSpriteSheet.BuildSheet(gif, _layout);
                _preview.hideFlags = HideFlags.HideAndDontSave;
                _preview.filterMode = FilterMode.Point;
                _timing = CreateInstance<FrameAnimation>();
                _timing.hideFlags = HideFlags.HideAndDontSave;
                foreach (var frame in gif.Frames)
                    _timing.frames.Add(new FrameAnimation.Frame { seconds = UtcgGifToSpriteSheet.SecondsOf(frame.DelayCentiseconds) });
                _timing.loop = true;   // the preview always repeats
                _decoded = gif;
                _previewStart = EditorApplication.timeSinceStartup;
            }
            catch (Exception e)
            {
                _error = "Cannot read '" + path + "': " + e.Message;
            }
        }

        // keeps the preview moving
        private void Update()
        {
            if (_decoded != null && _decoded.Frames.Count > 1) Repaint();
        }

        private void OnGUI()
        {
            // after a script reload the fields are kept but what was read from the file is not
            if (!_loaded) Load();

            EditorGUILayout.HelpBox("Unity shows only the first frame of a .gif. This makes one sprite sheet (PNG) with every frame, "
                + "and a Frame Animation asset that keeps their order and the time of each frame.", MessageType.None);
            EditorGUILayout.Space();

            // one line high: shows the file name instead of a thumbnail (the preview below shows the picture)
            var gif = (Texture2D)EditorGUILayout.ObjectField(new GUIContent("GIF", "Drag a .gif file here from the Project window"), _gif, typeof(Texture2D), false,
                GUILayout.Height(EditorGUIUtility.singleLineHeight));
            if (gif != _gif) { _gif = gif; Load(); }
            _folder = (DefaultAsset)EditorGUILayout.ObjectField(new GUIContent("Output Folder", "The folder the files are saved in. Empty: next to each GIF."), _folder, typeof(DefaultAsset), false);

            string chosenFolder = ChosenFolder;
            bool folderOk = chosenFolder == null || AssetDatabase.IsValidFolder(chosenFolder);
            if (!folderOk) EditorGUILayout.HelpBox("Output Folder: '" + chosenFolder + "' is not a folder of this project.", MessageType.Error);

            bool ready = _gif != null && _error == null && _decoded != null;
            if (_gif == null) EditorGUILayout.HelpBox("Choose a .gif file: drag it from the Project window into the GIF field.", MessageType.Info);
            else if (_error != null) EditorGUILayout.HelpBox(_error, MessageType.Error);
            else if (ready) DrawChosen(chosenFolder, folderOk);

            DrawSelected(chosenFolder, folderOk);

            if (!ready) return;
            EditorGUILayout.Space();
            DrawPreview();
        }

        /// <summary>What the GIF in the field holds, what converting it saves, and the button that does it.</summary>
        private void DrawChosen(string chosenFolder, bool folderOk)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Frames", _decoded.Frames.Count + " of " + _decoded.Width + " x " + _decoded.Height + " px");
            EditorGUILayout.LabelField("Length", _timing.TotalSeconds.ToString("0.00") + " s, " + (_decoded.LoopsForever ? "loops" : "plays once"));
            EditorGUILayout.LabelField("Sprite Sheet", _layout.Width + " x " + _layout.Height + " px (" + _layout.Columns + " columns x " + _layout.Rows + " rows)");
            if (!folderOk) return;

            string gifPath = GifPath, folder = UtcgGifToSpriteSheet.FolderFor(gifPath, chosenFolder);
            string sheetPath = UtcgGifToSpriteSheet.SheetPath(gifPath, folder);
            string animationPath = UtcgGifToSpriteSheet.AnimationPath(gifPath, folder);
            bool sheetExists = File.Exists(sheetPath), animationExists = File.Exists(animationPath);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Saves", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(sheetPath + (sheetExists ? "   (replaces the file)" : ""), EditorStyles.wordWrappedLabel);
            EditorGUILayout.LabelField(animationPath + (animationExists ? "   (updates the asset)" : ""), EditorStyles.wordWrappedLabel);
            EditorGUILayout.Space();
            if (GUILayout.Button(sheetExists || animationExists ? "Convert Again" : "Convert", GUILayout.Height(28f)))
                EditorApplication.delayCall += ConvertNow;   // after this OnGUI: a dialog in the middle of it breaks the layout
        }

        /// <summary>Several GIFs selected in the Project window: one button for all of them.</summary>
        private void DrawSelected(string chosenFolder, bool folderOk)
        {
            int count = SelectedGifs.Count;
            if (count < 2) return;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField(count + " GIF files are selected in the Project window", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(chosenFolder == null ? "Each is saved next to its GIF." : "All are saved in " + chosenFolder + ".", EditorStyles.wordWrappedLabel);
            using (new EditorGUI.DisabledScope(!folderOk))
                if (GUILayout.Button("Convert the " + count + " Selected GIFs", GUILayout.Height(28f)))
                    EditorApplication.delayCall += ConvertSelectedNow;
        }

        private void DrawPreview()
        {
            float elapsed = (float)(EditorApplication.timeSinceStartup - _previewStart);
            int index = Mathf.Max(0, _timing.FrameIndexAt(elapsed));
            EditorGUILayout.LabelField("Preview", "frame " + (index + 1) + " / " + _decoded.Frames.Count, EditorStyles.boldLabel);

            var area = GUILayoutUtility.GetRect(64f, 4096f, 64f, 4096f, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            if (Event.current.type != EventType.Repaint) return;
            EditorGUI.DrawRect(area, new Color(0.16f, 0.16f, 0.18f));
            // whole-number zoom keeps the pixels square; a picture larger than the area is shrunk to fit
            float fit = Mathf.Min((area.width - 8f) / _decoded.Width, (area.height - 8f) / _decoded.Height);
            if (fit <= 0f) return;
            float zoom = fit >= 1f ? Mathf.Floor(fit) : fit;
            float width = _decoded.Width * zoom, height = _decoded.Height * zoom;
            var target = new Rect(Mathf.Round(area.center.x - width / 2f), Mathf.Round(area.center.y - height / 2f), width, height);
            var cell = _layout.RectOf(index);
            var uv = new Rect((float)cell.x / _layout.Width, (float)cell.y / _layout.Height,
                (float)cell.width / _layout.Width, (float)cell.height / _layout.Height);
            GUI.DrawTextureWithTexCoords(target, _preview, uv, true);
        }

        /// <summary>Asks before files that are there already are replaced. True: go on.</summary>
        private static bool ConfirmReplacing(List<string> existing)
        {
            if (existing.Count == 0) return true;
            const int shown = 8;
            string list = string.Join("\n", existing.GetRange(0, Mathf.Min(shown, existing.Count)));
            if (existing.Count > shown) list += "\n... and " + (existing.Count - shown) + " more";
            return EditorUtility.DisplayDialog("Convert again?", "Already there:\n" + list
                + "\n\nThe sprite sheet is drawn again and the animation gets the new frames. What uses them keeps working, with the new pictures.",
                "Convert Again", "Cancel");
        }

        private static void AddExisting(List<string> existing, string gifPath, string folder)
        {
            string sheetPath = UtcgGifToSpriteSheet.SheetPath(gifPath, folder);
            string animationPath = UtcgGifToSpriteSheet.AnimationPath(gifPath, folder);
            if (File.Exists(sheetPath)) existing.Add(sheetPath);
            if (File.Exists(animationPath)) existing.Add(animationPath);
        }

        private void ConvertNow()
        {
            if (this == null || _gif == null) return;
            string gifPath = GifPath, folder = UtcgGifToSpriteSheet.FolderFor(gifPath, ChosenFolder);
            if (!UtcgGifToSpriteSheet.IsGifPath(gifPath) || !AssetDatabase.IsValidFolder(folder)) return;
            var existing = new List<string>();
            AddExisting(existing, gifPath, folder);
            if (!ConfirmReplacing(existing)) return;

            try
            {
                var animation = UtcgGifToSpriteSheet.Convert(gifPath, folder);
                Selection.activeObject = animation;
                EditorGUIUtility.PingObject(animation);
            }
            catch (Exception e)
            {
                Debug.LogError("UTCG: could not convert " + gifPath + ": " + e.Message);
                EditorUtility.DisplayDialog("GIF to Sprite Sheet", "Could not convert " + gifPath + ":\n\n" + e.Message, "OK");
            }
            Repaint();
        }

        private void ConvertSelectedNow()
        {
            if (this == null) return;
            _selected = null;   // look at the selection as it is now
            var paths = new List<string>(SelectedGifs);
            string chosenFolder = ChosenFolder;
            if (paths.Count == 0 || (chosenFolder != null && !AssetDatabase.IsValidFolder(chosenFolder))) return;
            var existing = new List<string>();
            foreach (string path in paths) AddExisting(existing, path, UtcgGifToSpriteSheet.FolderFor(path, chosenFolder));
            if (!ConfirmReplacing(existing)) return;

            var failures = new List<string>();
            int converted;
            try
            {
                converted = UtcgGifToSpriteSheet.ConvertAll(paths, chosenFolder, failures,
                    (index, path) => EditorUtility.DisplayProgressBar("GIF to Sprite Sheet", path, (float)index / paths.Count));
            }
            finally { EditorUtility.ClearProgressBar(); }

            Debug.Log("UTCG: converted " + converted + " of the " + paths.Count + " selected GIF files.");
            if (failures.Count > 0)
            {
                Debug.LogError("UTCG: could not convert:\n" + string.Join("\n", failures));
                EditorUtility.DisplayDialog("GIF to Sprite Sheet", "Converted " + converted + " of " + paths.Count + ". Could not convert:\n\n" + string.Join("\n", failures), "OK");
            }
            Repaint();
        }
    }
}
