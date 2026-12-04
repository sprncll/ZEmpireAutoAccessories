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
    /// Coordinates are in a box 1000 wide and as tall as the style needs: the right side on top, the car
    /// seen from above in the middle, the left side below - the front of the
    /// car to the left in all three, so they line up.
    /// </summary>
    public static class ChecklistDiagram
    {
        /// <summary>
        /// A shape on the drawing. Points are x,y pairs in the drawing's box.
        /// Fallback is the both-sides panel the shape belongs to - "2FWS" for
        /// either front window - used when the catalogue has no panel for
        /// the side itself yet, or for a checklist recorded before it did.
        /// </summary>
        public sealed record Shape(string Key, string View, double[] Points, string? Label = null,
                                   double LabelX = 0, double LabelY = 0, string? Fallback = null, string? Side = null);

        private static double[] Shift(double[] p, double dy) =>
            p.Select((v, i) => i % 2 == 1 ? v + dy : v).ToArray();

        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, List<Shape>> ShapeCache = new();

        /// <summary>Every shape on the drawing for a body style (a sedan when none is given).</summary>
        public static IReadOnlyList<Shape> ShapesFor(CarBodyStyle? style)
        {
            var d = CarDrawing.For(style);
            return ShapeCache.GetOrAdd(d.Style.Key, _ =>
            {
                var shapes = new List<Shape>();
                foreach (var (side, dy, view) in new[] { ("Right", 0d, "right"), ("Left", d.LeftOffset, "left") })
                {
                    foreach (var (key, points) in d.SideShared)
                        shapes.Add(new Shape(key, view, Shift(points, dy)));
                    foreach (var t in d.SideTemplate)
                        shapes.Add(new Shape(string.Format(t.Key, side), view, Shift(t.Points, dy),
                            t.Label, t.LX, t.LY + dy, t.Fallback, side));
                }
                shapes.AddRange(d.TopShapes);
                return shapes;
            });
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
        /// view and each side's panels, in the same coordinates, with the few
        /// heights and positions the car needs besides.
        /// </summary>
        public static string ProfileJson(CarBodyStyle? style = null)
        {
            var d = CarDrawing.For(style);
            var st = d.Style;
            double R(double v) => Math.Round(v, 1);
            return JsonSerializer.Serialize(new
            {
                style = st.Key,
                rearKind = st.Rear.ToString().ToLowerInvariant(),
                // the drawing's layout: the 3D car's paint is this drawing
                height = R(d.Height),
                ground = R(d.Ground),
                topCenter = R(d.TopCenter),
                leftOffset = R(d.LeftOffset),
                front = R(d.FrontX),
                rear = R(d.RearX),
                halfWidth = R(st.Width / 2 * d.Scale),
                cabinHalf = R(st.Width / 2 * d.Scale * st.CabinRatio),
                round = st.Round,
                wheels = d.Wheels.Select(w => new { x = R(w.X), y = R(w.Y), r = R(w.R), arch = R(st.ArchRadius * d.Scale) }),
                // heights, as drawing y on the right side
                sill = R(d.Y(st.Sill)),
                belt = R(d.Y(st.Belt)),
                deck = R(d.Y(st.Deck)),
                roof = R(d.Y(st.Height)),
                hoodFront = R(d.Y(st.HoodFront)),
                bumperTop = R(d.Y(st.BumperTop)),
                rearBumperTop = R(d.Y(st.RearBumperTop)),
                headlight = new[] { R(d.Y(st.HoodFront - 70)), R(d.Y(st.BumperTop + 50)) },
                tailLight = st.Rear switch
                {
                    CarRear.Notch => new[] { R(d.Y(st.Deck - 30)), R(d.Y(st.Deck - 200)) },
                    CarRear.Bed => new[] { R(d.Y(st.Deck - 60)), R(d.Y(st.Deck - 420)) },
                    _ => new[] { R(d.Y(st.Belt + 120)), R(d.Y(st.Belt - 260)) },
                },
                mirror = new[] { R(d.X(st.Cowl + 200)), R(d.Y(st.Belt + 100)) },
                body = d.SideBody,
                cabin = d.SideCabin,
                topBody = d.TopBody,
                shapes = ShapesFor(st).Select(x => new { key = x.Key, view = x.View, fallback = x.Fallback, points = x.Points }),
            });
        }

        /// <summary>Panels on the walk that the drawing has no shape for.</summary>
        public static List<WalkaroundRow> Extras(IEnumerable<WalkaroundRow> rows, CarBodyStyle? style = null)
        {
            var list = rows.ToList();
            var byKey = Index(list);
            var drawn = new HashSet<int>();
            foreach (var shape in ShapesFor(style))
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
        public static Dictionary<string, int> KeyPanels(IEnumerable<WalkaroundRow> rows, CarBodyStyle? style = null)
        {
            var byKey = Index(rows);
            var map = new Dictionary<string, int>();
            foreach (var shape in ShapesFor(style))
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
        public static string Svg(IEnumerable<WalkaroundRow> rows, bool interactive, CarBodyStyle? style = null)
        {
            var byKey = Index(rows);
            var d = CarDrawing.For(style);
            var st = d.Style;

            var sb = new StringBuilder();
            string N(double v) => Math.Round(v, 1).ToString(CultureInfo.InvariantCulture);
            sb.Append($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 1000 {N(d.Height)}\" class=\"car-diagram\" role=\"img\" aria-label=\"Car diagram\">");

            // view captions
            var halfW = st.Width / 2 * d.Scale;
            Text(sb, 30, 32, "RIGHT SIDE", 15, "#7b8290", "start", bold: true);
            Text(sb, 30, d.SideBand + 26, "TOP", 15, "#7b8290", "start", bold: true);
            Text(sb, 30, 32 + d.LeftOffset, "LEFT SIDE", 15, "#7b8290", "start", bold: true);
            Text(sb, d.FrontX, d.Ground + 18, "FRONT", 12, "#9aa2ae", "start");
            Text(sb, d.RearX, d.Ground + 18, "REAR", 12, "#9aa2ae", "end");
            Text(sb, 500, d.TopCenter - halfW - 34, "right side", 11, "#9aa2ae", "middle");
            Text(sb, 500, d.TopCenter + halfW + 44, "left side", 11, "#9aa2ae", "middle");

            foreach (var dy in new[] { 0d, d.LeftOffset })
            {
                Poly(sb, Shift(d.SideBody, dy), "#f4f5f7", "#5d6472", 2.5);
                Poly(sb, Shift(d.SideCabin, dy), "#e9ebef", "#5d6472", 2.5);
                foreach (var (wx, wy, r) in d.Wheels)
                {
                    sb.Append($"<circle cx=\"{N(wx)}\" cy=\"{N(wy + dy)}\" r=\"{N(r * 0.96)}\" fill=\"#2b2f36\"/>");
                    sb.Append($"<circle cx=\"{N(wx)}\" cy=\"{N(wy + dy)}\" r=\"{N(r * 0.55)}\" fill=\"#c7ccd4\"/>");
                }
                sb.Append($"<line x1=\"40\" y1=\"{N(d.Ground + dy)}\" x2=\"960\" y2=\"{N(d.Ground + dy)}\" stroke=\"#d6d9df\" stroke-width=\"2\"/>");
            }

            Poly(sb, d.TopBody, "#f4f5f7", "#5d6472", 2.5);

            var shapes = ShapesFor(style);
            foreach (var shape in shapes)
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
            // Labels last, so a shape never covers one - and only as big as the
            // shape has room for: a small car's window takes a smaller word.
            foreach (var shape in shapes.Where(s => s.Label != null))
            {
                var xs = shape.Points.Where((_, i) => i % 2 == 0).ToArray();
                var room = xs.Max() - xs.Min();
                var size = Math.Min(15, room * 0.92 / (shape.Label!.Length * 0.58));
                if (size >= 9.5)
                    Text(sb, shape.LabelX, shape.LabelY, shape.Label!, (int)Math.Floor(size), "#3b4250", "middle", bold: true);
            }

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
