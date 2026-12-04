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
    /// vehicle, measured off a car of that class common on Philippine roads -
    /// a Vios for a sedan, a Fortuner for an SUV, a Hiace for a van - so the
    /// proportions are a real car's. Every panel outline is worked out from
    /// these figures (see <see cref="CarDrawing"/>).
    ///
    /// All in millimetres. x runs back from the front bumper; heights are from
    /// the ground. Cowl is the foot of the windshield; RoofFront and RoofRear
    /// where the roof meets the windshield and the rear glass; RearGlassX/Y the
    /// foot of the rear glass; BPillar splits the doors; CPillar is where the
    /// rear door's glass ends, RearDoorEnd where the door itself ends - on most
    /// cars it wraps round the rear wheel arch. Deck is the boot lid (sedan) or bed rail (pickup).
    /// CabinRatio is the roof's width against the body's; Round how square the
    /// car is seen from above (higher is boxier).
    /// </summary>
    public sealed record CarBodyStyle(
        string Key, string Name, string LookingLike, CarRear Rear,
        double Length, double Width, double Height, double Wheelbase, double FrontOverhang, double Tyre,
        double Belt, double HoodFront, double Cowl,
        double RoofFront, double RoofRear, double RearGlassX, double RearGlassY,
        double BPillar, double CPillar, double RearDoorEnd, double Deck,
        double CabinRatio = 0.8, double Round = 5)
    {
        public double WheelFront => FrontOverhang;
        public double WheelBack => FrontOverhang + Wheelbase;
        public double ArchRadius => Tyre / 2 * 1.12;
        /// <summary>The bottom edge of the body's side, between the wheels.</summary>
        public double Sill => Tyre / 2 * 0.8;
        public double BumperTop => HoodFront * 0.66;
        public double RearBumperTop => (Rear == CarRear.Notch ? Deck : Belt) * 0.56;

        // Toyota Vios: 4425 x 1730 x 1475, wheelbase 2550, 185/60R15.
        public static readonly CarBodyStyle Sedan = new("sedan", "Sedan", "Vios, City, Mirage G4", CarRear.Notch,
            Length: 4425, Width: 1730, Height: 1475, Wheelbase: 2550, FrontOverhang: 905, Tyre: 603,
            Belt: 960, HoodFront: 730, Cowl: 1700,
            RoofFront: 2330, RoofRear: 3220, RearGlassX: 3780, RearGlassY: 1000,
            BPillar: 2830, CPillar: 3330, RearDoorEnd: 3560, Deck: 1015, CabinRatio: 0.78, Round: 5);

        // Suzuki Swift / Honda Brio class: 3845 x 1735 x 1495, wheelbase 2450.
        public static readonly CarBodyStyle Hatchback = new("hatchback", "Hatchback", "Swift, Brio, Yaris", CarRear.Hatch,
            Length: 3845, Width: 1735, Height: 1495, Wheelbase: 2450, FrontOverhang: 735, Tyre: 620,
            Belt: 985, HoodFront: 770, Cowl: 1430,
            RoofFront: 2040, RoofRear: 3180, RearGlassX: 3700, RearGlassY: 1010,
            BPillar: 2470, CPillar: 2900, RearDoorEnd: 3150, Deck: 985, CabinRatio: 0.8, Round: 5);

        // Toyota Wigo: 3660 x 1600 x 1520, wheelbase 2455, 175/65R14.
        public static readonly CarBodyStyle Small = new("small", "Small car", "Wigo, Mirage, Celerio", CarRear.Hatch,
            Length: 3660, Width: 1600, Height: 1520, Wheelbase: 2455, FrontOverhang: 640, Tyre: 583,
            Belt: 965, HoodFront: 790, Cowl: 1330,
            RoofFront: 1880, RoofRear: 3050, RearGlassX: 3570, RearGlassY: 1000,
            BPillar: 2290, CPillar: 2780, RearDoorEnd: 3020, Deck: 965, CabinRatio: 0.82, Round: 5);

        // Toyota Raize: 4030 x 1710 x 1635, wheelbase 2525, 205/60R17.
        public static readonly CarBodyStyle Crossover = new("crossover", "Crossover", "Raize, Territory, Coolray", CarRear.Hatch,
            Length: 4030, Width: 1710, Height: 1635, Wheelbase: 2525, FrontOverhang: 790, Tyre: 678,
            Belt: 1080, HoodFront: 880, Cowl: 1580,
            RoofFront: 2200, RoofRear: 3420, RearGlassX: 3910, RearGlassY: 1130,
            BPillar: 2540, CPillar: 3080, RearDoorEnd: 3290, Deck: 1080, CabinRatio: 0.8, Round: 5.5);

        // Toyota Fortuner: 4795 x 1855 x 1835, wheelbase 2745, 265/60R18.
        public static readonly CarBodyStyle Suv = new("suv", "SUV", "Fortuner, Montero Sport, Everest", CarRear.Box,
            Length: 4795, Width: 1855, Height: 1835, Wheelbase: 2745, FrontOverhang: 900, Tyre: 775,
            Belt: 1240, HoodFront: 1050, Cowl: 1830,
            RoofFront: 2460, RoofRear: 4330, RearGlassX: 4690, RearGlassY: 1270,
            BPillar: 2880, CPillar: 3520, RearDoorEnd: 3640, Deck: 1240, CabinRatio: 0.84, Round: 7);

        // Toyota Land Cruiser 300: 4985 x 1980 x 1945, wheelbase 2850, 265/55R20.
        public static readonly CarBodyStyle BigSuv = new("bigsuv", "Big SUV", "Land Cruiser, Expedition, Patrol", CarRear.Box,
            Length: 4985, Width: 1980, Height: 1945, Wheelbase: 2850, FrontOverhang: 920, Tyre: 800,
            Belt: 1290, HoodFront: 1120, Cowl: 1910,
            RoofFront: 2560, RoofRear: 4540, RearGlassX: 4880, RearGlassY: 1330,
            BPillar: 3000, CPillar: 3700, RearDoorEnd: 3800, Deck: 1290, CabinRatio: 0.85, Round: 8);

        // Toyota Innova: 4735 x 1830 x 1795, wheelbase 2750, 205/65R16.
        public static readonly CarBodyStyle Mpv = new("mpv", "MPV", "Innova, Xpander, Avanza", CarRear.Box,
            Length: 4735, Width: 1830, Height: 1795, Wheelbase: 2750, FrontOverhang: 870, Tyre: 672,
            Belt: 1120, HoodFront: 930, Cowl: 1500,
            RoofFront: 2060, RoofRear: 4280, RearGlassX: 4640, RearGlassY: 1150,
            BPillar: 2470, CPillar: 3420, RearDoorEnd: 3580, Deck: 1120, CabinRatio: 0.84, Round: 6.5);

        // Toyota Hiace GL Grandia: 5300 x 1950 x 1990, wheelbase 3210, 215/70R16.
        public static readonly CarBodyStyle Van = new("van", "Van", "Hiace, Urvan, Staria", CarRear.Box,
            Length: 5300, Width: 1950, Height: 1990, Wheelbase: 3210, FrontOverhang: 990, Tyre: 717,
            Belt: 1180, HoodFront: 1090, Cowl: 1300,
            RoofFront: 1780, RoofRear: 5080, RearGlassX: 5240, RearGlassY: 1210,
            BPillar: 2300, CPillar: 3450, RearDoorEnd: 3500, Deck: 1180, CabinRatio: 0.9, Round: 9);

        // Toyota Hilux double cab: 5325 x 1855 x 1815, wheelbase 3085, 265/65R17.
        public static readonly CarBodyStyle Pickup = new("pickup", "Pickup", "Hilux, Ranger, Navara", CarRear.Bed,
            Length: 5325, Width: 1855, Height: 1815, Wheelbase: 3085, FrontOverhang: 930, Tyre: 776,
            Belt: 1240, HoodFront: 1090, Cowl: 1960,
            RoofFront: 2570, RoofRear: 3490, RearGlassX: 3580, RearGlassY: 1270,
            BPillar: 2930, CPillar: 3420, RearDoorEnd: 3520, Deck: 1240, CabinRatio: 0.84, Round: 7);

        public static readonly IReadOnlyList<CarBodyStyle> All =
            new[] { Sedan, Hatchback, Small, Crossover, Suv, BigSuv, Mpv, Van, Pickup };

        public static CarBodyStyle ByKey(string? key) =>
            All.FirstOrDefault(s => string.Equals(s.Key, key, StringComparison.OrdinalIgnoreCase)) ?? Sedan;

        /// <summary>
        /// The style for a vehicle classification, read from its name, so a
        /// class added on the Vehicle Classifications screen is drawn sensibly
        /// without a code change. Anything not recognised is drawn as a sedan.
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
