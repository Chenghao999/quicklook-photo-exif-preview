using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace PhotoExifPreview.Core
{
    /// <summary>
    /// Minimal ICC v2/v4 matrix-shaper RGB profile (colourant matrix + tone curves). Used to bring
    /// wide-gamut photos (Display P3 from iPhones, Adobe RGB from cameras) into the sRGB colour
    /// space WPF displays, matching lumen-raw's behaviour.
    ///
    /// Supported: RGB profiles with XYZ PCS, rXYZ/gXYZ/bXYZ colorant tags and curv/para rTRC/gTRC/bTRC.
    /// Not supported: LUT-based (A2B/B2A) profiles — those are reported as unsupported and left alone.
    /// </summary>
    public sealed class IccProfile
    {
        // D50-adapted sRGB colorant matrix (rows: X, Y, Z; columns: R, G, B) and its inverse.
        private static readonly double[] SrgbMatrix =
        {
            0.4360747, 0.3850649, 0.1430804,
            0.2225045, 0.7168786, 0.0606169,
            0.0139322, 0.0971045, 0.7141733,
        };

        private static readonly double[] SrgbInverse =
        {
            3.1338561, -1.6168667, -0.4906146,
            -0.9787684, 1.9161415, 0.0334540,
            0.0719453, -0.2289914, 1.4052427,
        };

        // Adobe RGB (1998) colorants adapted to D50, gamma 563/256 (from the standard profile).
        private static readonly double[] AdobeRgbR =
        {
            0.60974121, 0.31111145, 0.01947021,
        };
        private static readonly double[] AdobeRgbG =
        {
            0.20527649, 0.62567139, 0.06086731,
        };
        private static readonly double[] AdobeRgbB =
        {
            0.14918518, 0.06321716, 0.74456787,
        };
        private const double AdobeRgbGamma = 2.19921875;

        private const int SrgbEncodeTableSize = 16384;
        private static readonly byte[] SrgbEncodeTable = BuildSrgbEncodeTable();

        private double[] _combined;      // linear source RGB -> linear sRGB (3x3, row-major)
        private ToneCurve[] _curves;     // per channel R, G, B
        private double[][] _decodeLut;   // per channel: 8-bit value -> linear [0, 1]

        public string Description { get; private set; }

        /// <summary>Display label (shorter, used in the source badge).</summary>
        public string ShortName { get; private set; }

        /// <summary>The ICC bytes describing this profile (embedded bytes or a generated one).</summary>
        public byte[] RawBytes { get; private set; }

        /// <summary>True when the profile is a matrix/TRC RGB profile we can convert from.</summary>
        public bool IsSupported { get; private set; }

        /// <summary>True when the profile is mathematically equivalent to sRGB (no conversion needed).</summary>
        public bool IsSrgbEquivalent { get; private set; }

        public bool NeedsConversion
        {
            get { return IsSupported && !IsSrgbEquivalent; }
        }

        /// <summary>The built-in Adobe RGB (1998) profile used when a camera only tags EXIF ColorSpace.</summary>
        public static IccProfile AdobeRgb { get; } = CreateAdobeRgb();

        private static IccProfile CreateAdobeRgb()
        {
            byte[] bytes = BuildMatrixProfile("Adobe RGB (1998)", AdobeRgbR, AdobeRgbG, AdobeRgbB, AdobeRgbGamma, false);
            var profile = TryParse(bytes);
            return profile;
        }

        /// <summary>
        /// Parses an ICC profile. Returns null when the bytes are not an ICC profile at all; returns
        /// a profile with <see cref="IsSupported"/> = false when it is an ICC profile we cannot convert from
        /// (e.g. LUT-based or non-RGB).
        /// </summary>
        public static IccProfile TryParse(byte[] bytes)
        {
            if (bytes == null || bytes.Length < 132)
                return null;
            if (Signature(bytes, 36) != "acsp")
                return null;

            string colourSpace = Signature(bytes, 16);
            string pcs = Signature(bytes, 20);
            int tagCount = ReadU32(bytes, 128);
            var tags = new Dictionary<string, int[]>(StringComparer.Ordinal);
            if (tagCount > 0 && tagCount <= 1000 && 132 + tagCount * 12 <= bytes.Length)
            {
                for (int i = 0; i < tagCount; i++)
                {
                    int entry = 132 + i * 12;
                    string sig = Signature(bytes, entry);
                    int offset = ReadU32(bytes, entry + 4);
                    int size = ReadU32(bytes, entry + 8);
                    if (offset < 0 || size < 0 || (long)offset + size > bytes.Length)
                        continue;
                    if (!tags.ContainsKey(sig))
                        tags[sig] = new[] { offset, size };
                }
            }

            string description = null;
            int[] descTag;
            if (tags.TryGetValue("desc", out descTag))
                description = ReadDescription(bytes, descTag[0], descTag[1]);
            if (string.IsNullOrEmpty(description))
                description = "ICC";

            var profile = new IccProfile
            {
                Description = description,
                ShortName = ShortenDescription(description),
                RawBytes = bytes,
            };

            if (colourSpace != "RGB " || pcs != "XYZ ")
                return profile;

            double[] rXyz, gXyz, bXyz;
            ToneCurve rCurve, gCurve, bCurve;
            if (!TryReadXyz(bytes, tags, "rXYZ", out rXyz) ||
                !TryReadXyz(bytes, tags, "gXYZ", out gXyz) ||
                !TryReadXyz(bytes, tags, "bXYZ", out bXyz) ||
                !TryReadCurve(bytes, tags, "rTRC", out rCurve) ||
                !TryReadCurve(bytes, tags, "gTRC", out gCurve) ||
                !TryReadCurve(bytes, tags, "bTRC", out bCurve))
                return profile;

            // Colorant tags are columns of the source RGB->XYZ matrix (PCS D50).
            double[] source =
            {
                rXyz[0], gXyz[0], bXyz[0],
                rXyz[1], gXyz[1], bXyz[1],
                rXyz[2], gXyz[2], bXyz[2],
            };
            double[] combined = Multiply(SrgbInverse, source);

            profile._combined = combined;
            profile._curves = new[] { rCurve, gCurve, bCurve };
            profile.IsSupported = true;
            profile.IsSrgbEquivalent = IsIdentity(combined) && CurvesMatchSrgb(profile._curves);
            profile.BuildDecodeLuts();
            return profile;
        }

        /// <summary>
        /// Converts RGB24 pixels (top-down, tightly packed) from this profile to sRGB, in place.
        /// </summary>
        public void ConvertToSrgb(byte[] rgb, int width, int height)
        {
            if (!NeedsConversion)
                return;
            if (rgb == null)
                throw new ArgumentNullException(nameof(rgb));
            long pixelCount = (long)width * height;
            if (width <= 0 || height <= 0 || rgb.Length < pixelCount * 3)
                throw new ArgumentException("RGB buffer is too small for the given dimensions.", nameof(rgb));
            if (_decodeLut == null)
                BuildDecodeLuts();

            double[] c = _combined;
            double[] rLut = _decodeLut[0];
            double[] gLut = _decodeLut[1];
            double[] bLut = _decodeLut[2];
            byte[] encode = SrgbEncodeTable;
            int maxIndex = SrgbEncodeTableSize;

            int length = (int)(pixelCount * 3);
            for (int i = 0; i < length; i += 3)
            {
                double r = rLut[rgb[i]];
                double g = gLut[rgb[i + 1]];
                double b = bLut[rgb[i + 2]];
                double sr = c[0] * r + c[1] * g + c[2] * b;
                double sg = c[3] * r + c[4] * g + c[5] * b;
                double sb = c[6] * r + c[7] * g + c[8] * b;
                rgb[i] = Encode(sr, encode, maxIndex);
                rgb[i + 1] = Encode(sg, encode, maxIndex);
                rgb[i + 2] = Encode(sb, encode, maxIndex);
            }
        }

        /// <summary>Converts a single 8-bit RGB triple (exposed for tests / CLI diagnostics).</summary>
        public void ConvertPixel(ref byte r, ref byte g, ref byte b)
        {
            byte[] px = { r, g, b };
            ConvertToSrgb(px, 1, 1);
            r = px[0];
            g = px[1];
            b = px[2];
        }

        private static byte Encode(double linear, byte[] table, int maxIndex)
        {
            if (double.IsNaN(linear) || linear <= 0)
                return table[0];
            if (linear >= 1)
                return table[maxIndex];
            int index = (int)(linear * maxIndex + 0.5);
            if (index < 0) index = 0;
            else if (index > maxIndex) index = maxIndex;
            return table[index];
        }

        private void BuildDecodeLuts()
        {
            _decodeLut = new double[3][];
            for (int ch = 0; ch < 3; ch++)
            {
                var lut = new double[256];
                for (int i = 0; i < 256; i++)
                    lut[i] = _curves[ch].Evaluate(i / 255.0);
                _decodeLut[ch] = lut;
            }
        }

        private static byte[] BuildSrgbEncodeTable()
        {
            var table = new byte[SrgbEncodeTableSize + 1];
            for (int i = 0; i <= SrgbEncodeTableSize; i++)
            {
                double linear = (double)i / SrgbEncodeTableSize;
                double v = linear <= 0.0031308
                    ? 12.92 * linear
                    : 1.055 * Math.Pow(linear, 1.0 / 2.4) - 0.055;
                int b = (int)Math.Round(v * 255.0);
                if (b < 0) b = 0;
                else if (b > 255) b = 255;
                table[i] = (byte)b;
            }
            return table;
        }

        private static double SrgbDecode(double v)
        {
            if (v <= 0) return 0;
            if (v >= 1) return 1;
            return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        }

        private static bool CurvesMatchSrgb(ToneCurve[] curves)
        {
            foreach (var curve in curves)
            {
                for (int i = 0; i < 256; i += 3)
                {
                    double x = i / 255.0;
                    double diff = Math.Abs(curve.Evaluate(x) - SrgbDecode(x));
                    if (diff > 0.004)
                        return false;
                }
            }
            return true;
        }

        private static bool IsIdentity(double[] m)
        {
            for (int row = 0; row < 3; row++)
            {
                for (int col = 0; col < 3; col++)
                {
                    double expected = row == col ? 1.0 : 0.0;
                    if (Math.Abs(m[row * 3 + col] - expected) > 0.01)
                        return false;
                }
            }
            return true;
        }

        private static double[] Multiply(double[] a, double[] b)
        {
            var result = new double[9];
            for (int row = 0; row < 3; row++)
            {
                for (int col = 0; col < 3; col++)
                {
                    result[row * 3 + col] =
                        a[row * 3] * b[col] +
                        a[row * 3 + 1] * b[3 + col] +
                        a[row * 3 + 2] * b[6 + col];
                }
            }
            return result;
        }

        private static string ShortenDescription(string description)
        {
            if (string.IsNullOrEmpty(description))
                return "ICC";
            if (description.IndexOf("Adobe RGB", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Adobe RGB";
            return description.Trim();
        }

        // ------------------------------------------------------------------------------------
        // tag parsing
        // ------------------------------------------------------------------------------------

        private static bool TryReadXyz(byte[] data, Dictionary<string, int[]> tags, string name, out double[] xyz)
        {
            xyz = null;
            int[] loc;
            if (!tags.TryGetValue(name, out loc) || loc[1] < 20)
                return false;
            int o = loc[0];
            if (Signature(data, o) != "XYZ ")
                return false;
            xyz = new[]
            {
                ReadS15Fixed16(data, o + 8),
                ReadS15Fixed16(data, o + 12),
                ReadS15Fixed16(data, o + 16),
            };
            return true;
        }

        private static bool TryReadCurve(byte[] data, Dictionary<string, int[]> tags, string name, out ToneCurve curve)
        {
            curve = null;
            int[] loc;
            if (!tags.TryGetValue(name, out loc))
                return false;
            int o = loc[0];
            int size = loc[1];
            if (size < 12)
                return false;
            string sig = Signature(data, o);
            if (sig == "curv")
            {
                int count = ReadU32(data, o + 8);
                if (count == 0)
                {
                    curve = ToneCurve.Identity();
                    return true;
                }
                if (count == 1)
                {
                    if (size < 14)
                        return false;
                    double gamma = ReadU16(data, o + 12) / 256.0;
                    if (gamma <= 0)
                        return false;
                    curve = ToneCurve.Power(gamma);
                    return true;
                }
                if (count > (size - 12) / 2 || count > 65536)
                    return false;
                var table = new ushort[count];
                for (int i = 0; i < count; i++)
                    table[i] = (ushort)ReadU16(data, o + 12 + i * 2);
                curve = ToneCurve.Table(table);
                return true;
            }
            if (sig == "para")
            {
                int functionType = ReadU16(data, o + 8);
                int count;
                switch (functionType)
                {
                    case 0: count = 1; break;
                    case 1: count = 3; break;
                    case 2: count = 4; break;
                    case 3: count = 5; break;
                    case 4: count = 7; break;
                    default: return false;
                }
                if (size < 12 + count * 4)
                    return false;
                var p = new double[count];
                for (int i = 0; i < count; i++)
                    p[i] = ReadS15Fixed16(data, o + 12 + i * 4);
                curve = ToneCurve.Parametric(functionType, p);
                return true;
            }
            return false;
        }

        private static string ReadDescription(byte[] data, int offset, int size)
        {
            if (size < 12)
                return null;
            string sig = Signature(data, offset);
            if (sig == "desc")
            {
                int asciiCount = ReadU32(data, offset + 8);
                if (asciiCount <= 0 || asciiCount > size - 12)
                    return null;
                string text = Encoding.ASCII.GetString(data, offset + 12, asciiCount);
                int nul = text.IndexOf('\0');
                if (nul >= 0)
                    text = text.Substring(0, nul);
                return text.Trim();
            }
            if (sig == "mluc")
            {
                int records = ReadU32(data, offset + 8);
                int recordSize = ReadU32(data, offset + 12);
                if (records <= 0 || records > 100 || recordSize < 12)
                    return null;
                string fallback = null;
                for (int i = 0; i < records; i++)
                {
                    int rec = offset + 16 + i * recordSize;
                    if (rec + 12 > offset + size)
                        break;
                    int length = ReadU32(data, rec + 4);
                    int textOffset = ReadU32(data, rec + 8);
                    if (length <= 0 || length > size || (long)offset + textOffset + length > offset + size)
                        continue;
                    string text = Encoding.BigEndianUnicode.GetString(data, offset + textOffset, length);
                    int nul = text.IndexOf('\0');
                    if (nul >= 0)
                        text = text.Substring(0, nul);
                    text = text.Trim();
                    if (text.Length == 0)
                        continue;
                    string lang = Encoding.ASCII.GetString(data, rec, 2);
                    if (string.Equals(lang, "en", StringComparison.OrdinalIgnoreCase))
                        return text;
                    if (fallback == null)
                        fallback = text;
                }
                return fallback;
            }
            if (sig == "text")
            {
                string text = Encoding.ASCII.GetString(data, offset + 8, size - 8);
                int nul = text.IndexOf('\0');
                if (nul >= 0)
                    text = text.Substring(0, nul);
                return text.Trim();
            }
            return null;
        }

        // ------------------------------------------------------------------------------------
        // writing (used to generate the built-in Adobe RGB profile and test profiles)
        // ------------------------------------------------------------------------------------

        /// <summary>
        /// Builds a minimal ICC v4 matrix/TRC RGB profile. Used for the built-in Adobe RGB (1998)
        /// fallback (cameras that only tag EXIF ColorSpace = Adobe RGB) and for tests.
        /// </summary>
        public static byte[] BuildMatrixProfile(string description, double[] rXyz, double[] gXyz, double[] bXyz,
            double gamma, bool srgbToneCurve)
        {
            var tags = new List<KeyValuePair<string, byte[]>>();
            tags.Add(new KeyValuePair<string, byte[]>("desc", BuildMlucTag(description)));
            tags.Add(new KeyValuePair<string, byte[]>("cprt", BuildMlucTag("Public Domain")));
            tags.Add(new KeyValuePair<string, byte[]>("wtpt", BuildXyzTag(0.96420288, 1.0, 0.82490540)));
            tags.Add(new KeyValuePair<string, byte[]>("rXYZ", BuildXyzTag(rXyz[0], rXyz[1], rXyz[2])));
            tags.Add(new KeyValuePair<string, byte[]>("gXYZ", BuildXyzTag(gXyz[0], gXyz[1], gXyz[2])));
            tags.Add(new KeyValuePair<string, byte[]>("bXYZ", BuildXyzTag(bXyz[0], bXyz[1], bXyz[2])));
            byte[] trc = srgbToneCurve
                ? BuildParaTag(3, new[] { 2.4, 1.0 / 1.055, 0.055 / 1.055, 1.0 / 12.92, 0.04045 })
                : BuildParaTag(0, new[] { gamma });
            tags.Add(new KeyValuePair<string, byte[]>("rTRC", trc));
            tags.Add(new KeyValuePair<string, byte[]>("gTRC", trc));
            tags.Add(new KeyValuePair<string, byte[]>("bTRC", trc));

            int tagTableSize = 4 + tags.Count * 12;
            int dataOffset = 128 + tagTableSize;
            int cursor = dataOffset;
            var offsets = new int[tags.Count];
            var sizes = new int[tags.Count];
            for (int i = 0; i < tags.Count; i++)
            {
                offsets[i] = cursor;
                sizes[i] = tags[i].Value.Length;
                cursor += (sizes[i] + 3) & ~3;
            }

            byte[] result = new byte[cursor];
            WriteU32(result, 0, (uint)result.Length);
            WriteU32(result, 8, 0x04300000); // ICC v4.3
            WriteAscii(result, 12, "mntr");
            WriteAscii(result, 16, "RGB ");
            WriteAscii(result, 20, "XYZ ");
            WriteU16(result, 24, 2026);
            WriteU16(result, 26, 1);
            WriteU16(result, 28, 1);
            WriteAscii(result, 36, "acsp");
            WriteU32(result, 64, 0); // perceptual rendering intent
            WriteS15Fixed16(result, 68, 0.96420288);
            WriteS15Fixed16(result, 72, 1.0);
            WriteS15Fixed16(result, 76, 0.82490540);
            WriteU32(result, 128, (uint)tags.Count);
            for (int i = 0; i < tags.Count; i++)
            {
                int entry = 132 + i * 12;
                WriteAscii(result, entry, tags[i].Key);
                WriteU32(result, entry + 4, (uint)offsets[i]);
                WriteU32(result, entry + 8, (uint)sizes[i]);
                Array.Copy(tags[i].Value, 0, result, offsets[i], sizes[i]);
            }
            return result;
        }

        private static byte[] BuildXyzTag(double x, double y, double z)
        {
            var data = new byte[20];
            WriteAscii(data, 0, "XYZ ");
            WriteS15Fixed16(data, 8, x);
            WriteS15Fixed16(data, 12, y);
            WriteS15Fixed16(data, 16, z);
            return data;
        }

        private static byte[] BuildParaTag(int functionType, double[] parameters)
        {
            var data = new byte[12 + parameters.Length * 4];
            WriteAscii(data, 0, "para");
            WriteU16(data, 8, (ushort)functionType);
            WriteU16(data, 10, 0);
            for (int i = 0; i < parameters.Length; i++)
                WriteS15Fixed16(data, 12 + i * 4, parameters[i]);
            return data;
        }

        private static byte[] BuildMlucTag(string text)
        {
            byte[] utf16 = Encoding.BigEndianUnicode.GetBytes(text);
            var data = new byte[28 + utf16.Length];
            WriteAscii(data, 0, "mluc");
            WriteU32(data, 8, 1);          // one record
            WriteU32(data, 12, 12);        // record size
            data[16] = (byte)'e';
            data[17] = (byte)'n';
            data[18] = (byte)'U';
            data[19] = (byte)'S';
            WriteU32(data, 20, (uint)utf16.Length);
            WriteU32(data, 24, 28);        // offset from the start of the tag
            Array.Copy(utf16, 0, data, 28, utf16.Length);
            return data;
        }

        // ------------------------------------------------------------------------------------
        // helpers
        // ------------------------------------------------------------------------------------

        private static string Signature(byte[] data, int offset)
        {
            if (data == null || offset < 0 || offset + 4 > data.Length)
                return string.Empty;
            return new string(new[]
            {
                (char)data[offset], (char)data[offset + 1], (char)data[offset + 2], (char)data[offset + 3],
            });
        }

        private static int ReadU16(byte[] data, int offset)
        {
            return (data[offset] << 8) | data[offset + 1];
        }

        private static int ReadU32(byte[] data, int offset)
        {
            return (data[offset] << 24) | (data[offset + 1] << 16) | (data[offset + 2] << 8) | data[offset + 3];
        }

        private static double ReadS15Fixed16(byte[] data, int offset)
        {
            return (int)unchecked((uint)ReadU32(data, offset)) / 65536.0;
        }

        private static void WriteU16(byte[] data, int offset, ushort value)
        {
            data[offset] = (byte)(value >> 8);
            data[offset + 1] = (byte)value;
        }

        private static void WriteU32(byte[] data, int offset, uint value)
        {
            data[offset] = (byte)(value >> 24);
            data[offset + 1] = (byte)(value >> 16);
            data[offset + 2] = (byte)(value >> 8);
            data[offset + 3] = (byte)value;
        }

        private static void WriteS15Fixed16(byte[] data, int offset, double value)
        {
            int fixedValue = (int)Math.Round(value * 65536.0);
            WriteU32(data, offset, unchecked((uint)fixedValue));
        }

        private static void WriteAscii(byte[] data, int offset, string text)
        {
            for (int i = 0; i < text.Length; i++)
                data[offset + i] = (byte)text[i];
        }

        private sealed class ToneCurve
        {
            private int _kind; // 0 identity, 1 power, 2 table, 10+functionType = para
            private double _g, _a, _b, _c, _d, _e, _f;
            private double[] _table;

            public static ToneCurve Identity()
            {
                return new ToneCurve { _kind = 0 };
            }

            public static ToneCurve Power(double gamma)
            {
                return new ToneCurve { _kind = 1, _g = gamma };
            }

            public static ToneCurve Table(ushort[] table)
            {
                var values = new double[table.Length];
                for (int i = 0; i < table.Length; i++)
                    values[i] = table[i] / 65535.0;
                return new ToneCurve { _kind = 2, _table = values };
            }

            public static ToneCurve Parametric(int functionType, double[] p)
            {
                var curve = new ToneCurve { _kind = 10 + functionType };
                switch (functionType)
                {
                    case 0:
                        curve._g = p[0];
                        break;
                    case 1:
                        curve._g = p[0]; curve._a = p[1]; curve._b = p[2];
                        break;
                    case 2:
                        curve._g = p[0]; curve._a = p[1]; curve._b = p[2]; curve._c = p[3];
                        break;
                    case 3:
                        curve._g = p[0]; curve._a = p[1]; curve._b = p[2]; curve._c = p[3]; curve._d = p[4];
                        break;
                    case 4:
                        curve._g = p[0]; curve._a = p[1]; curve._b = p[2]; curve._c = p[3];
                        curve._d = p[4]; curve._e = p[5]; curve._f = p[6];
                        break;
                }
                return curve;
            }

            public double Evaluate(double x)
            {
                if (x <= 0)
                {
                    if (_kind == 12) return _c;             // function type 2
                    if (_kind == 14) return _f;             // function type 4
                    return 0;
                }
                if (x > 1) x = 1;
                switch (_kind)
                {
                    case 0:
                        return x;
                    case 1:
                        return Math.Pow(x, _g);
                    case 2:
                    {
                        double pos = x * (_table.Length - 1);
                        int i = (int)pos;
                        if (i >= _table.Length - 1)
                            return _table[_table.Length - 1];
                        double frac = pos - i;
                        return _table[i] + frac * (_table[i + 1] - _table[i]);
                    }
                    case 10:
                        return Math.Pow(x, _g);
                    case 11:
                    {
                        double v = _a * x + _b;
                        return v > 0 ? Math.Pow(v, _g) : 0;
                    }
                    case 12:
                    {
                        double v = _a * x + _b;
                        return (v > 0 ? Math.Pow(v, _g) : 0) + _c;
                    }
                    case 13:
                        return x >= _d ? Math.Pow(Math.Max(_a * x + _b, 0), _g) : _c * x;
                    case 14:
                        return x >= _d ? Math.Pow(Math.Max(_a * x + _b, 0), _g) + _e : _c * x + _f;
                    default:
                        return x;
                }
            }
        }
    }
}
