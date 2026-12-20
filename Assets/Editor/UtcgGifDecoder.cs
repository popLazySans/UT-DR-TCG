// UtcgGifDecoder.cs — reads a .gif file into full pictures, one per frame.
// Unity itself imports a GIF as a still picture (first frame only), and has no GIF reader
// a script can call, so the file format is read here: GIF87a / GIF89a, global and local
// colour tables, LZW, interlaced frames, transparency, per-frame delay, frame disposal
// (keep / clear / restore previous) and the NETSCAPE2.0 loop block.
//
// Every frame comes out already composed onto the whole canvas, the way a browser shows
// it: a GIF may store only the part that changed, the result here never does.
// Areas no frame has painted are transparent ("restore to background" clears to
// transparent as well, as browsers do).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace UTCG.EditorTools
{
    public sealed class GifFrame
    {
        /// <summary>The whole canvas, Width x Height, top row first.</summary>
        public Color32[] Pixels;
        /// <summary>The delay as the file states it, in 1/100 s. 0 is common and means "as fast as the viewer goes".</summary>
        public int DelayCentiseconds;
    }

    public sealed class GifImage
    {
        public int Width, Height;
        public readonly List<GifFrame> Frames = new List<GifFrame>();
        /// <summary>False: the file has no loop block, viewers play it once.</summary>
        public bool HasLoopBlock;
        /// <summary>From the loop block: 0 = repeat forever, otherwise how many times to repeat.</summary>
        public int LoopCount;
        public bool LoopsForever => HasLoopBlock && LoopCount == 0;
    }

    public static class UtcgGifDecoder
    {
        private const int MaxCodes = 4096;   // LZW codes are at most 12 bits

        /// <summary>Decodes a whole .gif file. Throws FormatException when the bytes are not a readable GIF.</summary>
        public static GifImage Decode(byte[] data)
        {
            if (data == null || data.Length < 13) throw new FormatException("The file is too short to be a GIF.");
            string signature = System.Text.Encoding.ASCII.GetString(data, 0, 6);
            if (signature != "GIF89a" && signature != "GIF87a") throw new FormatException("The file does not start with a GIF header.");

            var gif = new GifImage { Width = U16(data, 6), Height = U16(data, 8) };
            if (gif.Width == 0 || gif.Height == 0) throw new FormatException("The GIF says its size is 0.");
            int pos = 13;
            Color32[] globalTable = null;
            if ((data[10] & 0x80) != 0) globalTable = ReadTable(data, ref pos, 1 << ((data[10] & 7) + 1));

            var canvas = new Color32[gif.Width * gif.Height];   // starts transparent
            // what the Graphic Control block in front of a frame says about that frame
            int delay = 0, disposal = 0, transparentIndex = -1;

            while (pos < data.Length)
            {
                int block = data[pos++];
                if (block == 0x3B) break;   // trailer: end of file
                if (block == 0x21)          // extension
                {
                    if (pos >= data.Length) break;
                    int label = data[pos++];
                    if (label == 0xF9 && pos + 5 < data.Length && data[pos] == 4)
                    {
                        int packed = data[pos + 1];
                        disposal = (packed >> 2) & 7;
                        delay = U16(data, pos + 2);
                        transparentIndex = (packed & 1) != 0 ? data[pos + 4] : -1;
                        pos += 5;
                        SkipSubBlocks(data, ref pos);
                    }
                    else if (label == 0xFF && pos + 11 < data.Length && data[pos] == 11
                             && System.Text.Encoding.ASCII.GetString(data, pos + 1, 11) == "NETSCAPE2.0")
                    {
                        pos += 12;
                        // sub-block: 3 bytes = 0x01, loop count (2 bytes)
                        if (pos + 3 < data.Length && data[pos] == 3 && data[pos + 1] == 1)
                        {
                            gif.HasLoopBlock = true;
                            gif.LoopCount = U16(data, pos + 2);
                        }
                        SkipSubBlocks(data, ref pos);
                    }
                    else SkipSubBlocks(data, ref pos);   // comment, plain text, other application data
                    continue;
                }
                if (block != 0x2C) break;   // not a frame: the rest cannot be read, keep what there is

                if (pos + 9 > data.Length) break;
                int left = U16(data, pos), top = U16(data, pos + 2);
                int width = U16(data, pos + 4), height = U16(data, pos + 6);
                int flags = data[pos + 8];
                pos += 9;
                Color32[] table = globalTable;
                if ((flags & 0x80) != 0) table = ReadTable(data, ref pos, 1 << ((flags & 7) + 1));
                if (table == null) throw new FormatException("A frame of the GIF has no colour table.");
                bool interlaced = (flags & 0x40) != 0;
                if (pos >= data.Length) break;
                int minCodeSize = data[pos++];
                byte[] packedPixels = ReadSubBlocks(data, ref pos);
                byte[] indices = Unpack(packedPixels, minCodeSize, width * height);

                Color32[] before = disposal == 3 ? (Color32[])canvas.Clone() : null;
                Paint(canvas, gif.Width, gif.Height, indices, left, top, width, height, interlaced, table, transparentIndex);
                gif.Frames.Add(new GifFrame { Pixels = (Color32[])canvas.Clone(), DelayCentiseconds = delay });

                // what happens to this frame's area before the next frame is painted
                if (disposal == 2) Clear(canvas, gif.Width, gif.Height, left, top, width, height);
                else if (disposal == 3) canvas = before;
                delay = 0; disposal = 0; transparentIndex = -1;
            }

            if (gif.Frames.Count == 0) throw new FormatException("The GIF has no picture in it.");
            return gif;
        }

        private static int U16(byte[] data, int at) => data[at] | (data[at + 1] << 8);

        private static Color32[] ReadTable(byte[] data, ref int pos, int count)
        {
            if (pos + count * 3 > data.Length) throw new FormatException("The GIF ends inside a colour table.");
            var table = new Color32[count];
            for (int i = 0; i < count; i++, pos += 3)
                table[i] = new Color32(data[pos], data[pos + 1], data[pos + 2], 255);
            return table;
        }

        private static void SkipSubBlocks(byte[] data, ref int pos)
        {
            while (pos < data.Length)
            {
                int size = data[pos++];
                if (size == 0) return;
                pos += size;
            }
        }

        /// <summary>The data of a chain of sub-blocks (each: a length byte, then that many bytes; length 0 ends it) as one array.</summary>
        private static byte[] ReadSubBlocks(byte[] data, ref int pos)
        {
            int start = pos, total = 0;
            while (pos < data.Length)
            {
                int size = data[pos++];
                if (size == 0) break;
                size = Math.Min(size, data.Length - pos);
                total += size;
                pos += size;
            }
            var joined = new byte[total];
            int at = 0, p = start;
            while (at < total)
            {
                int size = Math.Min(data[p++], total - at);
                Buffer.BlockCopy(data, p, joined, at, size);
                at += size;
                p += size;
            }
            return joined;
        }

        /// <summary>LZW as GIF uses it: variable-width codes, low bit first. Returns one colour index per pixel.</summary>
        private static byte[] Unpack(byte[] packed, int minCodeSize, int pixelCount)
        {
            if (minCodeSize < 1 || minCodeSize > 8) throw new FormatException("A frame of the GIF has an unreadable code size (" + minCodeSize + ").");
            var output = new byte[pixelCount];
            var prefix = new short[MaxCodes];
            var suffix = new byte[MaxCodes];
            var stack = new byte[MaxCodes + 1];

            int clear = 1 << minCodeSize, end = clear + 1;
            int available = clear + 2, codeSize = minCodeSize + 1, codeMask = (1 << codeSize) - 1;
            int previous = -1, first = 0;
            int bitBuffer = 0, bitCount = 0, read = 0, stackTop = 0, written = 0;
            for (int code = 0; code < clear; code++) suffix[code] = (byte)code;

            while (written < pixelCount)
            {
                if (stackTop > 0) { output[written++] = stack[--stackTop]; continue; }

                if (bitCount < codeSize)
                {
                    if (read >= packed.Length) break;   // data ran out: the rest stays index 0
                    bitBuffer |= packed[read++] << bitCount;
                    bitCount += 8;
                    continue;
                }
                int codeIn = bitBuffer & codeMask;
                bitBuffer >>= codeSize;
                bitCount -= codeSize;

                if (codeIn == end || codeIn > available) break;
                if (codeIn == clear)
                {
                    codeSize = minCodeSize + 1;
                    codeMask = (1 << codeSize) - 1;
                    available = clear + 2;
                    previous = -1;
                    continue;
                }
                if (previous == -1)
                {
                    if (codeIn >= clear) break;   // the first code after a clear must be a plain colour
                    stack[stackTop++] = suffix[codeIn];
                    previous = codeIn;
                    first = codeIn;
                    continue;
                }

                int walk = codeIn;
                if (codeIn == available) { stack[stackTop++] = (byte)first; walk = previous; }   // the code being defined right now
                while (walk > clear) { stack[stackTop++] = suffix[walk]; walk = prefix[walk]; }
                first = suffix[walk];
                stack[stackTop++] = (byte)first;

                if (available < MaxCodes)
                {
                    prefix[available] = (short)previous;
                    suffix[available] = (byte)first;
                    available++;
                    if ((available & codeMask) == 0 && available < MaxCodes) { codeSize++; codeMask = (1 << codeSize) - 1; }
                }
                previous = codeIn;
            }
            return output;
        }

        private static void Paint(Color32[] canvas, int canvasWidth, int canvasHeight, byte[] indices,
            int left, int top, int width, int height, bool interlaced, Color32[] table, int transparentIndex)
        {
            int[] rows = interlaced ? InterlacedRows(height) : null;
            for (int line = 0; line < height; line++)
            {
                int y = top + (rows != null ? rows[line] : line);
                if (y < 0 || y >= canvasHeight) continue;
                int source = line * width, target = y * canvasWidth + left;
                for (int x = 0; x < width; x++)
                {
                    int cx = left + x;
                    if (cx < 0 || cx >= canvasWidth) continue;
                    int index = indices[source + x];
                    if (index == transparentIndex) continue;   // leaves what is under it
                    canvas[target + x] = index < table.Length ? table[index] : new Color32(0, 0, 0, 255);
                }
            }
        }

        /// <summary>An interlaced frame stores its rows in four passes; this gives the real row of each stored row.</summary>
        private static int[] InterlacedRows(int height)
        {
            var rows = new int[height];
            int n = 0;
            for (int y = 0; y < height; y += 8) rows[n++] = y;
            for (int y = 4; y < height; y += 8) rows[n++] = y;
            for (int y = 2; y < height; y += 4) rows[n++] = y;
            for (int y = 1; y < height; y += 2) rows[n++] = y;
            return rows;
        }

        private static void Clear(Color32[] canvas, int canvasWidth, int canvasHeight, int left, int top, int width, int height)
        {
            var none = new Color32(0, 0, 0, 0);
            int x0 = Math.Max(0, left), x1 = Math.Min(canvasWidth, left + width);
            int y0 = Math.Max(0, top), y1 = Math.Min(canvasHeight, top + height);
            for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                    canvas[y * canvasWidth + x] = none;
        }
    }
}
