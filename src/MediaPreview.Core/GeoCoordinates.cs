using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace MediaPreview.Core
{
    /// <summary>
    /// Parses GPS positions stored in media metadata: ISO 6709 ("+27.9881+086.9250+8848.86/"),
    /// MediaInfo's degrees/minutes/seconds form ("37 deg 46' 30.00\" N, 122 deg 25' 9.84\" W")
    /// and plain decimal "37.7749, -122.4194". Used by Video Pro to show coordinates and offline
    /// place names for videos that carry a location tag.
    /// </summary>
    public static class GeoCoordinates
    {
        private static readonly Regex Iso6709 = new Regex(
            @"^\s*(?<lat>[+-]\d+(?:\.\d+)?)(?<lon>[+-]\d+(?:\.\d+)?)(?:[+-]\d+(?:\.\d+)?)?\s*/?\s*$",
            RegexOptions.Compiled);

        private static readonly Regex DecimalPair = new Regex(
            @"^\s*(?<lat>[+-]?\d+(?:\.\d+)?)\s*[,;\s]\s*(?<lon>[+-]?\d+(?:\.\d+)?)\s*$",
            RegexOptions.Compiled);

        private static readonly Regex DmsPart = new Regex(
            @"(?<d>\d+(?:\.\d+)?)\s*(?:deg|°)\s*(?:(?<m>\d+(?:\.\d+)?)\s*'\s*)?(?:(?<s>\d+(?:\.\d+)?)\s*""?\s*)?(?<h>[NSEWnsew])",
            RegexOptions.Compiled);

        public static bool TryParse(string text, out double latitude, out double longitude)
        {
            latitude = longitude = 0;
            if (string.IsNullOrWhiteSpace(text))
                return false;

            string value = text.Trim();
            Match iso = Iso6709.Match(value);
            if (iso.Success)
            {
                if (double.TryParse(iso.Groups["lat"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out latitude)
                    && double.TryParse(iso.Groups["lon"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out longitude)
                    && Valid(latitude, longitude))
                    return true;
                return false;
            }

            MatchCollection parts = DmsPart.Matches(value);
            if (parts.Count >= 2)
            {
                double? lat = null, lon = null;
                foreach (Match part in parts)
                {
                    double d = Parse(part.Groups["d"].Value);
                    double m = part.Groups["m"].Success ? Parse(part.Groups["m"].Value) : 0;
                    double s = part.Groups["s"].Success ? Parse(part.Groups["s"].Value) : 0;
                    double amount = d + m / 60.0 + s / 3600.0;
                    char hemi = char.ToUpperInvariant(part.Groups["h"].Value[0]);
                    if (hemi == 'S' || hemi == 'W')
                        amount = -amount;
                    if (hemi == 'N' || hemi == 'S')
                        lat = amount;
                    else
                        lon = amount;
                }
                if (lat.HasValue && lon.HasValue && Valid(lat.Value, lon.Value))
                {
                    latitude = lat.Value;
                    longitude = lon.Value;
                    return true;
                }
                return false;
            }

            Match pair = DecimalPair.Match(value);
            if (pair.Success
                && double.TryParse(pair.Groups["lat"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out latitude)
                && double.TryParse(pair.Groups["lon"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out longitude)
                && Valid(latitude, longitude))
                return true;

            latitude = longitude = 0;
            return false;
        }

        public static string Format(double latitude, double longitude)
        {
            return string.Format(CultureInfo.InvariantCulture, "{0:0.######}, {1:0.######}", latitude, longitude);
        }

        private static double Parse(string text)
        {
            return double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        private static bool Valid(double latitude, double longitude)
        {
            return latitude >= -90 && latitude <= 90 && longitude >= -180 && longitude <= 180
                   && !double.IsNaN(latitude) && !double.IsNaN(longitude);
        }
    }
}
