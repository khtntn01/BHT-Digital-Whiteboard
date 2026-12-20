# Kiến trúc phần mềm BHT Digital Whiteboard

## 1. Công nghệ nền tảng
- **Framework**: .NET 10 (`net10.0-windows10.0.19041.0`), **WPF (Windows Presentation Foundation)**, **Windows Ink RealTimeStylus (`StylusPlugIn`)**, **WinRT Windows Ink Recognition**.
- **Đóng gói**: Ứng dụng Win64 độc lập (`win-x64 --self-contained`) và trình cài đặt native `BHT_Digital_Whiteboard_Setup.exe` (WPF Setup Wizard tích hợp `payload.zip`, tạo shortcut Desktop/Start Menu, liên kết tệp `.bhtwb`, hỗ trợ gỡ cài đặt trong Add/Remove Programs).

## 2. Cấu trúc 10 Module chính
1. **`BHT.Core`**: Mô hình bảng vô hạn (`BoardDocument`, `BoardPage`, `StrokeData`, `InkPoint`, `BoardElement`), phép biến đổi tọa độ `InfiniteCanvasTransform`, `StrokeMath`, và `UndoRedoManager` (Command Pattern).
2. **`BHT.Settings`**: Cấu hình giao diện Sáng/Tối/Trình chiếu, bảng màu tùy chỉnh, bút yêu thích, danh sách học sinh, tham số AI Beautifier và chống tì tay (`SettingsService`).
3. **`BHT.InkEngine`**:
   - `BhtStylusPlugIn`: Thu thập gói dữ liệu bút trực tiếp trên luồng Real-Time Stylus (lực nhấn, độ nghiêng, đầu tẩy đảo ngược, chống tì tay Palm Rejection).
   - `StrokeGeometryBuilder`: 7 loại bút (`Regular`, `Fountain`, `Highlighter`, `Marker`, `Pencil`, `Calligraphy`, `LaserPointer`) với thuật toán nội suy Catmull-Rom/Bezier mượt nét.
   - `PartialEraserEngine`: 4 chế độ tẩy (`PartialPoint` tách đoạn vector chính xác, `WholeStroke`, `RegionLasso`, `ClearAll`).
   - `BoardBackgroundRenderer`: 7 nền bảng (Bảng trắng, Bảng đen, Kẻ ngang, Ô vuông, Ô ly, Chấm, Tùy chỉnh).
4. **`BHT.DocumentManager`**: `ProjectSerializer` (`.bhtwb` nén GZip UTF-8), `AutoSaveService` (tự động lưu + khôi phục sau sự cố), `PageManager` (thêm, xóa, nhân bản, đổi vị trí trang).
5. **`BHT.DrawingTools`**: `ShapeRenderer` (12 hình học + trục tọa độ Oxy), `VirtualInstrumentState` (Thước kẻ bám cạnh, Thước đo góc 180°, Compa vẽ cung tròn, Ê-ke 30/60 & 45°), `SelectionManager` (chọn, di chuyển, co giãn, cắt/sao chép/dán, đổi màu).
6. **`BHT.PdfAndMedia`**: Nhập PDF nhiều trang (`PDFtoImage`), PNG/JPG/SVG (`Svg`), Word `.docx` (`DocumentFormat.OpenXml`), Video (`VideoElement`), Văn bản Unicode & Công thức Toán/Khoa học LaTeX (`WpfMath`), kéo thả tệp trực tiếp từ Explorer.
7. **`BHT.ExportEngine`**: `BoardPageRenderer`, `ImageExportService` (PNG/JPG), `PdfExportService` (xuất PDF đơn trang hoặc toàn tài liệu qua `PdfSharpCore`), `SampleLessonsGenerator`.
8. **`BHT.AI.Handwriting`**: **AI Handwriting Beautifier** xử lý trực tiếp trên dữ liệu vector nét bút (`StrokeGroupingEngine`, `StrokeVectorProcessor`, `HandwritingBeautifierService`) gồm 5 chế độ (Nhẹ, Tiêu chuẩn, Chữ bảng giáo viên, Ngay ngắn, Chuyển thành văn bản), bảo toàn dấu thanh/dấu mũ/dấu móc tiếng Việt, xem trước so sánh Trước/Sau và hoàn nguyên gốc.
9. **`BHT.AI.Recognition`**: Nhận diện hình vẽ tay thành hình học chuẩn (`HandDrawnShapeRecognizer`), biểu thức toán thành LaTeX (`MathExpressionRecognizer`), sơ đồ khoa học (`ScienceDiagramRecognizer`), căn chỉnh tự động (`BoardAutoAligner`), tóm tắt bảng, tạo câu hỏi & giải thích kiến thức THCS ngoại tuyến (`TeachingAssistantService`).
10. **`BHT.Presentation`**: Đồng hồ bấm giờ/đếm ngược (`ClassroomTimerWindow`), chọn ngẫu nhiên học sinh (`StudentPickerWindow`), rèm che nội dung (`MaskCurtainElement`), trình chiếu từng bước (`PresentationRevealController`), và quay video bài giảng chuẩn RIFF MJPEG `.avi` (`MjpegAviWriter`, `LectureRecorderService`).
