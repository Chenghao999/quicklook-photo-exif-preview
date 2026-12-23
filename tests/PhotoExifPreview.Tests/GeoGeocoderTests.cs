using System.Text;
using PhotoExifPreview.Core;
using Xunit;

namespace PhotoExifPreview.Tests;

public class GeoGeocoderTests
{
    private const int None = 0xFFFF;

    // ---------------------------------------------------------------------------------------
    // Synthetic datasets (exercise the binary lookup logic without depending on GeoNames data)
    // ---------------------------------------------------------------------------------------

    private static byte[] BuildDataset(
        string[] countries,
        (string Name, int Country)[] regions,
        (double Lat, double Lon, int Country, int Region, string Name)[] cities,
        int gridWidth = 0,
        int gridHeight = 0,
        byte[] grid = null)
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms, Encoding.UTF8, leaveOpen: true);
        w.Write(Encoding.ASCII.GetBytes("QGEO"));
        w.Write((byte)1);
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
            new[] { (30.0, 120.0, 0, 0, "Testville") },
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
        Assert.Equal("Testville, Test Region, Testland", place.DisplayName);
    }

    [Fact]
    public void FallsBackToCountryOnlyWhenNoCityIsWithinTwentyFiveKilometres()
    {
        var geocoder = GeoGeocoder.FromBytes(SimpleDataset());

        // ~33 km north of Testville, still inside the Testland grid cell.
        var place = geocoder.Lookup(30.3, 120.0);

        Assert.NotNull(place);
        Assert.Equal("Testland", place.Country);
        Assert.Null(place.Region);
        Assert.Null(place.City);
        Assert.Equal("Testland", place.DisplayName);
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
            Array.Empty<(double, double, int, int, string)>(),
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
    public void PicksTheCloserOfTwoCities()
    {
        var data = BuildDataset(
            new[] { "Testland" },
            Array.Empty<(string, int)>(),
            new[]
            {
                (30.0, 120.0, 0, -1, "North Town"),
                (30.1, 120.0, 0, -1, "South Town"),
            });
        var geocoder = GeoGeocoder.FromBytes(data);

        var place = geocoder.Lookup(30.09, 120.0);

        Assert.NotNull(place);
        Assert.Equal("South Town", place.City);
        Assert.Null(place.Region); // region index 0xFFFF = none
        Assert.Equal("South Town, Testland", place.DisplayName);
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

    [Fact]
    public void FallbackCountryGridWorksForRemoteLandAndOceanReturnsNull()
    {
        // Yellowstone (no populated place within 25 km) still resolves to its country.
        var yellowstone = GeoGeocoder.Shared.Lookup(44.4280, -110.5885);
        Assert.NotNull(yellowstone);
        Assert.Equal("United States", yellowstone.Country);
        Assert.Null(yellowstone.City);

        // Middle of the Pacific: nothing.
        Assert.Null(GeoGeocoder.Shared.Lookup(0.0, -140.0));
    }

    [Fact]
    public void GeoPlaceDisplayNameSkipsMissingParts()
    {
        Assert.Equal("Hangzhou, Zhejiang, China", new GeoPlace("China", "Zhejiang", "Hangzhou").DisplayName);
        Assert.Equal("Hangzhou, China", new GeoPlace("China", null, "Hangzhou").DisplayName);
        Assert.Equal("Zhejiang, China", new GeoPlace("China", "Zhejiang", null).DisplayName);
        Assert.Equal("China", new GeoPlace("China", null, null).DisplayName);
        Assert.Equal("Hangzhou", new GeoPlace(null, null, "Hangzhou").DisplayName);
        Assert.Null(new GeoPlace(null, null, null).DisplayName);
        Assert.False(new GeoPlace(null, null, null).HasAny);
    }
}
