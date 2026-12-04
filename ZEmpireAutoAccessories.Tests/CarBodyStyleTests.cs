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
    public void Doors_sit_between_the_wheel_arches()
    {
        foreach (var s in CarBodyStyle.All)
        {
            // The pillars in order, and the rear door ending no further back
            // than over the rear wheel, where it wraps round the arch.
            Assert.True(s.Cowl < s.BPillar && s.BPillar < s.CPillar && s.CPillar <= s.RearDoorEnd, s.Name);
            Assert.True(s.RearDoorEnd <= s.WheelBack + s.ArchRadius, s.Name);
            // The front door starts behind the front wheel arch.
            Assert.True(s.Cowl + 150 >= s.WheelFront + s.ArchRadius, s.Name);
        }
    }

    [Fact]
    public void Every_style_is_a_real_cars_size()
    {
        foreach (var s in CarBodyStyle.All)
        {
            Assert.InRange(s.Length, 3400, 5500);
            Assert.InRange(s.Width, 1450, 2050);
            Assert.InRange(s.Height, 1400, 2100);
            Assert.True(s.Wheelbase + s.FrontOverhang < s.Length, s.Name);
            Assert.True(s.RoofFront < s.RoofRear && s.RoofRear <= s.RearGlassX && s.RearGlassX < s.Length, s.Name);
        }
    }

    [Fact]
    public void The_3d_profile_carries_the_body_wheels_and_every_shape()
    {
        foreach (var style in CarBodyStyle.All)
        {
            using var doc = System.Text.Json.JsonDocument.Parse(ChecklistDiagram.ProfileJson(style));
            var root = doc.RootElement;
            Assert.Equal(style.Key, root.GetProperty("style").GetString());
            Assert.Equal(2, root.GetProperty("wheels").GetArrayLength());
            Assert.True(root.GetProperty("body").GetArrayLength() >= 8, style.Name);
            Assert.Equal(8, root.GetProperty("cabin").GetArrayLength());
            var shapes = root.GetProperty("shapes").EnumerateArray().Select(e => e.GetProperty("key").GetString()).ToHashSet();
            Assert.Contains("Hood", shapes);
            Assert.Contains("Front Door Left", shapes);
            Assert.Contains("Rear Door Right", shapes);
        }
    }
}
