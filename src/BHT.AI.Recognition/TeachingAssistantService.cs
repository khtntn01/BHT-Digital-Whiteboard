using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media.Imaging;
using BHT.AI.Handwriting;
using BHT.Core.Models;
using BHT.DrawingTools;

namespace BHT.AI.Recognition;

public sealed record AiPromptResponse(
    string AnswerText,
    List<BoardElement> DrawnElements,
    string ActionSummary);

public sealed class TeachingAssistantService
{
    private readonly VietnameseHandwritingRecognizer _hwr = new();
    private readonly ImageProblemAnalyzer _imageAnalyzer = new();

    private static readonly (string[] Keywords, string Title, string Explanation)[] KnowledgeBase =
    {
        (new[] { "pytago", "a^2 + b^2", "a² + b²", "tam giác vuông" },
         "Định lý Pytago (Toán THCS)",
         "Trong một tam giác vuông, bình phương cạnh huyền bằng tổng bình phương hai cạnh góc vuông: c² = a² + b² (với c là cạnh huyền; a, b là hai cạnh góc vuông). Dùng để tính độ dài cạnh còn lại hoặc kiểm tra tam giác vuông."),

        (new[] { "b^2 - 4ac", "delta", "phương trình bậc", "ax^2" },
         "Công thức nghiệm phương trình bậc hai",
         "Với phương trình ax² + bx + c = 0 (a ≠ 0), biệt thức Δ = b² - 4ac quyết định số nghiệm: Δ > 0 có 2 nghiệm phân biệt x₁,₂ = (-b ± √Δ)/(2a); Δ = 0 có nghiệm kép x = -b/(2a); Δ < 0 vô nghiệm thực."),

        (new[] { "u/r", "định luật ôm", "cường độ dòng điện", "i = " },
         "Định luật Ôm (Vật lý THCS)",
         "Cường độ dòng điện chạy qua dây dẫn tỉ lệ thuận với hiệu điện thế đặt vào hai đầu dây và tỉ lệ nghịch với điện trở của dây: I = U / R. Đơn vị: I (Ampe - A), U (Vôn - V), R (Ôm - Ω)."),

        (new[] { "v = s/t", "vận tốc", "quãng đường" },
         "Công thức Vận tốc & Chuyển động đều (Vật lý)",
         "Vận tốc đo độ nhanh chậm của chuyển động: v = s / t, trong đó s là quãng đường đi được (m hoặc km) và t là thời gian (s hoặc h)."),

        (new[] { "p = f/s", "áp suất" },
         "Công thức Áp suất (Vật lý)",
         "Áp suất được tính bằng độ lớn của áp lực trên một đơn vị diện tích bị ép: p = F / S (đơn vị Pascal: Pa = N/m²)."),

        (new[] { "h2so4", "naoh", "phản ứng", "hóa học", "n = m/m" },
         "Kiến thức Phản ứng Hóa học & Số mol (Hóa học THCS)",
         "• Định luật bảo toàn khối lượng: Tổng khối lượng các chất tham gia bằng tổng khối lượng các sản phẩm.\n• Công thức tính số mol: n = m / M (với m là khối lượng gam, M là khối lượng mol g/mol)."),

        (new[] { "khúc xạ", "ánh sáng", "thấu kính" },
         "Hiện tượng Khúc xạ ánh sáng & Thấu kính (Vật lý 9)",
         "Khúc xạ ánh sáng là hiện tượng tia sáng truyền từ môi trường trong suốt này sang môi trường trong suốt khác bị gãy khúc tại mặt phân cách. Thấu kính hội tụ cho chùm tia ló hội tụ tại tiêu điểm F.")
    };

    public async Task<string> ExtractBoardTextContentAsync(BoardPage page)
    {
        var sb = new StringBuilder();
        foreach (var el in page.Elements)
        {
            if (el is TextElement te && !string.IsNullOrWhiteSpace(te.Text))
                sb.AppendLine(te.Text.Trim());
            else if (el is MathElement me && !string.IsNullOrWhiteSpace(me.Latex))
                sb.AppendLine($"[Công thức] {me.Latex}");
        }

        if (page.Strokes.Count > 0)
        {
            string recognized = await _hwr.RecognizeAsync(page.Strokes);
            if (!string.IsNullOrWhiteSpace(recognized))
                sb.AppendLine($"[Chữ viết tay nhận diện] {recognized}");
        }

        return sb.ToString().Trim();
    }

    public async Task<string> SummarizeBoardAsync(BoardDocument doc)
    {
        var page = doc.ActivePage;
        string extracted = await ExtractBoardTextContentAsync(page);
        var mathCount = page.Elements.OfType<MathElement>().Count();
        var shapeCount = page.Elements.OfType<ShapeElement>().Count();
        var pdfCount = page.Elements.OfType<PdfPageElement>().Count();

        var sb = new StringBuilder();
        sb.AppendLine($"📌 TÓM TẮT NỘI DUNG BẢNG — {doc.Title} ({page.Title})");
        sb.AppendLine(new string('─', 48));
        sb.AppendLine($"• Thống kê: {page.Strokes.Count} nét viết tay, {mathCount} công thức toán, {shapeCount} hình học, {pdfCount} trang PDF.");

        if (string.IsNullOrWhiteSpace(extracted))
        {
            sb.AppendLine("• Nội dung văn bản trên bảng hiện đang trống hoặc chỉ có hình vẽ phác thảo.");
            return sb.ToString();
        }

        var lines = extracted.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.Trim())
            .Distinct()
            .ToList();

        sb.AppendLine("\n📖 Ý chính & Công thức trên bảng:");
        foreach (var line in lines.Take(10))
            sb.AppendLine($"  - {line}");

        return sb.ToString();
    }

    public async Task<string> GenerateLessonQuestionsAsync(BoardDocument doc)
    {
        string extracted = await ExtractBoardTextContentAsync(doc.ActivePage);
        var mathElements = doc.ActivePage.Elements.OfType<MathElement>().ToList();
        var sb = new StringBuilder();

        sb.AppendLine($"📝 BỘ CÂU HỎI ÔN TẬP TỪ BÀI GIẢNG ({doc.ActivePage.Title})");
        sb.AppendLine(new string('─', 48));

        int qNum = 1;
        string lower = extracted.ToLowerInvariant();

        if (lower.Contains("pytago") || lower.Contains("a² + b²") || lower.Contains("a^2 + b^2"))
        {
            sb.AppendLine($"Câu {qNum++} (Trắc nghiệm): Cho tam giác ABC vuông tại A có AB = 3 cm, AC = 4 cm. Độ dài cạnh huyền BC là:");
            sb.AppendLine("   A. 5 cm    B. 6 cm    C. 7 cm    D. 25 cm   (Đáp án: A)");
        }
        if (lower.Contains("b^2 - 4ac") || lower.Contains("phương trình"))
        {
            sb.AppendLine($"Câu {qNum++} (Trắc nghiệm): Phương trình x² - 5x + 6 = 0 có tập nghiệm là:");
            sb.AppendLine("   A. {1; 6}    B. {2; 3}    C. {-2; -3}    D. Vô nghiệm   (Đáp án: B)");
        }
        if (lower.Contains("u/r") || lower.Contains("định luật ôm"))
        {
            sb.AppendLine($"Câu {qNum++} (Trắc nghiệm): Đặt hiệu điện thế U = 12V vào hai đầu điện trở R = 4Ω. Cường độ dòng điện I bằng:");
            sb.AppendLine("   A. 48 A    B. 8 A    C. 3 A    D. 0,33 A   (Đáp án: C)");
        }

        foreach (var me in mathElements.Take(2))
        {
            sb.AppendLine($"Câu {qNum++} (Tự luận): Hãy nêu ý nghĩa từng đại lượng trong công thức: {me.Latex} và lấy 1 ví dụ áp dụng.");
        }

        var textSnippets = doc.ActivePage.Elements.OfType<TextElement>()
            .Select(t => t.Text.Trim())
            .Where(t => t.Length > 10)
            .Take(2)
            .ToList();

        foreach (var snippet in textSnippets)
        {
            sb.AppendLine($"Câu {qNum++} (Câu hỏi gợi mở): Dựa vào nội dung \"{snippet}\", hãy giải thích tại sao và trình bày các bước vận dụng.");
        }

        if (qNum == 1)
        {
            sb.AppendLine("Câu 1 (Kiểm tra bài cũ): Hãy phát biểu định nghĩa và viết công thức trọng tâm vừa học trên bảng.");
            sb.AppendLine("Câu 2 (Vận dụng): Nêu một ví dụ thực tế minh họa cho kiến thức của tiết học hôm nay.");
        }

        return sb.ToString();
    }

    public string ExplainFormulaOrConcept(string queryOrBoardContent)
    {
        if (string.IsNullOrWhiteSpace(queryOrBoardContent))
            return "Hãy nhập công thức hoặc chọn nội dung trên bảng để AI giải thích chi tiết.";

        string lower = queryOrBoardContent.ToLowerInvariant();
        var sb = new StringBuilder();
        bool matched = false;

        foreach (var (keywords, title, explanation) in KnowledgeBase)
        {
            if (keywords.Any(k => lower.Contains(k)))
            {
                matched = true;
                sb.AppendLine($"💡 {title}");
                sb.AppendLine(explanation);
                sb.AppendLine();
            }
        }

        if (!matched)
        {
            sb.AppendLine("🔍 PHÂN TÍCH BIỂU THỨC / KHÁI NIỆM:");
            sb.AppendLine($"• Nội dung phân tích: {queryOrBoardContent.Trim()}");
            if (queryOrBoardContent.Contains('='))
                sb.AppendLine("• Đây là một đẳng thức / phương trình liên hệ giữa vế trái và vế phải. Khi giảng dạy, giáo viên nên xác định rõ điều kiện xác định của các biến và đơn vị đo đi kèm.");
            if (queryOrBoardContent.Contains(@"\frac"))
                sb.AppendLine("• Biểu thức có dạng phân số (tỉ số): chú ý điều kiện mẫu số khác 0.");
            if (queryOrBoardContent.Contains(@"\sqrt"))
                sb.AppendLine("• Biểu thức chứa căn bậc hai: chú ý điều kiện biểu thức dưới dấu căn ≥ 0.");
        }

        return sb.ToString().Trim();
    }

    /// <summary>
    /// Analyzes a pasted screenshot or photo of a Math/Physics problem via Windows OCR + shape heuristic,
    /// then explains the problem and draws the corresponding 3D/2D/Physics diagram onto the board.
    /// </summary>
    public async Task<AiPromptResponse> AnalyzeImageAndDrawAsync(
        BitmapSource image,
        string? userPrompt,
        BoardDocument doc,
        double spawnX,
        double spawnY,
        string colorHex = "#FF1D4ED8")
    {
        var imgRes = await _imageAnalyzer.AnalyzeAsync(image);
        string combined = string.Join(" ", new[] { userPrompt?.Trim(), imgRes.ExtractedText, imgRes.ShapeHint }
            .Where(s => !string.IsNullOrWhiteSpace(s)));

        if (string.IsNullOrWhiteSpace(combined))
        {
            return new AiPromptResponse(
                "🖼 Không đọc được chữ rõ nét từ ảnh chụp và chưa nhận ra mẫu hình đặc trưng. Thầy/Cô có thể gõ thêm vài từ khóa mô tả (ví dụ: \"Hình chóp S.ABCD\", \"Tam giác vuông ABC\", \"Mạch điện song song\") rồi gửi lại.",
                new List<BoardElement>(),
                "Phân tích ảnh chưa đủ dữ liệu");
        }

        var response = await AskAiAndDrawAsync(combined, doc, spawnX, spawnY, colorHex);
        string ocrPreview = string.IsNullOrWhiteSpace(imgRes.ExtractedText)
            ? "(Nhận dạng theo cấu trúc hình ảnh)"
            : $"📄 Nội dung đọc từ ảnh:\n\"{imgRes.ExtractedText}\"";

        return new AiPromptResponse(
            $"{ocrPreview}\n\n{response.AnswerText}",
            response.DrawnElements,
            response.ActionSummary);
    }

    /// <summary>
    /// Interactive AI assistant for teacher prompts: answers questions, solves equations,
    /// AND draws requested 3D solid geometry, 2D plane geometry, function graphs (y = f(x)), or Physics diagrams.
    /// </summary>
    public async Task<AiPromptResponse> AskAiAndDrawAsync(
        string prompt,
        BoardDocument doc,
        double spawnX,
        double spawnY,
        string colorHex = "#FF1D4ED8")
    {
        if (string.IsNullOrWhiteSpace(prompt))
            return new AiPromptResponse("Vui lòng nhập hoặc dán đề bài / ảnh chụp (ví dụ: \"Cho hình chóp S.ABCD\", \"Tam giác ABC vuông tại A, đường cao AH\", \"Vẽ đồ thị y = x^2\", \"Vẽ mạch điện song song\").", new List<BoardElement>(), "Trống");

        string trimmed = prompt.Trim();
        string lower = trimmed.ToLowerInvariant();
        var drawn = new List<BoardElement>();

        // 1. Function Graph Request: "vẽ đồ thị y = ..." or contains "y =" / "đồ thị"
        if (lower.Contains("đồ thị") || Regex.IsMatch(lower, @"y\s*=\s*[0-9x\-\+\*/\^\(\)\.a-z]+"))
        {
            var eqMatch = Regex.Match(trimmed, @"y\s*=\s*[^\n,;]+", RegexOptions.IgnoreCase);
            string eq = eqMatch.Success ? eqMatch.Value.Trim() : "y = x^2";
            drawn.AddRange(FunctionGraphBuilder.BuildGraphElements(eq, spawnX, spawnY, 460, 380, 6.0, colorHex, 3.0));
            return new AiPromptResponse(
                $"📈 Đã vẽ đồ thị hàm số **{eq}** trên hệ trục tọa độ Oxy.",
                drawn,
                $"Vẽ đồ thị {eq}");
        }

        // 2. 3D Solid Geometry (Hình học không gian) - matches full exercise statements too!
        if (lower.Contains("hình chóp") || lower.Contains("s.abcd") || lower.Contains("tứ diện") || lower.Contains("s.abc"))
        {
            bool isTri = lower.Contains("tam giác") || lower.Contains("tứ diện") || (lower.Contains("s.abc") && !lower.Contains("s.abcd"));
            bool saPerp = lower.Contains("sa vuông") || lower.Contains("sa ⊥") || lower.Contains("sa perpendicular");
            var kind = isTri
                ? DiagramKind.PyramidTriangleRegular
                : (saPerp ? DiagramKind.PyramidSquarePerpEdge : DiagramKind.PyramidSquareRegular);
            drawn.AddRange(GeometryAndPhysicsDiagramBuilder.Build(kind, spawnX, spawnY, 1.0, colorHex));
            string desc = isTri
                ? "Hình chóp tam giác / Tứ diện S.ABC (nét khuất AC, trọng tâm G, đường cao SG vuông góc đáy)"
                : (saPerp ? "Hình chóp S.ABCD có SA ⊥ (ABCD) (đầy đủ nét khuất SA, AD, AB & ký hiệu góc vuông)"
                          : "Hình chóp tứ giác đều S.ABCD (đầy đủ nét khuất, tâm O & đường cao SO ⊥ đáy)");
            return new AiPromptResponse($"📐 Đã phân tích đề và vẽ chuẩn hình không gian: **{desc}**.", drawn, "Vẽ hình chóp 3D");
        }
        if (lower.Contains("hình nón") || lower.Contains("mặt nón"))
        {
            drawn.AddRange(GeometryAndPhysicsDiagramBuilder.Build(DiagramKind.Cone, spawnX, spawnY, 1.0, colorHex));
            return new AiPromptResponse("🔺 Đã vẽ **Hình nón** (đỉnh S, tâm O, bán kính đáy r, đường cao h, đường sinh l với cung khuất nét đứt).", drawn, "Vẽ hình nón 3D");
        }
        if (lower.Contains("hình trụ") || lower.Contains("mặt trụ"))
        {
            drawn.AddRange(GeometryAndPhysicsDiagramBuilder.Build(DiagramKind.Cylinder, spawnX, spawnY, 1.0, colorHex));
            return new AiPromptResponse("🛢 Đã vẽ **Hình trụ** (hai đáy elip chuẩn phối cảnh, cung khuất nét đứt, trục OO', chiều cao h, bán kính r).", drawn, "Vẽ hình trụ 3D");
        }
        if (lower.Contains("hình cầu") || lower.Contains("mặt cầu"))
        {
            drawn.AddRange(GeometryAndPhysicsDiagramBuilder.Build(DiagramKind.Sphere, spawnX, spawnY, 1.0, colorHex));
            return new AiPromptResponse("🌐 Đã vẽ **Hình cầu / Mặt cầu** (tâm O, bán kính R, đường tròn lớn nét liền + nét đứt chuẩn 3D).", drawn, "Vẽ hình cầu 3D");
        }
        if (lower.Contains("lăng trụ"))
        {
            drawn.AddRange(GeometryAndPhysicsDiagramBuilder.Build(DiagramKind.TriangularPrism, spawnX, spawnY, 1.0, colorHex));
            return new AiPromptResponse("🔷 Đã vẽ **Hình lăng trụ đứng tam giác ABC.A'B'C'** (có cạnh khuất AC nét đứt).", drawn, "Vẽ lăng trụ 3D");
        }
        if (lower.Contains("lập phương") || lower.Contains("hình hộp"))
        {
            drawn.AddRange(GeometryAndPhysicsDiagramBuilder.Build(DiagramKind.Cuboid, spawnX, spawnY, 1.0, colorHex));
            return new AiPromptResponse("🧊 Đã vẽ **Hình lập phương / Hình hộp chữ nhật ABCD.A'B'C'D'** (các cạnh khuất tại A vẽ nét đứt).", drawn, "Vẽ hình hộp 3D");
        }

        // 3. 2D Plane Geometry Problems (Hình học phẳng kèm ký hiệu & đường phụ)
        if (lower.Contains("tam giác") && (lower.Contains("vuông") || lower.Contains("đường cao")))
        {
            drawn.AddRange(GeometryAndPhysicsDiagramBuilder.Build(DiagramKind.RightTriangleAltitude, spawnX, spawnY, 1.0, colorHex));
            return new AiPromptResponse("📐 Đã vẽ **ΔABC vuông tại A kèm đường cao AH** (ký hiệu vuông góc chuẩn tại A và H).", drawn, "Vẽ tam giác vuông & đường cao");
        }
        if (lower.Contains("tam giác cân") || lower.Contains("tam giác đều"))
        {
            drawn.AddRange(GeometryAndPhysicsDiagramBuilder.Build(DiagramKind.IsoscelesTriangle, spawnX, spawnY, 1.0, colorHex));
            return new AiPromptResponse("📐 Đã vẽ **ΔABC cân/đều kèm đường cao AH**.", drawn, "Vẽ tam giác cân/đều");
        }
        if (lower.Contains("hình thang"))
        {
            drawn.AddRange(GeometryAndPhysicsDiagramBuilder.Build(DiagramKind.Trapezoid, spawnX, spawnY, 1.0, colorHex));
            return new AiPromptResponse("📐 Đã vẽ **Hình thang ABCD** (đáy nhỏ AB // đáy lớn CD, đường cao AH).", drawn, "Vẽ hình thang");
        }
        if (lower.Contains("hình bình hành"))
        {
            drawn.AddRange(GeometryAndPhysicsDiagramBuilder.Build(DiagramKind.Parallelogram, spawnX, spawnY, 1.0, colorHex));
            return new AiPromptResponse("📐 Đã vẽ **Hình bình hành ABCD** kèm hai đường chéo AC, BD cắt nhau tại O.", drawn, "Vẽ hình bình hành");
        }
        if (lower.Contains("hình thoi"))
        {
            drawn.AddRange(GeometryAndPhysicsDiagramBuilder.Build(DiagramKind.Rhombus, spawnX, spawnY, 1.0, colorHex));
            return new AiPromptResponse("💎 Đã vẽ **Hình thoi ABCD** kèm hai đường chéo vuông góc tại O.", drawn, "Vẽ hình thoi");
        }
        if (lower.Contains("tiếp tuyến"))
        {
            drawn.AddRange(GeometryAndPhysicsDiagramBuilder.Build(DiagramKind.CircleWithTangents, spawnX, spawnY, 1.0, colorHex));
            return new AiPromptResponse("⭕ Đã vẽ **Đường tròn (O) và hai tiếp tuyến MA, MB** (kèm bán kính vuông góc tiếp tuyến tại A, B).", drawn, "Vẽ đường tròn & tiếp tuyến");
        }
        if (lower.Contains("dây cung") || (lower.Contains("đường tròn") && lower.Contains("khoảng cách")))
        {
            drawn.AddRange(GeometryAndPhysicsDiagramBuilder.Build(DiagramKind.CircleWithChord, spawnX, spawnY, 1.0, colorHex));
            return new AiPromptResponse("⭕ Đã vẽ **Đường tròn (O) có dây cung AB và OH ⊥ AB**.", drawn, "Vẽ đường tròn & dây cung");
        }

        // 4. Physics Diagram Requests (Extended)
        if (lower.Contains("song song") && (lower.Contains("mạch") || lower.Contains("điện trở") || lower.Contains("r1")))
        {
            drawn.AddRange(GeometryAndPhysicsDiagramBuilder.Build(DiagramKind.ParallelCircuit, spawnX, spawnY, 1.0, colorHex));
            return new AiPromptResponse("⚡ Đã vẽ **Sơ đồ mạch điện mắc song song** (Nguồn, R₁ // R₂, công thức I = I₁ + I₂).", drawn, "Vẽ mạch song song");
        }
        if (lower.Contains("nối tiếp") && (lower.Contains("mạch") || lower.Contains("điện trở") || lower.Contains("r1")))
        {
            drawn.AddRange(GeometryAndPhysicsDiagramBuilder.Build(DiagramKind.SeriesCircuit, spawnX, spawnY, 1.0, colorHex));
            return new AiPromptResponse("⚡ Đã vẽ **Sơ đồ mạch điện mắc nối tiếp** (Nguồn, Bóng đèn, Điện trở R).", drawn, "Vẽ mạch nối tiếp");
        }
        if (lower.Contains("mạch điện") || lower.Contains("điện trở") || lower.Contains("bóng đèn"))
        {
            drawn.AddRange(PhysicsDiagramBuilder.BuildPhysicsSymbol(PhysicsSymbolKind.CircuitComplete, spawnX, spawnY, 1.0));
            return new AiPromptResponse("⚡ Đã vẽ sơ đồ mạch điện chuẩn Vật lý THCS (Nguồn pin, Bóng đèn, Điện trở R).", drawn, "Vẽ mạch điện");
        }
        if (lower.Contains("đòn bẩy") || lower.Contains("cánh tay đòn"))
        {
            drawn.AddRange(GeometryAndPhysicsDiagramBuilder.Build(DiagramKind.Lever, spawnX, spawnY, 1.0, colorHex));
            return new AiPromptResponse("⚖ Đã vẽ **Mô hình Đòn bẩy** (điểm tựa O, hai lực F₁, F₂ và cánh tay đòn d₁, d₂).", drawn, "Vẽ đòn bẩy");
        }
        if (lower.Contains("ròng rọc"))
        {
            drawn.AddRange(GeometryAndPhysicsDiagramBuilder.Build(DiagramKind.Pulley, spawnX, spawnY, 1.0, colorHex));
            return new AiPromptResponse("⚙ Đã vẽ **Sơ đồ Ròng rọc** nâng vật nặng m (kèm vector P và lực kéo F).", drawn, "Vẽ ròng rọc");
        }
        if (lower.Contains("khúc xạ"))
        {
            drawn.AddRange(GeometryAndPhysicsDiagramBuilder.Build(DiagramKind.LightRefraction, spawnX, spawnY, 1.0, colorHex));
            return new AiPromptResponse("🔆 Đã vẽ **Sơ đồ Khúc xạ ánh sáng** qua mặt phân cách (tia tới SI, pháp tuyến NN', tia khúc xạ IR, góc i, r).", drawn, "Vẽ khúc xạ ánh sáng");
        }
        if (lower.Contains("phản xạ"))
        {
            drawn.AddRange(GeometryAndPhysicsDiagramBuilder.Build(DiagramKind.LightReflection, spawnX, spawnY, 1.0, colorHex));
            return new AiPromptResponse("🔆 Đã vẽ **Sơ đồ Phản xạ ánh sáng** (tia tới SI, pháp tuyến NN', tia phản xạ IR, i = i').", drawn, "Vẽ phản xạ ánh sáng");
        }
        if ((lower.Contains("phân kỳ") || lower.Contains("phân kì")) && lower.Contains("thấu kính"))
        {
            drawn.AddRange(PhysicsDiagramBuilder.BuildPhysicsSymbol(PhysicsSymbolKind.DivergingLens, spawnX, spawnY, 1.0));
            return new AiPromptResponse("🔍 Đã vẽ sơ đồ Thấu kính phân kỳ (rìa dày hai mặt lõm, không mũi tên) kèm quang tâm O và tiêu điểm F, F'.", drawn, "Vẽ thấu kính phân kỳ");
        }
        if (lower.Contains("vật sáng") || lower.Contains("tạo ảnh") || (lower.Contains("thấu kính") && lower.Contains("ab")))
        {
            drawn.AddRange(GeometryAndPhysicsDiagramBuilder.Build(DiagramKind.LensObjectImage, spawnX, spawnY, 1.0, colorHex));
            return new AiPromptResponse("🔍 Đã vẽ **Vật sáng AB qua Thấu kính hội tụ tạo ảnh thật A'B'** (đủ hai tia sáng đặc biệt và tiêu điểm F, F').", drawn, "Vẽ tạo ảnh thấu kính");
        }
        if (lower.Contains("bình thông nhau") || lower.Contains("áp suất chất lỏng"))
        {
            drawn.AddRange(GeometryAndPhysicsDiagramBuilder.Build(DiagramKind.CommunicatingVessels, spawnX, spawnY, 1.0, colorHex));
            return new AiPromptResponse("🧪 Đã vẽ **Bình thông nhau** (mặt thoáng chất lỏng cùng độ cao, p = d·h).", drawn, "Vẽ bình thông nhau");
        }
        if (lower.Contains("thấu kính hội tụ"))
        {
            drawn.AddRange(PhysicsDiagramBuilder.BuildPhysicsSymbol(PhysicsSymbolKind.ConvergingLens, spawnX, spawnY, 1.0));
            return new AiPromptResponse("🔍 Đã vẽ sơ đồ Thấu kính hội tụ kèm trục chính và tiêu điểm F, F'.", drawn, "Vẽ thấu kính hội tụ");
        }
        if (lower.Contains("mặt phẳng nghiêng"))
        {
            drawn.AddRange(PhysicsDiagramBuilder.BuildPhysicsSymbol(PhysicsSymbolKind.InclinedPlane, spawnX, spawnY, 1.0));
            return new AiPromptResponse("📐 Đã vẽ mô hình mặt phẳng nghiêng kèm vector trọng lực P.", drawn, "Vẽ mặt phẳng nghiêng");
        }

        // 5. Generic Math Geometry Drawing Request (supports size parsing like "bán kính 120", "300x180", "cạnh 150")
        if (lower.Contains("vẽ") || lower.Contains("cho hình") || lower.Contains("cho tam giác") || lower.Contains("cho đường tròn") || lower.Contains("cho δ"))
        {
            double parsedW = 220, parsedH = 160;
            var dimMatch = Regex.Match(lower, @"(\d{2,4})\s*[x×\*]\s*(\d{2,4})");
            var singleNum = Regex.Match(lower, @"(?:bán kính|cạnh|kích thước|r\s*=)\s*(\d{2,4})");
            if (dimMatch.Success)
            {
                parsedW = Math.Clamp(double.Parse(dimMatch.Groups[1].Value, CultureInfo.InvariantCulture), 40, 800);
                parsedH = Math.Clamp(double.Parse(dimMatch.Groups[2].Value, CultureInfo.InvariantCulture), 40, 800);
            }
            else if (singleNum.Success)
            {
                double val = Math.Clamp(double.Parse(singleNum.Groups[1].Value, CultureInfo.InvariantCulture), 30, 500);
                parsedW = lower.Contains("bán kính") ? val * 2 : val;
                parsedH = parsedW;
            }

            ShapeKind? shapeKind = null;
            string label = "";
            if (lower.Contains("tròn")) { shapeKind = ShapeKind.Circle; label = "Hình tròn"; parsedH = parsedW; }
            else if (lower.Contains("elip")) { shapeKind = ShapeKind.Ellipse; label = "Hình elip"; }
            else if (lower.Contains("vuông")) { shapeKind = ShapeKind.Square; label = "Hình vuông"; parsedH = parsedW; }
            else if (lower.Contains("chữ nhật")) { shapeKind = ShapeKind.Rectangle; label = "Hình chữ nhật"; }
            else if (lower.Contains("tam giác")) { shapeKind = ShapeKind.Triangle; label = "Tam giác"; }
            else if (lower.Contains("đa giác") || lower.Contains("lục giác")) { shapeKind = ShapeKind.Polygon; label = "Đa giác"; }
            else if (lower.Contains("trục tọa độ") || lower.Contains("oxy")) { shapeKind = ShapeKind.CoordinateAxis; label = "Trục tọa độ Oxy"; parsedW = Math.Max(360, parsedW); parsedH = Math.Max(300, parsedH); }
            else if (lower.Contains("mũi tên")) { shapeKind = ShapeKind.Arrow; label = "Mũi tên"; parsedH = 10; }
            else if (lower.Contains("đường thẳng")) { shapeKind = ShapeKind.Line; label = "Đường thẳng"; parsedH = 4; }

            if (shapeKind.HasValue)
            {
                var sh = ShapeRenderer.CreateFromDrag(
                    shapeKind.Value,
                    new Point(spawnX, spawnY),
                    new Point(spawnX + parsedW, spawnY + parsedH),
                    colorHex, "#00000000", 3.0, false);
                drawn.Add(sh);
                return new AiPromptResponse(
                    $"🔺 Đã vẽ **{label}** (kích thước {Math.Round(sh.Width)} × {Math.Round(sh.Height)} px) lên bảng. Bạn có thể kéo các nút viền để chỉnh kích thước tùy ý.",
                    drawn,
                    $"Vẽ {label}");
            }
        }

        // 4. Quadratic Equation Solver: ax^2 + bx + c = 0
        var quadMatch = Regex.Match(lower.Replace(" ", ""), @"([+-]?\d*\.?\d*)x\^2([+-]\d*\.?\d*)x([+-]\d+\.?\d*)=0");
        if (quadMatch.Success)
        {
            double a = ParseCoeff(quadMatch.Groups[1].Value, 1);
            double b = ParseCoeff(quadMatch.Groups[2].Value, 1);
            double c = double.Parse(quadMatch.Groups[3].Value, CultureInfo.InvariantCulture);
            double delta = b * b - 4 * a * c;
            var ans = new StringBuilder();
            ans.AppendLine($"📐 GIẢI PHƯƠNG TRÌNH: {a}x² + ({b})x + ({c}) = 0");
            ans.AppendLine($"• Δ = b² - 4ac = ({b})² - 4·({a})·({c}) = {delta}");
            if (delta > 0)
            {
                double x1 = (-b + Math.Sqrt(delta)) / (2 * a);
                double x2 = (-b - Math.Sqrt(delta)) / (2 * a);
                ans.AppendLine($"• Vì Δ > 0, phương trình có 2 nghiệm phân biệt: x₁ = {x1:0.###}, x₂ = {x2:0.###}");
            }
            else if (Math.Abs(delta) < 1e-9)
            {
                double x0 = -b / (2 * a);
                ans.AppendLine($"• Vì Δ = 0, phương trình có nghiệm kép: x₁ = x₂ = {x0:0.###}");
            }
            else
            {
                ans.AppendLine("• Vì Δ < 0, phương trình vô nghiệm thực.");
            }
            return new AiPromptResponse(ans.ToString().Trim(), drawn, "Giải phương trình bậc 2");
        }

        // 5. Board Summary / Question Generation / Science Knowledge Answer
        if (lower.Contains("tóm tắt"))
            return new AiPromptResponse(await SummarizeBoardAsync(doc), drawn, "Tóm tắt bảng");

        if (lower.Contains("tạo câu hỏi") || lower.Contains("trắc nghiệm"))
            return new AiPromptResponse(await GenerateLessonQuestionsAsync(doc), drawn, "Tạo câu hỏi");

        string explanation = ExplainFormulaOrConcept(trimmed);
        return new AiPromptResponse(explanation, drawn, "Trả lời câu hỏi AI");
    }

    private static double ParseCoeff(string raw, double defaultVal)
    {
        if (string.IsNullOrEmpty(raw) || raw == "+") return defaultVal;
        if (raw == "-") return -defaultVal;
        return double.TryParse(raw, CultureInfo.InvariantCulture, out double v) ? v : defaultVal;
    }
}
