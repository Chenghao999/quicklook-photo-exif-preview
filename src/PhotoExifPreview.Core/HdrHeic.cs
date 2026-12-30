using System;
using System.Globalization;
using System.Text;

namespace PhotoExifPreview.Core
{
    /// <summary>
    /// HDR HEIC helpers. iPhones store HDR photos as an 8-bit SDR HEVC base image plus an
    /// "urn:com:apple:photo:2020:aux:hdrgainmap" auxiliary image and XMP HDRGainMap metadata
    /// (headroom); the base image is already the correct SDR rendition, so it is shown as-is and
    /// the gain map metadata is reported. HEIC files whose primary image is PQ or HLG (10-bit
    /// HDR) are tone-mapped to SDR (BT.2408 203-nit reference white + highlight roll-off, like
    /// the Canon CR3 HDR-PQ path).
    /// </summary>
    public static class HdrHeic
    {
        public const int TransferPq = 16;
        public const int TransferHlg = 18;
        private const double ReferenceWhiteNits = 203.0;
        private const string HeadroomOpen = "<HDRGainMap:HDRGainMapHeadroom>";
        private const string HeadroomClose = "</HDRGainMap:HDRGainMapHeadroom>";
        private const string VersionOpen = "<HDRGainMap:HDRGainMapVersion>";
        private const string VersionClose = "</HDRGainMap:HDRGainMapVersion>";
        private const string AuxType = "urn:com:apple:photo:2020:aux:hdrgainmap";

        public static bool IsHdrTransfer(int transferCharacteristics)
        {
            return transferCharacteristics == TransferPq || transferCharacteristics == TransferHlg;
        }

        /// <summary>
        /// Finds the Apple HDR gain map metadata in raw HEIF bytes (XMP HDRGainMapHeadroom /
        /// HDRGainMapVersion, stored as plain text in the XMP item). Returns false when absent.
        /// </summary>
        public static bool TryParseAppleGainMap(byte[] fileBytes, out double headroom, out int version)
        {
            headroom = 0;
            version = 0;
            if (fileBytes == null || fileBytes.Length == 0)
                return false;
            string text = Encoding.ASCII.GetString(fileBytes);
            string headroomText = ReadElement(text, HeadroomOpen, HeadroomClose);
            if (string.IsNullOrEmpty(headroomText))
                return false;
            double value;
            if (!double.TryParse(headroomText.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value) ||
                double.IsNaN(value) || double.IsInfinity(value) || value <= 1.0 || value > 100.0)
                return false;
            headroom = value;
            string versionText = ReadElement(text, VersionOpen, VersionClose);
            int v;
            if (!string.IsNullOrEmpty(versionText) && int.TryParse(versionText.Trim(), out v))
                version = v;
            return true;
        }

        public static bool HasAppleGainMapAuxType(byte[] fileBytes)
        {
            if (fileBytes == null || fileBytes.Length == 0)
                return false;
            return Encoding.ASCII.GetString(fileBytes).IndexOf(AuxType, StringComparison.Ordinal) >= 0;
        }

        private static string ReadElement(string text, string open, string close)
        {
            int start = text.IndexOf(open, StringComparison.Ordinal);
            if (start < 0)
                return null;
            start += open.Length;
            int end = text.IndexOf(close, start, StringComparison.Ordinal);
            return end < 0 ? null : text.Substring(start, end - start);
        }

        /// <summary>SMPTE ST 2084 EOTF: normalized PQ signal → absolute luminance in nits.</summary>
        public static double PqToLinearNits(double signal)
        {
            const double m1 = 2610.0 / 16384.0;
            const double m2 = 2523.0 / 4096.0 * 128.0;
            const double c1 = 3424.0 / 4096.0;
            const double c2 = 2413.0 / 4096.0 * 32.0;
            const double c3 = 2392.0 / 4096.0 * 32.0;
            if (signal <= 0) return 0;
            if (signal > 1) signal = 1;
            double power = Math.Pow(signal, 1.0 / m2);
            double numerator = power - c1;
            if (numerator <= 0) return 0;
            double value = numerator / (c2 - c3 * power);
            return 10000.0 * Math.Pow(value, 1.0 / m1);
        }

        /// <summary>HLG inverse OETF (scene linear 0..1, normalized so 0.75 signal = 1.0).</summary>
        public static double HlgToLinear(double signal)
        {
            const double a = 0.17883277;
            const double b = 1.0 - 4.0 * a;
            double c = 0.5 - a * Math.Log(4.0 * a);
            if (signal <= 0) return 0;
            if (signal > 1) signal = 1;
            double scene = signal <= 0.5 ? signal * signal / 3.0 : (Math.Exp((signal - c) / a) + b) / 12.0;
            // inverse OETF at the 75% HLG reference-white signal
            double normalizer = (Math.Exp((0.75 - c) / a) + b) / 12.0;
            return scene / normalizer;
        }

        /// <summary>BT.2408 reference white (203 nits) → SDR white; highlights roll off smoothly.</summary>
        public static double SdrToneMap(double nits)
        {
            double x = nits / ReferenceWhiteNits;
            if (x <= 0.8)
                return x;
            return 0.8 + 0.2 * (1.0 - Math.Exp(-(x - 0.8) / 0.2));
        }

        /// <summary>
        /// Tone-maps an RGB24 image carrying a PQ or HLG transfer function (BT.2020 primaries) to
        /// 8-bit SDR sRGB. Returns a new buffer; when the transfer is not PQ/HLG the input is returned.
        /// </summary>
        public static byte[] ConvertToSdr(byte[] rgb, int width, int height, int transferCharacteristics)
        {
            if (!IsHdrTransfer(transferCharacteristics) || rgb == null)
                return rgb;
            long pixelCount = (long)width * height;
            if (width <= 0 || height <= 0 || rgb.Length < pixelCount * 3)
                return rgb;
            bool pq = transferCharacteristics == TransferPq;
            var result = new byte[rgb.Length];
            for (int i = 0; i < (int)(pixelCount * 3); i += 3)
            {
                double r = DecodeHdr(rgb[i] / 255.0, pq);
                double g = DecodeHdr(rgb[i + 1] / 255.0, pq);
                double b = DecodeHdr(rgb[i + 2] / 255.0, pq);
                // BT.2020 → BT.709/sRGB linear primaries.
                double sr = 1.6605 * r - 0.5876 * g - 0.0728 * b;
                double sg = -0.1246 * r + 1.1329 * g - 0.0083 * b;
                double sb = -0.0182 * r - 0.1006 * g + 1.1187 * b;
                result[i] = EncodeSrgb(SdrClip(sr));
                result[i + 1] = EncodeSrgb(SdrClip(sg));
                result[i + 2] = EncodeSrgb(SdrClip(sb));
            }
            return result;
        }

        private static double DecodeHdr(double signal, bool pq)
        {
            double nits = pq ? PqToLinearNits(signal) : HlgToLinear(signal) * ReferenceWhiteNits;
            return SdrToneMap(nits);
        }

        private static double SdrClip(double linear)
        {
            if (linear <= 0) return 0;
            if (linear >= 1) return 1;
            return linear;
        }

        private static byte EncodeSrgb(double linear)
        {
            if (linear <= 0) return 0;
            if (linear >= 1) return 255;
            double v = linear <= 0.0031308 ? 12.92 * linear : 1.055 * Math.Pow(linear, 1.0 / 2.4) - 0.055;
            if (v <= 0) return 0;
            if (v >= 1) return 255;
            return (byte)Math.Round(v * 255.0);
        }
    }
}
