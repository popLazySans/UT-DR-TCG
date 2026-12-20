// GifToSpriteSheetTests.cs — the GIF tool of the editor (UTCG > GIF to Sprite Sheet...):
// reading a .gif (UtcgGifDecoder), laying the frames out on a sheet, the times of a
// Frame Animation, and one whole conversion into sprites and an animation asset.
// The GIFs are built here byte by byte, so the tests need no picture file of the project.
// The conversion test saves into its own folder (Assets/UtcgGifTestTemp) and deletes it.
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UTCG.Core;
using UTCG.EditorTools;

namespace UTCG.Tests.EditMode
{
    [TestFixture]
    public class GifToSpriteSheetTests
    {
        private const string TempFolder = "Assets/UtcgGifTestTemp";

        private static readonly Color32 Red = new Color32(255, 0, 0, 255);
        private static readonly Color32 Green = new Color32(0, 255, 0, 255);
        private static readonly Color32 Blue = new Color32(0, 0, 255, 255);
        private static readonly Color32 White = new Color32(255, 255, 255, 255);
        private static readonly Color32 None = new Color32(0, 0, 0, 0);
        // colour index 3 (white) is the one the frames below use as "see-through"
        private static readonly Color32[] Table = { Red, Green, Blue, White };

        private readonly List<Object> _temp = new List<Object>();

        [SetUp]
        public void RemoveLeftovers() => DeleteTempFolder();

        private static void DeleteTempFolder()
        {
            if (AssetDatabase.IsValidFolder(TempFolder)) AssetDatabase.DeleteAsset(TempFolder);
        }

        [TearDown]
        public void CleanUp()
        {
            foreach (var o in _temp) if (o != null) Object.DestroyImmediate(o);
            _temp.Clear();
            DeleteTempFolder();
        }

        // ------------------------------------------------------------------
        // a GIF writer just good enough for tests: 4 colours, and every pixel sent as
        // "clear code + colour", which is valid LZW that never grows past 3-bit codes
        // ------------------------------------------------------------------
        private sealed class GifWriter
        {
            private readonly List<byte> _bytes = new List<byte>();

            public GifWriter(int width, int height, bool loopForever)
            {
                foreach (char c in "GIF89a") _bytes.Add((byte)c);
                U16(width); U16(height);
                _bytes.Add(0x81);   // a global table of 4 colours follows
                _bytes.Add(0); _bytes.Add(0);
                foreach (var c in Table) { _bytes.Add(c.r); _bytes.Add(c.g); _bytes.Add(c.b); }
                if (!loopForever) return;
                _bytes.Add(0x21); _bytes.Add(0xFF); _bytes.Add(11);
                foreach (char c in "NETSCAPE2.0") _bytes.Add((byte)c);
                _bytes.Add(3); _bytes.Add(1); U16(0); _bytes.Add(0);
            }

            private void U16(int value) { _bytes.Add((byte)(value & 0xFF)); _bytes.Add((byte)(value >> 8)); }

            /// <summary>One frame. <paramref name="indices"/>: a colour index per pixel, rows from the top (for an interlaced frame: in stored order).</summary>
            public GifWriter Frame(int left, int top, int width, int height, int[] indices, int delay, int disposal,
                int transparentIndex = -1, bool interlaced = false)
            {
                _bytes.Add(0x21); _bytes.Add(0xF9); _bytes.Add(4);
                _bytes.Add((byte)((disposal << 2) | (transparentIndex >= 0 ? 1 : 0)));
                U16(delay);
                _bytes.Add((byte)(transparentIndex >= 0 ? transparentIndex : 0));
                _bytes.Add(0);

                _bytes.Add(0x2C);
                U16(left); U16(top); U16(width); U16(height);
                _bytes.Add((byte)(interlaced ? 0x40 : 0));

                const int minCodeSize = 2, clear = 4, end = 5, bitsPerCode = 3;
                _bytes.Add(minCodeSize);
                var packed = new List<byte>();
                int buffer = 0, count = 0;
                void Put(int code)
                {
                    buffer |= code << count;
                    count += bitsPerCode;
                    while (count >= 8) { packed.Add((byte)(buffer & 0xFF)); buffer >>= 8; count -= 8; }
                }
                foreach (int index in indices) { Put(clear); Put(index); }
                Put(end);
                if (count > 0) packed.Add((byte)buffer);
                for (int at = 0; at < packed.Count; at += 255)
                {
                    int size = Mathf.Min(255, packed.Count - at);
                    _bytes.Add((byte)size);
                    for (int i = 0; i < size; i++) _bytes.Add(packed[at + i]);
                }
                _bytes.Add(0);
                return this;
            }

            public byte[] End()
            {
                _bytes.Add(0x3B);
                return _bytes.ToArray();
            }
        }

        /// <summary>
        /// Three frames on a 4 x 3 canvas. Frame 2 paints only two pixels and is cleared away
        /// afterwards; frame 3 paints one pixel. Frame times 0.05 s, "0" and 0.2 s.
        /// </summary>
        private static byte[] ThreeFrames() => new GifWriter(4, 3, loopForever: true)
            .Frame(0, 0, 4, 3, new[] { 0, 0, 0, 0, 1, 1, 1, 1, 3, 2, 2, 3 }, delay: 5, disposal: 1, transparentIndex: 3)
            .Frame(1, 1, 2, 1, new[] { 2, 3 }, delay: 0, disposal: 2, transparentIndex: 3)
            .Frame(0, 0, 1, 1, new[] { 2 }, delay: 20, disposal: 0)
            .End();

        // what a viewer shows for ThreeFrames, rows from the top
        private static readonly Color32[][] ThreeFramesShown =
        {
            new[] { Red, Red, Red, Red,   Green, Green, Green, Green,   None, Blue, Blue, None },
            new[] { Red, Red, Red, Red,   Green, Blue, Green, Green,    None, Blue, Blue, None },
            new[] { Blue, Red, Red, Red,  Green, None, None, Green,     None, Blue, Blue, None },
        };

        private static void AssertPixels(Color32[] expected, Color32[] actual, string what)
        {
            Assert.AreEqual(expected.Length, actual.Length, what + ": number of pixels");
            for (int i = 0; i < expected.Length; i++)
            {
                var e = expected[i];
                var a = actual[i];
                bool same = e.a == 0 ? a.a == 0 : e.r == a.r && e.g == a.g && e.b == a.b && e.a == a.a;
                Assert.IsTrue(same, what + ": pixel " + i + " is " + a + ", expected " + e);
            }
        }

        // ------------------------------------------------------------------
        // reading a GIF
        // ------------------------------------------------------------------

        [Test]
        public void Decode_ComposesEveryFrameOntoTheWholeCanvas()
        {
            var gif = UtcgGifDecoder.Decode(ThreeFrames());
            Assert.AreEqual(4, gif.Width);
            Assert.AreEqual(3, gif.Height);
            Assert.AreEqual(3, gif.Frames.Count);
            Assert.IsTrue(gif.LoopsForever);
            Assert.AreEqual(5, gif.Frames[0].DelayCentiseconds);
            Assert.AreEqual(0, gif.Frames[1].DelayCentiseconds);
            Assert.AreEqual(20, gif.Frames[2].DelayCentiseconds);
            for (int i = 0; i < 3; i++) AssertPixels(ThreeFramesShown[i], gif.Frames[i].Pixels, "frame " + i);
        }

        [Test]
        public void Decode_RestoreToPrevious_PutsBackWhatWasThereBeforeTheFrame()
        {
            var bytes = new GifWriter(2, 1, loopForever: false)
                .Frame(0, 0, 2, 1, new[] { 0, 0 }, delay: 10, disposal: 1)
                .Frame(0, 0, 1, 1, new[] { 1 }, delay: 10, disposal: 3)   // green, then taken away again
                .Frame(1, 0, 1, 1, new[] { 2 }, delay: 10, disposal: 0)
                .End();
            var gif = UtcgGifDecoder.Decode(bytes);
            Assert.IsFalse(gif.LoopsForever, "no loop block: plays once");
            AssertPixels(new[] { Red, Red }, gif.Frames[0].Pixels, "frame 0");
            AssertPixels(new[] { Green, Red }, gif.Frames[1].Pixels, "frame 1");
            AssertPixels(new[] { Red, Blue }, gif.Frames[2].Pixels, "frame 2");
        }

        [Test]
        public void Decode_InterlacedFrame_PutsTheRowsBackInOrder()
        {
            // 1 x 5, stored in the order of the four passes: rows 0, 4, 2, 1, 3
            var bytes = new GifWriter(1, 5, loopForever: true)
                .Frame(0, 0, 1, 5, new[] { 0, 1, 2, 3, 0 }, delay: 10, disposal: 0, interlaced: true)
                .End();
            var gif = UtcgGifDecoder.Decode(bytes);
            AssertPixels(new[] { Red, White, Blue, Red, Green }, gif.Frames[0].Pixels, "rows");
        }

        [Test]
        public void Decode_ReadsRealLzwData()
        {
            // The 10 x 10 sample picture of Matthew Flickinger's "What's in a GIF": packed the usual
            // way, with codes growing from 3 to 6 bits. Colours: 0 white, 1 red, 2 blue, 3 black.
            byte[] bytes =
            {
                0x47, 0x49, 0x46, 0x38, 0x39, 0x61, 0x0A, 0x00, 0x0A, 0x00, 0x91, 0x00, 0x00,
                0xFF, 0xFF, 0xFF, 0xFF, 0x00, 0x00, 0x00, 0x00, 0xFF, 0x00, 0x00, 0x00,
                0x21, 0xF9, 0x04, 0x00, 0x00, 0x00, 0x00, 0x00,
                0x2C, 0x00, 0x00, 0x00, 0x00, 0x0A, 0x00, 0x0A, 0x00, 0x00,
                0x02, 0x16, 0x8C, 0x2D, 0x99, 0x87, 0x2A, 0x1C, 0xDC, 0x33, 0xA0, 0x02, 0x75, 0xEC, 0x95, 0xFA,
                0xA8, 0xDE, 0x60, 0x8C, 0x04, 0x91, 0x4C, 0x01, 0x00,
                0x3B,
            };
            string[] rows =
            {
                "1111122222",
                "1111122222",
                "1111122222",
                "1110000222",
                "1110000222",
                "2220000111",
                "2220000111",
                "2222211111",
                "2222211111",
                "2222211111",
            };
            var palette = new[] { White, Red, Blue };
            var expected = new Color32[100];
            for (int y = 0; y < 10; y++)
                for (int x = 0; x < 10; x++)
                    expected[y * 10 + x] = palette[rows[y][x] - '0'];

            var gif = UtcgGifDecoder.Decode(bytes);
            Assert.AreEqual(1, gif.Frames.Count);
            AssertPixels(expected, gif.Frames[0].Pixels, "sample picture");
        }

        [Test]
        public void Decode_RefusesAFileThatIsNotAGif()
        {
            Assert.Throws<System.FormatException>(() => UtcgGifDecoder.Decode(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0, 0, 0 }));
            Assert.Throws<System.FormatException>(() => UtcgGifDecoder.Decode(new byte[3]));
        }

        // ------------------------------------------------------------------
        // the sheet
        // ------------------------------------------------------------------

        [Test]
        public void Layout_IsTheMostSquareSheet_FramesLeftToRightFromTheTop()
        {
            var layout = UtcgGifToSpriteSheet.Layout(116, 111, 38);
            Assert.AreEqual(6, layout.Columns);
            Assert.AreEqual(7, layout.Rows);
            Assert.AreEqual(6 * 116 + 5 * UtcgGifToSpriteSheet.Gap, layout.Width);
            Assert.AreEqual(7 * 111 + 6 * UtcgGifToSpriteSheet.Gap, layout.Height);
            // texture coordinates count from the bottom: the first frame is in the top-left corner
            Assert.AreEqual(new RectInt(0, layout.Height - 111, 116, 111), layout.RectOf(0));
            Assert.AreEqual(new RectInt(116 + UtcgGifToSpriteSheet.Gap, layout.Height - 111, 116, 111), layout.RectOf(1));
            Assert.AreEqual(new RectInt(116 + UtcgGifToSpriteSheet.Gap, 0, 116, 111), layout.RectOf(37), "the last frame: second in the bottom row");

            var one = UtcgGifToSpriteSheet.Layout(20, 10, 1);
            Assert.AreEqual(20, one.Width);
            Assert.AreEqual(10, one.Height);
        }

        [Test]
        public void SecondsOf_AZeroDelayIsATenthOfASecond_LikeInABrowser()
        {
            Assert.AreEqual(0.1f, UtcgGifToSpriteSheet.SecondsOf(0), 1e-6f);
            Assert.AreEqual(0.1f, UtcgGifToSpriteSheet.SecondsOf(1), 1e-6f);
            Assert.AreEqual(0.02f, UtcgGifToSpriteSheet.SecondsOf(2), 1e-6f);
            Assert.AreEqual(0.09f, UtcgGifToSpriteSheet.SecondsOf(9), 1e-6f);
        }

        // ------------------------------------------------------------------
        // the animation asset
        // ------------------------------------------------------------------

        private FrameAnimation Animation(bool loop, params float[] seconds)
        {
            var a = ScriptableObject.CreateInstance<FrameAnimation>();
            foreach (float s in seconds) a.frames.Add(new FrameAnimation.Frame { seconds = s });
            a.loop = loop;
            _temp.Add(a);
            return a;
        }

        [Test]
        public void FrameIndexAt_FollowsTheTimeOfEachFrame()
        {
            var a = Animation(true, 0.5f, 0.25f, 0.25f);
            Assert.AreEqual(1f, a.TotalSeconds, 1e-6f);
            Assert.AreEqual(0, a.FrameIndexAt(0f));
            Assert.AreEqual(0, a.FrameIndexAt(0.49f));
            Assert.AreEqual(1, a.FrameIndexAt(0.5f));
            Assert.AreEqual(2, a.FrameIndexAt(0.75f));
            Assert.AreEqual(2, a.FrameIndexAt(0.99f));
            Assert.AreEqual(0, a.FrameIndexAt(1f), "looping: starts again");
            Assert.AreEqual(1, a.FrameIndexAt(2.6f));
            Assert.AreEqual(0, a.FrameIndexAt(-3f));

            var once = Animation(false, 0.5f, 0.25f, 0.25f);
            Assert.AreEqual(2, once.FrameIndexAt(1f), "not looping: stays on the last frame");
            Assert.AreEqual(2, once.FrameIndexAt(50f));

            Assert.AreEqual(-1, Animation(true).FrameIndexAt(1f), "no frame");
            Assert.IsNull(Animation(true).SpriteAt(1f));
            Assert.AreEqual(0, Animation(true, 0f, 0f).FrameIndexAt(1f), "frames without time: the first one");
        }

        // ------------------------------------------------------------------
        // a whole conversion
        // ------------------------------------------------------------------

        private static Color32[] SheetPixels(string path, out int width, out int height)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                Assert.IsTrue(texture.LoadImage(File.ReadAllBytes(path)), "the sheet is a readable PNG");
                width = texture.width;
                height = texture.height;
                return texture.GetPixels32();
            }
            finally { Object.DestroyImmediate(texture); }
        }

        private static long FileIdOf(Object o)
        {
            Assert.IsTrue(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o, out string _, out long id));
            return id;
        }

        [Test]
        public void Convert_SavesASheetCutIntoSprites_AndAnAnimationWithTheGifTimes()
        {
            AssetDatabase.CreateFolder("Assets", Path.GetFileName(TempFolder));
            string gifPath = TempFolder + "/tiny.gif";
            File.WriteAllBytes(gifPath, ThreeFrames());
            AssetDatabase.ImportAsset(gifPath, ImportAssetOptions.ForceSynchronousImport);

            var animation = UtcgGifToSpriteSheet.Convert(gifPath, TempFolder);

            string sheetPath = TempFolder + "/tiny_sheet.png", animationPath = TempFolder + "/tiny_anim.asset";
            Assert.AreEqual(animationPath, AssetDatabase.GetAssetPath(animation));
            Assert.IsTrue(animation.loop);
            Assert.AreEqual(3, animation.FrameCount);
            Assert.AreEqual(0.05f, animation.frames[0].seconds, 1e-6f);
            Assert.AreEqual(0.1f, animation.frames[1].seconds, 1e-6f, "a delay of 0 becomes 0.1 s");
            Assert.AreEqual(0.2f, animation.frames[2].seconds, 1e-6f);

            var layout = UtcgGifToSpriteSheet.Layout(4, 3, 3);
            var pixels = SheetPixels(sheetPath, out int width, out int height);
            Assert.AreEqual(layout.Width, width);
            Assert.AreEqual(layout.Height, height);
            for (int i = 0; i < 3; i++)
            {
                var sprite = animation.frames[i].sprite;
                Assert.IsNotNull(sprite, "frame " + i + " has a sprite");
                Assert.AreEqual("tiny_" + i, sprite.name);
                Assert.AreEqual(sheetPath, AssetDatabase.GetAssetPath(sprite));
                var cell = layout.RectOf(i);
                Assert.AreEqual(new Rect(cell.x, cell.y, cell.width, cell.height), sprite.rect, "frame " + i + ": where the sprite is cut");
                Assert.AreEqual(layout.Width, sprite.texture.width, "Unity did not shrink the sheet");

                // the pixels of that cut, read from the top row down, are the frame a viewer shows
                var shown = new Color32[4 * 3];
                for (int y = 0; y < 3; y++)
                    for (int x = 0; x < 4; x++)
                        shown[y * 4 + x] = pixels[(cell.y + 2 - y) * width + cell.x + x];
                AssertPixels(ThreeFramesShown[i], shown, "frame " + i + " on the sheet");
            }

            // again: the same asset and the same sprites, so whatever refers to them still does
            long animationId = FileIdOf(animation), spriteId = FileIdOf(animation.frames[2].sprite);
            var again = UtcgGifToSpriteSheet.Convert(gifPath, TempFolder);
            Assert.AreSame(animation, again);
            Assert.AreEqual(3, again.FrameCount);
            Assert.IsNotNull(again.frames[2].sprite);
            Assert.AreEqual(animationId, FileIdOf(again));
            Assert.AreEqual(spriteId, FileIdOf(again.frames[2].sprite), "the sprite keeps its identity when the GIF is converted again");
        }

        [Test]
        public void ConvertAll_SavesEachGifNextToItself_OrAllInOneFolder_AndGoesOnAfterOneFails()
        {
            AssetDatabase.CreateFolder("Assets", Path.GetFileName(TempFolder));
            AssetDatabase.CreateFolder(TempFolder, "out");
            string first = TempFolder + "/first.gif", second = TempFolder + "/second.gif", missing = TempFolder + "/missing.gif";
            File.WriteAllBytes(first, ThreeFrames());
            File.WriteAllBytes(second, new GifWriter(2, 1, loopForever: false).Frame(0, 0, 2, 1, new[] { 0, 1 }, delay: 7, disposal: 0).End());
            AssetDatabase.ImportAsset(first, ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.ImportAsset(second, ImportAssetOptions.ForceSynchronousImport);

            // no folder given: each next to its GIF; the file that is not there is reported, the rest still converted
            var failures = new List<string>();
            var visited = new List<string>();
            int converted = UtcgGifToSpriteSheet.ConvertAll(new[] { first, missing, second }, null, failures, (i, path) => visited.Add(i + " " + path));
            Assert.AreEqual(2, converted);
            Assert.AreEqual(1, failures.Count);
            StringAssert.StartsWith(missing + ":", failures[0]);
            CollectionAssert.AreEqual(new[] { "0 " + first, "1 " + missing, "2 " + second }, visited);
            Assert.AreEqual(3, AssetDatabase.LoadAssetAtPath<FrameAnimation>(TempFolder + "/first_anim.asset").FrameCount);
            var one = AssetDatabase.LoadAssetAtPath<FrameAnimation>(TempFolder + "/second_anim.asset");
            Assert.AreEqual(1, one.FrameCount);
            Assert.IsFalse(one.loop, "a GIF without a loop block plays once");
            Assert.AreEqual(0.07f, one.frames[0].seconds, 1e-6f);
            Assert.IsNotNull(one.frames[0].sprite);

            // one folder for all; the same GIF named twice would overwrite itself, so the second is refused
            failures.Clear();
            converted = UtcgGifToSpriteSheet.ConvertAll(new[] { first, second, first }, TempFolder + "/out", failures);
            Assert.AreEqual(2, converted);
            Assert.AreEqual(1, failures.Count);
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<FrameAnimation>(TempFolder + "/out/first_anim.asset"));
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<FrameAnimation>(TempFolder + "/out/second_anim.asset"));
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Texture2D>(TempFolder + "/out/second_sheet.png"));
        }

        [Test]
        public void Convert_RefusesWhatIsNotAGifOrNotAFolder()
        {
            Assert.Throws<System.ArgumentException>(() => UtcgGifToSpriteSheet.Convert("Assets/picture.png", "Assets"));
            Assert.Throws<System.ArgumentException>(() => UtcgGifToSpriteSheet.Convert("Assets/picture.gif", "Assets/NoSuchFolderHere"));
        }
    }
}
