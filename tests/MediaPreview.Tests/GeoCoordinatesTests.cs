using MediaPreview.Core;
using Xunit;

namespace MediaPreview.Tests
{
    public class GeoCoordinatesTests
    {
        [Theory]
        [InlineData("+27.9881+086.9250/", 27.9881, 86.9250)]
        [InlineData("+27.9881+086.9250+8848.86/", 27.9881, 86.9250)]
        [InlineData("-33.8688+151.2093/", -33.8688, 151.2093)]
        [InlineData("37.7749, -122.4194", 37.7749, -122.4194)]
        [InlineData("37 deg 46' 30.00\" N, 122 deg 25' 9.84\" W", 37.775, -122.4194)]
        public void Parses_location_formats(string text, double latitude, double longitude)
        {
            Assert.True(GeoCoordinates.TryParse(text, out double lat, out double lon));
            Assert.Equal(latitude, lat, 3);
            Assert.Equal(longitude, lon, 3);
        }

        [Theory]
        [InlineData("")]
        [InlineData("no location here")]
        [InlineData("+95.0+10.0/")]
        [InlineData("200.0, 20.0")]
        public void Rejects_invalid_values(string text)
        {
            Assert.False(GeoCoordinates.TryParse(text, out _, out _));
        }

        [Fact]
        public void Formats_coordinates_invariantly()
        {
            Assert.Equal("27.9881, 86.925", GeoCoordinates.Format(27.9881, 86.925));
        }
    }
}
