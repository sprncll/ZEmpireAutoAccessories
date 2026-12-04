using ZEmpireAutoAccessories.Models;

namespace ZEmpireAutoAccessories.Tests;

public class CarBodyStyleTests
{
    // The shop's classifications, as on its Vehicle Classifications screen.
    [Theory]
    [InlineData("Big SUV", "bigsuv")]
    [InlineData("Hatchback", "hatchback")]
    [InlineData("MPV", "mpv")]
    [InlineData("Pickup", "pickup")]
    [InlineData("Sedan", "sedan")]
    [InlineData("Small", "small")]
    [InlineData("Subcompact/Crossover", "crossover")]
    [InlineData("SUV", "suv")]
    [InlineData("Van", "van")]
    [InlineData("Pick-up Truck", "pickup")]
    [InlineData("Something new", "sedan")]
    [InlineData(null, "sedan")]
    public void Each_classification_gets_its_body_style(string? classification, string style) =>
        Assert.Equal(style, CarBodyStyle.For(classification).Key);

    [Fact]
    public void Every_style_draws_the_panels_every_car_has()
    {
        var always = new[] { "Hood", "Roof", "Trunk", "Front WS", "Rear WS", "Front Bumper", "Rear Bumper",
                             "Front Door Left", "Front Door Right", "Rear Door Left", "Rear Door Right",
                             "Front Window Left", "Rear Window Right", "Front Fender Left", "Quarter Panel Right",
                             "Headlight Left", "Tail Light Right", "Mirror Left", "Siding Right", "Sunroof" };
        foreach (var style in CarBodyStyle.All)
        {
            var keys = ChecklistDiagram.ShapesFor(style).Select(s => s.Key).ToHashSet();
            foreach (var key in always)
                Assert.True(keys.Contains(key), $"{style.Name} has no {key}");
        }
    }

    [Fact]
    public void Only_a_pickup_has_no_quarter_windows()
    {
        foreach (var style in CarBodyStyle.All)
        {
            var has = ChecklistDiagram.ShapesFor(style).Any(s => s.Key == "Qtr Window Left");
            Assert.Equal(style != CarBodyStyle.Pickup, has);
        }
    }

    [Fact]
    public void Doors_end_before_the_rear_wheel_arch()
    {
        // The rear door and the wheel arch must not overlap on the drawing.
        foreach (var s in CarBodyStyle.All)
        {
            Assert.True(s.CPillar + 22 <= s.WheelBack - 47, s.Name);
            Assert.True(s.Cowl + 32 >= s.WheelFront + 47, s.Name);
        }
    }
}
