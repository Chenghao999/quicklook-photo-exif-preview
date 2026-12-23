using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;

namespace PhotoExifPreview.Core
{
    /// <summary>
    /// Place resolved from GPS coordinates. Names are English (GeoNames / Natural Earth data);
    /// <see cref="Region"/> and <see cref="City"/> may be null when only the country is known.
    /// </summary>
    public sealed class GeoPlace
    {
        public GeoPlace(string country, string region, string city)
        {
            Country = string.IsNullOrEmpty(country) ? null : country;
            Region = string.IsNullOrEmpty(region) ? null : region;
            City = string.IsNullOrEmpty(city) ? null : city;
        }

        public string Country { get; }
        public string Region { get; }
        public string City { get; }

        public bool HasAny
        {
            get { return Country != null || Region != null || City != null; }
        }

        /// <summary>"City, Region, Country" with missing parts skipped.</summary>
        public string DisplayName
        {
            get
            {
                if (City != null && Region != null && Country != null)
                    return City + ", " + Region + ", " + Country;
                if (City != null && Region != null)
                    return City + ", " + Region;
                if (City != null && Country != null)
                    return City + ", " + Country;
                if (Region != null && Country != null)
                    return Region + ", " + Country;
                return City ?? Region ?? Country;
            }
        }

        public override string ToString()
        {
            return DisplayName ?? string.Empty;
        }
    }

    /// <summary>
    /// Offline reverse geocoder (GPS coordinates -> nearest English place name). The dataset is
    /// built by tools/geonames/build_geo_data.py from GeoNames (cities500 + admin1 / country info,
    /// CC BY 4.0) and Natural Earth country boundaries (public domain) and embedded in this assembly.
    ///
    /// Lookup follows Immich's approach: the nearest populated place within 25 km wins (city +
    /// region + country); when no place is that close, a coarse rasterized country map supplies the
    /// country alone. Everything is lazy: the dataset is only decompressed on the first lookup.
    /// </summary>
    public sealed class GeoGeocoder
    {
        public const double DefaultMaxDistanceKm = 25.0;

        private const string ResourceName = "PhotoExifPreview.Core.Geo.geo-data.bin.gz";
        private const int NoIndex = 0xFFFF;
        private const int MaxCities = 2000000;
        private const int MaxRegions = 60000;
        private const int MaxNamePoolBytes = 64 * 1024 * 1024;
        private const int MaxGridCells = 16 * 1024 * 1024;
        private const double EarthRadiusKm = 6371.0088;
        private const double ScaleE5 = 100000.0;

        private static readonly Lazy<GeoGeocoder> LazyShared =
            new Lazy<GeoGeocoder>(TryLoadEmbedded, true);

        /// <summary>Process-wide instance backed by the embedded dataset (null if unavailable).</summary>
        public static GeoGeocoder Shared
        {
            get { return LazyShared.Value; }
        }

        private readonly double _maxDistanceKm;
        private readonly string[] _countries;
        private readonly string[] _regions;
        private readonly int[] _cityLatE5;
        private readonly int[] _cityLonE5;
        private readonly ushort[] _cityCountries;
        private readonly ushort[] _cityRegions;
        private readonly int[] _cityNameOffsets;
        private readonly ushort[] _cityNameLengths;
        private readonly byte[] _namePool;
        private readonly byte[] _grid;
        private readonly int _gridWidth;
        private readonly int _gridHeight;

        private GeoGeocoder(DataSet data, double maxDistanceKm)
        {
            _maxDistanceKm = maxDistanceKm;
            _countries = data.Countries;
            _regions = data.Regions;
            _cityLatE5 = data.CityLatE5;
            _cityLonE5 = data.CityLonE5;
            _cityCountries = data.CityCountries;
            _cityRegions = data.CityRegions;
            _cityNameOffsets = data.CityNameOffsets;
            _cityNameLengths = data.CityNameLengths;
            _namePool = data.NamePool;
            _grid = data.Grid;
            _gridWidth = data.GridWidth;
            _gridHeight = data.GridHeight;
        }

        private static GeoGeocoder TryLoadEmbedded()
        {
            try
            {
                var assembly = typeof(GeoGeocoder).GetTypeInfo().Assembly;
                using (var stream = assembly.GetManifestResourceStream(ResourceName))
                {
                    if (stream == null)
                        return null;
                    return FromGZipStream(stream);
                }
            }
            catch
            {
                return null;
            }
        }

        /// <summary>Loads a dataset produced by tools/geonames/build_geo_data.py from a gzip stream.</summary>
        public static GeoGeocoder FromGZipStream(Stream stream, double maxDistanceKm = DefaultMaxDistanceKm)
        {
            if (stream == null)
                throw new ArgumentNullException("stream");
            using (var gzip = new GZipStream(stream, CompressionMode.Decompress))
            using (var reader = new BinaryReader(gzip, Encoding.UTF8))
            {
                return new GeoGeocoder(ReadDataSet(reader), maxDistanceKm);
            }
        }

        /// <summary>Builds a geocoder from the raw (already decompressed) dataset bytes.</summary>
        public static GeoGeocoder FromBytes(byte[] data, double maxDistanceKm = DefaultMaxDistanceKm)
        {
            if (data == null)
                throw new ArgumentNullException("data");
            using (var reader = new BinaryReader(new MemoryStream(data), Encoding.UTF8))
            {
                return new GeoGeocoder(ReadDataSet(reader), maxDistanceKm);
            }
        }

        /// <summary>
        /// Reverse geocodes a WGS-84 coordinate. Returns null for invalid coordinates, for points
        /// with no place within <see cref="DefaultMaxDistanceKm"/> and no country in the fallback grid
        /// (e.g. open ocean).
        /// </summary>
        public GeoPlace Lookup(double latitude, double longitude)
        {
            if (double.IsNaN(latitude) || double.IsNaN(longitude) ||
                double.IsInfinity(latitude) || double.IsInfinity(longitude))
                return null;
            if (latitude < -90.0 || latitude > 90.0)
                return null;
            if (longitude < -180.0 || longitude > 180.0)
            {
                longitude = ((longitude + 180.0) % 360.0 + 360.0) % 360.0 - 180.0;
            }

            // Latitude half-window that is guaranteed to cover maxDistanceKm (1 degree of latitude
            // is never shorter than ~110.57 km). Only cities in this band can be within range.
            double latDelta = _maxDistanceKm / 110.0 + 0.0005;
            int latMin = (int)Math.Floor((latitude - latDelta) * ScaleE5);
            int latMax = (int)Math.Ceiling((latitude + latDelta) * ScaleE5);

            int start = LowerBound(_cityLatE5, latMin);
            int end = UpperBound(_cityLatE5, latMax);
            int best = -1;
            double bestKm = _maxDistanceKm;
            for (int i = start; i < end; i++)
            {
                double d = HaversineKm(latitude, longitude, _cityLatE5[i] / ScaleE5, _cityLonE5[i] / ScaleE5);
                if (d <= _maxDistanceKm && (best < 0 || d < bestKm))
                {
                    best = i;
                    bestKm = d;
                }
            }

            if (best >= 0)
            {
                int countryIndex = _cityCountries[best];
                if (countryIndex >= _countries.Length)
                    return null;
                int regionIndex = _cityRegions[best];
                string region = regionIndex != NoIndex && regionIndex < _regions.Length
                    ? _regions[regionIndex]
                    : null;
                return new GeoPlace(_countries[countryIndex], region, ReadCityName(best));
            }

            int gridCountry = LookupCountryGrid(latitude, longitude);
            if (gridCountry >= 0 && gridCountry < _countries.Length)
                return new GeoPlace(_countries[gridCountry], null, null);
            return null;
        }

        private string ReadCityName(int index)
        {
            int offset = _cityNameOffsets[index];
            int length = _cityNameLengths[index];
            if (_namePool == null || offset < 0 || length < 0 || offset + length > _namePool.Length)
                return null;
            return Encoding.UTF8.GetString(_namePool, offset, length);
        }

        private int LookupCountryGrid(double latitude, double longitude)
        {
            if (_grid == null || _gridWidth <= 0 || _gridHeight <= 0)
                return -1;

            double lonStep = 360.0 / _gridWidth;
            double latStep = 180.0 / _gridHeight;
            int col = (int)Math.Floor((longitude + 180.0) / lonStep);
            int row = (int)Math.Floor((90.0 - latitude) / latStep);
            if (col < 0) col = 0;
            if (col >= _gridWidth) col = _gridWidth - 1;
            if (row < 0) row = 0;
            if (row >= _gridHeight) row = _gridHeight - 1;

            byte cell = _grid[row * _gridWidth + col];
            if (cell != 255)
                return cell;

            // Coastal / small-island points can fall into an empty cell even though they are on land:
            // take the country of the closest non-empty cell among the 8 neighbours.
            double bestDist = double.MaxValue;
            int bestCountry = -1;
            for (int dr = -1; dr <= 1; dr++)
            {
                for (int dc = -1; dc <= 1; dc++)
                {
                    if (dr == 0 && dc == 0)
                        continue;
                    int r = row + dr;
                    int c = col + dc;
                    if (r < 0 || r >= _gridHeight || c < 0 || c >= _gridWidth)
                        continue;
                    byte neighbour = _grid[r * _gridWidth + c];
                    if (neighbour == 255)
                        continue;
                    double centreLon = -180.0 + (c + 0.5) * lonStep;
                    double centreLat = 90.0 - (r + 0.5) * latStep;
                    double dLon = centreLon - longitude;
                    if (dLon > 180.0) dLon -= 360.0;
                    else if (dLon < -180.0) dLon += 360.0;
                    double dLat = centreLat - latitude;
                    double dist = dLon * dLon + dLat * dLat;
                    if (dist < bestDist)
                    {
                        bestDist = dist;
                        bestCountry = neighbour;
                    }
                }
            }
            return bestCountry;
        }

        private static int LowerBound(int[] sorted, int value)
        {
            int lo = 0, hi = sorted.Length;
            while (lo < hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                if (sorted[mid] < value)
                    lo = mid + 1;
                else
                    hi = mid;
            }
            return lo;
        }

        private static int UpperBound(int[] sorted, int value)
        {
            int lo = 0, hi = sorted.Length;
            while (lo < hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                if (sorted[mid] <= value)
                    lo = mid + 1;
                else
                    hi = mid;
            }
            return lo;
        }

        private static double HaversineKm(double lat1, double lon1, double lat2, double lon2)
        {
            double phi1 = lat1 * (Math.PI / 180.0);
            double phi2 = lat2 * (Math.PI / 180.0);
            double dPhi = (lat2 - lat1) * (Math.PI / 180.0);
            double dLambda = (lon2 - lon1) * (Math.PI / 180.0);
            double sinPhi = Math.Sin(dPhi / 2.0);
            double sinLambda = Math.Sin(dLambda / 2.0);
            double a = sinPhi * sinPhi + Math.Cos(phi1) * Math.Cos(phi2) * sinLambda * sinLambda;
            if (a > 1.0) a = 1.0;
            double c = 2.0 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1.0 - a));
            return EarthRadiusKm * c;
        }

        private sealed class DataSet
        {
            public string[] Countries;
            public string[] Regions;
            public ushort[] RegionCountries;
            public int[] CityLatE5;
            public int[] CityLonE5;
            public ushort[] CityCountries;
            public ushort[] CityRegions;
            public int[] CityNameOffsets;
            public ushort[] CityNameLengths;
            public byte[] NamePool;
            public byte[] Grid;
            public int GridWidth;
            public int GridHeight;
        }

        private static DataSet ReadDataSet(BinaryReader reader)
        {
            byte[] magic = reader.ReadBytes(4);
            if (magic.Length != 4 || magic[0] != 'Q' || magic[1] != 'G' || magic[2] != 'E' || magic[3] != 'O')
                throw new InvalidDataException("Not a QGEO geocoding dataset.");
            byte version = reader.ReadByte();
            reader.ReadByte(); // reserved
            if (version != 1)
                throw new InvalidDataException("Unsupported geocoding dataset version " + version + ".");

            var data = new DataSet();
            int countryCount = reader.ReadUInt16();
            data.Countries = new string[countryCount];
            for (int i = 0; i < countryCount; i++)
                data.Countries[i] = ReadShortString(reader);

            int regionCount = reader.ReadUInt16();
            if (regionCount > MaxRegions)
                throw new InvalidDataException("Region count out of range.");
            data.Regions = new string[regionCount];
            data.RegionCountries = new ushort[regionCount];
            for (int i = 0; i < regionCount; i++)
            {
                data.Regions[i] = ReadShortString(reader);
                data.RegionCountries[i] = reader.ReadUInt16();
            }

            uint cityCount = reader.ReadUInt32();
            if (cityCount > MaxCities)
                throw new InvalidDataException("City count out of range.");
            int n = (int)cityCount;
            data.CityLatE5 = new int[n];
            data.CityLonE5 = new int[n];
            data.CityCountries = new ushort[n];
            data.CityRegions = new ushort[n];
            data.CityNameOffsets = new int[n];
            data.CityNameLengths = new ushort[n];
            int previousLat = int.MinValue;
            for (int i = 0; i < n; i++)
            {
                int lat = reader.ReadInt32();
                int lon = reader.ReadInt32();
                ushort country = reader.ReadUInt16();
                ushort region = reader.ReadUInt16();
                int offset = checked((int)reader.ReadUInt32());
                ushort length = reader.ReadUInt16();
                if (lat < previousLat)
                    throw new InvalidDataException("City table is not sorted by latitude.");
                previousLat = lat;
                if (country >= countryCount || (region != NoIndex && region >= regionCount))
                    throw new InvalidDataException("City references an unknown country or region.");
                if (offset < 0 || length < 0)
                    throw new InvalidDataException("Invalid city name reference.");
                data.CityLatE5[i] = lat;
                data.CityLonE5[i] = lon;
                data.CityCountries[i] = country;
                data.CityRegions[i] = region;
                data.CityNameOffsets[i] = offset;
                data.CityNameLengths[i] = length;
            }

            uint poolLength = reader.ReadUInt32();
            if (poolLength > MaxNamePoolBytes)
                throw new InvalidDataException("Name pool too large.");
            data.NamePool = reader.ReadBytes((int)poolLength);
            if (data.NamePool.Length != (int)poolLength)
                throw new InvalidDataException("Truncated geocoding dataset.");
            for (int i = 0; i < n; i++)
            {
                if (data.CityNameOffsets[i] + data.CityNameLengths[i] > data.NamePool.Length)
                    throw new InvalidDataException("City name reference out of range.");
            }

            int gridWidth = reader.ReadUInt16();
            int gridHeight = reader.ReadUInt16();
            if (gridWidth > 0 && gridHeight > 0)
            {
                long cells = (long)gridWidth * gridHeight;
                if (cells > MaxGridCells)
                    throw new InvalidDataException("Country grid too large.");
                data.Grid = reader.ReadBytes((int)cells);
                if (data.Grid.Length != (int)cells)
                    throw new InvalidDataException("Truncated geocoding dataset.");
                data.GridWidth = gridWidth;
                data.GridHeight = gridHeight;
            }
            return data;
        }

        private static string ReadShortString(BinaryReader reader)
        {
            int length = reader.ReadUInt16();
            byte[] bytes = reader.ReadBytes(length);
            if (bytes.Length != length)
                throw new InvalidDataException("Truncated geocoding dataset.");
            return Encoding.UTF8.GetString(bytes);
        }
    }
}
