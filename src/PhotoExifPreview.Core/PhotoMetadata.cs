using System.Collections.Generic;
using System.Globalization;

namespace PhotoExifPreview.Core
{
    public sealed class InfoItem
    {
        public InfoItem(string label, string value)
        {
            Label = label;
            Value = value;
        }

        public string Label { get; }
        public string Value { get; }
    }

    public sealed class InfoSection
    {
        public InfoSection(string title)
        {
            Title = title;
        }

        public string Title { get; }
        public List<InfoItem> Items { get; } = new List<InfoItem>();
    }

    /// <summary>
    /// Capture metadata for one photo: key values shown as chips plus grouped sections.
    /// </summary>
    public sealed class PhotoMetadata
    {
        public string FilePath { get; set; }
        public string FileName { get; set; }
        public string FormatLabel { get; set; }
        public string FileSizeDisplay { get; set; }
        public bool IsRaw { get; set; }

        // Key fields
        public string Make { get; set; }
        public string Model { get; set; }
        public string CameraDisplay { get; set; }
        public string LensMake { get; set; }
        public string LensDisplay { get; set; }
        public string Shutter { get; set; }
        public string Aperture { get; set; }
        public string Iso { get; set; }
        public string Focal { get; set; }
        public string Focal35 { get; set; }
        public string ExposureComp { get; set; }
        public string DateTimeDisplay { get; set; }
        public string RawInfo { get; set; }
        public string ColorSpace { get; set; }
        /// <summary>Raw EXIF ColorSpace value (1 = sRGB, 2 = Adobe RGB, 65535 = uncalibrated).</summary>
        public int? ColorSpaceValue { get; set; }
        /// <summary>Interoperability Index, e.g. "R98" (sRGB) or "R03" (Adobe RGB).</summary>
        public string InteropIndex { get; set; }
        /// <summary>True when EXIF tags say the pixels are Adobe RGB (ColorSpace = 2 or InteropIndex R03).</summary>
        public bool ExifColorSpaceAdobeRgb { get; set; }
        /// <summary>Embedded ICC profile description, e.g. "Display P3" or "sRGB IEC61966-2.1".</summary>
        public string IccProfile { get; set; }
        /// <summary>HDR gain map metadata summary, e.g. "HDR gain map · 5.300947× headroom".</summary>
        public string HdrInfo { get; set; }
        public string Software { get; set; }

        public int Width { get; set; }
        public int Height { get; set; }
        public int Orientation { get; set; } = 1;
        public int? BitsPerSample { get; set; }
        /// <summary>Star rating 0-5 from XMP (xmp:Rating): sidecar .xmp first, then embedded XMP.</summary>
        public int? Rating { get; set; }

        public bool HasGps { get; set; }
        public double? Latitude { get; set; }
        public double? Longitude { get; set; }
        public double? Altitude { get; set; }
        /// <summary>English place names resolved offline from the GPS coordinates (null when unknown).</summary>
        public string Country { get; set; }
        public string Region { get; set; }
        public string City { get; set; }
        public string Suburb { get; set; }

        public List<InfoSection> Sections { get; set; } = new List<InfoSection>();
        public List<InfoSection> AllSections { get; set; } = new List<InfoSection>();
        public int AllTagCount { get; set; }
        public string Error { get; set; }

        public bool HasDimensions
        {
            get { return Width > 0 && Height > 0; }
        }

        public string DimensionsDisplay
        {
            get
            {
                if (!HasDimensions)
                    return null;
                double megapixels = Width * (double)Height / 1000000.0;
                return string.Format(CultureInfo.InvariantCulture, "{0} × {1} ({2:0.#} MP)", Width, Height, megapixels);
            }
        }

        public bool HasPlace
        {
            get { return !string.IsNullOrEmpty(Country) || !string.IsNullOrEmpty(Region) || !string.IsNullOrEmpty(City) || !string.IsNullOrEmpty(Suburb); }
        }

        public bool HasShootingData
        {
            get
            {
                return !string.IsNullOrEmpty(Shutter) || !string.IsNullOrEmpty(Aperture) ||
                       !string.IsNullOrEmpty(Iso) || !string.IsNullOrEmpty(Focal) ||
                       !string.IsNullOrEmpty(ExposureComp);
            }
        }
    }
}
