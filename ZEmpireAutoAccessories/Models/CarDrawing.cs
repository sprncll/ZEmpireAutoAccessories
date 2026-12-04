using System.Collections.Concurrent;

namespace ZEmpireAutoAccessories.Models
{
    /// <summary>
    /// The outlines of one body style: the side view (drawn twice, right side
    /// and left), the top view between them, and what the 3D car is built
    /// from. Worked out once per style from its real dimensions
    /// (<see cref="CarBodyStyle"/>), scaled to fill the drawing.
    ///
    /// Every style has the same panels under the same keys - a pickup's
    /// "Trunk" is its bed, a van's "Rear Door" its sliding door - so a
    /// checklist reads the same whatever it was drawn on. A panel a body does
    /// not have (a pickup has no quarter windows) gets no shape, and the
    /// walkaround lists it beside the drawing instead.
    ///
    /// Drawing coordinates: 1000 wide, front of the car to the left. The right
    /// side is at the top, the top view in the middle, the left side below.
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

        /// <summary>Drawing units per millimetre.</summary>
        public double Scale { get; }

        // --- layout --------------------------------------------------------
        public double Ground { get; }
        public double SideBand { get; }
        public double TopCenter { get; }
        public double LeftOffset { get; }
        public double Height { get; }
        public double FrontX { get; }
        public double RearX { get; }

        // --- outlines, in drawing coordinates (right side for the side view) --
        public double[] SideBody { get; }
        public double[] SideCabin { get; }
        public IReadOnlyList<SidePanel> SideTemplate { get; }
        public IReadOnlyList<(string Key, double[] Points)> SideShared { get; }
        public double[] TopBody { get; }
        public IReadOnlyList<ChecklistDiagram.Shape> TopShapes { get; }
        public (double X, double Y, double R)[] Wheels { get; }
        public double SidingLabelY { get; }

        public sealed record SidePanel(string Key, double[] Points, string? Label, double LX, double LY, string? Fallback);

        /// <summary>A side-view point: x back from the front bumper, y up from the ground, in mm.</summary>
        public double X(double mm) => FrontX + mm * Scale;
        public double Y(double mm) => Ground - mm * Scale;
        /// <summary>Half the body's width, in drawing units, x mm back from the front.</summary>
        public double HalfWidthAt(double mm)
        {
            var s = Style;
            var u = Math.Clamp(Math.Abs((mm - s.Length / 2) / (s.Length / 2)), 0, 1);
            return s.Width / 2 * Scale * Math.Pow(1 - Math.Pow(u, s.Round), 1 / s.Round);
        }

        private CarDrawing(CarBodyStyle s)
        {
            Style = s;
            var k = Scale = Math.Min(860 / s.Length, 250 / s.Height);
            FrontX = (1000 - s.Length * k) / 2;
            RearX = FrontX + s.Length * k;
            Ground = 50 + s.Height * k;
            SideBand = Ground + 34;
            var halfW = s.Width / 2 * k;
            TopCenter = SideBand + 46 + halfW + 26;
            LeftOffset = TopCenter + halfW + 52;
            Height = LeftOffset + SideBand;

            double[] P(params double[] mm)
            {
                var r = new double[mm.Length];
                for (var i = 0; i < mm.Length; i += 2) { r[i] = Math.Round(X(mm[i]), 1); r[i + 1] = Math.Round(Y(mm[i + 1]), 1); }
                return r;
            }

            var L = s.Length; var belt = s.Belt; var H = s.Height; var hood = s.HoodFront; var cowl = s.Cowl;
            var sill = s.Sill; var a = s.ArchRadius; var wf = s.WheelFront; var wr = s.WheelBack; var wy = s.Tyre / 2;
            var bump = s.BumperTop; var rbump = s.RearBumperTop; var deck = s.Deck;
            var bx = s.BPillar; var cx = s.CPillar; var de = s.RearDoorEnd;
            var A = a + 22;   // the shut line round a wheel arch, just outside it

            // How high the arch's shut line is at x, where it runs over the rear wheel.
            double ArchY(double x) => wy + Math.Sqrt(Math.Max(0, A * A - (x - wr) * (x - wr)));
            // The shut line round the rear arch between two x's, walking from x0 to x1.
            double[] ArchBetween(double x0, double x1)
            {
                double Angle(double x) => Math.Acos(Math.Clamp((x - wr) / A, -1, 1));
                var t0 = Angle(x0); var t1 = Angle(x1);
                var steps = Math.Max(2, (int)Math.Ceiling(Math.Abs(t1 - t0) / (8 * Math.PI / 180)));
                return Enumerable.Range(0, steps + 1).SelectMany(i =>
                {
                    var t = t0 + (t1 - t0) * i / steps;
                    return new[] { wr + A * Math.Cos(t), wy + A * Math.Sin(t) };
                }).ToArray();
            }
            var doorOnArch = de > wr - A;
            var mid = (belt + sill) / 2;

            Wheels = new[] { (X(wf), Y(wy), s.Tyre / 2 * k), (X(wr), Y(wy), s.Tyre / 2 * k) };
            SidingLabelY = Y(sill) + 17;

            // Points round a wheel arch, from its back edge over the top to its front.
            double[] Arch(double c) => Enumerable.Range(0, 19).SelectMany(i =>
            {
                var t = i * 10 * Math.PI / 180;
                return new[] { c + a * Math.Cos(t), wy + a * Math.Sin(t) };
            }).ToArray();
            double[] Join(params double[][] parts) => parts.SelectMany(x => x).ToArray();

            // --- the body and the glass house -----------------------------
            var nose = new double[] { 20, sill, 0, sill + 60, 0, bump, 40, hood - 70, 160, hood, cowl, belt - 30 };
            var tail = s.Rear switch
            {
                CarRear.Notch => new double[] { s.RearGlassX - 80, deck, L - 260, deck, L - 50, deck - 40, L, deck - 170, L, sill + 60, L - 25, sill },
                CarRear.Bed => new double[] { L - 40, deck, L, deck - 60, L, sill + 60, L - 25, sill },
                _ => new double[] { L - 70, belt - 10, L, belt - 130, L, sill + 60, L - 25, sill },
            };
            SideBody = P(Join(nose, tail));
            SideCabin = P(cowl + 20, belt - 20, s.RoofFront, H, s.RoofRear, H, s.RearGlassX, s.RearGlassY);

            // x along the windshield, and along the rear glass, at height y.
            double Ws(double y) => Lerp(cowl + 20, belt - 20, s.RoofFront, H, y);
            double Rg(double y) => Lerp(s.RoofRear, H, s.RearGlassX, s.RearGlassY, y);
            var winTop = H - 70; var winBot = belt + 40;
            var tailLo = s.Rear switch { CarRear.Notch => deck - 200, CarRear.Bed => deck - 420, _ => belt - 260 };
            var tailHi = s.Rear switch { CarRear.Notch => deck - 30, CarRear.Bed => deck - 60, _ => belt + 120 };

            // --- one side's panels ------------------------------------------
            var panels = new List<SidePanel>();
            void Add(string key, double[] mm, string? label, double lx, double ly, string? fallback) =>
                panels.Add(new SidePanel(key, P(mm), label, Math.Round(X(lx), 1), Math.Round(Y(ly) + 5, 1), fallback));

            Add("Front Window {0}", new[] { Ws(winTop) + 110, winTop, bx - 35, winTop, bx - 35, winBot, Ws(winBot) + 120, winBot },
                "Front window", (Ws(winBot) + bx) / 2, (winTop + winBot) / 2, "2FWS");
            if (s.Rear == CarRear.Notch)
            {
                Add("Rear Window {0}", new[] { bx + 35, winTop, Rg(winTop) - 190, winTop, cx, winBot + 110, cx, winBot, bx + 35, winBot },
                    "Rear window", (bx + cx) / 2, (winTop + winBot) / 2, "2RWS");
                var qEnd = Math.Min(cx + 330, Rg(winBot) - 130);
                Add("Qtr Window {0}", new[] { cx + 60, winBot + Math.Min(170, (winTop - winBot) * 0.5), qEnd, winBot, cx + 60, winBot }, null, 0, 0, "Qtr Window");
            }
            else
            {
                Add("Rear Window {0}", new[] { bx + 35, winTop, cx, winTop, cx, winBot, bx + 35, winBot },
                    cx - bx > 420 ? "Rear window" : null, (bx + cx) / 2, (winTop + winBot) / 2, "2RWS");
                if (s.Rear != CarRear.Bed)
                {
                    var qTop = Rg(winTop) - 130; var qBot = Rg(winBot) - 110;
                    Add("Qtr Window {0}", new[] { cx + 60, winTop, qTop, winTop, qBot, winBot, cx + 60, winBot },
                        qBot - cx > 550 ? "Qtr window" : null, (cx + qBot) / 2, (winTop + winBot) / 2, "Qtr Window");
                }
            }

            Add("Front Door {0}", new[] { cowl + 170, belt, bx - 8, belt, bx - 8, sill + 70, cowl + 220, sill + 70, cowl + 150, mid },
                "Front door", (cowl + bx) / 2 + 60, mid, "Front Doors");
            // The rear door runs to its own end, round the top of the wheel arch
            // when it reaches that far, as it does on most cars.
            Add("Rear Door {0}", doorOnArch
                    ? Join(new[] { bx + 8, belt, de, belt }, ArchBetween(de, wr - A), new[] { wr - A, sill + 70, bx + 8, sill + 70 })
                    : new[] { bx + 8, belt, de, belt, de, sill + 70, bx + 8, sill + 70 },
                "Rear door", (bx + Math.Min(de, wr - A)) / 2 + 20, mid, "Rear Doors");
            // Too thin to write on: its label goes just under it.
            var sidingEnd = Math.Min(de, wr - A - 10);
            Add("Siding {0}", new[] { wf + a + 30, sill, sidingEnd, sill, sidingEnd, sill + 62, wf + a + 30, sill + 62 },
                "Siding", (wf + a + sidingEnd) / 2, sill - 12 / k, "Sidings");
            Add("Front Fender {0}", Join(
                    new[] { 185, hood - 25, cowl, belt - 32, cowl + 160, belt - 2, cowl + 140, mid, cowl + 210, sill + 70, wf + a + 22, sill + 64 },
                    Arch(wf),
                    new[] { wf - a - 22, sill + 64, 150, sill + 64, 150, bump + 20, 175, bump + 70 }),
                "Fender", wf + 40, Math.Max(wy + a + 120, (hood + bump) / 2 + 40), null);

            var qx = de + 14;
            var qRear = s.Rear == CarRear.Notch
                ? new[] { qx, belt, L - 270, deck - 20, L - 110, deck - 45, L - 90, tailLo, L - 90, rbump, L - 150, rbump, L - 150, sill + 64 }
                : new[] { qx, belt, L - 95, belt, L - 95, tailLo, L - 95, rbump, L - 150, rbump, L - 150, sill + 64 };
            Add("Quarter Panel {0}", Join(qRear,
                    new[] { wr + A, sill + 64 },
                    qx > wr - A ? ArchBetween(wr + A, qx) : Join(ArchBetween(wr + A, wr - A), new[] { wr - A, sill + 70, qx, sill + 70 })),
                s.Rear == CarRear.Bed ? "Bed side" : "Qtr panel",
                s.Rear == CarRear.Bed ? (cx + L) / 2 + 150 : wr + (s.Rear == CarRear.Notch ? 120 : 60),
                Math.Max(wy + a + 120, (belt + rbump) / 2 + 60), null);
            Add("Mirror {0}", new[] { cowl + 110, belt + 30, cowl + 260, belt + 60, cowl + 280, belt + 170, cowl + 130, belt + 155 }, null, 0, 0, null);
            Add("Headlight {0}", new[] { 0, bump + 40, 20, hood - 90, 175, hood - 25, 190, bump + 70 }, null, 0, 0, null);
            Add("Tail Light {0}", s.Rear == CarRear.Notch
                    ? new[] { L - 240, deck - 25, L - 55, deck - 42, L - 4, deck - 165, L - 85, tailLo }
                    : new[] { L - 90, tailHi, L - 4, tailHi - 20, L - 4, tailLo, L - 90, tailLo },
                null, 0, 0, null);
            SideTemplate = panels;

            SideShared = new List<(string, double[])>
            {
                ("Front WS", P(cowl + 50, belt - 15, cowl + 130, belt - 15, s.RoofFront + 70, H - 25, s.RoofFront, H - 25)),
                ("Rear WS", P(s.RoofRear, H - 25, s.RoofRear + 80, H - 25, s.RearGlassX, s.RearGlassY + 15, s.RearGlassX - 90, s.RearGlassY + 15)),
                ("Front Bumper", P(0, sill + 60, 145, sill + 60, 145, bump, 0, bump)),
                ("Rear Bumper", P(L - 145, sill + 60, L, sill + 60, L, rbump, L - 145, rbump)),
            };

            // --- top view -------------------------------------------------------
            // Front to the left; the car's right side is the top edge.
            var outline = new List<double>();
            const int n = 48;
            for (var i = 0; i <= n; i++) { var x = L * i / n; outline.Add(X(x)); outline.Add(TopCenter - HalfWidthAt(x)); }
            for (var i = n; i >= 0; i--) { var x = L * i / n; outline.Add(X(x)); outline.Add(TopCenter + HalfWidthAt(x)); }
            TopBody = outline.Select(v => Math.Round(v, 1)).ToArray();

            var hw = s.Width / 2 * k;
            var cw = hw * s.CabinRatio;
            // A band across the car from x0 to x1 (mm), inset from the body's edge, or capped at a half-width.
            double[] Band(double x0, double x1, double inset, double? cap = null)
            {
                var pts = new List<double>();
                const int steps = 8;
                for (var i = 0; i <= steps; i++)
                {
                    var x = x0 + (x1 - x0) * i / steps;
                    var w = Math.Max(1, Math.Min(HalfWidthAt(x) - inset, cap ?? double.MaxValue));
                    pts.Add(X(x)); pts.Add(TopCenter - w);
                }
                for (var i = steps; i >= 0; i--)
                {
                    var x = x0 + (x1 - x0) * i / steps;
                    var w = Math.Max(1, Math.Min(HalfWidthAt(x) - inset, cap ?? double.MaxValue));
                    pts.Add(X(x)); pts.Add(TopCenter + w);
                }
                return pts.Select(v => Math.Round(v, 1)).ToArray();
            }
            double[] Rect(double x0, double x1, double z0, double z1) =>
                new[] { X(x0), TopCenter + z0, X(x1), TopCenter + z0, X(x1), TopCenter + z1, X(x0), TopCenter + z1 }
                    .Select(v => Math.Round(v, 1)).ToArray();

            var rf = s.RoofFront; var rr = s.RoofRear; var rgx = s.RearGlassX;
            var rwEnd = s.Rear == CarRear.Box ? Math.Min(rgx, L - 220) : rgx;
            var trunkFrom = rwEnd + 25;
            var trunkTo = L - 150;
            var sunLen = Math.Min(820, (rr - rf) * 0.42);
            double Mid(double x0, double x1) => Math.Round(X((x0 + x1) / 2), 1);

            TopShapes = new List<ChecklistDiagram.Shape>
            {
                new("Front Bumper", "top", Band(0, 140, 0)),
                new("Hood", "top", Band(160, cowl - 20, hw * 0.06), "Hood", Mid(160, cowl), TopCenter + 5),
                new("Front WS", "top", Band(cowl, rf - 30, 0, cw), (rf - cowl) * k > 70 ? "Windshield" : null, Mid(cowl, rf), TopCenter + 5),
                new("Roof", "top", Band(rf, rr, 0, cw * 0.9),
                    (rr - rf - sunLen - 260) * k > 70 ? "Roof" : null, Mid(rf + 260 + sunLen, rr), TopCenter + 5),
                new("Sunroof", "top", Rect(rf + 260, rf + 260 + sunLen, -cw * 0.5, cw * 0.5), "Sunroof", Mid(rf + 260, rf + 260 + sunLen), TopCenter + 5),
                new("Rear WS", "top", Band(rr + 10, rwEnd, 0, cw), (rwEnd - rr) * k > 75 ? "Rear WS" : null, Mid(rr, rwEnd), TopCenter + 5),
                new("Trunk", "top", Band(trunkFrom, trunkTo, hw * 0.06),
                    (trunkTo - trunkFrom) * k < 55 ? null : s.Rear == CarRear.Bed ? "Bed" : "Trunk", Mid(trunkFrom, trunkTo), TopCenter + 5),
                new("Rear Bumper", "top", Band(L - 140, L, 0)),
                new("Headlight Right", "top", Rect(20, 190, -HalfWidthAt(100) + 4, -HalfWidthAt(100) * 0.5), Side: "Right"),
                new("Headlight Left", "top", Rect(20, 190, HalfWidthAt(100) * 0.5, HalfWidthAt(100) - 4), Side: "Left"),
                new("Tail Light Right", "top", Rect(L - 120, L - 20, -HalfWidthAt(L - 70) + 4, -HalfWidthAt(L - 70) * 0.62), Side: "Right"),
                new("Tail Light Left", "top", Rect(L - 120, L - 20, HalfWidthAt(L - 70) * 0.62, HalfWidthAt(L - 70) - 4), Side: "Left"),
                new("Mirror Right", "top", Rect(cowl + 110, cowl + 280, -HalfWidthAt(cowl) - 30, -HalfWidthAt(cowl)), Side: "Right"),
                new("Mirror Left", "top", Rect(cowl + 110, cowl + 280, HalfWidthAt(cowl), HalfWidthAt(cowl) + 30), Side: "Left"),
                new("Front Window Right", "top", Rect(rf, bx - 35, -cw, -cw * 0.9), Fallback: "2FWS", Side: "Right"),
                new("Rear Window Right", "top", Rect(bx + 35, Math.Min(cx, rr), -cw, -cw * 0.9), Fallback: "2RWS", Side: "Right"),
                new("Front Window Left", "top", Rect(rf, bx - 35, cw * 0.9, cw), Fallback: "2FWS", Side: "Left"),
                new("Rear Window Left", "top", Rect(bx + 35, Math.Min(cx, rr), cw * 0.9, cw), Fallback: "2RWS", Side: "Left"),
            };
        }

        /// <summary>x at height y on the line through (x0,y0) and (x1,y1).</summary>
        private static double Lerp(double x0, double y0, double x1, double y1, double y) =>
            Math.Abs(y1 - y0) < 0.001 ? x0 : x0 + (x1 - x0) * (y - y0) / (y1 - y0);
    }
}
