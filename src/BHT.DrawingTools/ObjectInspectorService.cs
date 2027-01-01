using System.Globalization;
using BHT.Core.Models;

namespace BHT.DrawingTools;

public sealed record InspectableTargetItem(
    string Key,
    string DisplayName,
    Guid? ElementId,
    bool IsStrokesGroup);

public sealed class ObjectInspectorState
{
    public bool HasSelection { get; init; }
    public string HeaderTitle { get; init; } = "THUỘC TÍNH: CHỌN & KÍCH THƯỚC";
    public string SummaryText { get; init; } = "Chưa chọn đối tượng. Chạm trực tiếp vào đối tượng trên bảng để chỉnh thuộc tính riêng.";

    public bool ShowComponentSelector { get; init; }
    public string ActiveTargetKey { get; init; } = "ALL";
    public IReadOnlyList<InspectableTargetItem> Components { get; init; } = Array.Empty<InspectableTargetItem>();

    public IReadOnlyList<BoardElement> TargetElements { get; init; } = Array.Empty<BoardElement>();
    public IReadOnlyList<StrokeData> TargetStrokes { get; init; } = Array.Empty<StrokeData>();

    public bool ShowPositionAndSize { get; init; }
    public bool ShowWidthHeightBoxes { get; init; }
    public string WidthLabel { get; init; } = "Chiều rộng (px):";
    public string HeightLabel { get; init; } = "Chiều cao (px):";
    public bool ShowOrderLock { get; init; }
    public bool ShowRevealOrder { get; init; }
    public bool ShowElementRotation { get; init; }

    public bool ShowSolid3D { get; init; }
    public Solid3DElement? PrimarySolid3D { get; init; }

    public bool ShowShape { get; init; }
    public ShapeElement? PrimaryShape { get; init; }
    public bool HasMixedShapeKinds { get; init; }
    public bool ShowShapeSquareSide { get; init; }
    public bool ShowShapeCircleMetrics { get; init; }
    public bool ShowShapeCircleCenter { get; init; }
    public bool ShowShapeCircleRadiusLine { get; init; }
    public bool ShowShapeEllipseAxes { get; init; }
    public bool ShowShapeLineMetrics { get; init; }
    public bool ShowShapeArrowExtra { get; init; }
    public bool ShowShapeArcAngles { get; init; }
    public bool ShowShapePolygonSides { get; init; }
    public bool ShowShapePolygonCustomInfo { get; init; }
    public bool ShowShapeCurveBulge { get; init; }
    public bool ShowShapeCurveMultiInfo { get; init; }
    public bool ShowShapeAxisOptions { get; init; }
    public bool ShowShapeSpecialPoints { get; init; }
    public bool ShowShapeFill { get; init; }
    public bool ShowShapeRotation { get; init; }

    public bool ShowText { get; init; }
    public TextElement? PrimaryText { get; init; }

    public bool ShowMath { get; init; }
    public MathElement? PrimaryMath { get; init; }

    public bool ShowImage { get; init; }
    public ImageElement? PrimaryImage { get; init; }

    public bool ShowPdf { get; init; }
    public PdfPageElement? PrimaryPdf { get; init; }

    public bool ShowVideo { get; init; }
    public VideoElement? PrimaryVideo { get; init; }

    public bool ShowMask { get; init; }
    public MaskCurtainElement? PrimaryMask { get; init; }

    public bool ShowFunctionGraph { get; init; }
    public ShapeElement? PrimaryGraphAxis { get; init; }

    public bool ShowStrokes { get; init; }
    public StrokeData? PrimaryStroke { get; init; }
}

public static class ObjectInspectorService
{
    public const string AllTargetKey = "ALL";
    public const string StrokesTargetKey = "STROKES";

    public static string MakeElementKey(Guid id) => $"EL:{id:N}";

    public static ObjectInspectorState Inspect(
        IReadOnlyList<BoardElement> selectedElements,
        IReadOnlyList<StrokeData> selectedStrokes,
        string? requestedTargetKey = null)
    {
        if (selectedElements.Count == 0 && selectedStrokes.Count == 0)
            return new ObjectInspectorState();

        var components = BuildComponents(selectedElements, selectedStrokes);
        bool showSelector = components.Count > 1;
        string activeKey = ResolveActiveTargetKey(components, requestedTargetKey);

        IReadOnlyList<BoardElement> targetElements;
        IReadOnlyList<StrokeData> targetStrokes;

        if (activeKey == AllTargetKey || !showSelector)
        {
            targetElements = selectedElements;
            targetStrokes = selectedStrokes;
        }
        else if (activeKey == StrokesTargetKey)
        {
            targetElements = Array.Empty<BoardElement>();
            targetStrokes = selectedStrokes;
        }
        else
        {
            var matched = selectedElements.FirstOrDefault(e => MakeElementKey(e.Id) == activeKey);
            targetElements = matched != null ? new[] { matched } : selectedElements;
            targetStrokes = Array.Empty<StrokeData>();
        }

        return BuildStateForTargets(
            selectedElements,
            selectedStrokes,
            targetElements,
            targetStrokes,
            components,
            showSelector,
            activeKey);
    }

    private static List<InspectableTargetItem> BuildComponents(
        IReadOnlyList<BoardElement> selectedElements,
        IReadOnlyList<StrokeData> selectedStrokes)
    {
        var items = new List<InspectableTargetItem>();
        int totalUnits = selectedElements.Count + (selectedStrokes.Count > 0 ? 1 : 0);
        if (totalUnits <= 1)
        {
            if (selectedElements.Count == 1)
            {
                var el = selectedElements[0];
                items.Add(new InspectableTargetItem(MakeElementKey(el.Id), GetElementShortLabel(el), el.Id, false));
            }
            else if (selectedStrokes.Count > 0)
            {
                items.Add(new InspectableTargetItem(StrokesTargetKey, $"Nét bút ({selectedStrokes.Count} nét)", null, true));
            }
            return items;
        }

        items.Add(new InspectableTargetItem(
            AllTargetKey,
            $"📦 Tất cả ({selectedElements.Count} đối tượng{(selectedStrokes.Count > 0 ? $" + {selectedStrokes.Count} nét" : "")})",
            null,
            false));

        for (int i = 0; i < selectedElements.Count; i++)
        {
            var el = selectedElements[i];
            items.Add(new InspectableTargetItem(
                MakeElementKey(el.Id),
                $"{i + 1}. {GetElementShortLabel(el)}",
                el.Id,
                false));
        }

        if (selectedStrokes.Count > 0)
        {
            items.Add(new InspectableTargetItem(
                StrokesTargetKey,
                $"{selectedElements.Count + 1}. Nét bút viết tay ({selectedStrokes.Count} nét)",
                null,
                true));
        }

        return items;
    }

    private static string ResolveActiveTargetKey(IReadOnlyList<InspectableTargetItem> components, string? requestedKey)
    {
        if (!string.IsNullOrEmpty(requestedKey))
        {
            foreach (var item in components)
            {
                if (string.Equals(item.Key, requestedKey, StringComparison.Ordinal))
                    return item.Key;
            }
        }
        return components.Count > 0 ? components[0].Key : AllTargetKey;
    }

    private static ObjectInspectorState BuildStateForTargets(
        IReadOnlyList<BoardElement> allElements,
        IReadOnlyList<StrokeData> allStrokes,
        IReadOnlyList<BoardElement> targetElements,
        IReadOnlyList<StrokeData> targetStrokes,
        IReadOnlyList<InspectableTargetItem> components,
        bool showSelector,
        string activeKey)
    {
        var s3d = targetElements.OfType<Solid3DElement>().FirstOrDefault();
        var shapes = targetElements.OfType<ShapeElement>().ToList();
        var sh = shapes.FirstOrDefault();
        var te = targetElements.OfType<TextElement>().FirstOrDefault();
        var me = targetElements.OfType<MathElement>().FirstOrDefault();
        var ie = targetElements.OfType<ImageElement>().FirstOrDefault();
        var pe = targetElements.OfType<PdfPageElement>().FirstOrDefault();
        var ve = targetElements.OfType<VideoElement>().FirstOrDefault();
        var mk = targetElements.OfType<MaskCurtainElement>().FirstOrDefault();
        var st = targetStrokes.FirstOrDefault();

        ShapeElement? graphAxis = null;
        bool isFunctionGraph = targetStrokes.Count == 0 && IsFunctionGraphSelection(targetElements, out graphAxis) && graphAxis != null;
        if (isFunctionGraph && graphAxis != null)
        {
            sh = graphAxis;
            te = null; // Equations are edited directly in the dedicated Function Graph panel
        }

        bool hasMixedShapeKinds = !isFunctionGraph && shapes.Select(s => s.ShapeKind).Distinct().Count() > 1;
        bool singleTargetIsLine = targetElements.Count == 1 && targetStrokes.Count == 0 &&
            sh != null && sh.ShapeKind is ShapeKind.Line or ShapeKind.DashedLine or ShapeKind.Arrow;

        bool showWidthHeight = true;
        string widthLabel = "Chiều rộng (px):";
        string heightLabel = "Chiều cao (px):";

        if (sh != null && !hasMixedShapeKinds && targetElements.All(e => e is ShapeElement))
        {
            switch (sh.ShapeKind)
            {
                case ShapeKind.Circle:
                case ShapeKind.CircularArc:
                case ShapeKind.Ellipse:
                case ShapeKind.Square:
                case ShapeKind.Line:
                case ShapeKind.DashedLine:
                case ShapeKind.Arrow:
                    showWidthHeight = false;
                    break;
                case ShapeKind.Triangle:
                    widthLabel = "Độ rộng đáy (px):";
                    heightLabel = "Chiều cao Δ (px):";
                    break;
            }
        }

        // Shape sub-panels: only display ShapeKind-specific panels when all targeted shapes share that ShapeKind
        bool showSquare = false, showCircleMetrics = false, showCircleCenter = false, showCircleRadiusLine = false;
        bool showEllipseAxes = false, showLineMetrics = false, showArrowExtra = false, showArcAngles = false;
        bool showPolySides = false, showPolyCustom = false, showCurveBulge = false, showCurveMulti = false;
        bool showAxisOpts = false, showSpecialPoints = false, showShapeFill = false, showShapeRotation = false;

        if (sh != null)
        {
            if (hasMixedShapeKinds)
            {
                showShapeFill = shapes.Any(s => SupportsFill(s.ShapeKind));
                showShapeRotation = shapes.Any(s => SupportsShapeRotation(s.ShapeKind));
            }
            else
            {
                switch (sh.ShapeKind)
                {
                    case ShapeKind.Square:
                        showSquare = true;
                        showSpecialPoints = true;
                        showShapeFill = true;
                        showShapeRotation = true;
                        break;
                    case ShapeKind.Circle:
                        showCircleMetrics = true;
                        showCircleCenter = true;
                        showCircleRadiusLine = true;
                        showShapeFill = true;
                        break;
                    case ShapeKind.Ellipse:
                        showEllipseAxes = true;
                        showCircleCenter = true;
                        showShapeFill = true;
                        showShapeRotation = true;
                        break;
                    case ShapeKind.CircularArc:
                        showCircleMetrics = true;
                        showCircleCenter = true;
                        showArcAngles = true;
                        showShapeRotation = true;
                        break;
                    case ShapeKind.Line:
                    case ShapeKind.DashedLine:
                    case ShapeKind.Arrow:
                        showLineMetrics = true;
                        showArrowExtra = true;
                        break;
                    case ShapeKind.Polygon:
                        showPolySides = shapes.All(s => s.ControlPoints.Count < 3);
                        showPolyCustom = !showPolySides;
                        showSpecialPoints = true;
                        showShapeFill = true;
                        showShapeRotation = true;
                        break;
                    case ShapeKind.Curve:
                        showCurveBulge = shapes.All(s => s.ControlPoints.Count <= 3);
                        showCurveMulti = !showCurveBulge;
                        showShapeRotation = true;
                        break;
                    case ShapeKind.CoordinateAxis:
                        showAxisOpts = true;
                        break;
                    default: // Rectangle, Triangle
                        showSpecialPoints = true;
                        showShapeFill = true;
                        showShapeRotation = true;
                        break;
                }
            }
        }

        bool showElementRotation = te != null || me != null || ie != null || pe != null || ve != null || mk != null;

        var (header, summary) = BuildHeaderAndSummary(
            allElements, allStrokes, targetElements, targetStrokes, activeKey,
            s3d, sh, hasMixedShapeKinds, isFunctionGraph, graphAxis, te, me, ie, pe, ve, mk, st);

        return new ObjectInspectorState
        {
            HasSelection = true,
            HeaderTitle = header,
            SummaryText = summary,
            ShowComponentSelector = showSelector,
            ActiveTargetKey = activeKey,
            Components = components,
            TargetElements = targetElements,
            TargetStrokes = targetStrokes,

            ShowPositionAndSize = !singleTargetIsLine && (targetElements.Count > 0 || targetStrokes.Count > 0),
            ShowWidthHeightBoxes = showWidthHeight,
            WidthLabel = widthLabel,
            HeightLabel = heightLabel,
            ShowOrderLock = targetElements.Count > 0,
            ShowRevealOrder = targetElements.Count > 0 || targetStrokes.Count > 0,
            ShowElementRotation = showElementRotation,

            ShowSolid3D = s3d != null,
            PrimarySolid3D = s3d,

            ShowShape = sh != null,
            PrimaryShape = sh,
            HasMixedShapeKinds = hasMixedShapeKinds,
            ShowShapeSquareSide = showSquare,
            ShowShapeCircleMetrics = showCircleMetrics,
            ShowShapeCircleCenter = showCircleCenter,
            ShowShapeCircleRadiusLine = showCircleRadiusLine,
            ShowShapeEllipseAxes = showEllipseAxes,
            ShowShapeLineMetrics = showLineMetrics,
            ShowShapeArrowExtra = showArrowExtra,
            ShowShapeArcAngles = showArcAngles,
            ShowShapePolygonSides = showPolySides,
            ShowShapePolygonCustomInfo = showPolyCustom,
            ShowShapeCurveBulge = showCurveBulge,
            ShowShapeCurveMultiInfo = showCurveMulti,
            ShowShapeAxisOptions = showAxisOpts,
            ShowShapeSpecialPoints = showSpecialPoints,
            ShowShapeFill = showShapeFill,
            ShowShapeRotation = showShapeRotation,

            ShowText = te != null,
            PrimaryText = te,
            ShowMath = me != null,
            PrimaryMath = me,
            ShowImage = ie != null,
            PrimaryImage = ie,
            ShowPdf = pe != null,
            PrimaryPdf = pe,
            ShowVideo = ve != null,
            PrimaryVideo = ve,
            ShowMask = mk != null,
            PrimaryMask = mk,
            ShowFunctionGraph = isFunctionGraph,
            PrimaryGraphAxis = graphAxis,
            ShowStrokes = st != null,
            PrimaryStroke = st
        };
    }

    private static (string Header, string Summary) BuildHeaderAndSummary(
        IReadOnlyList<BoardElement> allElements,
        IReadOnlyList<StrokeData> allStrokes,
        IReadOnlyList<BoardElement> targetElements,
        IReadOnlyList<StrokeData> targetStrokes,
        string activeKey,
        Solid3DElement? s3d,
        ShapeElement? sh,
        bool hasMixedShapeKinds,
        bool isFunctionGraph,
        ShapeElement? graphAxis,
        TextElement? te,
        MathElement? me,
        ImageElement? ie,
        PdfPageElement? pe,
        VideoElement? ve,
        MaskCurtainElement? mk,
        StrokeData? st)
    {
        if (isFunctionGraph && graphAxis != null)
        {
            var (funcs, _, _, _, _) = ExtractGraphSpec(targetElements, graphAxis);
            if (funcs.Count > 0)
            {
                string exprSummary = string.Join("; ", funcs.Select(f => f.Expression));
                return ("THUỘC TÍNH: ĐỒ THỊ HÀM SỐ", $"Đang chọn: ĐỒ THỊ ({exprSummary})");
            }
            return ("THUỘC TÍNH: HỆ TRỤC TỌA ĐỘ OXY", "Đang chọn: HỆ TRỤC TỌA ĐỘ OXY (có thể nhập hàm số để vẽ lên trục này)");
        }

        if (activeKey == AllTargetKey && allElements.Count + (allStrokes.Count > 0 ? 1 : 0) > 1)
        {
            int distinctKinds = CountDistinctInspectorCategories(targetElements, targetStrokes, hasMixedShapeKinds);
            if (distinctKinds > 1 || hasMixedShapeKinds)
            {
                return (
                    $"THUỘC TÍNH: NHÓM ({allElements.Count} đối tượng)",
                    $"Đang chọn nhóm {allElements.Count} thành phần{(allStrokes.Count > 0 ? $" và {allStrokes.Count} nét bút" : "")}. Chọn thành phần bên dưới để chỉnh thông số riêng hoặc chỉnh chung bên dưới.");
            }
        }

        if (targetElements.Count == 1 && targetStrokes.Count == 0)
        {
            if (s3d != null)
            {
                string n3d = GetSolid3DKindName(s3d.SolidKind);
                return ("THUỘC TÍNH: HÌNH 3D", $"Đang chọn: {n3d}");
            }
            if (sh != null)
            {
                string shapeName = GetShapeKindName(sh.ShapeKind);
                return ($"THUỘC TÍNH: {shapeName}", $"Đang chọn: {shapeName}");
            }
            if (te != null) return ("THUỘC TÍNH: VĂN BẢN", "Đang chọn: HỘP VĂN BẢN");
            if (me != null) return ("THUỘC TÍNH: CÔNG THỨC", "Đang chọn: CÔNG THỨC TOÁN LATEX");
            if (ie != null) return ("THUỘC TÍNH: HÌNH ẢNH", "Đang chọn: HÌNH ẢNH");
            if (pe != null) return ("THUỘC TÍNH: TRANG PDF", $"Đang chọn: TRANG PDF #{pe.PageNumber}");
            if (ve != null) return ("THUỘC TÍNH: VIDEO", $"Đang chọn: VIDEO \"{ve.Title}\"");
            if (mk != null) return ("THUỘC TÍNH: RÈM CHE", "Đang chọn: RÈM CHE ĐÁP ÁN");
        }

        if (targetElements.Count == 0 && st != null)
        {
            return ("THUỘC TÍNH: NÉT BÚT", $"Đang chọn: {targetStrokes.Count} NÉT BÚT VIẾT TAY");
        }

        if (sh != null && !hasMixedShapeKinds && targetElements.All(e => e is ShapeElement))
        {
            string shapeName = GetShapeKindName(sh.ShapeKind);
            return ($"THUỘC TÍNH: {shapeName}", $"Đang chọn {targetElements.Count} {shapeName.ToLowerInvariant()}");
        }

        if (te != null && targetElements.All(e => e is TextElement))
            return ("THUỘC TÍNH: VĂN BẢN", $"Đang chọn {targetElements.Count} hộp văn bản");

        return (
            $"THUỘC TÍNH: {targetElements.Count} ĐỐI TƯỢNG",
            $"Đang chọn {targetElements.Count} đối tượng{(targetStrokes.Count > 0 ? $" và {targetStrokes.Count} nét bút" : "")}");
    }

    private static int CountDistinctInspectorCategories(
        IReadOnlyList<BoardElement> elements,
        IReadOnlyList<StrokeData> strokes,
        bool hasMixedShapeKinds)
    {
        int count = 0;
        if (elements.Any(e => e is Solid3DElement)) count++;
        if (elements.Any(e => e is ShapeElement)) count += hasMixedShapeKinds ? 2 : 1;
        if (elements.Any(e => e is TextElement)) count++;
        if (elements.Any(e => e is MathElement)) count++;
        if (elements.Any(e => e is ImageElement)) count++;
        if (elements.Any(e => e is PdfPageElement)) count++;
        if (elements.Any(e => e is VideoElement)) count++;
        if (elements.Any(e => e is MaskCurtainElement)) count++;
        if (strokes.Count > 0) count++;
        return count;
    }

    public static bool SupportsFill(ShapeKind kind) => kind is
        ShapeKind.Circle or ShapeKind.Ellipse or ShapeKind.Square or
        ShapeKind.Rectangle or ShapeKind.Triangle or ShapeKind.Polygon;

    public static bool SupportsShapeRotation(ShapeKind kind) => kind is
        ShapeKind.Ellipse or ShapeKind.Square or ShapeKind.Rectangle or
        ShapeKind.Triangle or ShapeKind.Polygon or ShapeKind.CircularArc or ShapeKind.Curve;

    public static string GetShapeKindName(ShapeKind kind) => kind switch
    {
        ShapeKind.Circle => "HÌNH TRÒN",
        ShapeKind.Ellipse => "HÌNH ELIP",
        ShapeKind.Line => "ĐOẠN THẲNG",
        ShapeKind.DashedLine => "ĐƯỜNG NÉT ĐỨT",
        ShapeKind.Arrow => "MŨI TÊN / VECTOR",
        ShapeKind.Square => "HÌNH VUÔNG",
        ShapeKind.Rectangle => "HÌNH CHỮ NHẬT",
        ShapeKind.Triangle => "TAM GIÁC",
        ShapeKind.Polygon => "ĐA GIÁC",
        ShapeKind.Curve => "ĐƯỜNG CONG",
        ShapeKind.CircularArc => "CUNG TRÒN",
        ShapeKind.CoordinateAxis => "HỆ TRỤC TỌA ĐỘ OXY",
        _ => "HÌNH HỌC"
    };

    public static string GetSolid3DKindName(Solid3DKind kind) => kind switch
    {
        Solid3DKind.PyramidSquareRegular => "Hình chóp đều S.ABCD",
        Solid3DKind.PyramidSquarePerpSA => "Hình chóp S.ABCD (SA ⊥ đáy)",
        Solid3DKind.PyramidTriangleRegular => "Hình chóp tam giác S.ABC",
        Solid3DKind.Cuboid => "Hình hộp / Lập phương",
        Solid3DKind.TriangularPrism => "Lăng trụ tam giác",
        Solid3DKind.Cone => "Hình nón",
        Solid3DKind.Cylinder => "Hình trụ",
        Solid3DKind.Sphere => "Hình cầu",
        _ => kind.ToString()
    };

    public static string GetElementShortLabel(BoardElement el) => el switch
    {
        Solid3DElement s3d => $"Khối 3D: {GetSolid3DKindName(s3d.SolidKind)}",
        ShapeElement sh => sh.ShapeKind switch
        {
            ShapeKind.Circle => $"Hình tròn (R={Math.Round(Math.Min(sh.Width, sh.Height) * 0.5)})",
            ShapeKind.Square => $"Hình vuông (a={Math.Round(Math.Min(sh.Width, sh.Height))})",
            ShapeKind.Ellipse => $"Hình elip ({Math.Round(sh.Width * 0.5)}×{Math.Round(sh.Height * 0.5)})",
            ShapeKind.Line or ShapeKind.DashedLine or ShapeKind.Arrow =>
                $"{GetShapeKindName(sh.ShapeKind)} (L={Math.Round(GetLineLength(sh))})",
            _ => GetShapeKindName(sh.ShapeKind)
        },
        TextElement te => $"Văn bản: \"{Truncate(te.Text, 18)}\"",
        MathElement me => $"Công thức: {Truncate(me.Latex, 18)}",
        ImageElement ie => $"Hình ảnh ({Math.Round(ie.Width)}×{Math.Round(ie.Height)})",
        PdfPageElement pe => $"Trang PDF #{pe.PageNumber}",
        VideoElement ve => $"Video: {Truncate(ve.Title, 18)}",
        MaskCurtainElement mk => $"Rèm che: {Truncate(mk.Label, 18)}",
        _ => el.GetType().Name
    };

    public static string GetEffectiveDashPattern(ShapeElement sh)
    {
        if (!string.Equals(sh.LineDashPattern, "Solid", StringComparison.OrdinalIgnoreCase))
            return sh.LineDashPattern;
        return (sh.ShapeKind == ShapeKind.DashedLine || sh.IsDashed) ? "Dash" : "Solid";
    }

    public static void ApplyShapeDashPattern(ShapeElement sh, string dashPattern)
    {
        string normalized = string.IsNullOrWhiteSpace(dashPattern) ? "Solid" : dashPattern;
        sh.LineDashPattern = normalized;
        sh.IsDashed = !string.Equals(normalized, "Solid", StringComparison.OrdinalIgnoreCase);

        if (sh.ShapeKind == ShapeKind.DashedLine && !sh.IsDashed)
            sh.ShapeKind = ShapeKind.Line;
        else if (sh.ShapeKind == ShapeKind.Line && string.Equals(normalized, "Dash", StringComparison.OrdinalIgnoreCase))
            sh.ShapeKind = ShapeKind.DashedLine;
    }

    public static void ApplySquareSide(ShapeElement sh, double side)
    {
        double clamped = Math.Clamp(side, 8, 2500);
        double cx = sh.X + sh.Width * 0.5;
        double cy = sh.Y + sh.Height * 0.5;
        sh.X = cx - clamped * 0.5;
        sh.Y = cy - clamped * 0.5;
        sh.Width = clamped;
        sh.Height = clamped;
    }

    public static void ApplyCircleRadius(ShapeElement sh, double radius)
    {
        double r = Math.Clamp(radius, 5, 1200);
        double cx = sh.X + sh.Width * 0.5;
        double cy = sh.Y + sh.Height * 0.5;
        sh.X = cx - r;
        sh.Y = cy - r;
        sh.Width = r * 2;
        sh.Height = r * 2;
    }

    public static void ApplyEllipseRadii(ShapeElement sh, double rx, double ry)
    {
        double clampedRx = Math.Clamp(rx, 4, 1500);
        double clampedRy = Math.Clamp(ry, 4, 1500);
        double cx = sh.X + sh.Width * 0.5;
        double cy = sh.Y + sh.Height * 0.5;
        sh.X = cx - clampedRx;
        sh.Y = cy - clampedRy;
        sh.Width = clampedRx * 2;
        sh.Height = clampedRy * 2;
    }

    public static (InkPoint P1, InkPoint P2) GetLineEndpoints(ShapeElement sh)
    {
        if (sh.ControlPoints.Count >= 2)
            return (sh.ControlPoints[0], sh.ControlPoints[1]);
        return (new InkPoint(sh.X, sh.Y), new InkPoint(sh.X + sh.Width, sh.Y + sh.Height));
    }

    public static double GetLineLength(ShapeElement sh)
    {
        var (p1, p2) = GetLineEndpoints(sh);
        double dx = p2.X - p1.X;
        double dy = p2.Y - p1.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    public static double GetLineAngleDegrees(ShapeElement sh)
    {
        var (p1, p2) = GetLineEndpoints(sh);
        return Math.Atan2(-(p2.Y - p1.Y), p2.X - p1.X) * 180.0 / Math.PI;
    }

    public static void ApplyLineEndpoints(ShapeElement sh, double x1, double y1, double x2, double y2)
    {
        var p1 = new InkPoint(x1, y1);
        var p2 = new InkPoint(x2, y2);
        sh.ControlPoints = new List<InkPoint> { p1, p2 };
        sh.X = Math.Min(x1, x2);
        sh.Y = Math.Min(y1, y2);
        sh.Width = Math.Max(4, Math.Abs(x2 - x1));
        sh.Height = Math.Max(4, Math.Abs(y2 - y1));
    }

    public static void ApplyLineLengthAndAngle(ShapeElement sh, double length, double deg)
    {
        double len = Math.Clamp(length, 8, 2500);
        double rad = -deg * Math.PI / 180.0;
        var (p1, _) = GetLineEndpoints(sh);
        ApplyLineEndpoints(sh, p1.X, p1.Y, p1.X + len * Math.Cos(rad), p1.Y + len * Math.Sin(rad));
    }

    public static bool IsFunctionGraphSelection(IReadOnlyList<BoardElement> targetElements, out ShapeElement? axis)
    {
        axis = null;
        var axes = targetElements.OfType<ShapeElement>().Where(s => s.ShapeKind == ShapeKind.CoordinateAxis).ToList();
        if (axes.Count != 1) return false;
        var foundAxis = axes[0];
        axis = foundAxis;

        if (targetElements.Count == 1)
            return true;

        return targetElements.All(el =>
            ReferenceEquals(el, foundAxis) ||
            (el is ShapeElement s && s.ShapeKind is ShapeKind.Curve or ShapeKind.Circle or ShapeKind.Line or ShapeKind.DashedLine) ||
            el is TextElement);
    }

    public static (IReadOnlyList<GraphFunctionSpec> Functions, double XMin, double XMax, double CurveThickness, bool CurveDashed) ExtractGraphSpec(
        IReadOnlyList<BoardElement> targetElements,
        ShapeElement axis)
    {
        double step = Math.Clamp(axis.AxisPixelsPerUnit <= 0 ? 32.0 : axis.AxisPixelsPerUnit, 14.0, 96.0);
        double defaultHalf = Math.Max(1.0, Math.Round((axis.Width * 0.5 - 16) / step, 1));
        double xMin = axis.GraphFunctions.Count > 0 ? axis.GraphXMin : -defaultHalf;
        double xMax = axis.GraphFunctions.Count > 0 ? axis.GraphXMax : defaultHalf;
        if (xMin >= xMax) { xMin = -defaultHalf; xMax = defaultHalf; }

        var firstCurve = targetElements.OfType<ShapeElement>().FirstOrDefault(s => s.ShapeKind == ShapeKind.Curve && s.ControlPoints.Count >= 2);
        double curveThick = (axis.GraphFunctions.Count > 0 || axis.GraphPoints.Count > 0)
            ? Math.Clamp(axis.GraphCurveThickness, 0.5, 12.0)
            : Math.Clamp(firstCurve?.StrokeThickness ?? 3.2, 0.5, 12.0);
        bool curveDashed = (axis.GraphFunctions.Count > 0 || axis.GraphPoints.Count > 0)
            ? axis.GraphCurveDashed
            : (firstCurve?.IsDashed == true);

        if (axis.GraphFunctions.Count > 0)
            return (axis.GraphFunctions.Select(f => f.Clone()).ToList(), xMin, xMax, curveThick, curveDashed);

        if (axis.AxisUseExplicitBounds)
            return (new List<GraphFunctionSpec>(), xMin, xMax, curveThick, curveDashed);

        var inferred = new List<GraphFunctionSpec>();
        foreach (var te in targetElements.OfType<TextElement>())
        {
            string txt = te.Text?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(txt)) continue;
            inferred.Add(new GraphFunctionSpec
            {
                Expression = txt,
                ColorHex = string.IsNullOrWhiteSpace(te.ColorHex) ? "#FF1D4ED8" : te.ColorHex
            });
        }
        return (inferred, xMin, xMax, curveThick, curveDashed);
    }

    public static string FormatNum(double value) =>
        Math.Round(value, 1).ToString("0.#", CultureInfo.InvariantCulture);

    private static string Truncate(string? raw, int maxLen)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "(trống)";
        string singleLine = raw.Replace("\r", " ").Replace("\n", " ").Trim();
        return singleLine.Length <= maxLen ? singleLine : singleLine[..maxLen] + "…";
    }
}
