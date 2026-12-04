using System.Collections.Concurrent;

namespace ZEmpireAutoAccessories.Models
{
    /// <summary>
    /// The outlines of one body style: the side view (drawn twice, right side
    /// and left), the top view, and what the 3D car is extruded from. Worked
    /// out once per style from its <see cref="CarBodyStyle"/> measurements.
    ///
    /// Every style has the same panels under the same keys - a pickup's
    /// "Trunk" is its bed, a van's "Rear Door" its sliding door - so a
    /// checklist reads the same whatever it was drawn on. The one exception is
    /// a panel a body does not have (a pickup has no quarter windows): it gets
    /// no shape, and the walkaround lists it beside the drawing instead.
    /// </summary>
    public sealed class CarDrawing
    {
        private static readonly ConcurrentDictionary<string, CarDrawing> Cache = new();

        public static CarDrawing For(CarBodyStyle? style)
        {
            style ??= CarBodyStyle.Sedan;
            return Cache.GetOrAdd(style.Key, _ => new CarDrawing(style));
        }

        public CarBodyStyle Style { get; }

        /// <summary>The body in side view, wheel arches not cut (the drawing paints the tyres over them).</summary>
        public double[] SideBody { get; }

        /// <summary>The glass house in side view: windshield foot, roof front, roof rear, rear glass foot.</summary>
        public double[] SideCabin { get; }

        /// <summary>One side's panels, keyed with {0} for Left or Right.</summary>
        public IReadOnlyList<SidePanel> SideTemplate { get; }

        /// <summary>Panels seen from both sides: there is one of each.</summary>
        public IReadOnlyList<(string Key, double[] Points)> SideShared { get; }

        public double[] TopBody { get; }
        public IReadOnlyList<ChecklistDiagram.Shape> TopShapes { get; }

        // The few figures the 3D car needs beyond the outlines.
        public double[] Hood { get; }
        public (double[] A, double[] B, double[] Out) Trunk { get; }
        public double[] HeadlightY { get; }
        public double[] TailLightY { get; }
        public double[] Mirror { get; }

        public sealed record SidePanel(string Key, double[] Points, string? Label, double LX, double LY, string? Fallback);

        private CarDrawing(CarBodyStyle s)
        {
            Style = s;
            var F = s.Front; var R = s.Back;
            var belt = s.Belt; var H = s.HoodFront; var cowl = s.Cowl;
            var cowlY = belt - 6;
            var winTop = s.Roof + 8;
            var winBot = belt - 12;
            var boxy = s.Rear != CarRear.Notch;

            // x on the windshield line, and on the rear glass line, at a height y.
            double Ws(double y) => Lerp(cowl + 4, cowlY + 2, s.RoofFront, s.Roof, y);
            double Rg(double y) => Lerp(s.RoofRear, s.Roof, s.RearGlassX, s.RearGlassY, y);

            // --- side view outlines ---------------------------------------
            var nose = new double[] { F, 245, F, H + 32, F + 14, H + 10, F + 50, H, cowl, cowlY };
            SideBody = s.Rear switch
            {
                CarRear.Notch => Join(nose, new double[]
                {
                    s.RearGlassX - 112, s.Deck, R - 55, s.Deck + 12, R - 17, s.Deck + 24, R, s.Deck + 57, R, 245
                }),
                _ => Join(nose, new double[]
                {
                    R - 14, belt - 2, R - 2, belt + 18, R, belt + 50, R, 245
                }),
            };
            SideCabin = new[] { cowl + 4, cowlY + 2, s.RoofFront, s.Roof, s.RoofRear, s.Roof, s.RearGlassX, s.RearGlassY };

            Hood = new[] { F + 50, H, cowl, cowlY };
            TrunkOf(out var trunk);
            Trunk = trunk;
            HeadlightY = new[] { H + 33, H + 46 };
            TailLightY = s.Rear == CarRear.Notch ? new[] { s.Deck + 60.0, s.Deck + 75 } : new[] { belt + 24, belt + 62 };
            Mirror = new[] { cowl + 38, belt - 14 };

            // --- one side's panels ------------------------------------------
            var bx = s.BPillar; var cx = s.CPillar;
            var panels = new List<SidePanel>();

            var fwFrontTop = Ws(winTop) + 22;
            var fwFrontBot = Ws(winBot) + 26;
            panels.Add(new("Front Window {0}",
                new[] { fwFrontTop, winTop, bx - 7, winTop, bx - 7, winBot, fwFrontBot, winBot },
                "Front window", (fwFrontBot + bx) / 2, winBot - 18, "2FWS"));

            if (s.Rear == CarRear.Notch)
            {
                // The sedan's rear door glass follows the C-pillar down.
                panels.Add(new("Rear Window {0}",
                    new[] { bx + 7, winTop, Rg(winTop) - 36, winTop, cx, winBot - 22, cx, winBot, bx + 7, winBot },
                    "Rear window", (bx + cx) / 2 + 2, winBot - 18, "2RWS"));
                panels.Add(new("Qtr Window {0}",
                    new[] { cx + 12, winBot - 30, cx + 56, winBot, cx + 12, winBot }, null, 0, 0, "Qtr Window"));
            }
            else
            {
                panels.Add(new("Rear Window {0}",
                    new[] { bx + 7, winTop, cx, winTop, cx, winBot, bx + 7, winBot },
                    cx - bx > 95 ? "Rear window" : null, (bx + cx) / 2, winBot - 18, "2RWS"));
                if (s.Rear != CarRear.Bed)
                {
                    // Behind the rear door: the long side glass of an SUV or a
                    // van, the small one of a hatchback.
                    var qTop = Rg(winTop) - 26; var qBot = Rg(winBot) - 22;
                    panels.Add(new("Qtr Window {0}",
                        new[] { cx + 12, winTop, qTop, winTop, qBot, winBot, cx + 12, winBot },
                        qBot - cx > 120 ? "Qtr window" : null, (cx + 12 + qBot) / 2, winBot - 18, "Qtr Window"));
                }
            }

            panels.Add(new("Front Door {0}",
                new[] { cowl + 36, belt, bx - 1, belt, bx - 1, 232, cowl + 42, 232, cowl + 32, 190 },
                "Front door", (cowl + 36 + bx) / 2, 194, "Front Doors"));
            panels.Add(new("Rear Door {0}",
                new[] { bx + 4, belt, cx + 22, belt, cx + 30, 180, cx + 22, 232, bx + 4, 232 },
                "Rear door", (bx + cx) / 2 + 13, 194, "Rear Doors"));
            panels.Add(new("Siding {0}",
                new[] { s.WheelFront + 48, 236, cx + 22, 236, cx + 22, 246, s.WheelFront + 48, 246 },
                "Siding", (s.WheelFront + 48 + cx + 22) / 2, 264, "Sidings"));
            panels.Add(new("Front Fender {0}",
                Join(new[] { F + 30, H + 10, F + 50, H + 4, cowl, belt, cowl + 28, belt, cowl + 28, 190, cowl + 36, 232, s.WheelFront + 48, 236 },
                     Arch(s.WheelFront),
                     new[] { s.WheelFront - 48, 236, F + 30, 236, F + 30, H + 46 }),
                "Fender", s.WheelFront + 12, Math.Max(186, belt + 40), null));
            panels.Add(new("Quarter Panel {0}",
                s.Rear == CarRear.Notch
                    ? Join(new[] { cx + 28, belt, R - 55, s.Deck + 14, R - 23, s.Deck + 28, R - 19, 200, R - 19, 236, s.WheelBack + 48, 236 },
                           Arch(s.WheelBack), new[] { cx + 22, 236, cx + 28, 232, cx + 36, 180 })
                    : Join(new[] { cx + 28, belt, R - 16, belt + 2, R - 21, belt + 20, R - 21, 236, s.WheelBack + 48, 236 },
                           Arch(s.WheelBack), new[] { cx + 22, 236, cx + 28, 232, cx + 36, 180 }),
                s.Rear == CarRear.Bed ? "Bed side" : "Qtr panel",
                s.Rear == CarRear.Notch ? s.WheelBack + 96 : (cx + 28 + R - 21) / 2, s.Rear == CarRear.Notch ? 206 : belt + 30, null));
            panels.Add(new("Mirror {0}",
                new[] { cowl + 24, belt - 22, cowl + 48, belt - 26, cowl + 54, belt - 10, cowl + 28, belt - 6 }, null, 0, 0, null));
            panels.Add(new("Headlight {0}",
                new[] { F + 2, H + 34, F + 28, H + 16, F + 30, H + 42, F + 2, H + 44 }, null, 0, 0, null));
            panels.Add(new("Tail Light {0}", s.Rear == CarRear.Notch
                    ? new[] { R - 21, s.Deck + 28, R - 5, s.Deck + 52, R - 3, s.Deck + 66, R - 19, s.Deck + 62 }
                    : new[] { R - 19, belt + 22, R - 4, belt + 22, R - 3, belt + 62, R - 19, belt + 62 },
                null, 0, 0, null));
            SideTemplate = panels;

            SideShared = new List<(string, double[])>
            {
                ("Front WS", new[] { cowl + 8, cowlY, cowl + 22, cowlY, s.RoofFront + 12, s.Roof + 4, s.RoofFront, s.Roof + 4 }),
                ("Rear WS", new[] { s.RoofRear + 2, s.Roof + 4, s.RoofRear + 16, s.Roof + 4, s.RearGlassX, s.RearGlassY - 2, s.RearGlassX - 16, s.RearGlassY - 2 }),
                ("Front Bumper", new[] { F, H + 48, F + 28, H + 48, F + 28, 245, F, 245 }),
                ("Rear Bumper", new[] { R - 17, 206, R, 206, R, 245, R - 17, 245 }),
            };

            // --- top view -----------------------------------------------------
            // Front to the left; the car's right side is the top edge.
            TopBody = new[]
            {
                F + 40, 334, R - 55, 340, R - 15, 350, R + 3, 400, R + 3, 460, R - 15, 510, R - 55, 520,
                F + 40, 526, F + 4, 516, F - 10, 470, F - 10, 390, F + 4, 344
            };

            var rf = s.RoofFront; var rr = s.RoofRear; var rgx = s.RearGlassX;
            // Where the rear glass ends and the boot, tailgate or bed begins, seen from above.
            var (rwEnd, trunkFrom, trunkTo, bumperFrom) = s.Rear switch
            {
                CarRear.Notch => (rgx - 12, rgx - 8, R - 59, R - 55),
                CarRear.Bed => (rgx + 2, rgx + 8, R - 24, R - 20),
                _ => (Math.Min(rgx - 12, R - 48), Math.Min(rgx - 8, R - 44), R - 24, R - 20),
            };

            var top = new List<ChecklistDiagram.Shape>
            {
                new("Front Bumper", "top", new[] { F + 4, 346, F + 28, 344, F + 28, 516, F + 4, 514, F - 10, 470, F - 10, 390 }),
                new("Hood", "top", new[] { F + 32, 346, cowl - 4, 352, cowl - 4, 508, F + 32, 514 }, "Hood", (F + 32 + cowl - 4) / 2, 434),
                new("Front WS", "top", new[] { cowl, 352, rf - 12, 368, rf - 12, 492, cowl, 508 }, rf - cowl > 70 ? "Windshield" : null, (cowl + rf - 12) / 2, 434),
                new("Roof", "top", new[] { rf - 8, 372, rr + 4, 368, rr + 4, 492, rf - 8, 488 },
                    rr - (rf + 172) > 70 ? "Roof" : null, (rf + 172 + rr) / 2 + 4, 434),
                new("Sunroof", "top", new[] { rf + 54, 398, rf + 172, 398, rf + 172, 462, rf + 54, 462 }, "Sunroof", rf + 113, 434),
                new("Rear WS", "top", new[] { rr + 8, 368, rwEnd, 354, rwEnd, 506, rr + 8, 492 }, rwEnd - rr > 80 ? "Rear WS" : null, (rr + 8 + rwEnd) / 2, 434),
                new("Trunk", "top", new[] { trunkFrom, 354, trunkTo, 344, trunkTo, 516, trunkFrom, 506 },
                    trunkTo - trunkFrom < 50 ? null : s.Rear == CarRear.Bed ? "Bed" : "Trunk", (trunkFrom + trunkTo) / 2, 434),
                new("Rear Bumper", "top", new[] { bumperFrom, 342, R - 15, 352, R + 1, 400, R + 1, 460, R - 15, 508, bumperFrom, 518 }),
                new("Headlight Right", "top", new[] { F - 6, 374, F + 12, 352, F + 26, 356, F + 10, 382 }, Side: "Right"),
                new("Headlight Left", "top", new[] { F - 6, 486, F + 12, 508, F + 26, 504, F + 10, 478 }, Side: "Left"),
                new("Tail Light Right", "top", new[] { R - 3, 382, R - 15, 356, R - 29, 358, R - 21, 386 }, Side: "Right"),
                new("Tail Light Left", "top", new[] { R - 3, 478, R - 15, 504, R - 29, 502, R - 21, 474 }, Side: "Left"),
                new("Mirror Right", "top", new[] { cowl + 74, 338, cowl + 90, 322, cowl + 102, 324, cowl + 94, 342 }, Side: "Right"),
                new("Mirror Left", "top", new[] { cowl + 74, 522, cowl + 90, 538, cowl + 102, 536, cowl + 94, 518 }, Side: "Left"),
                new("Front Window Right", "top", new[] { rf - 8, 360, bx - 7, 356, bx - 7, 366, rf - 8, 370 }, Fallback: "2FWS", Side: "Right"),
                new("Rear Window Right", "top", new[] { bx + 7, 356, Math.Min(rr + 2, cx), 358, Math.Min(rr + 2, cx), 366, bx + 7, 366 }, Fallback: "2RWS", Side: "Right"),
                new("Front Window Left", "top", new[] { rf - 8, 490, bx - 7, 494, bx - 7, 504, rf - 8, 500 }, Fallback: "2FWS", Side: "Left"),
                new("Rear Window Left", "top", new[] { bx + 7, 494, Math.Min(rr + 2, cx), 494, Math.Min(rr + 2, cx), 502, bx + 7, 504 }, Fallback: "2RWS", Side: "Left"),
            };
            TopShapes = top;

            void TrunkOf(out (double[] A, double[] B, double[] Out) t)
            {
                t = s.Rear switch
                {
                    // The boot lid: the body's top face behind the rear glass.
                    CarRear.Notch => (new[] { s.RearGlassX - 112, s.Deck }, new[] { R - 55, s.Deck + 12 }, new[] { 0, 0.085 }),
                    // The bed, covered.
                    CarRear.Bed => (new[] { s.RearGlassX + 8, belt - 2 }, new[] { R - 14, belt - 2 }, new[] { 0, 0.085 }),
                    // The tailgate: the upright face at the back, under the glass.
                    _ => (new[] { R, belt + 30 }, new[] { R, 204 }, new[] { 0.095, 0 }),
                };
            }
        }

        /// <summary>x at height y on the line through (x0,y0) and (x1,y1).</summary>
        private static double Lerp(double x0, double y0, double x1, double y1, double y) =>
            Math.Abs(y1 - y0) < 0.001 ? x0 : x0 + (x1 - x0) * (y - y0) / (y1 - y0);

        /// <summary>Points round the top of a wheel arch, from its back edge to its front.</summary>
        private static double[] Arch(double cx) =>
            Enumerable.Range(1, 17).SelectMany(i =>
            {
                var a = i * 10 * Math.PI / 180;
                return new[] { Math.Round(cx + 47 * Math.Cos(a), 1), Math.Round(250 - 47 * Math.Sin(a), 1) };
            }).ToArray();

        private static double[] Join(params double[][] parts) => parts.SelectMany(x => x).ToArray();
    }
}
