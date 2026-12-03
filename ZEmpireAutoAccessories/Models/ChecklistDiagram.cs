using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;

namespace ZEmpireAutoAccessories.Models
{
    /// <summary>
    /// The car drawn for the walkaround: a side view and a top view, each
    /// panel a shape coloured by what was found on it. One drawing, used three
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
    /// Coordinates are in a 1000 x 560 box: side view on top, front of the
    /// car to the left; top view below, the same way round.
    /// </summary>
    public static class ChecklistDiagram
    {
        public const string FrontWs = "Front WS";
        public const string FrontWindows = "2FWS";
        public const string RearWindows = "2RWS";
        public const string QtrWindow = "Qtr Window";
        public const string RearWs = "Rear WS";
        public const string Sunroof = "Sunroof";
        public const string FrontDoors = "Front Doors";
        public const string RearDoors = "Rear Doors";
        public const string Sidings = "Sidings";

        /// <summary>A shape on the drawing. Points are x,y pairs in the 1000 x 560 box.</summary>
        public sealed record Shape(string Key, string View, double[] Points, string? Label = null, double LabelX = 0, double LabelY = 0);

        // --- side view ------------------------------------------------------
        // Ground at y=292; wheels centred at x=220 and x=770, radius 42.

        private static readonly double[] SideBody =
        {
            70,245, 70,190, 84,168, 120,158, 330,140, 700,138, 880,150, 918,162, 935,195, 935,245
        };

        /// <summary>The glass house in side view: windshield base, roof, rear windshield base.</summary>
        private static readonly double[] SideCabin = { 334,142, 432,72, 688,72, 812,142 };

        public static readonly IReadOnlyList<Shape> Shapes = new[]
        {
            // side view
            new Shape(FrontWs, "side", new double[] { 338,140, 352,140, 444,76, 432,76 }),
            new Shape(FrontWindows, "side", new double[] { 452,80, 560,80, 560,134, 372,134 }, "Front window", 486, 116),
            new Shape(RearWindows, "side", new double[] { 574,80, 666,80, 700,112, 700,134, 574,134 }, "Rear window", 636, 116),
            new Shape(QtrWindow, "side", new double[] { 712,104, 756,134, 712,134 }),
            new Shape(RearWs, "side", new double[] { 690,76, 704,76, 812,140, 796,140 }),
            new Shape(FrontDoors, "side", new double[] { 366,146, 566,146, 566,232, 372,232, 362,190 }, "Front door", 466, 194),
            new Shape(RearDoors, "side", new double[] { 571,146, 724,146, 732,180, 724,232, 571,232 }, "Rear door", 648, 194),
            new Shape(Sidings, "side", new double[] { 268,236, 724,236, 724,246, 268,246 }, "Sidings", 496, 262),

            // top view - the roof and glass seen from above
            new Shape(FrontWs, "top", new double[] { 330,352, 420,368, 420,492, 330,508 }, "Windshield", 375, 434),
            new Shape(Sunroof, "top", new double[] { 486,398, 604,398, 604,462, 486,462 }, "Sunroof", 545, 434),
            new Shape(RearWs, "top", new double[] { 696,368, 800,354, 800,506, 696,492 }, "Rear WS", 748, 434),
            new Shape(FrontWindows, "top", new double[] { 424,360, 560,356, 560,364, 424,370 }),
            new Shape(FrontWindows, "top", new double[] { 424,490, 560,496, 560,504, 424,500 }),
            new Shape(RearWindows, "top", new double[] { 574,356, 690,358, 690,366, 574,364 }),
            new Shape(RearWindows, "top", new double[] { 574,496, 690,494, 690,502, 574,504 }),
        };

        private static readonly double[] TopBody =
        {
            110,334, 880,340, 920,350, 938,400, 938,460, 920,510, 880,520, 110,526, 74,516, 60,470, 60,390, 74,344
        };

        private static readonly double[] TopRoof = { 424,370, 692,366, 692,494, 424,490 };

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
        /// view and every side-view panel, in the same coordinates.
        /// </summary>
        public static string ProfileJson() => JsonSerializer.Serialize(new
        {
            body = SideBody,
            cabin = SideCabin,
            panels = Shapes.Where(s => s.View == "side").Select(s => new { key = s.Key, points = s.Points }),
            sunroof = Shapes.First(s => s.Key == Sunroof && s.View == "top").Points,
        });

        /// <summary>Panels on the walk that the drawing has no shape for.</summary>
        public static List<WalkaroundRow> Extras(IEnumerable<WalkaroundRow> rows)
        {
            var drawn = Shapes.Select(s => s.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
            return rows.Where(r => !drawn.Contains(WalkaroundPanels.Canonical(r.PanelName) ?? "")).ToList();
        }

        /// <summary>
        /// The drawing as SVG, coloured from the rows. Interactive adds the
        /// panel id to each shape for the screen's script; the PDF leaves it
        /// out. A shape with no panel in the catalogue is drawn faint and is
        /// not tappable.
        /// </summary>
        public static string Svg(IEnumerable<WalkaroundRow> rows, bool interactive)
        {
            var byKey = new Dictionary<string, WalkaroundRow>(StringComparer.OrdinalIgnoreCase);
            foreach (var row in rows)
            {
                var key = WalkaroundPanels.Canonical(row.PanelName);
                if (key != null && !byKey.ContainsKey(key))
                    byKey[key] = row;
            }

            var sb = new StringBuilder();
            sb.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 1000 560\" class=\"car-diagram\" role=\"img\" aria-label=\"Car diagram\">");

            // view captions
            Text(sb, 30, 32, "SIDE", 15, "#7b8290", "start", bold: true);
            Text(sb, 30, 326, "TOP", 15, "#7b8290", "start", bold: true);
            Text(sb, 70, 312, "FRONT", 12, "#9aa2ae", "start");
            Text(sb, 935, 312, "REAR", 12, "#9aa2ae", "end");

            // side view: body, cabin, wheels
            Poly(sb, SideBody, "#f4f5f7", "#5d6472", 2.5);
            Poly(sb, SideCabin, "#e9ebef", "#5d6472", 2.5);
            foreach (var cx in new[] { 220, 770 })
            {
                sb.Append($"<circle cx=\"{cx}\" cy=\"250\" r=\"44\" fill=\"#ffffff\" stroke=\"#ffffff\" stroke-width=\"6\"/>");
                sb.Append($"<circle cx=\"{cx}\" cy=\"250\" r=\"40\" fill=\"#2b2f36\"/>");
                sb.Append($"<circle cx=\"{cx}\" cy=\"250\" r=\"18\" fill=\"#c7ccd4\"/>");
            }
            sb.Append("<line x1=\"40\" y1=\"292\" x2=\"960\" y2=\"292\" stroke=\"#d6d9df\" stroke-width=\"2\"/>");

            // top view: body and roof
            Poly(sb, TopBody, "#f4f5f7", "#5d6472", 2.5);
            Poly(sb, TopRoof, "#e9ebef", "#5d6472", 2);
            // mirrors
            Poly(sb, new double[] { 404,338, 420,322, 432,324, 424,342 }, "#e9ebef", "#5d6472", 2);
            Poly(sb, new double[] { 404,522, 420,538, 432,536, 424,518 }, "#e9ebef", "#5d6472", 2);
            // headlights and tail lights
            Poly(sb, new double[] { 66,372, 84,352, 96,356, 80,380 }, "#ffffff", "#9aa2ae", 1.5);
            Poly(sb, new double[] { 66,488, 84,508, 96,504, 80,480 }, "#ffffff", "#9aa2ae", 1.5);
            Poly(sb, new double[] { 930,380, 920,356, 908,358, 916,384 }, "#fecaca", "#9aa2ae", 1.5);
            Poly(sb, new double[] { 930,480, 920,504, 908,502, 916,476 }, "#fecaca", "#9aa2ae", 1.5);

            // panels
            foreach (var shape in Shapes)
            {
                byKey.TryGetValue(shape.Key, out var row);
                var paint = PaintFor(row?.Tone ?? ConditionTone.NotRecorded);
                var points = Points(shape.Points);
                var dash = paint.Dashed ? " stroke-dasharray=\"6 4\"" : "";

                if (row == null)
                {
                    sb.Append($"<polygon points=\"{points}\" fill=\"#f4f5f7\" stroke=\"#c7ccd4\" stroke-width=\"1.5\"/>");
                    continue;
                }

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
