using LumenPlayer.Core.Helpers;

namespace LumenPlayer.Tests;

public sealed class ColorMathTests
{
    [Theory]
    [InlineData(255, 0, 0, 0.0)]
    [InlineData(0, 255, 0, 120.0)]
    [InlineData(0, 0, 255, 240.0)]
    [InlineData(255, 255, 0, 60.0)]
    [InlineData(0, 255, 255, 180.0)]
    [InlineData(255, 0, 255, 300.0)]
    public void FromRgb_ComputesExpectedHue(byte red, byte green, byte blue, double hue)
    {
        var hsv = ColorMath.FromRgb(red, green, blue);

        Assert.Equal(hue, hsv.Hue, 3);
        Assert.Equal(1.0, hsv.Saturation, 3);
        Assert.Equal(1.0, hsv.Value, 3);
    }

    [Fact]
    public void FromRgb_GrayHasZeroSaturation()
    {
        var hsv = ColorMath.FromRgb(128, 128, 128);

        Assert.Equal(0.0, hsv.Saturation, 6);
        Assert.Equal(128.0 / 255.0, hsv.Value, 6);
    }

    [Theory]
    [InlineData(0.0, 1.0, 1.0, 255, 0, 0)]
    [InlineData(120.0, 1.0, 1.0, 0, 255, 0)]
    [InlineData(240.0, 1.0, 1.0, 0, 0, 255)]
    [InlineData(0.0, 0.0, 1.0, 255, 255, 255)]
    [InlineData(0.0, 0.0, 0.0, 0, 0, 0)]
    [InlineData(45.0, 1.0, 1.0, 255, 191, 0)]
    public void ToRgb_ProducesExpectedColor(
        double hue, double saturation, double value,
        byte red, byte green, byte blue)
    {
        var (r, g, b) = ColorMath.ToRgb(new HsvColor(hue, saturation, value));

        Assert.Equal(red, r);
        Assert.Equal(green, g);
        Assert.Equal(blue, b);
    }

    [Fact]
    public void RgbHsvRoundTrip_PreservesColor()
    {
        foreach (var (red, green, blue) in new[]
                 {
                     ((byte)255, (byte)180, (byte)84),
                     ((byte)79, (byte)216, (byte)232),
                     ((byte)12, (byte)200, (byte)90),
                     ((byte)1, (byte)2, (byte)3)
                 })
        {
            var hsv = ColorMath.FromRgb(red, green, blue);
            var (r, g, b) = ColorMath.ToRgb(hsv);

            Assert.Equal(red, r);
            Assert.Equal(green, g);
            Assert.Equal(blue, b);
        }
    }

    [Fact]
    public void ToHex_FormatsUppercaseWithoutAlpha()
    {
        Assert.Equal("#FFB454", ColorMath.ToHex(255, 180, 84));
        Assert.Equal("#000000", ColorMath.ToHex(0, 0, 0));
    }

    [Theory]
    [InlineData(-30.0, 330.0)]
    [InlineData(390.0, 30.0)]
    public void ToRgb_WrapsHueOutsideRange(double hue, double expected)
    {
        var wrapped = ColorMath.ToRgb(new HsvColor(expected, 1, 1));
        var direct = ColorMath.ToRgb(new HsvColor(hue, 1, 1));

        Assert.Equal(wrapped, direct);
    }
}
