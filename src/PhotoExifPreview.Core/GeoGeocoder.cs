using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;

namespace PhotoExifPreview.Core
{
    /// <summary>
    /// Place resolved from GPS coordinates. Names are English by default, or Simplified / Traditional
    /// Chinese for China and the Chinese-named regions Hong Kong, Macao and Taiwan when a Chinese UI
    /// language is requested. <see cref="Region"/>, <see cref="City"/> and <see cref="Suburb"/> may
    /// be null when only the country is known.
    /// </summary>
    public sealed class GeoPlace
    {
        public GeoPlace(string country, string region, string city, string suburb = null)
        {
            Country = string.IsNullOrEmpty(country) ? null : country;
            Region = string.IsNullOrEmpty(region) ? null : region;
            City = string.IsNullOrEmpty(city) ? null : city;
            Suburb = string.IsNullOrEmpty(suburb) ? null : suburb;
        }

        public string Country { get; }
        public string Region { get; }
        public string City { get; }
        /// <summary>Neighbourhood / district / street-level place (e.g. Mishixiang, Tribeca, Eifuku).</summary>
        public string Suburb { get; }

        public bool HasAny
        {
            get { return Country != null || Region != null || City != null || Suburb != null; }
        }

        /// <summary>"Suburb, City, Region, Country" with missing parts skipped.</summary>
        public string DisplayName
        {
            get
            {
                var parts = new System.Collections.Generic.List<string>(4);
                if (Suburb != null) parts.Add(Suburb);
                if (City != null) parts.Add(City);
                if (Region != null) parts.Add(Region);
                if (Country != null) parts.Add(Country);
                return parts.Count == 0 ? null : string.Join(", ", parts);
            }
        }

        public override string ToString()
        {
            return DisplayName ?? string.Empty;
        }
    }

    /// <summary>
    /// Offline reverse geocoder (GPS coordinates -> place names). The dataset is built by
    /// tools/geonames/build_geo_data.py from GeoNames (cities500 + admin1 / country info, CC BY 4.0)
    /// and Natural Earth country boundaries (public domain) and embedded in this assembly.
    ///
    /// Lookup: within 25 km, the populated place with the largest population is the city (ties break
    /// by distance), and the nearest local place in the same region is the suburb / neighbourhood
    /// (e.g. Mishixiang, Tribeca, Eifuku). When no place is within 25 km (remote areas), the nearest
    /// populated place within 150 km still supplies the region, city and suburb; if there is none, a
    /// coarse rasterized country map supplies the country alone. Everything is lazy: the dataset is
    /// only decompressed on the first lookup.
    ///
    /// Localisation: the dataset carries Simplified and Traditional Chinese names for China and the
    /// Chinese-named regions Hong Kong, Macao and Taiwan (Taiwan 台湾省 / 台灣省, Hong Kong
    /// 香港特别行政区 / 香港特別行政區, Macao 澳门特别行政区 / 澳門特別行政區, all under 中国).
    /// Passing <see cref="UiLanguage.Chinese"/> or <see cref="UiLanguage.ChineseTraditional"/> uses
    /// them; other places fall back to their English names for now.
    /// </summary>
    public sealed class GeoGeocoder
    {
        public const double DefaultMaxDistanceKm = 25.0;
        /// <summary>When nothing is within <see cref="DefaultMaxDistanceKm"/>, the nearest populated place up to this distance supplies region, city and suburb.</summary>
        public const double FallbackMaxDistanceKm = 150.0;

        private const string ResourceName = "PhotoExifPreview.Core.Geo.geo-data.bin.gz";
        private const int NoIndex = 0xFFFF;
        // Feature-code bytes written by tools/geonames/build_geo_data.py.
        private const byte FeaturePplc = 7;
        private static readonly bool[] SuburbExcludedCodes = BuildSuburbExcludedCodes();

        private static bool[] BuildSuburbExcludedCodes()
        {
            // PPLC (capital), PPLH (historical), PPLQ (abandoned), PPLR (abandoned), PPLW (destroyed),
            // PPLCH (historical capital) are not suburb / neighbourhood candidates.
            var excluded = new bool[32];
            excluded[FeaturePplc] = true;
            excluded[10] = true; // PPLH
            excluded[13] = true; // PPLQ
            excluded[14] = true; // PPLR
            excluded[16] = true; // PPLW
            excluded[17] = true; // PPLCH
            return excluded;
        }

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
        private readonly string[] _countriesZhHans;
        private readonly string[] _countriesZhHant;
        private readonly string[] _regions;
        private readonly string[] _regionsZhHans;
        private readonly string[] _regionsZhHant;
        private readonly int[] _cityLatE5;
        private readonly int[] _cityLonE5;
        private readonly ushort[] _cityCountries;
        private readonly ushort[] _cityRegions;
        private readonly uint[] _cityPopulations;
        private readonly byte[] _cityCodes;
        private readonly int[] _cityNameOffsets;
        private readonly ushort[] _cityNameLengths;
        private readonly int[] _cityZhHansOffsets;
        private readonly ushort[] _cityZhHansLengths;
        private readonly int[] _cityZhHantOffsets;
        private readonly ushort[] _cityZhHantLengths;
        private readonly byte[] _namePool;
        private readonly byte[] _grid;
        private readonly int _gridWidth;
        private readonly int _gridHeight;
        // Hong Kong / Macao / Taiwan: keep their points assigned to their own territory even
        // when a larger mainland city is within 25 km (e.g. Macao vs Zhuhai).
        private readonly bool[] _isSpecialTerritory;

        private GeoGeocoder(DataSet data, double maxDistanceKm)
        {
            _maxDistanceKm = maxDistanceKm;
            _countries = data.Countries;
            _countriesZhHans = data.CountriesZhHans;
            _countriesZhHant = data.CountriesZhHant;
            _regions = data.Regions;
            _regionsZhHans = data.RegionsZhHans;
            _regionsZhHant = data.RegionsZhHant;
            _cityLatE5 = data.CityLatE5;
            _cityLonE5 = data.CityLonE5;
            _cityCountries = data.CityCountries;
            _cityRegions = data.CityRegions;
            _cityPopulations = data.CityPopulations;
            _cityCodes = data.CityCodes;
            _cityNameOffsets = data.CityNameOffsets;
            _cityNameLengths = data.CityNameLengths;
            _cityZhHansOffsets = data.CityZhHansOffsets;
            _cityZhHansLengths = data.CityZhHansLengths;
            _cityZhHantOffsets = data.CityZhHantOffsets;
            _cityZhHantLengths = data.CityZhHantLengths;
            _namePool = data.NamePool;
            _grid = data.Grid;
            _gridWidth = data.GridWidth;
            _gridHeight = data.GridHeight;
            _isSpecialTerritory = new bool[_countries.Length];
            for (int i = 0; i < _countries.Length; i++)
            {
                string c = _countries[i];
                _isSpecialTerritory[i] = c == "Hong Kong" || c == "Macao" || c == "Taiwan";
            }
        }

        internal static string LoadError { get; private set; }

        private static Stream OpenDatasetStream(Assembly assembly)
        {
            var stream = assembly.GetManifestResourceStream(ResourceName);
            if (stream != null)
                return stream;
            // Defensive fallback: the MSBuild logical name can differ slightly across SDK / OS
            // combinations, so match the embedded file name by suffix as well.
            foreach (var name in assembly.GetManifestResourceNames())
            {
                if (name.EndsWith("geo-data.bin.gz", StringComparison.OrdinalIgnoreCase))
                    return assembly.GetManifestResourceStream(name);
            }
            // Some MSBuild / SDK combinations (seen on the Windows runner) compile embedded
            // resources into a separate *.resources.dll, so also look for the dataset shipped
            // next to the assembly (Core.csproj copies it to Geo/geo-data.bin.gz).
            try
            {
                string baseDir = Path.GetDirectoryName(assembly.Location);
                if (!string.IsNullOrEmpty(baseDir))
                {
                    foreach (var dir in new[] { Path.Combine(baseDir, "Geo"), baseDir })
                    {
                        string single = Path.Combine(dir, "geo-data.bin.gz");
                        if (File.Exists(single))
                            return File.OpenRead(single);
                        if (!Directory.Exists(dir))
                            continue;
                        var parts = new System.Collections.Generic.List<string>();
                        foreach (var path in Directory.GetFiles(dir, "geo-data.bin.gz.part*"))
                            parts.Add(path);
                        if (parts.Count > 0)
                        {
                            parts.Sort(StringComparer.Ordinal);
                            return new ConcatFileStream(parts);
                        }
                    }
                }
            }
            catch
            {
                // Fall through to null.
            }
            return null;
        }

        /// <summary>Reads several file parts sequentially as one stream (dataset split into parts).</summary>
        private sealed class ConcatFileStream : Stream
        {
            private readonly string[] _paths;
            private int _index;
            private FileStream _current;

            public ConcatFileStream(System.Collections.Generic.List<string> paths)
            {
                _paths = paths.ToArray();
            }

            public override bool CanRead { get { return true; } }
            public override bool CanSeek { get { return false; } }
            public override bool CanWrite { get { return false; } }
            public override long Length { get { throw new NotSupportedException(); } }
            public override long Position
            {
                get { throw new NotSupportedException(); }
                set { throw new NotSupportedException(); }
            }

            public override int Read(byte[] buffer, int offset, int count)
            {
                while (true)
                {
                    if (_current == null)
                    {
                        if (_index >= _paths.Length)
                            return 0;
                        _current = new FileStream(_paths[_index++], FileMode.Open, FileAccess.Read, FileShare.Read);
                    }
                    int read = _current.Read(buffer, offset, count);
                    if (read > 0)
                        return read;
                    _current.Dispose();
                    _current = null;
                }
            }

            public override void Flush()
            {
            }

            public override long Seek(long offset, SeekOrigin origin)
            {
                throw new NotSupportedException();
            }

            public override void SetLength(long value)
            {
                throw new NotSupportedException();
            }

            public override void Write(byte[] buffer, int offset, int count)
            {
                throw new NotSupportedException();
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing && _current != null)
                {
                    _current.Dispose();
                    _current = null;
                }
                base.Dispose(disposing);
            }
        }

        private static GeoGeocoder TryLoadEmbedded()
        {
            try
            {
                var assembly = typeof(GeoGeocoder).GetTypeInfo().Assembly;
                using (var stream = OpenDatasetStream(assembly))
                {
                    if (stream == null)
                    {
                        LoadError = "resource not found: " + ResourceName + " (available: " +
                                    string.Join(", ", assembly.GetManifestResourceNames()) + ")";
                        return null;
                    }
                    return FromGZipStream(stream);
                }
            }
            catch (Exception ex)
            {
                LoadError = ex.ToString();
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
        /// Reverse geocodes a WGS-84 coordinate into English place names. Returns null for invalid
        /// coordinates, for points with no place within <see cref="DefaultMaxDistanceKm"/> and no
        /// country in the fallback grid (e.g. open ocean).
        /// </summary>
        public GeoPlace Lookup(double latitude, double longitude)
        {
            return Lookup(latitude, longitude, UiLanguage.English);
        }

        /// <summary>
        /// Reverse geocodes a WGS-84 coordinate. Chinese UI languages use the embedded Simplified /
        /// Traditional Chinese names for China and Hong Kong / Macao / Taiwan; English (and missing
        /// translations) fall back to the English names.
        /// </summary>
        public GeoPlace Lookup(double latitude, double longitude, UiLanguage language)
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

            bool chinese = language != null && (language.IsSimplifiedChinese || language.IsTraditionalChinese);
            bool traditional = language != null && language.IsTraditionalChinese;

            // Latitude half-window that is guaranteed to cover maxDistanceKm (1 degree of latitude
            // is never shorter than ~110.57 km). Only cities in this band can be within range.
            double latDelta = _maxDistanceKm / 110.0 + 0.0005;
            int latMin = (int)Math.Floor((latitude - latDelta) * ScaleE5);
            int latMax = (int)Math.Ceiling((latitude + latDelta) * ScaleE5);

            int start = LowerBound(_cityLatE5, latMin);
            int end = UpperBound(_cityLatE5, latMax);

            // City: the most populous place within range (ties break by distance).
            int city = -1;
            uint bestPopulation = 0;
            double bestCityKm = double.MaxValue;
            int nearest = -1;
            double nearestKm = double.MaxValue;
            for (int i = start; i < end; i++)
            {
                double d = HaversineKm(latitude, longitude, _cityLatE5[i] / ScaleE5, _cityLonE5[i] / ScaleE5);
                if (d > _maxDistanceKm)
                    continue;
                if (d < nearestKm)
                {
                    nearestKm = d;
                    nearest = i;
                }
                uint population = _cityPopulations[i];
                if (city < 0 || population > bestPopulation ||
                    (population == bestPopulation && d < bestCityKm))
                {
                    city = i;
                    bestPopulation = population;
                    bestCityKm = d;
                }
            }

            // If the nearest place is in Hong Kong / Macao / Taiwan, choose the city from that
            // territory instead of letting a populous mainland city across the border win.
            if (nearest >= 0)
            {
                ushort nearestCountry = _cityCountries[nearest];
                if (nearestCountry < _isSpecialTerritory.Length && _isSpecialTerritory[nearestCountry])
                {
                    city = -1;
                    bestPopulation = 0;
                    bestCityKm = double.MaxValue;
                    for (int i = start; i < end; i++)
                    {
                        if (_cityCountries[i] != nearestCountry)
                            continue;
                        double d = HaversineKm(latitude, longitude, _cityLatE5[i] / ScaleE5, _cityLonE5[i] / ScaleE5);
                        if (d > _maxDistanceKm)
                            continue;
                        uint population = _cityPopulations[i];
                        if (city < 0 || population > bestPopulation ||
                            (population == bestPopulation && d < bestCityKm))
                        {
                            city = i;
                            bestPopulation = population;
                            bestCityKm = d;
                        }
                    }
                }
            }

            if (city < 0)
            {
                int gridCountry = LookupCountryGrid(latitude, longitude);

                // Remote area: no populated place within 25 km. Look further for the nearest
                // populated place within FallbackMaxDistanceKm (same country when the grid knows
                // it) so that region and an approximate city are still shown.
                double wideDelta = FallbackMaxDistanceKm / 110.0 + 0.0005;
                int wideStart = LowerBound(_cityLatE5, (int)Math.Floor((latitude - wideDelta) * ScaleE5));
                int wideEnd = UpperBound(_cityLatE5, (int)Math.Ceiling((latitude + wideDelta) * ScaleE5));
                bool constrainCountry = gridCountry >= 0 && gridCountry < _countries.Length;
                int nearestPopulated = -1;
                double nearestPopulatedKm = double.MaxValue;
                int nearestAny = -1;
                double nearestAnyKm = double.MaxValue;
                for (int i = wideStart; i < wideEnd; i++)
                {
                    if (constrainCountry && _cityCountries[i] != gridCountry)
                        continue;
                    double d = HaversineKm(latitude, longitude, _cityLatE5[i] / ScaleE5, _cityLonE5[i] / ScaleE5);
                    if (d > FallbackMaxDistanceKm)
                        continue;
                    if (d < nearestAnyKm)
                    {
                        nearestAnyKm = d;
                        nearestAny = i;
                    }
                    if (_cityPopulations[i] > 0 && d < nearestPopulatedKm)
                    {
                        nearestPopulatedKm = d;
                        nearestPopulated = i;
                    }
                }
                int wideCity = nearestPopulated >= 0 ? nearestPopulated : nearestAny;
                if (wideCity >= 0)
                {
                    int wideCountry = _cityCountries[wideCity];
                    if (wideCountry < _countries.Length)
                    {
                        int wideRegion = _cityRegions[wideCity];
                        string wideRegionName = GetRegion(wideRegion, wideCountry, chinese, traditional);

                        // Nearest local place in the same region as the fallback city (up to the
                        // fallback radius) so the suburb row is populated for remote photos too.
                        int wideSuburb = -1;
                        double bestWideSuburbKm = double.MaxValue;
                        for (int i = wideStart; i < wideEnd; i++)
                        {
                            if (i == wideCity)
                                continue;
                            if (_cityCountries[i] != wideCountry)
                                continue;
                            if (wideRegion != NoIndex && _cityRegions[i] != wideRegion)
                                continue;
                            byte code = _cityCodes[i];
                            if (code < SuburbExcludedCodes.Length && SuburbExcludedCodes[code])
                                continue;
                            double d = HaversineKm(latitude, longitude, _cityLatE5[i] / ScaleE5, _cityLonE5[i] / ScaleE5);
                            if (d <= FallbackMaxDistanceKm && d < bestWideSuburbKm)
                            {
                                bestWideSuburbKm = d;
                                wideSuburb = i;
                            }
                        }

                        return new GeoPlace(GetCountry(wideCountry, chinese, traditional), wideRegionName,
                            GetCity(wideCity, chinese, traditional),
                            wideSuburb >= 0 ? GetCity(wideSuburb, chinese, traditional) : null);
                    }
                }

                if (gridCountry >= 0 && gridCountry < _countries.Length)
                    return new GeoPlace(GetCountry(gridCountry, chinese, traditional), null, null);
                return null;
            }

            // Suburb / neighbourhood: the nearest local place in the same region as the city.
            ushort cityCountry = _cityCountries[city];
            ushort cityRegion = _cityRegions[city];
            int suburb = -1;
            double bestSuburbKm = double.MaxValue;
            for (int i = start; i < end; i++)
            {
                if (i == city)
                    continue;
                if (_cityCountries[i] != cityCountry)
                    continue;
                if (cityRegion != NoIndex && _cityRegions[i] != cityRegion)
                    continue;
                byte code = _cityCodes[i];
                if (code < SuburbExcludedCodes.Length && SuburbExcludedCodes[code])
                    continue;
                double d = HaversineKm(latitude, longitude, _cityLatE5[i] / ScaleE5, _cityLonE5[i] / ScaleE5);
                if (d <= _maxDistanceKm && d < bestSuburbKm)
                {
                    bestSuburbKm = d;
                    suburb = i;
                }
            }

            if (cityCountry >= _countries.Length)
                return null;
            return new GeoPlace(GetCountry(cityCountry, chinese, traditional),
                GetRegion(cityRegion, cityCountry, chinese, traditional),
                GetCity(city, chinese, traditional),
                suburb >= 0 ? GetCity(suburb, chinese, traditional) : null);
        }

        private string GetCountry(int index, bool chinese, bool traditional)
        {
            if (index < 0 || index >= _countries.Length)
                return null;
            if (chinese)
            {
                string zh = traditional ? _countriesZhHant[index] : _countriesZhHans[index];
                if (!string.IsNullOrEmpty(zh))
                    return zh;
            }
            return _countries[index];
        }

        private string GetRegion(int index, int countryIndex, bool chinese, bool traditional)
        {
            // Hong Kong / Macao / Taiwan always use the mainland official Chinese region name in
            // Chinese UI, regardless of the GeoNames district code of the chosen place.
            if (chinese && countryIndex >= 0 && countryIndex < _countries.Length &&
                _isSpecialTerritory[countryIndex])
            {
                string c = _countries[countryIndex];
                if (c == "Hong Kong")
                    return traditional ? "香港特別行政區" : "香港特别行政区";
                if (c == "Macao")
                    return traditional ? "澳門特別行政區" : "澳门特别行政区";
                if (c == "Taiwan")
                    return traditional ? "台灣省" : "台湾省";
            }
            if (index == NoIndex || index < 0 || index >= _regions.Length)
                return null;
            if (chinese)
            {
                string zh = traditional ? _regionsZhHant[index] : _regionsZhHans[index];
                if (!string.IsNullOrEmpty(zh))
                    return zh;
            }
            return _regions[index];
        }

        private string GetCity(int index, bool chinese, bool traditional)
        {
            if (chinese)
            {
                string zh = traditional
                    ? ReadPoolString(_cityZhHantOffsets[index], _cityZhHantLengths[index])
                    : ReadPoolString(_cityZhHansOffsets[index], _cityZhHansLengths[index]);
                if (!string.IsNullOrEmpty(zh))
                    return zh;
            }
            return ReadPoolString(_cityNameOffsets[index], _cityNameLengths[index]);
        }

        private string ReadPoolString(int offset, int length)
        {
            if (length <= 0 || _namePool == null || offset < 0 || offset + length > _namePool.Length)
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
            public string[] CountriesZhHans;
            public string[] CountriesZhHant;
            public string[] Regions;
            public string[] RegionsZhHans;
            public string[] RegionsZhHant;
            public ushort[] RegionCountries;
            public int[] CityLatE5;
            public int[] CityLonE5;
            public ushort[] CityCountries;
            public ushort[] CityRegions;
            public uint[] CityPopulations;
            public byte[] CityCodes;
            public int[] CityNameOffsets;
            public ushort[] CityNameLengths;
            public int[] CityZhHansOffsets;
            public ushort[] CityZhHansLengths;
            public int[] CityZhHantOffsets;
            public ushort[] CityZhHantLengths;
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
            if (version != 3)
                throw new InvalidDataException("Unsupported geocoding dataset version " + version + ".");

            var data = new DataSet();
            int countryCount = reader.ReadUInt16();
            data.Countries = new string[countryCount];
            data.CountriesZhHans = new string[countryCount];
            data.CountriesZhHant = new string[countryCount];
            for (int i = 0; i < countryCount; i++)
            {
                data.Countries[i] = ReadShortString(reader);
                data.CountriesZhHans[i] = ReadShortString(reader);
                data.CountriesZhHant[i] = ReadShortString(reader);
            }

            int regionCount = reader.ReadUInt16();
            if (regionCount > MaxRegions)
                throw new InvalidDataException("Region count out of range.");
            data.Regions = new string[regionCount];
            data.RegionsZhHans = new string[regionCount];
            data.RegionsZhHant = new string[regionCount];
            data.RegionCountries = new ushort[regionCount];
            for (int i = 0; i < regionCount; i++)
            {
                data.Regions[i] = ReadShortString(reader);
                data.RegionsZhHans[i] = ReadShortString(reader);
                data.RegionsZhHant[i] = ReadShortString(reader);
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
            data.CityPopulations = new uint[n];
            data.CityCodes = new byte[n];
            data.CityNameOffsets = new int[n];
            data.CityNameLengths = new ushort[n];
            data.CityZhHansOffsets = new int[n];
            data.CityZhHansLengths = new ushort[n];
            data.CityZhHantOffsets = new int[n];
            data.CityZhHantLengths = new ushort[n];
            int previousLat = int.MinValue;
            for (int i = 0; i < n; i++)
            {
                int lat = reader.ReadInt32();
                int lon = reader.ReadInt32();
                ushort country = reader.ReadUInt16();
                ushort region = reader.ReadUInt16();
                uint population = reader.ReadUInt32();
                byte featureCode = reader.ReadByte();
                int offset = checked((int)reader.ReadUInt32());
                ushort length = reader.ReadUInt16();
                int zhHansOffset = checked((int)reader.ReadUInt32());
                ushort zhHansLength = reader.ReadUInt16();
                int zhHantOffset = checked((int)reader.ReadUInt32());
                ushort zhHantLength = reader.ReadUInt16();
                if (lat < previousLat)
                    throw new InvalidDataException("City table is not sorted by latitude.");
                previousLat = lat;
                if (country >= countryCount || (region != NoIndex && region >= regionCount))
                    throw new InvalidDataException("City references an unknown country or region.");
                if (offset < 0 || zhHansOffset < 0 || zhHantOffset < 0)
                    throw new InvalidDataException("Invalid city name reference.");
                data.CityLatE5[i] = lat;
                data.CityLonE5[i] = lon;
                data.CityCountries[i] = country;
                data.CityRegions[i] = region;
                data.CityPopulations[i] = population;
                data.CityCodes[i] = featureCode;
                data.CityNameOffsets[i] = offset;
                data.CityNameLengths[i] = length;
                data.CityZhHansOffsets[i] = zhHansOffset;
                data.CityZhHansLengths[i] = zhHansLength;
                data.CityZhHantOffsets[i] = zhHantOffset;
                data.CityZhHantLengths[i] = zhHantLength;
            }

            uint poolLength = reader.ReadUInt32();
            if (poolLength > MaxNamePoolBytes)
                throw new InvalidDataException("Name pool too large.");
            data.NamePool = reader.ReadBytes((int)poolLength);
            if (data.NamePool.Length != (int)poolLength)
                throw new InvalidDataException("Truncated geocoding dataset.");
            for (int i = 0; i < n; i++)
            {
                if (!PoolRangeValid(data.CityNameOffsets[i], data.CityNameLengths[i], data.NamePool.Length) ||
                    !PoolRangeValid(data.CityZhHansOffsets[i], data.CityZhHansLengths[i], data.NamePool.Length) ||
                    !PoolRangeValid(data.CityZhHantOffsets[i], data.CityZhHantLengths[i], data.NamePool.Length))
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

        private static bool PoolRangeValid(int offset, int length, int poolLength)
        {
            return offset >= 0 && length >= 0 && offset + length <= poolLength;
        }

        private static string ReadShortString(BinaryReader reader)
        {
            int length = reader.ReadUInt16();
            if (length == 0)
                return null;
            byte[] bytes = reader.ReadBytes(length);
            if (bytes.Length != length)
                throw new InvalidDataException("Truncated geocoding dataset.");
            return Encoding.UTF8.GetString(bytes);
        }
    }
}
