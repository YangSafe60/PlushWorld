using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace PlushWorld.Input
{
    /// <summary>
    /// Zero-dependency pure C# QR Code generator (Byte mode, ECC Level L, Versions 1..6)
    /// producing a crisp point-filtered Unity Texture2D scannable by any iOS/Android camera.
    /// </summary>
    public static class QrCodeGenerator
    {
        // Data codewords & ECC codewords per version (ECC Level L, single block for V1..V5, 2 blocks for V6)
        private static readonly int[] VersionDataBytes = { 0, 19, 34, 55, 80, 108 };
        private static readonly int[] VersionEccBytes = { 0, 7, 10, 15, 20, 26 };
        private static readonly int[][] AlignmentCoords =
        {
            Array.Empty<int>(),
            Array.Empty<int>(),
            new[] { 6, 18 },
            new[] { 6, 22 },
            new[] { 6, 26 },
            new[] { 6, 30 }
        };

        // Precomputed GF(256) exp/log tables (primitive polynomial 0x11D)
        private static readonly byte[] GfExp = new byte[512];
        private static readonly byte[] GfLog = new byte[256];

        static QrCodeGenerator()
        {
            int x = 1;
            for (int i = 0; i < 255; i++)
            {
                GfExp[i] = (byte)x;
                GfLog[x] = (byte)i;
                x <<= 1;
                if ((x & 0x100) != 0) x ^= 0x11D;
            }
            for (int i = 255; i < 512; i++) GfExp[i] = GfExp[i - 255];
        }

        public static Texture2D GenerateTexture(string payload, int pixelsPerModule = 8, int quietZone = 3)
        {
            bool[,] modules = Encode(payload ?? "http://plushworld.local");
            int n = modules.GetLength(0);
            int totalModules = n + quietZone * 2;
            int texSize = totalModules * pixelsPerModule;

            Texture2D tex = new Texture2D(texSize, texSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            Color32 white = new Color32(252, 249, 242, 255);
            Color32 dark = new Color32(26, 22, 20, 255);
            Color32[] pixels = new Color32[texSize * texSize];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = white;

            for (int row = 0; row < n; row++)
            {
                for (int col = 0; col < n; col++)
                {
                    if (!modules[row, col]) continue;
                    int px0 = (col + quietZone) * pixelsPerModule;
                    // Flip Y so row 0 is at the top of the Unity Texture2D
                    int py0 = (totalModules - 1 - (row + quietZone)) * pixelsPerModule;
                    for (int dy = 0; dy < pixelsPerModule; dy++)
                    {
                        int rowOffset = (py0 + dy) * texSize + px0;
                        for (int dx = 0; dx < pixelsPerModule; dx++)
                        {
                            pixels[rowOffset + dx] = dark;
                        }
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        public static bool[,] Encode(string text)
        {
            byte[] utf8 = Encoding.UTF8.GetBytes(text);
            int version = 1;
            // Byte mode needs 4-bit mode + 8-bit length + 8*len bits + 4-bit terminator
            int neededBytes = utf8.Length + 2;
            while (version < 5 && VersionDataBytes[version] < neededBytes) version++;
            int maxPayload = VersionDataBytes[version] - 2;
            if (utf8.Length > maxPayload)
            {
                Array.Resize(ref utf8, maxPayload);
            }

            int dataCap = VersionDataBytes[version];
            int eccCount = VersionEccBytes[version];
            int size = 17 + version * 4;

            // 1. Build bit stream: Byte Mode (0100) + 8-bit char count + data bytes + terminator + pad
            List<bool> bits = new List<bool>(dataCap * 8);
            AppendBits(bits, 0b0100, 4);
            AppendBits(bits, utf8.Length, 8);
            for (int i = 0; i < utf8.Length; i++) AppendBits(bits, utf8[i], 8);
            int term = Math.Min(4, dataCap * 8 - bits.Count);
            AppendBits(bits, 0, term);
            while (bits.Count % 8 != 0) bits.Add(false);

            byte[] data = new byte[dataCap];
            int byteCount = bits.Count / 8;
            for (int i = 0; i < byteCount; i++)
            {
                byte b = 0;
                for (int bit = 0; bit < 8; bit++)
                {
                    if (bits[i * 8 + bit]) b |= (byte)(1 << (7 - bit));
                }
                data[i] = b;
            }
            for (int i = byteCount, padIdx = 0; i < dataCap; i++, padIdx++)
            {
                data[i] = (padIdx % 2 == 0) ? (byte)0xEC : (byte)0x11;
            }

            // 2. Reed-Solomon ECC codewords
            byte[] ecc = ComputeReedSolomon(data, eccCount);
            byte[] allCodewords = new byte[data.Length + ecc.Length];
            Buffer.BlockCopy(data, 0, allCodewords, 0, data.Length);
            Buffer.BlockCopy(ecc, 0, allCodewords, data.Length, ecc.Length);

            // 3. Allocate matrix & function mask
            bool[,] mat = new bool[size, size];
            bool[,] isFunc = new bool[size, size];

            DrawFinderPattern(mat, isFunc, 0, 0);
            DrawFinderPattern(mat, isFunc, 0, size - 7);
            DrawFinderPattern(mat, isFunc, size - 7, 0);

            // Timing patterns
            for (int i = 8; i < size - 8; i++)
            {
                bool dark = (i % 2) == 0;
                SetFunc(mat, isFunc, 6, i, dark);
                SetFunc(mat, isFunc, i, 6, dark);
            }

            // Alignment patterns (V2..V5)
            int[] align = AlignmentCoords[version];
            for (int i = 0; i < align.Length; i++)
            {
                for (int j = 0; j < align.Length; j++)
                {
                    int r = align[i];
                    int c = align[j];
                    if (isFunc[r, c]) continue;
                    DrawAlignmentPattern(mat, isFunc, r, c);
                }
            }

            // Reserve format info areas & dark module
            for (int i = 0; i < 9; i++)
            {
                if (i != 6)
                {
                    isFunc[8, i] = true;
                    isFunc[i, 8] = true;
                }
            }
            for (int i = 0; i < 8; i++)
            {
                isFunc[8, size - 1 - i] = true;
                isFunc[size - 1 - i, 8] = true;
            }
            SetFunc(mat, isFunc, size - 8, 8, true); // Dark module

            // 4. Place data + ECC bits in standard upward/downward zigzag
            int bitIdx = 0;
            int totalBits = allCodewords.Length * 8;
            bool upward = true;
            for (int right = size - 1; right >= 1; right -= 2)
            {
                if (right == 6) right = 5;
                for (int step = 0; step < size; step++)
                {
                    int r = upward ? (size - 1 - step) : step;
                    for (int dx = 0; dx < 2; dx++)
                    {
                        int c = right - dx;
                        if (isFunc[r, c]) continue;
                        bool dark = false;
                        if (bitIdx < totalBits)
                        {
                            dark = ((allCodewords[bitIdx >> 3] >> (7 - (bitIdx & 7))) & 1) != 0;
                            bitIdx++;
                        }
                        // Apply Mask 0: (r + c) % 2 == 0
                        if (((r + c) & 1) == 0) dark = !dark;
                        mat[r, c] = dark;
                    }
                }
                upward = !upward;
            }

            // 5. Write Format Info for ECC Level L (01) + Mask 0 (000) -> 15-bit BCH(15,5) ^ 0x5412 = 0x77C4
            const int formatBits = 0x77C4;
            for (int i = 0; i < 6; i++) SetFunc(mat, isFunc, 8, i, ((formatBits >> (14 - i)) & 1) != 0);
            SetFunc(mat, isFunc, 8, 7, ((formatBits >> 8) & 1) != 0);
            SetFunc(mat, isFunc, 8, 8, ((formatBits >> 7) & 1) != 0);
            SetFunc(mat, isFunc, 7, 8, ((formatBits >> 6) & 1) != 0);
            for (int i = 0; i < 6; i++) SetFunc(mat, isFunc, 5 - i, 8, ((formatBits >> (5 - i)) & 1) != 0);

            for (int i = 0; i < 7; i++) SetFunc(mat, isFunc, size - 1 - i, 8, ((formatBits >> (14 - i)) & 1) != 0);
            for (int i = 0; i < 8; i++) SetFunc(mat, isFunc, 8, size - 8 + i, ((formatBits >> (7 - i)) & 1) != 0);

            return mat;
        }

        private static void AppendBits(List<bool> bits, int value, int count)
        {
            for (int i = count - 1; i >= 0; i--) bits.Add(((value >> i) & 1) != 0);
        }

        private static void SetFunc(bool[,] mat, bool[,] isFunc, int r, int c, bool dark)
        {
            mat[r, c] = dark;
            isFunc[r, c] = true;
        }

        private static void DrawFinderPattern(bool[,] mat, bool[,] isFunc, int r0, int c0)
        {
            int size = mat.GetLength(0);
            for (int dr = -1; dr <= 7; dr++)
            {
                for (int dc = -1; dc <= 7; dc++)
                {
                    int r = r0 + dr;
                    int c = c0 + dc;
                    if (r < 0 || r >= size || c < 0 || c >= size) continue;
                    bool dark = (dr >= 0 && dr <= 6 && dc >= 0 && dc <= 6) &&
                                (dr == 0 || dr == 6 || dc == 0 || dc == 6 || (dr >= 2 && dr <= 4 && dc >= 2 && dc <= 4));
                    SetFunc(mat, isFunc, r, c, dark);
                }
            }
        }

        private static void DrawAlignmentPattern(bool[,] mat, bool[,] isFunc, int cr, int cc)
        {
            for (int dr = -2; dr <= 2; dr++)
            {
                for (int dc = -2; dc <= 2; dc++)
                {
                    int dist = Math.Max(Math.Abs(dr), Math.Abs(dc));
                    SetFunc(mat, isFunc, cr + dr, cc + dc, dist != 1);
                }
            }
        }

        private static byte[] ComputeReedSolomon(byte[] data, int eccCount)
        {
            byte[] gen = { 1 };
            for (int i = 0; i < eccCount; i++)
            {
                byte[] next = new byte[gen.Length + 1];
                byte factor = GfExp[i];
                for (int j = 0; j < gen.Length; j++)
                {
                    next[j] ^= gen[j];
                    next[j + 1] ^= GfMul(gen[j], factor);
                }
                gen = next;
            }

            byte[] rem = new byte[eccCount];
            for (int i = 0; i < data.Length; i++)
            {
                byte factor = (byte)(data[i] ^ rem[0]);
                Array.Copy(rem, 1, rem, 0, eccCount - 1);
                rem[eccCount - 1] = 0;
                for (int j = 0; j < eccCount; j++)
                {
                    rem[j] ^= GfMul(gen[j + 1], factor);
                }
            }
            return rem;
        }

        private static byte GfMul(byte a, byte b)
        {
            if (a == 0 || b == 0) return 0;
            return GfExp[GfLog[a] + GfLog[b]];
        }
    }
}
