using System;
using System.Text;
using UnityEngine;

namespace Akik
{
    /// <summary>
    /// Draws a web address as a QR code. Always version 5, error correction L, mask 0: 37 modules a side and room for 106
    /// characters, which any address of the pairing page fits in.
    /// </summary>
    public static class Qr
    {
        const int Side = 37, Data = 108, Check = 26, Quiet = 4;
        /// <summary>Level L and mask 0, with the check bits the standard gives them.</summary>
        const int Format = 0b111011111000100;

        /// <summary>One texel per module, with the white margin a camera needs.</summary>
        public static Texture2D Draw(string text)
        {
            var dark = new bool[Side, Side];
            var taken = new bool[Side, Side];
            void Set(int x, int y, bool on) => (dark[x, y], taken[x, y]) = (on, true);

            for (int i = 0; i < Side; i++)
            {
                Set(6, i, i % 2 == 0);
                Set(i, 6, i % 2 == 0);
            }
            Finder(3, 3);
            Finder(Side - 4, 3);
            Finder(3, Side - 4);
            for (int y = -2; y <= 2; y++)
                for (int x = -2; x <= 2; x++)
                    Set(30 + x, 30 + y, Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)) != 1);
            for (int i = 0; i < 15; i++)
            {
                bool on = (Format >> i & 1) != 0;
                Set(8, i < 6 ? i : i < 8 ? i + 1 : Side - 15 + i, on);
                Set(i < 8 ? Side - 1 - i : i < 9 ? 7 : 14 - i, 8, on);
            }
            Set(8, Side - 8, true);

            void Finder(int cx, int cy)
            {
                for (int y = -4; y <= 4; y++)
                    for (int x = -4; x <= 4; x++)
                        if (cx + x is >= 0 and < Side && cy + y is >= 0 and < Side)
                            Set(cx + x, cy + y, Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)) is not (2 or 4));
            }

            // The bits run up and down in columns two wide, from the lower right, and skip the timing column.
            var words = Words(text);
            int bit = 0;
            for (int right = Side - 1; right > 0; right -= 2)
            {
                if (right == 6) right--;
                bool up = (right + 1 & 2) == 0;
                for (int step = 0; step < Side; step++)
                    for (int x = right; x > right - 2; x--)
                    {
                        int y = up ? Side - 1 - step : step;
                        if (taken[x, y]) continue;
                        bool on = bit < words.Length * 8 && (words[bit >> 3] >> (7 - (bit & 7)) & 1) != 0;
                        dark[x, y] = on ^ (x + y) % 2 == 0;
                        bit++;
                    }
            }

            const int size = Side + 2 * Quiet;
            var picture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int mx = x - Quiet, my = size - 1 - y - Quiet;
                    bool on = mx is >= 0 and < Side && my is >= 0 and < Side && dark[mx, my];
                    picture.SetPixel(x, y, on ? Palette.Ink : Color.white);
                }
            picture.Apply();
            return picture;
        }

        /// <summary>The text as bytes, filled up to the size of the code, and its Reed-Solomon check words.</summary>
        static byte[] Words(string text)
        {
            var bytes = Encoding.UTF8.GetBytes(text);
            if (bytes.Length > Data - 2) throw new ArgumentException($"{bytes.Length} bytes do not fit in the code");
            var words = new byte[Data + Check];
            // Half a byte says "bytes follow", then comes their number, so everything after sits half a byte off.
            words[0] = (byte)(0x40 | bytes.Length >> 4);
            words[1] = (byte)(bytes.Length << 4);
            for (int i = 0; i < bytes.Length; i++)
            {
                words[i + 1] |= (byte)(bytes[i] >> 4);
                words[i + 2] = (byte)(bytes[i] << 4);
            }
            for (int i = bytes.Length + 2; i < Data; i++) words[i] = (byte)((i - bytes.Length) % 2 == 0 ? 0xEC : 0x11);

            var divisor = new byte[Check];
            divisor[Check - 1] = 1;
            for (int i = 0, root = 1; i < Check; i++, root = Times(root, 2))
                for (int j = 0; j < Check; j++)
                    divisor[j] = (byte)(Times(divisor[j], root) ^ (j + 1 < Check ? divisor[j + 1] : 0));
            var rest = new byte[Check];
            for (int i = 0; i < Data; i++)
            {
                int factor = words[i] ^ rest[0];
                for (int j = 0; j < Check; j++)
                    rest[j] = (byte)((j + 1 < Check ? rest[j + 1] : 0) ^ Times(divisor[j], factor));
            }
            rest.CopyTo(words, Data);
            return words;
        }

        /// <summary>A product in the field of 256 elements that QR codes calculate in.</summary>
        static int Times(int a, int b)
        {
            int product = 0;
            for (; b > 0; b >>= 1, a = a << 1 ^ (a >> 7) * 0x11D)
                if ((b & 1) != 0) product ^= a;
            return product;
        }
    }
}
