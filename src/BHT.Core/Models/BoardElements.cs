using System.Text.Json.Serialization;

namespace BHT.Core.Models;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "$type")]
[JsonDerivedType(typeof(ShapeElement), "shape")]
[JsonDerivedType(typeof(TextElement), "text")]
[JsonDerivedType(typeof(MathElement), "math")]
[JsonDerivedType(typeof(ImageElement), "image")]
[JsonDerivedType(typeof(PdfPageElement), "pdf")]
[JsonDerivedType(typeof(VideoElement), "video")]
[JsonDerivedType(typeof(MaskCurtainElement), "mask")]
[JsonDerivedType(typeof(Solid3DElement), "solid3d")]
public abstract class BoardElement
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public double X { get; set; }
    public double Y { get; set; }
    public double Width { get; set; } = 200;
    public double Height { get; set; } = 120;
    public double RotationDegrees { get; set; }
    public int ZIndex { get; set; }
    public int RevealOrder { get; set; }
    public bool IsLocked { get; set; }
    public Guid? GroupId { get; set; }

    [JsonIgnore]
    public WorldRect Bounds => new(X, Y, Width, Height);

    public abstract BoardElement Clone(bool newId = false);

    public static Guid? AssignGroup(IReadOnlyCollection<BoardElement> elements)
    {
        if (elements.Count < 2) return null;
        Guid gid = Guid.NewGuid();
        foreach (var el in elements)
            el.GroupId = gid;
        return gid;
    }
}

public sealed class GraphFunctionSpec
{
    public string Expression { get; set; } = string.Empty;
    public string ColorHex { get; set; } = "#FF1D4ED8";

    public GraphFunctionSpec Clone() => new()
    {
        Expression = Expression,
        ColorHex = ColorHex
    };
}

public sealed class GraphPointSpec
{
    public string Label { get; set; } = "A";
    public double X { get; set; }
    public double Y { get; set; }
    public string ColorHex { get; set; } = "#FF7C3AED";
    public bool ShowProjections { get; set; } = true;
    public bool IsVisible { get; set; } = true;

    public GraphPointSpec Clone() => new()
    {
        Label = Label,
        X = X,
        Y = Y,
        ColorHex = ColorHex,
        ShowProjections = ShowProjections,
        IsVisible = IsVisible
    };
}

public sealed class ShapeElement : BoardElement
{
    public ShapeKind ShapeKind { get; set; } = ShapeKind.Rectangle;
    public string StrokeColorHex { get; set; } = "#FF1E40AF";
    public string FillColorHex { get; set; } = "#00000000";
    public double StrokeThickness { get; set; } = 3.0;
    public double Opacity { get; set; } = 1.0;
    public List<InkPoint> ControlPoints { get; set; } = new();
    public double ArcStartAngle { get; set; }
    public double ArcSweepAngle { get; set; } = 180;
    public bool ShowGridNumbers { get; set; } = true;
    public bool IsDashed { get; set; }

    // Type-specific deep geometry & display options
    public bool ShowCenter { get; set; }
    public string CenterLabel { get; set; } = "O";
    public bool ShowRadius { get; set; }
    public int PolygonSides { get; set; } = 6;
    public bool ShowGridLines { get; set; }
    public bool ShowAxisNames { get; set; } = true;
    public bool ShowOriginLabel { get; set; } = true;
    public bool ShowSpecialPoints { get; set; }
    public double AxisPixelsPerUnit { get; set; } = 32.0;
    public bool ShowArrowAtStart { get; set; }
    public string ArrowStartStyle { get; set; } = "None"; // None, Triangle, OpenV, Stealth, Dot, OpenDot, Bar
    public string ArrowEndStyle { get; set; } = "Auto"; // Auto, None, Triangle, OpenV, Stealth, Dot, OpenDot, Bar
    public double ArrowHeadSize { get; set; } = 12.0;
    public string LineDashPattern { get; set; } = "Solid"; // Solid, Dash, Dot, DashDot
    public double CurveBulge { get; set; } = -0.35;

    // Function graph metadata (used when ShapeKind == CoordinateAxis for a plotted graph)
    public List<GraphFunctionSpec> GraphFunctions { get; set; } = new();
    public List<GraphPointSpec> GraphPoints { get; set; } = new();
    public string GraphConnectPointsMode { get; set; } = "None"; // None, Polyline, Smooth, ClosedPolygon
    public string GraphConnectColorHex { get; set; } = "#FF7C3AED";
    public bool AxisUseExplicitBounds { get; set; }
    public double GraphXMin { get; set; } = -6.0;
    public double GraphXMax { get; set; } = 6.0;
    public double AxisYMin { get; set; } = -5.0;
    public double AxisYMax { get; set; } = 5.0;
    public double AxisTickStepX { get; set; } = 1.0;
    public double AxisTickStepY { get; set; } = 1.0;
    public double GraphCurveThickness { get; set; } = 3.2;
    public bool GraphCurveDashed { get; set; }

    public override BoardElement Clone(bool newId = false) => new ShapeElement
    {
        Id = newId ? Guid.NewGuid() : Id,
        X = X,
        Y = Y,
        Width = Width,
        Height = Height,
        RotationDegrees = RotationDegrees,
        ZIndex = ZIndex,
        RevealOrder = RevealOrder,
        IsLocked = IsLocked,
        GroupId = GroupId,
        ShapeKind = ShapeKind,
        StrokeColorHex = StrokeColorHex,
        FillColorHex = FillColorHex,
        StrokeThickness = StrokeThickness,
        Opacity = Opacity,
        ControlPoints = new List<InkPoint>(ControlPoints),
        ArcStartAngle = ArcStartAngle,
        ArcSweepAngle = ArcSweepAngle,
        ShowGridNumbers = ShowGridNumbers,
        IsDashed = IsDashed,
        ShowCenter = ShowCenter,
        CenterLabel = CenterLabel,
        ShowRadius = ShowRadius,
        PolygonSides = PolygonSides,
        ShowGridLines = ShowGridLines,
        ShowAxisNames = ShowAxisNames,
        ShowOriginLabel = ShowOriginLabel,
        ShowSpecialPoints = ShowSpecialPoints,
        AxisPixelsPerUnit = AxisPixelsPerUnit,
        ShowArrowAtStart = ShowArrowAtStart,
        ArrowStartStyle = ArrowStartStyle,
        ArrowEndStyle = ArrowEndStyle,
        ArrowHeadSize = ArrowHeadSize,
        LineDashPattern = LineDashPattern,
        CurveBulge = CurveBulge,
        GraphFunctions = GraphFunctions.Select(f => f.Clone()).ToList(),
        GraphPoints = GraphPoints.Select(p => p.Clone()).ToList(),
        GraphConnectPointsMode = GraphConnectPointsMode,
        GraphConnectColorHex = GraphConnectColorHex,
        AxisUseExplicitBounds = AxisUseExplicitBounds,
        GraphXMin = GraphXMin,
        GraphXMax = GraphXMax,
        AxisYMin = AxisYMin,
        AxisYMax = AxisYMax,
        AxisTickStepX = AxisTickStepX,
        AxisTickStepY = AxisTickStepY,
        GraphCurveThickness = GraphCurveThickness,
        GraphCurveDashed = GraphCurveDashed
    };
}

public sealed class TextElement : BoardElement
{
    public string Text { get; set; } = "Nhập văn bản...";
    public string FontFamily { get; set; } = "Segoe UI";
    public double FontSize { get; set; } = 24;
    public string ColorHex { get; set; } = "#FF111827";
    public string BackgroundHex { get; set; } = "#00FFFFFF";
    public bool IsBold { get; set; }
    public bool IsItalic { get; set; }
    public bool IsUnderline { get; set; }
    public string Alignment { get; set; } = "Left"; // Left, Center, Right

    public override BoardElement Clone(bool newId = false) => new TextElement
    {
        Id = newId ? Guid.NewGuid() : Id,
        X = X,
        Y = Y,
        Width = Width,
        Height = Height,
        RotationDegrees = RotationDegrees,
        ZIndex = ZIndex,
        RevealOrder = RevealOrder,
        IsLocked = IsLocked,
        GroupId = GroupId,
        Text = Text,
        FontFamily = FontFamily,
        FontSize = FontSize,
        ColorHex = ColorHex,
        BackgroundHex = BackgroundHex,
        IsBold = IsBold,
        IsItalic = IsItalic,
        IsUnderline = IsUnderline,
        Alignment = Alignment
    };
}

public sealed class MathElement : BoardElement
{
    public string Latex { get; set; } = @"x = \frac{-b \pm \sqrt{b^2 - 4ac}}{2a}";
    public double FontSize { get; set; } = 30;
    public string ColorHex { get; set; } = "#FF111827";

    public override BoardElement Clone(bool newId = false) => new MathElement
    {
        Id = newId ? Guid.NewGuid() : Id,
        X = X,
        Y = Y,
        Width = Width,
        Height = Height,
        RotationDegrees = RotationDegrees,
        ZIndex = ZIndex,
        RevealOrder = RevealOrder,
        IsLocked = IsLocked,
        GroupId = GroupId,
        Latex = Latex,
        FontSize = FontSize,
        ColorHex = ColorHex
    };
}

public sealed class ImageElement : BoardElement
{
    public string? SourcePath { get; set; }
    public string? Base64PngData { get; set; }
    public string? SvgContent { get; set; }
    public double Opacity { get; set; } = 1.0;

    public override BoardElement Clone(bool newId = false) => new ImageElement
    {
        Id = newId ? Guid.NewGuid() : Id,
        X = X,
        Y = Y,
        Width = Width,
        Height = Height,
        RotationDegrees = RotationDegrees,
        ZIndex = ZIndex,
        RevealOrder = RevealOrder,
        IsLocked = IsLocked,
        GroupId = GroupId,
        SourcePath = SourcePath,
        Base64PngData = Base64PngData,
        SvgContent = SvgContent,
        Opacity = Opacity
    };
}

public sealed class PdfPageElement : BoardElement
{
    public string SourcePdfPath { get; set; } = string.Empty;
    public int PageNumber { get; set; } = 1;
    public string? CachedPagePngBase64 { get; set; }

    public override BoardElement Clone(bool newId = false) => new PdfPageElement
    {
        Id = newId ? Guid.NewGuid() : Id,
        X = X,
        Y = Y,
        Width = Width,
        Height = Height,
        RotationDegrees = RotationDegrees,
        ZIndex = ZIndex,
        RevealOrder = RevealOrder,
        IsLocked = IsLocked,
        GroupId = GroupId,
        SourcePdfPath = SourcePdfPath,
        PageNumber = PageNumber,
        CachedPagePngBase64 = CachedPagePngBase64
    };
}

public sealed class VideoElement : BoardElement
{
    public string SourcePath { get; set; } = string.Empty;
    public string Title { get; set; } = "Video bài giảng";

    public override BoardElement Clone(bool newId = false) => new VideoElement
    {
        Id = newId ? Guid.NewGuid() : Id,
        X = X,
        Y = Y,
        Width = Width,
        Height = Height,
        RotationDegrees = RotationDegrees,
        ZIndex = ZIndex,
        RevealOrder = RevealOrder,
        IsLocked = IsLocked,
        GroupId = GroupId,
        SourcePath = SourcePath,
        Title = Title
    };
}

public sealed class MaskCurtainElement : BoardElement
{
    public string CoverColorHex { get; set; } = "#FF1E293B";
    public string Label { get; set; } = "Nhấn để lật mở đáp án";
    public bool IsRevealed { get; set; }

    public override BoardElement Clone(bool newId = false) => new MaskCurtainElement
    {
        Id = newId ? Guid.NewGuid() : Id,
        X = X,
        Y = Y,
        Width = Width,
        Height = Height,
        RotationDegrees = RotationDegrees,
        ZIndex = ZIndex,
        RevealOrder = RevealOrder,
        IsLocked = IsLocked,
        GroupId = GroupId,
        CoverColorHex = CoverColorHex,
        Label = Label,
        IsRevealed = IsRevealed
    };
}

public sealed class Solid3DEdgeStyle
{
    public string? ColorHex { get; set; }
    public double? Thickness { get; set; }
    /// <summary>null = tự động theo góc 3D, true = luôn nét đứt, false = luôn nét liền</summary>
    public bool? DashOverride { get; set; }

    public Solid3DEdgeStyle Clone() => new()
    {
        ColorHex = ColorHex,
        Thickness = Thickness,
        DashOverride = DashOverride
    };
}

public sealed class Solid3DElement : BoardElement
{
    public Solid3DKind SolidKind { get; set; } = Solid3DKind.PyramidSquareRegular;
    public double YawDegrees { get; set; } = 28.0;
    public double PitchDegrees { get; set; } = 22.0;
    public double RollDegrees { get; set; } = 0.0;
    public string StrokeColorHex { get; set; } = "#FF1E293B";
    public string FillColorHex { get; set; } = "#123B82F6";
    public double StrokeThickness { get; set; } = 2.6;
    public double Opacity { get; set; } = 1.0;
    public bool ShowLabels { get; set; } = true;
    public bool ShowAuxiliaryLines { get; set; } = true;
    public Dictionary<string, Solid3DEdgeStyle> EdgeStyles { get; set; } = new();
    public Dictionary<string, string> LabelOverrides { get; set; } = new();
    public HashSet<string> HiddenLabels { get; set; } = new();
    public HashSet<string> HiddenEdges { get; set; } = new();

    public override BoardElement Clone(bool newId = false) => new Solid3DElement
    {
        Id = newId ? Guid.NewGuid() : Id,
        X = X,
        Y = Y,
        Width = Width,
        Height = Height,
        RotationDegrees = RotationDegrees,
        ZIndex = ZIndex,
        RevealOrder = RevealOrder,
        IsLocked = IsLocked,
        GroupId = GroupId,
        SolidKind = SolidKind,
        YawDegrees = YawDegrees,
        PitchDegrees = PitchDegrees,
        RollDegrees = RollDegrees,
        StrokeColorHex = StrokeColorHex,
        FillColorHex = FillColorHex,
        StrokeThickness = StrokeThickness,
        Opacity = Opacity,
        ShowLabels = ShowLabels,
        ShowAuxiliaryLines = ShowAuxiliaryLines,
        EdgeStyles = EdgeStyles.ToDictionary(kv => kv.Key, kv => kv.Value.Clone()),
        LabelOverrides = new Dictionary<string, string>(LabelOverrides),
        HiddenLabels = new HashSet<string>(HiddenLabels),
        HiddenEdges = new HashSet<string>(HiddenEdges)
    };
}
