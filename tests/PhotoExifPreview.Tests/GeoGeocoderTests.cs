using System.Text;
using PhotoExifPreview.Core;
using Xunit;

namespace PhotoExifPreview.Tests;

public class GeoGeocoderTests
{
    private const int None = 0xFFFF;
    private const byte CodePpl = 1;
    private const byte CodePpla = 2;
    private const byte CodePpla4 = 5;
    private const byte CodePplc = 7;
    private const byte CodePplx = 11;
    private const byte CodePplq = 13;

    private readonly struct City
    {
        public readonly double Lat;
        public readonly double Lon;
        public readonly int Country;
        public readonly int Region;
        public readonly string Name;
        public readonly uint Pop;
        public readonly byte Code;
        public readonly string ZhHans;
        public readonly string ZhHant;

        public City(double lat, double lon, int country, int region, string name, uint pop = 0,
            byte code = CodePpl, string zhHans = null, string zhHant = null)
        {
            Lat = lat;
            Lon = lon;
            Country = country;
            Region = region;
            Name = name;
            Pop = pop;
            Code = code;
            ZhHans = zhHans;
            ZhHant = zhHant;
        }
    }

    // ---------------------------------------------------------------------------------------
    // Synthetic datasets (exercise the binary lookup logic without depending on GeoNames data)
    // ---------------------------------------------------------------------------------------

    private static void WriteShortString(BinaryWriter w, string text)
    {
        var bytes = string.IsNullOrEmpty(text) ? Array.Empty<byte>() : Encoding.UTF8.GetBytes(text);
        w.Write((ushort)bytes.Length);
        if (bytes.Length > 0)
            w.Write(bytes);
    }

    private static byte[] BuildDataset(
        string[] countries,
        (string Name, int Country)[] regions,
        City[] cities,
        int gridWidth = 0,
        int gridHeight = 0,
        byte[] grid = null,
        string[] countryZhHans = null,
        string[] countryZhHant = null,
        (string ZhHans, string ZhHant)[] regionZh = null)
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms, Encoding.UTF8, leaveOpen: true);
        w.Write(Encoding.ASCII.GetBytes("QGEO"));
        w.Write((byte)3);
        w.Write((byte)0);
        w.Write((ushort)countries.Length);
        for (int i = 0; i < countries.Length; i++)
        {
            WriteShortString(w, countries[i]);
            WriteShortString(w, countryZhHans != null && i < countryZhHans.Length ? countryZhHans[i] : null);
            WriteShortString(w, countryZhHant != null && i < countryZhHant.Length ? countryZhHant[i] : null);
        }
        w.Write((ushort)regions.Length);
        for (int i = 0; i < regions.Length; i++)
        {
            WriteShortString(w, regions[i].Name);
            WriteShortString(w, regionZh != null && i < regionZh.Length ? regionZh[i].ZhHans : null);
            WriteShortString(w, regionZh != null && i < regionZh.Length ? regionZh[i].ZhHant : null);
            w.Write((ushort)regions[i].Country);
        }
        var sorted = cities.OrderBy(c => (int)Math.Round(c.Lat * 100000.0)).ThenBy(c => (int)Math.Round(c.Lon * 100000.0)).ToArray();
        var pool = new MemoryStream();
        var refs = new List<(int EnOff, int EnLen, int HansOff, int HansLen, int HantOff, int HantLen)>();
        int AddString(string text)
        {
            if (string.IsNullOrEmpty(text))
                return -1;
            var bytes = Encoding.UTF8.GetBytes(text);
            int off = (int)pool.Length;
            pool.Write(bytes, 0, bytes.Length);
            return off;
        }
        foreach (var c in sorted)
        {
            int enOff = AddString(c.Name);
            int hansOff = AddString(c.ZhHans);
            int hantOff = AddString(c.ZhHant);
            refs.Add((enOff, enOff < 0 ? 0 : Encoding.UTF8.GetByteCount(c.Name),
                hansOff, hansOff < 0 ? 0 : Encoding.UTF8.GetByteCount(c.ZhHans),
                hantOff, hantOff < 0 ? 0 : Encoding.UTF8.GetByteCount(c.ZhHant)));
        }
        w.Write((uint)sorted.Length);
        for (int i = 0; i < sorted.Length; i++)
        {
            var c = sorted[i];
            w.Write((int)Math.Round(c.Lat * 100000.0));
            w.Write((int)Math.Round(c.Lon * 100000.0));
            w.Write((ushort)c.Country);
            w.Write((ushort)(c.Region < 0 ? None : c.Region));
            w.Write(c.Pop);
            w.Write(c.Code);
            var r = refs[i];
            w.Write((uint)Math.Max(0, r.EnOff)); w.Write((ushort)r.EnLen);
            w.Write((uint)Math.Max(0, r.HansOff)); w.Write((ushort)r.HansLen);
            w.Write((uint)Math.Max(0, r.HantOff)); w.Write((ushort)r.HantLen);
        }
        var poolBytes = pool.ToArray();
        w.Write((uint)poolBytes.Length);
        w.Write(poolBytes);
        w.Write((ushort)gridWidth);
        w.Write((ushort)gridHeight);
        if (gridWidth > 0 && gridHeight > 0)
            w.Write(grid ?? new byte[gridWidth * gridHeight]);
        w.Flush();
        return ms.ToArray();
    }

    private static byte[] SimpleDataset()
    {
        // 4 x 2 grid: lon step 90°, lat step 90°. Cell (row 0, col 3) = Testland (lat 0..90, lon 90..180).
        var grid = new byte[8];
        Array.Fill(grid, (byte)255);
        grid[3] = 0;
        return BuildDataset(
            new[] { "Testland" },
            new[] { ("Test Region", 0) },
            new[] { new City(30.0, 120.0, 0, 0, "Testville", 100000, CodePpla) },
            gridWidth: 4, gridHeight: 2, grid: grid);
    }

    [Fact]
    public void FindsNearestCityWithinTwentyFiveKilometres()
    {
        var geocoder = GeoGeocoder.FromBytes(SimpleDataset());

        var place = geocoder.Lookup(30.05, 120.05); // ~7 km away

        Assert.NotNull(place);
        Assert.Equal("Testville", place.City);
        Assert.Equal("Test Region", place.Region);
        Assert.Equal("Testland", place.Country);
        Assert.Null(place.Suburb);
        Assert.Equal("Testville, Test Region, Testland", place.DisplayName);
    }

    [Fact]
    public void FallsBackToCountryOnlyWhenNoPlaceIsWithinFallbackRadius()
    {
        var geocoder = GeoGeocoder.FromBytes(SimpleDataset());

        // Far from Testville (>150 km), still inside the Testland grid cell (lat 0..90, lon 90..180).
        var place = geocoder.Lookup(75.0, 135.0);

        Assert.NotNull(place);
        Assert.Equal("Testland", place.Country);
        Assert.Null(place.Region);
        Assert.Null(place.City);
        Assert.Null(place.Suburb);
        Assert.Equal("Testland", place.DisplayName);
    }

    [Fact]
    public void FallsBackToRegionAndCityBetweenTwentyFiveAndOneHundredFiftyKilometres()
    {
        var geocoder = GeoGeocoder.FromBytes(SimpleDataset());

        // ~33 km north of Testville: beyond the 25 km suburb radius but within the 150 km fallback.
        var place = geocoder.Lookup(30.3, 120.0);

        Assert.NotNull(place);
        Assert.Equal("Testland", place.Country);
        Assert.Equal("Test Region", place.Region);
        Assert.Equal("Testville", place.City);
        Assert.Null(place.Suburb);
    }

    [Fact]
    public void FallsBackToNeighbouringGridCellForCoastalPoint()
    {
        // 8 x 4 grid: lon step 45°, lat step 45°. Only cell (row 1, col 3) — lat 0..45, lon -45..45 —
        // belongs to Testland; cell (row 1, col 2) is empty (ocean) but touches it.
        var grid = new byte[32];
        Array.Fill(grid, (byte)255);
        grid[1 * 8 + 3] = 0;
        var data = BuildDataset(
            new[] { "Testland" },
            Array.Empty<(string, int)>(),
            Array.Empty<City>(),
            gridWidth: 8, gridHeight: 4, grid: grid);
        var geocoder = GeoGeocoder.FromBytes(data);

        var place = geocoder.Lookup(20.0, -10.0); // inside the empty cell, adjacent to the Testland cell

        Assert.NotNull(place);
        Assert.Equal("Testland", place.Country);
        Assert.Null(place.Region);
    }

    [Fact]
    public void ReturnsNullForOpenOceanAndInvalidCoordinates()
    {
        var geocoder = GeoGeocoder.FromBytes(SimpleDataset());

        Assert.Null(geocoder.Lookup(-45.0, -135.0)); // empty cell with only empty neighbours
        Assert.Null(geocoder.Lookup(95.0, 120.0));
        Assert.Null(geocoder.Lookup(double.NaN, 120.0));
        Assert.Null(geocoder.Lookup(30.0, double.PositiveInfinity));
    }

    [Fact]
    public void PicksTheCloserOfTwoCitiesWhenPopulationIsEqual()
    {
        var data = BuildDataset(
            new[] { "Testland" },
            new[] { ("North Region", 0), ("South Region", 0) },
            new[]
            {
                new City(30.0, 120.0, 0, 0, "North Town", 100, CodePpl),
                new City(30.1, 120.0, 0, 1, "South Town", 100, CodePpl),
            });
        var geocoder = GeoGeocoder.FromBytes(data);

        var place = geocoder.Lookup(30.09, 120.0);

        Assert.NotNull(place);
        Assert.Equal("South Town", place.City);
        Assert.Equal("South Region", place.Region); // region index 0xFFFF = none not used here
        Assert.Null(place.Suburb); // North Town is in another region
        Assert.Equal("South Town, South Region, Testland", place.DisplayName);
    }

    [Fact]
    public void PrefersMostPopulousPlaceAsCityAndNearestLocalPlaceAsSuburb()
    {
        var data = BuildDataset(
            new[] { "Testland" },
            new[] { ("Test Region", 0) },
            new[]
            {
                new City(30.0, 120.0, 0, 0, "Big City", 500000, CodePpla),
                new City(30.05, 120.0, 0, 0, "Village", 500, CodePpl),
                new City(30.02, 120.0, 0, 0, "Hamlet", 10, CodePpla4),
            });
        var geocoder = GeoGeocoder.FromBytes(data);

        var place = geocoder.Lookup(30.05, 120.0);

        Assert.NotNull(place);
        Assert.Equal("Big City", place.City);
        Assert.Equal("Village", place.Suburb);
        Assert.Equal("Village, Big City, Test Region, Testland", place.DisplayName);
    }

    [Fact]
    public void SuburbMustShareTheCityRegion()
    {
        var data = BuildDataset(
            new[] { "Testland" },
            new[] { ("West Region", 0), ("East Region", 0) },
            new[]
            {
                new City(30.0, 120.0, 0, 0, "Pop City", 50000, CodePpla),
                new City(30.01, 120.0, 0, 1, "Other Region Place", 100, CodePplx), // closer, wrong region
                new City(30.05, 120.0, 0, 0, "Same Region Place", 100, CodePplx),
            });
        var geocoder = GeoGeocoder.FromBytes(data);

        var place = geocoder.Lookup(30.0, 120.0);

        Assert.NotNull(place);
        Assert.Equal("Pop City", place.City);
        Assert.Equal("Same Region Place", place.Suburb);
    }

    [Fact]
    public void SuburbSkipsCapitalsAndAbandonedPlaces()
    {
        var data = BuildDataset(
            new[] { "Testland" },
            new[] { ("Test Region", 0) },
            new[]
            {
                new City(30.0, 120.0, 0, 0, "Big City", 50000, CodePpla),
                new City(30.01, 120.0, 0, 0, "Capital Elsewhere", 100, CodePplc),
                new City(30.02, 120.0, 0, 0, "Abandoned", 100, CodePplq),
                new City(30.05, 120.0, 0, 0, "Good Suburb", 100, CodePplx),
            });
        var geocoder = GeoGeocoder.FromBytes(data);

        var place = geocoder.Lookup(30.0, 120.0);

        Assert.NotNull(place);
        Assert.Equal("Big City", place.City);
        Assert.Equal("Good Suburb", place.Suburb);
    }

    [Fact]
    public void FallsBackToNearestPopulatedPlaceWithinFallbackRadiusForRemotePoints()
    {
        var data = BuildDataset(
            new[] { "Testland" },
            new[] { ("Far Region", 0) },
            new[]
            {
                new City(30.0, 120.0, 0, 0, "Small Town", 0, CodePpla4),  // ~28 km, no population
                new City(30.6, 120.0, 0, 0, "Real City", 5000, CodePpl), // ~39 km, populated
                new City(31.8, 120.0, 0, 0, "Too Far City", 900000, CodePpl), // ~172 km: outside fallback
            });
        var geocoder = GeoGeocoder.FromBytes(data);

        var place = geocoder.Lookup(30.25, 120.0); // 28-39 km from the nearby places (outside 25 km)

        Assert.NotNull(place);
        Assert.Equal("Testland", place.Country);
        Assert.Equal("Far Region", place.Region);
        Assert.Equal("Real City", place.City); // nearest populated place within 150 km
        Assert.Equal("Small Town", place.Suburb); // nearest local place within 150 km (excluding the city)
    }

    [Fact]
    public void FallsBackToCountryOnlyWhenNothingIsWithinFallbackRadius()
    {
        // Testville sits in the Testland grid cell (row 0, col 3: lat 0..90, lon 90..180).
        var grid = new byte[8];
        Array.Fill(grid, (byte)255);
        grid[3] = 0;
        var data = BuildDataset(
            new[] { "Testland" },
            Array.Empty<(string, int)>(),
            new[] { new City(75.0, 135.0, 0, -1, "Far North Town", 1000, CodePpl) },
            gridWidth: 4, gridHeight: 2, grid: grid);
        var geocoder = GeoGeocoder.FromBytes(data);

        var place = geocoder.Lookup(20.0, 135.0); // >150 km away from the only town

        Assert.NotNull(place);
        Assert.Equal("Testland", place.Country);
        Assert.Null(place.City);
        Assert.Null(place.Region);
        Assert.Null(place.Suburb);
    }

    [Fact]
    public void ReturnsLocalisedNamesAndFallsBackToEnglishWhenMissing()
    {
        var data = BuildDataset(
            new[] { "Testland", "Otherland" },
            new[] { ("Test Region", 0), ("Other Region", 1) },
            new[]
            {
                new City(30.0, 120.0, 0, 0, "Big City", 500000, CodePpla, "测试城", "測試城"),
                new City(30.05, 120.0, 0, 0, "Village", 500, CodePpl, "测试村", "測試村"),
                new City(34.0, 120.0, 1, 1, "Other Town", 5000, CodePpl),
            },
            countryZhHans: new[] { "测试国", null },
            countryZhHant: new[] { "測試國", null },
            regionZh: new[] { ("测试省", "測試省"), (null, null) });
        var geocoder = GeoGeocoder.FromBytes(data);

        var zh = geocoder.Lookup(30.05, 120.0, UiLanguage.Chinese);
        Assert.Equal("测试国", zh.Country);
        Assert.Equal("测试省", zh.Region);
        Assert.Equal("测试城", zh.City);
        Assert.Equal("测试村", zh.Suburb);
        Assert.Equal("测试村, 测试城, 测试省, 测试国", zh.DisplayName);

        var zhTw = geocoder.Lookup(30.05, 120.0, UiLanguage.ChineseTraditional);
        Assert.Equal("測試國", zhTw.Country);
        Assert.Equal("測試省", zhTw.Region);
        Assert.Equal("測試城", zhTw.City);
        Assert.Equal("測試村", zhTw.Suburb);

        var en = geocoder.Lookup(30.05, 120.0, UiLanguage.English);
        Assert.Equal("Testland", en.Country);
        Assert.Equal("Big City", en.City);
        Assert.Equal("Village", en.Suburb);

        // Otherland has no Chinese names: Chinese UI falls back to English.
        var fallback = geocoder.Lookup(34.0, 120.0, UiLanguage.Chinese);
        Assert.Equal("Otherland", fallback.Country);
        Assert.Equal("Other Region", fallback.Region);
        Assert.Equal("Other Town", fallback.City);
    }

    [Fact]
    public void NormalisesLongitudesOutsideTheStandardRange()
    {
        var geocoder = GeoGeocoder.FromBytes(SimpleDataset());

        // 480° = 120° (same place as the direct lookup).
        var place = geocoder.Lookup(30.0, 480.0);

        Assert.NotNull(place);
        Assert.Equal("Testville", place.City);
    }

    [Fact]
    public void RejectsCorruptDatasets()
    {
        Assert.Throws<InvalidDataException>(() => GeoGeocoder.FromBytes(new byte[] { 1, 2, 3, 4 }));
        var data = SimpleDataset();
        data[0] = (byte)'X';
        Assert.Throws<InvalidDataException>(() => GeoGeocoder.FromBytes(data));
    }

    // ---------------------------------------------------------------------------------------
    // Embedded GeoNames dataset (real places, real coordinates)
    // ---------------------------------------------------------------------------------------

    [Fact]
    public void EmbeddedDatasetLoads()
    {
        Assert.True(GeoGeocoder.Shared != null, GeoGeocoder.LoadError);
    }

    [Theory]
    [InlineData(30.2741, 120.1551, "Hangzhou", "Zhejiang", "China")]
    [InlineData(35.6895, 139.6917, "Tokyo", "Tokyo", "Japan")]
    [InlineData(37.7749, -122.4194, "San Francisco", "California", "United States")]
    [InlineData(-33.8688, 151.2093, "Sydney", "New South Wales", "Australia")]
    public void ResolvesRealCitiesToEnglishNames(double lat, double lon, string city, string region, string country)
    {
        var place = GeoGeocoder.Shared.Lookup(lat, lon);

        Assert.NotNull(place);
        Assert.Equal(city, place.City);
        Assert.Equal(region, place.Region);
        Assert.Equal(country, place.Country);
    }

    [Theory]
    [InlineData(30.2741, 120.1551, "Hangzhou", "Mishixiang")]
    [InlineData(30.2590, 120.1300, "Hangzhou", "Xihu")]
    [InlineData(35.6895, 139.6917, "Tokyo", "Kabukicho")]
    [InlineData(40.7128, -74.0060, "New York City", "Tribeca")]
    [InlineData(37.7749, -122.4194, "San Francisco", "Mission District")]
    [InlineData(-33.8688, 151.2093, "Sydney", "Sydney Central Business District")]
    public void ResolvesSuburbLevelPlaceForRealPhotos(double lat, double lon, string city, string suburb)
    {
        var place = GeoGeocoder.Shared.Lookup(lat, lon);

        Assert.NotNull(place);
        Assert.Equal(city, place.City);
        Assert.Equal(suburb, place.Suburb);
    }

    [Fact]
    public void ResolvesRemotePhotoToNearestPopulatedPlaceWithinFallbackRadius()
    {
        // Canon EOS R6 Mark III photo IMG_0817.CR3 (2026-02-21, Yunnan): the nearest populated
        // place is Jianshui ~44 km away, so region and an approximate city are still shown.
        var place = GeoGeocoder.Shared.Lookup(24.050127, 101.576843);

        Assert.NotNull(place);
        Assert.Equal("China", place.Country);
        Assert.Equal("Yunnan", place.Region);
        Assert.Equal("Jianshui", place.City);
        Assert.Equal("Guishan", place.Suburb);
    }

    [Fact]
    public void FallbackCountryGridWorksForRemoteLandAndOceanReturnsNull()
    {
        // Yellowstone has no populated place within 25 km; the 150 km fallback finds the nearest
        // town (West Yellowstone) and its state.
        var yellowstone = GeoGeocoder.Shared.Lookup(44.4280, -110.5885);
        Assert.NotNull(yellowstone);
        Assert.Equal("United States", yellowstone.Country);
        Assert.Equal("Montana", yellowstone.Region);
        Assert.Equal("West Yellowstone", yellowstone.City);
        Assert.Equal("Gardiner", yellowstone.Suburb);

        // Middle of the Pacific: nothing.
        Assert.Null(GeoGeocoder.Shared.Lookup(0.0, -140.0));
    }

    [Theory]
    [InlineData(30.2741, 120.1551, "中国", "浙江省", "杭州市", "米市巷街道")]
    [InlineData(30.2590, 120.1300, "中国", "浙江省", "杭州市", "西湖区")]
    [InlineData(22.5431, 114.0579, "中国", "广东省", "深圳市", "冈厦")]
    [InlineData(39.9042, 116.4074, "中国", "北京市", "北京市", "东城区")]
    [InlineData(34.6200, 112.4500, "中国", "河南省", "洛阳市", "洛龙区")]
    [InlineData(34.6968, 112.4972, "中国", "河南省", "洛阳市", "瀍河回族区")]
    public void LocalisesMainlandChinaPlaceNamesInChinese(double lat, double lon, string country, string region, string city, string suburb)
    {
        var zh = GeoGeocoder.Shared.Lookup(lat, lon, UiLanguage.Chinese);

        Assert.NotNull(zh);
        Assert.Equal(country, zh.Country);
        Assert.Equal(region, zh.Region);
        Assert.Equal(city, zh.City);
        Assert.Equal(suburb, zh.Suburb);

        // English UI keeps the English names.
        var en = GeoGeocoder.Shared.Lookup(lat, lon, UiLanguage.English);
        Assert.NotNull(en);
        Assert.Equal("China", en.Country);
        Assert.NotEqual(country, en.Country);
    }

    [Fact]
    public void LocalisesHongKongMacaoAndTaiwanWithMainlandOfficialNaming()
    {
        var hk = GeoGeocoder.Shared.Lookup(22.3193, 114.1694, UiLanguage.Chinese);
        Assert.Equal("中国", hk.Country);
        Assert.Equal("香港特别行政区", hk.Region);
        Assert.Equal("香港", hk.City);
        Assert.Equal("旺角", hk.Suburb);

        var hkTw = GeoGeocoder.Shared.Lookup(22.3193, 114.1694, UiLanguage.ChineseTraditional);
        Assert.Equal("中國", hkTw.Country);
        Assert.Equal("香港特別行政區", hkTw.Region);
        Assert.Equal("香港", hkTw.City);
        Assert.Equal("旺角", hkTw.Suburb);

        var mo = GeoGeocoder.Shared.Lookup(22.1987, 113.5439, UiLanguage.Chinese);
        Assert.Equal("中国", mo.Country);
        Assert.Equal("澳门特别行政区", mo.Region);
        Assert.Equal("澳门", mo.City);

        var moTw = GeoGeocoder.Shared.Lookup(22.1987, 113.5439, UiLanguage.ChineseTraditional);
        Assert.Equal("中國", moTw.Country);
        Assert.Equal("澳門特別行政區", moTw.Region);
        Assert.Equal("澳門", moTw.City);

        var tw = GeoGeocoder.Shared.Lookup(25.0330, 121.5654, UiLanguage.Chinese);
        Assert.Equal("中国", tw.Country);
        Assert.Equal("台湾省", tw.Region);

        var twTw = GeoGeocoder.Shared.Lookup(25.0330, 121.5654, UiLanguage.ChineseTraditional);
        Assert.Equal("中國", twTw.Country);
        Assert.Equal("台灣省", twTw.Region);
    }

    [Fact]
    public void LocalisesCountryAndRegionOnlyForOtherCountries()
    {
        var zh = GeoGeocoder.Shared.Lookup(35.6895, 139.6917, UiLanguage.Chinese);
        Assert.Equal("日本", zh.Country);
        Assert.Equal("东京都", zh.Region);
        Assert.Equal("Tokyo", zh.City);       // city stays English (no literal translation)
        Assert.Equal("Kabukicho", zh.Suburb); // suburb stays English

        var zhTw = GeoGeocoder.Shared.Lookup(35.6895, 139.6917, UiLanguage.ChineseTraditional);
        Assert.Equal("日本", zhTw.Country);
        Assert.Equal("東京都", zhTw.Region);
        Assert.Equal("Tokyo", zhTw.City);
        Assert.Equal("Kabukicho", zhTw.Suburb);

        var sf = GeoGeocoder.Shared.Lookup(37.7749, -122.4194, UiLanguage.Chinese);
        Assert.Equal("美国", sf.Country);
        Assert.Equal("加利福尼亚州", sf.Region);
        Assert.Equal("San Francisco", sf.City);
        Assert.Equal("Mission District", sf.Suburb);

        var en = GeoGeocoder.Shared.Lookup(35.6895, 139.6917, UiLanguage.English);
        Assert.Equal("Japan", en.Country);
        Assert.Equal("Tokyo", en.Region);
        Assert.Equal("Tokyo", en.City);
    }

    [Fact]
    public void KeepsEnglishPlaceNamesForNewZealandExamples()
    {
        // Auckland City / Mission Bay keep their English names; only country and region are Chinese.
        var auckland = GeoGeocoder.Shared.Lookup(-36.8485, 174.7633, UiLanguage.Chinese);
        Assert.Equal("新西兰", auckland.Country);
        Assert.Equal("奥克兰大区", auckland.Region);
        Assert.Equal("Auckland", auckland.City);
        Assert.Equal("Grafton", auckland.Suburb);

        var missionBay = GeoGeocoder.Shared.Lookup(-36.8470, 174.8290, UiLanguage.Chinese);
        Assert.Equal("新西兰", missionBay.Country);
        Assert.Equal("奥克兰大区", missionBay.Region);
        Assert.Equal("Auckland", missionBay.City);
        Assert.Equal("Mission Bay", missionBay.Suburb); // not 教会湾 / 奥克兰大都会
    }

    [Fact]
    public void GeoPlaceDisplayNameSkipsMissingParts()
    {
        Assert.Equal("Mishixiang, Hangzhou, Zhejiang, China", new GeoPlace("China", "Zhejiang", "Hangzhou", "Mishixiang").DisplayName);
        Assert.Equal("Hangzhou, Zhejiang, China", new GeoPlace("China", "Zhejiang", "Hangzhou").DisplayName);
        Assert.Equal("Hangzhou, China", new GeoPlace("China", null, "Hangzhou").DisplayName);
        Assert.Equal("Zhejiang, China", new GeoPlace("China", "Zhejiang", null).DisplayName);
        Assert.Equal("China", new GeoPlace("China", null, null).DisplayName);
        Assert.Equal("Hangzhou", new GeoPlace(null, null, "Hangzhou").DisplayName);
        Assert.Null(new GeoPlace(null, null, null).DisplayName);
        Assert.False(new GeoPlace(null, null, null).HasAny);
    }
}
