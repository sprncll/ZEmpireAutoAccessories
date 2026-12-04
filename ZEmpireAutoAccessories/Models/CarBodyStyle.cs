using System.Text.RegularExpressions;

namespace ZEmpireAutoAccessories.Models
{
    /// <summary>How the back of the car ends, which decides its rear panels.</summary>
    public enum CarRear
    {
        /// <summary>A boot lid below a sloped rear windshield: a sedan.</summary>
        Notch,
        /// <summary>A sloped rear glass down to a short tailgate: a hatchback or crossover.</summary>
        Hatch,
        /// <summary>A near-upright tailgate: an SUV, MPV or van.</summary>
        Box,
        /// <summary>A cab with an open bed behind it: a pickup.</summary>
        Bed,
    }

    /// <summary>
    /// The shape the walkaround drawing and the 3D car take for a class of
    /// vehicle. Every panel outline is worked out from these few measurements
    /// (see <see cref="CarDrawing"/>), so a style is a handful of numbers, not
    /// a second drawing to keep in step with the first.
    ///
    /// Side-view coordinates, front of the car to the left: the ground is at
    /// y=292, wheels centred at y=250. Belt is the line under the side
    /// windows; Roof the roof line; RoofFront and RoofRear where the roof
    /// meets the windshield and the rear glass; RearGlass the foot of the rear
    /// glass. BPillar splits the doors; CPillar is where the rear door's glass
    /// ends. Cowl is the foot of the windshield.
    /// </summary>
    public sealed record CarBodyStyle(
        string Key, string Name, CarRear Rear,
        double Front, double Back, double WheelFront, double WheelBack,
        double Belt, double HoodFront, double Cowl,
        double Roof, double RoofFront, double RoofRear,
        double RearGlassX, double RearGlassY,
        double BPillar, double CPillar,
        double Deck = 138, double CabinHalf = 0.74)
    {
        public static readonly CarBodyStyle Sedan = new("sedan", "Sedan", CarRear.Notch,
            Front: 70, Back: 935, WheelFront: 220, WheelBack: 770,
            Belt: 146, HoodFront: 158, Cowl: 330,
            Roof: 72, RoofFront: 432, RoofRear: 688, RearGlassX: 812, RearGlassY: 142,
            BPillar: 567, CPillar: 700);

        public static readonly CarBodyStyle Hatchback = new("hatchback", "Hatchback", CarRear.Hatch,
            Front: 100, Back: 905, WheelFront: 240, WheelBack: 755,
            Belt: 146, HoodFront: 158, Cowl: 330,
            Roof: 68, RoofFront: 440, RoofRear: 740, RearGlassX: 880, RearGlassY: 144,
            BPillar: 570, CPillar: 682, CabinHalf: 0.76);

        public static readonly CarBodyStyle Small = new("small", "Small car", CarRear.Hatch,
            Front: 140, Back: 870, WheelFront: 262, WheelBack: 728,
            Belt: 144, HoodFront: 162, Cowl: 320,
            Roof: 62, RoofFront: 418, RoofRear: 724, RearGlassX: 850, RearGlassY: 142,
            BPillar: 548, CPillar: 656, CabinHalf: 0.76);

        public static readonly CarBodyStyle Crossover = new("crossover", "Crossover", CarRear.Hatch,
            Front: 80, Back: 925, WheelFront: 230, WheelBack: 765,
            Belt: 140, HoodFront: 148, Cowl: 336,
            Roof: 56, RoofFront: 452, RoofRear: 764, RearGlassX: 900, RearGlassY: 138,
            BPillar: 580, CPillar: 694, CabinHalf: 0.78);

        public static readonly CarBodyStyle Suv = new("suv", "SUV", CarRear.Box,
            Front: 70, Back: 935, WheelFront: 225, WheelBack: 770,
            Belt: 134, HoodFront: 140, Cowl: 340,
            Roof: 44, RoofFront: 452, RoofRear: 884, RearGlassX: 918, RearGlassY: 132,
            BPillar: 580, CPillar: 700, CabinHalf: 0.8);

        public static readonly CarBodyStyle BigSuv = new("bigsuv", "Big SUV", CarRear.Box,
            Front: 50, Back: 955, WheelFront: 215, WheelBack: 790,
            Belt: 128, HoodFront: 132, Cowl: 346,
            Roof: 34, RoofFront: 456, RoofRear: 908, RearGlassX: 940, RearGlassY: 126,
            BPillar: 590, CPillar: 718, CabinHalf: 0.82);

        public static readonly CarBodyStyle Mpv = new("mpv", "MPV", CarRear.Box,
            Front: 70, Back: 935, WheelFront: 225, WheelBack: 775,
            Belt: 138, HoodFront: 152, Cowl: 300,
            Roof: 46, RoofFront: 404, RoofRear: 872, RearGlassX: 920, RearGlassY: 134,
            BPillar: 548, CPillar: 704, CabinHalf: 0.8);

        public static readonly CarBodyStyle Van = new("van", "Van", CarRear.Box,
            Front: 60, Back: 945, WheelFront: 200, WheelBack: 775,
            Belt: 130, HoodFront: 140, Cowl: 236,
            Roof: 30, RoofFront: 290, RoofRear: 916, RearGlassX: 936, RearGlassY: 126,
            BPillar: 450, CPillar: 704, CabinHalf: 0.84);

        public static readonly CarBodyStyle Pickup = new("pickup", "Pickup", CarRear.Bed,
            Front: 50, Back: 955, WheelFront: 215, WheelBack: 790,
            Belt: 134, HoodFront: 140, Cowl: 336,
            Roof: 48, RoofFront: 452, RoofRear: 652, RearGlassX: 664, RearGlassY: 130,
            BPillar: 556, CPillar: 630, CabinHalf: 0.8);

        public static readonly IReadOnlyList<CarBodyStyle> All =
            new[] { Sedan, Hatchback, Small, Crossover, Suv, BigSuv, Mpv, Van, Pickup };

        public static CarBodyStyle ByKey(string? key) =>
            All.FirstOrDefault(s => string.Equals(s.Key, key, StringComparison.OrdinalIgnoreCase)) ?? Sedan;

        /// <summary>
        /// The style for a vehicle classification, read from its name, so a
        /// class added on the Vehicle Classifications screen is drawn sensibly
        /// without a code change. Anything not recognised is drawn as a sedan,
        /// which is what every car was drawn as before.
        /// </summary>
        public static CarBodyStyle For(string? classificationName)
        {
            var n = (classificationName ?? "").ToLowerInvariant();
            bool Has(string pattern) => Regex.IsMatch(n, pattern);

            if (Has(@"pick\s*-?\s*up|\btruck\b")) return Pickup;
            if (Has(@"\bvans?\b")) return Van;
            if (Has(@"\bmpv\b|\bauv\b|minivan")) return Mpv;
            if (Has(@"\b(big|large|full[\s-]*size)\b.*\bsuv\b|\bsuv\b.*\b(big|large)\b")) return BigSuv;
            if (Has(@"\bsuv\b")) return Suv;
            if (Has(@"crossover|subcompact")) return Crossover;
            if (Has(@"hatch")) return Hatchback;
            if (Has(@"\bsmall\b|\bmini\b|\bcompact\b|kei")) return Small;
            return Sedan;
        }
    }
}
