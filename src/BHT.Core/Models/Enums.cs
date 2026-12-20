namespace BHT.Core.Models;

public enum PenType
{
    Regular = 0,
    Fountain = 1,
    Highlighter = 2,
    Marker = 3,
    Pencil = 4,
    Calligraphy = 5,
    LaserPointer = 6
}

public enum EraserMode
{
    PartialPoint = 0,
    WholeStroke = 1,
    RegionLasso = 2,
    ClearAll = 3
}

public enum ActiveTool
{
    Pen = 0,
    Eraser = 1,
    Select = 2,
    HandPan = 3,
    Text = 4,
    Shape = 5,
    GeometryInstrument = 6,
    BeautifyLasso = 7,
    CurtainMask = 8
}

public enum ShapeKind
{
    Line = 0,
    DashedLine = 1,
    Arrow = 2,
    Circle = 3,
    Ellipse = 4,
    Square = 5,
    Rectangle = 6,
    Triangle = 7,
    Polygon = 8,
    Curve = 9,
    CircularArc = 10,
    CoordinateAxis = 11
}

public enum InstrumentKind
{
    Ruler = 0,
    Protractor = 1,
    Compass = 2,
    SetSquare3060 = 3,
    SetSquare45 = 4
}

public enum BoardBackgroundStyle
{
    Whiteboard = 0,
    Blackboard = 1,
    LinedPaper = 2,
    SquareGrid = 3,
    PrimaryGrid = 4,
    DottedPaper = 5,
    Custom = 6
}

public enum AppTheme
{
    Light = 0,
    Dark = 1,
    Presentation = 2
}

public enum BeautifyMode
{
    Light = 0,
    Standard = 1,
    TeacherBoard = 2,
    NeatAligned = 3,
    HandwritingToText = 4
}

public enum Solid3DKind
{
    PyramidSquareRegular = 0,
    PyramidSquarePerpSA = 1,
    PyramidTriangleRegular = 2,
    Cuboid = 3,
    TriangularPrism = 4,
    Cone = 5,
    Cylinder = 6,
    Sphere = 7
}
