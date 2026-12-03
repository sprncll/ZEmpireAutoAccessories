using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;

namespace ZEmpireAutoAccessories.Models
{
    /// <summary>
    /// The car drawn for the walkaround: both sides and the top, each panel
    /// - every door, window, light and piece of bodywork, left and right
    /// apart - a shape coloured by what was found on it. One drawing, used three
    /// ways - tapped on the checklist screen, printed on the customer's copy,
    /// and extruded into the 3D car (which takes its outlines from
    /// <see cref="ProfileJson"/>), so the three can never disagree about where
    /// a panel is.
    ///
    /// Shapes are keyed by the panel's walk name (see WalkaroundPanels.Canonical),
    /// so "Front Windshield" and "Front WS" colour the same glass. A panel the
    /// drawing has no shape for - the inside of the car, anything added to
    /// the catalogue later - is listed beside it instead (see Extras).
    ///
    /// Coordinates are in a 1000 x 880 box: the right side on top, the car
    /// seen from above in the middle, the left side below - the front of the
    /// car to the left in all three, so they line up.
    /// </summary>
    public static class ChecklistDiagram
    {
        /// <summary>
        /// A shape on the drawing. Points are x,y pairs in the 1000 x 880 box.
        /// Fallback is the both-sides panel the shape belongs to - "2FWS" for
        /// either front window - used when the catalogue has no panel for
        /// the side itself yet, or for a checklist recorded before it did.
        /// </summary>
        public sealed record Shape(string Key, string View, double[] Points, string? Label = null,
                                   double LabelX = 0, double LabelY = 0, string? Fallback = null, string? Side = null);

        // --- side view, drawn twice -------------------------------------------
        // Front of the car to the left in both, so they line up with the top
        // view between them: the RIGHT side above it, the LEFT side below.
        // Ground at y=292; wheels centred at x=220 and x=770, radius 42.

        private const double LeftSideOffset = 584;

        private static readonly double[] SideBody =
        {
            70,245, 70,190, 84,168, 120,158, 330,140, 700,138, 880,150, 918,162, 935,195, 935,245
        };

        /// <summary>The glass house in side view: windshield base, roof, rear windshield base.</summary>
        private static readonly double[] SideCabin = { 334,142, 432,72, 688,72, 812,142 };

        /// <summary>Points round the top of a wheel arch, from its back edge to its front.</summary>
        private static double[] Arch(double cx) =>
            Enumerable.Range(1, 17).SelectMany(i =>
            {
                var a = i * 10 * Math.PI / 180;
                return new[] { Math.Round(cx + 47 * Math.Cos(a), 1), Math.Round(250 - 47 * Math.Sin(a), 1) };
            }).ToArray();

        private static double[] Join(params double[][] parts) => parts.SelectMany(x => x).ToArray();

        /// <summary>One side's panels, in the side view's own coordinates. {0} is Left or Right.</summary>
        private static readonly (string Key, double[] Points, string? Label, double LX, double LY, string? Fallback)[] SideTemplate =
        {
            ("Front Window {0}", new double[] { 452,80, 560,80, 560,134, 372,134 }, "Front window", 486, 116, "2FWS"),
            ("Rear Window {0}", new double[] { 574,80, 666,80, 700,112, 700,134, 574,134 }, "Rear window", 636, 116, "2RWS"),
            ("Qtr Window {0}", new double[] { 712,104, 756,134, 712,134 }, null, 0, 0, "Qtr Window"),
            ("Front Door {0}", new double[] { 366,146, 566,146, 566,232, 372,232, 362,190 }, "Front door", 466, 194, "Front Doors"),
            ("Rear Door {0}", new double[] { 571,146, 722,146, 730,180, 722,232, 571,232 }, "Rear door", 648, 194, "Rear Doors"),
            ("Siding {0}", new double[] { 268,236, 722,236, 722,246, 268,246 }, "Siding", 496, 264, "Sidings"),
            ("Front Fender {0}", Join(new double[] { 100,168, 120,162, 330,146, 358,146, 358,190, 366,232, 268,236 }, Arch(220), new double[] { 172,236, 100,236, 100,204 }), "Fender", 232, 186, null),
            ("Quarter Panel {0}", Join(new double[] { 728,146, 880,152, 912,166, 916,200, 916,236, 818,236 }, Arch(770), new double[] { 722,236, 728,232, 736,180 }), "Qtr panel", 866, 206, null),
            ("Mirror {0}", new double[] { 354,124, 378,120, 384,136, 358,140 }, null, 0, 0, null),
            ("Headlight {0}", new double[] { 72,192, 98,174, 100,200, 72,202 }, null, 0, 0, null),
            ("Tail Light {0}", new double[] { 914,166, 930,190, 932,204, 916,200 }, null, 0, 0, null),
        };

        /// <summary>Panels that show in both side views: there is one of each.</summary>
        private static readonly (string Key, double[] Points)[] SideShared =
        {
            ("Front WS", new double[] { 338,140, 352,140, 444,76, 432,76 }),
            ("Rear WS", new double[] { 690,76, 704,76, 812,140, 796,140 }),
            ("Front Bumper", new double[] { 70,206, 98,206, 98,245, 70,245 }),
            ("Rear Bumper", new double[] { 918,206, 935,206, 935,245, 918,245 }),
        };

        private static double[] Shift(double[] p, double dy) =>
            p.Select((v, i) => i % 2 == 1 ? v + dy : v).ToArray();

        // --- top view -----------------------------------------------------------
        // Looking down with the front to the left, the car's RIGHT side is the
        // top edge and its LEFT side the bottom - the same way round as the
        // side views above and below it.

        private static readonly double[] TopBody =
        {
            110,334, 880,340, 920,350, 938,400, 938,460, 920,510, 880,520, 110,526, 74,516, 60,470, 60,390, 74,344
        };

        private static readonly Shape[] TopShapes =
        {
            new("Front Bumper", "top", new double[] { 74,346, 98,344, 98,516, 74,514, 60,470, 60,390 }),
            new("Hood", "top", new double[] { 102,346, 326,352, 326,508, 102,514 }, "Hood", 214, 434),
            new("Front WS", "top", new double[] { 330,352, 420,368, 420,492, 330,508 }, "Windshield", 375, 434),
            new("Roof", "top", new double[] { 424,372, 692,368, 692,492, 424,488 }, "Roof", 648, 434),
            new("Sunroof", "top", new double[] { 486,398, 604,398, 604,462, 486,462 }, "Sunroof", 545, 434),
            new("Rear WS", "top", new double[] { 696,368, 800,354, 800,506, 696,492 }, "Rear WS", 748, 434),
            new("Trunk", "top", new double[] { 804,354, 876,344, 876,516, 804,506 }, "Trunk", 840, 434),
            new("Rear Bumper", "top", new double[] { 880,342, 920,352, 936,400, 936,460, 920,508, 880,518 }),
            new("Headlight Right", "top", new double[] { 64,374, 82,352, 96,356, 80,382 }, Side: "Right"),
            new("Headlight Left", "top", new double[] { 64,486, 82,508, 96,504, 80,478 }, Side: "Left"),
            new("Tail Light Right", "top", new double[] { 932,382, 920,356, 906,358, 914,386 }, Side: "Right"),
            new("Tail Light Left", "top", new double[] { 932,478, 920,504, 906,502, 914,474 }, Side: "Left"),
            new("Mirror Right", "top", new double[] { 404,338, 420,322, 432,324, 424,342 }, Side: "Right"),
            new("Mirror Left", "top", new double[] { 404,522, 420,538, 432,536, 424,518 }, Side: "Left"),
            new("Front Window Right", "top", new double[] { 424,360, 560,356, 560,366, 424,370 }, Fallback: "2FWS", Side: "Right"),
            new("Rear Window Right", "top", new double[] { 574,356, 690,358, 690,366, 574,366 }, Fallback: "2RWS", Side: "Right"),
            new("Front Window Left", "top", new double[] { 424,490, 560,494, 560,504, 424,500 }, Fallback: "2FWS", Side: "Left"),
            new("Rear Window Left", "top", new double[] { 574,494, 690,494, 690,502, 574,504 }, Fallback: "2RWS", Side: "Left"),
        };

        public static readonly IReadOnlyList<Shape> Shapes = BuildShapes();

        private static List<Shape> BuildShapes()
        {
            var shapes = new List<Shape>();
            foreach (var (side, dy, view) in new[] { ("Right", 0d, "right"), ("Left", LeftSideOffset, "left") })
            {
                foreach (var (key, points) in SideShared)
                    shapes.Add(new Shape(key, view, Shift(points, dy)));
                foreach (var t in SideTemplate)
                    shapes.Add(new Shape(string.Format(t.Key, side), view, Shift(t.Points, dy),
                        t.Label, t.LX, t.LY + dy, t.Fallback, side));
            }
            shapes.AddRange(TopShapes);
            return shapes;
        }

        // --- colours, the same as the dots on the panel list -----------------

        public sealed record Paint(string Fill, string Stroke, bool Dashed = false);

        public static Paint PaintFor(ConditionTone tone) => tone switch
        {
            ConditionTone.Clear => new Paint("#bbf7d0", "#15803d"),
            ConditionTone.Issue => new Paint("#fecaca", "#dc2626"),
            ConditionTone.Noted => new Paint("#bfdbfe", "#2563eb"),
            ConditionTone.NotApplicable => new Paint("#f1f3f6", "#9aa2ae", Dashed: true),
            _ => new Paint("#ffffff", "#8a93a1"),
        };

        /// <summary>For the 3D car and the screen's script: tone name to colour.</summary>
        public static string PaletteJson() => JsonSerializer.Serialize(
            Enum.GetValues<ConditionTone>().ToDictionary(t => t.ToString(), t => new { fill = PaintFor(t).Fill, stroke = PaintFor(t).Stroke }));

        /// <summary>
        /// The outlines the 3D car is extruded from: the body and cabin in side
        /// view and each side's panels, in the same coordinates.
        /// </summary>
        public static string ProfileJson() => JsonSerializer.Serialize(new
        {
            body = SideBody,
            cabin = SideCabin,
            panels = SideTemplate
                .Where(t => !t.Key.StartsWith("Mirror") && !t.Key.StartsWith("Headlight") && !t.Key.StartsWith("Tail Light"))
                .SelectMany(t => new[] { "Left", "Right" }.Select(side => new
                {
                    key = string.Format(t.Key, side), fallback = t.Fallback, side = side.ToLowerInvariant(), points = t.Points
                })),
            sunroof = TopShapes.First(s => s.Key == "Sunroof").Points,
        });

        /// <summary>Panels on the walk that the drawing has no shape for.</summary>
        public static List<WalkaroundRow> Extras(IEnumerable<WalkaroundRow> rows)
        {
            var list = rows.ToList();
            var byKey = Index(list);
            var drawn = new HashSet<int>();
            foreach (var shape in Shapes)
                if (Resolve(byKey, shape) is { } row)
                    drawn.Add(row.PanelID);
            return list.Where(r => !drawn.Contains(r.PanelID)).ToList();
        }

        private static Dictionary<string, WalkaroundRow> Index(IEnumerable<WalkaroundRow> rows)
        {
            var byKey = new Dictionary<string, WalkaroundRow>(StringComparer.OrdinalIgnoreCase);
            foreach (var row in rows)
            {
                var key = WalkaroundPanels.Canonical(row.PanelName) ?? row.PanelName;
                if (!byKey.ContainsKey(key))
                    byKey[key] = row;
            }
            return byKey;
        }

        /// <summary>
        /// The row a shape stands for. Its own panel once that has anything
        /// recorded; otherwise the both-sides panel it belongs to, when this
        /// checklist has one (one recorded before each side had its own, or a
        /// catalogue without the sides yet); otherwise its own, empty.
        /// </summary>
        private static WalkaroundRow? Resolve(Dictionary<string, WalkaroundRow> byKey, Shape shape)
        {
            byKey.TryGetValue(shape.Key, out var own);
            if (own != null && own.Tone != ConditionTone.NotRecorded)
                return own;
            if (shape.Fallback != null && byKey.TryGetValue(shape.Fallback, out var pair))
                return pair;
            return own;
        }

        /// <summary>For the 3D car: each key the drawing knows, to the panel it records on.</summary>
        public static Dictionary<string, int> KeyPanels(IEnumerable<WalkaroundRow> rows)
        {
            var byKey = Index(rows);
            var map = new Dictionary<string, int>();
            foreach (var shape in Shapes)
                if (!map.ContainsKey(shape.Key) && Resolve(byKey, shape) is { } row)
                    map[shape.Key] = row.PanelID;
            return map;
        }

        /// <summary>
        /// The drawing as SVG, coloured from the rows. Interactive adds the
        /// panel id to each shape for the screen's script; the PDF leaves it
        /// out. A shape with no panel in the catalogue is drawn faint and is
        /// not tappable.
        /// </summary>
        public static string Svg(IEnumerable<WalkaroundRow> rows, bool interactive)
        {
            var byKey = Index(rows);

            var sb = new StringBuilder();
            sb.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 1000 880\" class=\"car-diagram\" role=\"img\" aria-label=\"Car diagram\">");

            // view captions
            Text(sb, 30, 32, "RIGHT SIDE", 15, "#7b8290", "start", bold: true);
            Text(sb, 30, 326, "TOP", 15, "#7b8290", "start", bold: true);
            Text(sb, 30, 32 + LeftSideOffset, "LEFT SIDE", 15, "#7b8290", "start", bold: true);
            Text(sb, 70, 312, "FRONT", 12, "#9aa2ae", "start");
            Text(sb, 935, 312, "REAR", 12, "#9aa2ae", "end");
            Text(sb, 500, 330, "right side", 11, "#9aa2ae", "middle");
            Text(sb, 500, 545, "left side", 11, "#9aa2ae", "middle");

            foreach (var dy in new[] { 0d, LeftSideOffset })
            {
                Poly(sb, Shift(SideBody, dy), "#f4f5f7", "#5d6472", 2.5);
                Poly(sb, Shift(SideCabin, dy), "#e9ebef", "#5d6472", 2.5);
                foreach (var cx in new[] { 220, 770 })
                {
                    var cy = (250 + dy).ToString(CultureInfo.InvariantCulture);
                    sb.Append($"<circle cx=\"{cx}\" cy=\"{cy}\" r=\"40\" fill=\"#2b2f36\"/>");
                    sb.Append($"<circle cx=\"{cx}\" cy=\"{cy}\" r=\"18\" fill=\"#c7ccd4\"/>");
                }
                var gy = (292 + dy).ToString(CultureInfo.InvariantCulture);
                sb.Append($"<line x1=\"40\" y1=\"{gy}\" x2=\"960\" y2=\"{gy}\" stroke=\"#d6d9df\" stroke-width=\"2\"/>");
            }

            Poly(sb, TopBody, "#f4f5f7", "#5d6472", 2.5);

            foreach (var shape in Shapes)
            {
                var row = Resolve(byKey, shape);
                var points = Points(shape.Points);

                if (row == null)
                {
                    sb.Append($"<polygon points=\"{points}\" fill=\"#f4f5f7\" stroke=\"#c7ccd4\" stroke-width=\"1.5\"/>");
                    continue;
                }

                var paint = PaintFor(row.Tone);
                var dash = paint.Dashed ? " stroke-dasharray=\"6 4\"" : "";
                var title = WebUtility.HtmlEncode(row.PanelName + (string.IsNullOrWhiteSpace(row.Condition) ? "" : ": " + row.Condition));
                var attrs = interactive
                    ? $" class=\"dg-panel\" data-panel-id=\"{row.PanelID}\" data-key=\"{WebUtility.HtmlEncode(shape.Key)}\" tabindex=\"0\" role=\"button\""
                    : "";
                sb.Append($"<polygon{attrs} points=\"{points}\" fill=\"{paint.Fill}\" stroke=\"{paint.Stroke}\" stroke-width=\"2.5\" stroke-linejoin=\"round\"{dash}><title>{title}</title></polygon>");
            }

            // labels last, so a shape never covers one
            foreach (var shape in Shapes.Where(s => s.Label != null))
                Text(sb, shape.LabelX, shape.LabelY, shape.Label!, 15, "#3b4250", "middle", bold: true);

            sb.Append("</svg>");
            return sb.ToString();
        }

        private static string Points(double[] p)
        {
            var parts = new List<string>();
            for (var i = 0; i + 1 < p.Length; i += 2)
                parts.Add(p[i].ToString(CultureInfo.InvariantCulture) + "," + p[i + 1].ToString(CultureInfo.InvariantCulture));
            return string.Join(" ", parts);
        }

        private static void Poly(StringBuilder sb, double[] p, string fill, string stroke, double width) =>
            sb.Append($"<polygon points=\"{Points(p)}\" fill=\"{fill}\" stroke=\"{stroke}\" stroke-width=\"{width.ToString(CultureInfo.InvariantCulture)}\" stroke-linejoin=\"round\"/>");

        private static void Text(StringBuilder sb, double x, double y, string text, int size, string color, string anchor, bool bold = false) =>
            sb.Append($"<text x=\"{x.ToString(CultureInfo.InvariantCulture)}\" y=\"{y.ToString(CultureInfo.InvariantCulture)}\" font-family=\"Arial, Helvetica, sans-serif\" font-size=\"{size}\" fill=\"{color}\" text-anchor=\"{anchor}\"{(bold ? " font-weight=\"700\"" : "")} pointer-events=\"none\">{WebUtility.HtmlEncode(text)}</text>");
    }
}
