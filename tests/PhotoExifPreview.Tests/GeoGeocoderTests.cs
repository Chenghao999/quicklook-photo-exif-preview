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

        public City(double lat, double lon, int country, int region, string name, uint pop = 0, byte code = CodePpl)
        {
            Lat = lat;
            Lon = lon;
            Country = country;
            Region = region;
            Name = name;
            Pop = pop;
            Code = code;
        }
    }

    // ---------------------------------------------------------------------------------------
    // Synthetic datasets (exercise the binary lookup logic without depending on GeoNames data)
    // ---------------------------------------------------------------------------------------

    private static byte[] BuildDataset(
        string[] countries,
        (string Name, int Country)[] regions,
        City[] cities,
        int gridWidth = 0,
        int gridHeight = 0,
        byte[] grid = null)
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms, Encoding.UTF8, leaveOpen: true);
        w.Write(Encoding.ASCII.GetBytes("QGEO"));
        w.Write((byte)2);
        w.Write((byte)0);
        w.Write((ushort)countries.Length);
        foreach (var c in countries)
        {
            var bytes = Encoding.UTF8.GetBytes(c);
            w.Write((ushort)bytes.Length);
            w.Write(bytes);
        }
        w.Write((ushort)regions.Length);
        foreach (var r in regions)
        {
            var bytes = Encoding.UTF8.GetBytes(r.Name);
            w.Write((ushort)bytes.Length);
            w.Write(bytes);
            w.Write((ushort)r.Country);
        }
        var sorted = cities.OrderBy(c => (int)Math.Round(c.Lat * 100000.0)).ThenBy(c => (int)Math.Round(c.Lon * 100000.0)).ToArray();
        var pool = new MemoryStream();
        var refs = new List<(int Offset, int Length)>();
        foreach (var c in sorted)
        {
            var bytes = Encoding.UTF8.GetBytes(c.Name);
            refs.Add(((int)pool.Length, bytes.Length));
            pool.Write(bytes, 0, bytes.Length);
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
            w.Write((uint)refs[i].Offset);
            w.Write((ushort)refs[i].Length);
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
        Assert.NotNull(GeoGeocoder.Shared);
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
