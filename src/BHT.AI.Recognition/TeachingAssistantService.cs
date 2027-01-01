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
        string colorHex = "#FF1D4ED8",
        CloudAiConfig? cloudConfig = null)
    {
        if (CloudAiDiagramClient.HasUsableKey(cloudConfig))
        {
            try
            {
                string prompt = string.IsNullOrWhiteSpace(userPrompt)
                    ? "Phân tích hình ảnh bài toán này và vẽ chính xác hình đúng với đề bài (không tự ý thêm nội dung không có trong đề)."
                    : userPrompt.Trim();
                var cloudRes = await CloudAiDiagramClient.GenerateOrEditAsync(prompt, image, null, spawnX, spawnY, cloudConfig!);
                if (cloudRes.HasValue && cloudRes.Value.Elements.Count > 0)
                    return new AiPromptResponse(cloudRes.Value.Summary, cloudRes.Value.Elements, "AI Cloud vẽ từ ảnh");
            }
            catch (Exception ex)
            {
                // Fall back to local OCR + strict parser if cloud call fails, noting error cleanly
                var fallback = await AnalyzeImageLocallyAsync(image, userPrompt, doc, spawnX, spawnY, colorHex);
                return new AiPromptResponse($"⚠ Lỗi API ({ex.Message}) — chuyển sang xử lý cục bộ:\n\n{fallback.AnswerText}", fallback.DrawnElements, fallback.ActionSummary);
            }
        }

        return await AnalyzeImageLocallyAsync(image, userPrompt, doc, spawnX, spawnY, colorHex);
    }

    private async Task<AiPromptResponse> AnalyzeImageLocallyAsync(
        BitmapSource image, string? userPrompt, BoardDocument doc, double spawnX, double spawnY, string colorHex)
    {
        var imgRes = await _imageAnalyzer.AnalyzeAsync(image);
        string combined = string.Join(" ", new[] { userPrompt?.Trim(), imgRes.ExtractedText, imgRes.ShapeHint }
            .Where(s => !string.IsNullOrWhiteSpace(s)));

        if (string.IsNullOrWhiteSpace(combined))
        {
            return new AiPromptResponse(
                "🖼 Không đọc được chữ rõ nét từ ảnh chụp và chưa nhận ra mẫu hình đặc trưng. Thầy/Cô có thể nhập thêm từ khóa hoặc cấu hình Google/OpenAI API Key trong menu ☕ Mời Cafe để nhận diện ảnh chính xác.",
                new List<BoardElement>(),
                "Phân tích ảnh chưa đủ dữ liệu");
        }

        var response = await AskAiAndDrawAsync(combined, doc, spawnX, spawnY, colorHex, null);
        string ocrPreview = string.IsNullOrWhiteSpace(imgRes.ExtractedText)
            ? "(Nhận dạng theo cấu trúc hình ảnh)"
            : $"📄 Nội dung đọc từ ảnh:\n\"{imgRes.ExtractedText}\"";

        return new AiPromptResponse(
            $"{ocrPreview}\n\n{response.AnswerText}",
            response.DrawnElements,
            response.ActionSummary);
    }

    /// <summary>
    /// Interactive AI assistant: draws strictly what the user requests (never adding unrequested captions/elements),
    /// using Cloud AI (Google Gemini / OpenAI latest models) when API key is configured, or strict local parser offline.
    /// </summary>
    public async Task<AiPromptResponse> AskAiAndDrawAsync(
        string prompt,
        BoardDocument doc,
        double spawnX,
        double spawnY,
        string colorHex = "#FF1D4ED8",
        CloudAiConfig? cloudConfig = null)
    {
        if (string.IsNullOrWhiteSpace(prompt))
            return new AiPromptResponse("Vui lòng nhập hoặc dán đề bài / ảnh chụp (ví dụ: \"Cho hình chóp S.ABCD\", \"Tam giác ABC vuông tại A, đường cao AH\", \"Vẽ đồ thị y = x^2\").", new List<BoardElement>(), "Trống");

        string trimmed = prompt.Trim();
        string lower = trimmed.ToLowerInvariant();
        var drawn = new List<BoardElement>();

        if (CloudAiDiagramClient.HasUsableKey(cloudConfig))
        {
            try
            {
                var cloudRes = await CloudAiDiagramClient.GenerateOrEditAsync(trimmed, null, null, spawnX, spawnY, cloudConfig!);
                if (cloudRes.HasValue && (cloudRes.Value.Elements.Count > 0 || !string.IsNullOrWhiteSpace(cloudRes.Value.Summary)))
                    return new AiPromptResponse(cloudRes.Value.Summary, cloudRes.Value.Elements, "AI Cloud vẽ hình");
            }
            catch (Exception ex)
            {
                // Fall back cleanly to strict local parser
                var localFallback = await AskAiLocallyAsync(trimmed, lower, doc, spawnX, spawnY, colorHex, drawn);
                return new AiPromptResponse($"⚠ Lỗi API ({ex.Message}) — dùng bộ vẽ cục bộ:\n\n{localFallback.AnswerText}", localFallback.DrawnElements, localFallback.ActionSummary);
            }
        }

        return await AskAiLocallyAsync(trimmed, lower, doc, spawnX, spawnY, colorHex, drawn);
    }

    /// <summary>
    /// Applies follow-up user edits ("đổi tên A thành M", "tô đỏ cạnh SA", "nét đứt cạnh SB", "ẩn điểm O", "xoay 45 độ")
    /// to the previously AI-drawn elements on the board.
    /// </summary>
    public async Task<AiPromptResponse> EditAiDrawnElementsAsync(
        string editPrompt,
        IReadOnlyList<BoardElement> currentElements,
        double spawnX,
        double spawnY,
        CloudAiConfig? cloudConfig = null)
    {
        if (string.IsNullOrWhiteSpace(editPrompt) || currentElements.Count == 0)
            return new AiPromptResponse("Chưa có hình vừa vẽ hoặc yêu cầu chỉnh sửa đang trống.", new List<BoardElement>(), "Không đổi");

        string trimmed = editPrompt.Trim();
        string lower = trimmed.ToLowerInvariant();

        var updated = currentElements.Select(e => e.Clone(newId: false)).ToList();
        var changes = new List<string>();

        // 1. Rename points/labels: "đổi tên X thành Y" or "đổi X thành Y"
        foreach (Match m in Regex.Matches(trimmed, @"(?:đổi\s+tên|đổi)\s+([A-Za-z0-9'Δ]+)\s+thành\s+([A-Za-z0-9'Δ]+)", RegexOptions.IgnoreCase))
        {
            string from = m.Groups[1].Value.Trim();
            string to = m.Groups[2].Value.Trim();
            foreach (var s3d in updated.OfType<Solid3DElement>())
            {
                s3d.LabelOverrides[from] = to;
                changes.Add($"đổi {from} → {to}");
            }
            foreach (var te in updated.OfType<TextElement>().Where(t => string.Equals(t.Text.Trim(), from, StringComparison.OrdinalIgnoreCase)))
            {
                te.Text = to;
                changes.Add($"đổi {from} → {to}");
            }
            foreach (var sh in updated.OfType<ShapeElement>().Where(s => s.ShowCenter && string.Equals(s.CenterLabel?.Trim(), from, StringComparison.OrdinalIgnoreCase)))
            {
                sh.CenterLabel = to;
                changes.Add($"đổi tâm {from} → {to}");
            }
        }

        // 2. Hide/Show labels or specific edges ("ẩn O", "ẩn điểm S", "ẩn cạnh SO", "ẩn đường chéo AC", "hiện O")
        foreach (Match m in Regex.Matches(trimmed, @"(?:ẩn|xóa|bỏ)(?:\s+(cạnh|đoạn|đường\s+chéo|đường\s+cao|đường))?(?:\s+(?:điểm|tên))?\s+([A-Za-z0-9']+)", RegexOptions.IgnoreCase))
        {
            bool isEdgeVerb = !string.IsNullOrWhiteSpace(m.Groups[1].Value);
            string rawKey = m.Groups[2].Value.Trim();
            string upperKey = rawKey.ToUpperInvariant();
            if (isEdgeVerb && upperKey.Length >= 2)
            {
                foreach (var s3d in updated.OfType<Solid3DElement>())
                {
                    s3d.HiddenEdges.Add(NormalizeSolidEdgeKey(upperKey));
                    changes.Add($"ẩn cạnh {upperKey}");
                }
                var segMatch = Find2DSegmentForEdgeName(updated, upperKey);
                if (segMatch != null)
                {
                    updated.Remove(segMatch);
                    changes.Add($"xóa đoạn {upperKey}");
                }
            }
            else
            {
                foreach (var s3d in updated.OfType<Solid3DElement>())
                {
                    s3d.HiddenLabels.Add(rawKey);
                    changes.Add($"ẩn {rawKey}");
                }
                foreach (var sh in updated.OfType<ShapeElement>().Where(s => s.ShowCenter && string.Equals(s.CenterLabel?.Trim(), rawKey, StringComparison.OrdinalIgnoreCase)))
                {
                    sh.ShowCenter = false;
                    changes.Add($"ẩn tâm {rawKey}");
                }
                updated.RemoveAll(e => e is TextElement te && string.Equals(te.Text.Trim(), rawKey, StringComparison.OrdinalIgnoreCase));
            }
        }
        foreach (Match m in Regex.Matches(trimmed, @"hiện(?:\s+lại)?(?:\s+(cạnh|đoạn|đường\s+chéo|đường\s+cao|đường))?(?:\s+điểm|\s+tên)?\s+([A-Za-z0-9']+)", RegexOptions.IgnoreCase))
        {
            bool isEdgeVerb = !string.IsNullOrWhiteSpace(m.Groups[1].Value);
            string rawKey = m.Groups[2].Value.Trim();
            string upperKey = rawKey.ToUpperInvariant();
            if (isEdgeVerb && upperKey.Length >= 2)
            {
                foreach (var s3d in updated.OfType<Solid3DElement>())
                {
                    s3d.HiddenEdges.Remove(NormalizeSolidEdgeKey(upperKey));
                    if (!s3d.EdgeStyles.ContainsKey(NormalizeSolidEdgeKey(upperKey)))
                        s3d.EdgeStyles[NormalizeSolidEdgeKey(upperKey)] = new Solid3DEdgeStyle();
                    changes.Add($"hiện cạnh {upperKey}");
                }
            }
            else
            {
                foreach (var s3d in updated.OfType<Solid3DElement>())
                {
                    s3d.HiddenLabels.Remove(rawKey);
                    changes.Add($"hiện {rawKey}");
                }
                foreach (var sh in updated.OfType<ShapeElement>().Where(s => string.Equals(s.CenterLabel?.Trim(), rawKey, StringComparison.OrdinalIgnoreCase)))
                {
                    sh.ShowCenter = true;
                    changes.Add($"hiện tâm {rawKey}");
                }
            }
        }

        // 3. Edge color / dashed / solid / thickness: works on BOTH Solid3D and 2D ShapeElement segments
        string? parsedColor = ParseColorKeyword(lower);
        bool? parsedDash = lower.Contains("nét đứt") ? true : (lower.Contains("nét liền") ? false : null);
        double? parsedThick = null;
        var thM = Regex.Match(lower, @"(?:độ\s*dày|dày|cỡ\s*nét)\s*(\d+(?:\.\d+)?)");
        if (thM.Success && double.TryParse(thM.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double pv))
            parsedThick = Math.Clamp(pv, 0.8, 12);

        var edgeMatches = Regex.Matches(trimmed, @"(?:cạnh|đoạn|đường)\s+([A-Z]'?[A-Z]'?)", RegexOptions.IgnoreCase);
        if (edgeMatches.Count > 0 && (parsedColor != null || parsedDash.HasValue || parsedThick.HasValue))
        {
            foreach (Match em in edgeMatches)
            {
                string edgeKey = NormalizeSolidEdgeKey(em.Groups[1].Value.ToUpperInvariant());
                foreach (var s3d in updated.OfType<Solid3DElement>())
                {
                    if (!s3d.EdgeStyles.TryGetValue(edgeKey, out var st))
                    {
                        st = new Solid3DEdgeStyle();
                        s3d.EdgeStyles[edgeKey] = st;
                    }
                    if (parsedColor != null) st.ColorHex = parsedColor;
                    if (parsedDash.HasValue) st.DashOverride = parsedDash;
                    if (parsedThick.HasValue) st.Thickness = parsedThick;
                    changes.Add($"cập nhật cạnh {edgeKey}");
                }
                var seg = Find2DSegmentForEdgeName(updated, edgeKey);
                if (seg != null)
                {
                    if (parsedColor != null) seg.StrokeColorHex = parsedColor;
                    if (parsedThick.HasValue) seg.StrokeThickness = parsedThick.Value;
                    if (parsedDash.HasValue)
                    {
                        seg.IsDashed = parsedDash.Value;
                        seg.LineDashPattern = parsedDash.Value ? "Dash" : "Solid";
                        if (seg.ShapeKind is ShapeKind.Line or ShapeKind.DashedLine)
                            seg.ShapeKind = parsedDash.Value ? ShapeKind.DashedLine : ShapeKind.Line;
                    }
                    changes.Add($"cập nhật đoạn {edgeKey}");
                }
            }
        }
        else if (edgeMatches.Count == 0 && (parsedColor != null || parsedDash.HasValue || parsedThick.HasValue))
        {
            foreach (var s3d in updated.OfType<Solid3DElement>())
            {
                if (parsedColor != null) s3d.StrokeColorHex = parsedColor;
                if (parsedThick.HasValue) s3d.StrokeThickness = parsedThick.Value;
            }
            if (!updated.OfType<Solid3DElement>().Any())
            {
                foreach (var sh in updated.OfType<ShapeElement>())
                {
                    if (parsedColor != null) sh.StrokeColorHex = parsedColor;
                    if (parsedThick.HasValue) sh.StrokeThickness = parsedThick.Value;
                    if (parsedDash.HasValue)
                    {
                        sh.IsDashed = parsedDash.Value;
                        sh.LineDashPattern = parsedDash.Value ? "Dash" : "Solid";
                    }
                }
            }
            changes.Add("cập nhật thuộc tính nét vẽ");
        }

        // 4. Rotate 3D: supports full 360 custom Yaw / Pitch / Roll
        foreach (Match rotMatch in Regex.Matches(lower, @"(xoay|nghiêng|lật|yaw|pitch|roll)\s*(trái|phải|lên|xuống|ngang|z)?\s*(-?\d{1,3})"))
        {
            if (!double.TryParse(rotMatch.Groups[3].Value, out double deg)) continue;
            string verb = rotMatch.Groups[1].Value;
            string dir = rotMatch.Groups[2].Value;
            foreach (var s3d in updated.OfType<Solid3DElement>())
            {
                if (verb == "roll" || dir == "z")
                    s3d.RollDegrees = NormalizeDeg(s3d.RollDegrees + deg);
                else if (verb is "nghiêng" or "lật" or "pitch" || dir is "lên" or "xuống")
                    s3d.PitchDegrees = NormalizeDeg(s3d.PitchDegrees + (dir == "xuống" ? -deg : deg));
                else
                    s3d.YawDegrees = NormalizeDeg(s3d.YawDegrees + (dir == "trái" ? -deg : deg));
                changes.Add($"xoay hình 3D {deg}°");
            }
        }

        if (changes.Count > 0)
            return new AiPromptResponse($"🔧 Đã chỉnh sửa đúng yêu cầu: {string.Join(", ", changes.Distinct())}.", updated, "Chỉnh sửa hình AI");

        // Delegate complex/freeform edits ONLY if deterministic patch didn't match, using strict JSON patch
        if (CloudAiDiagramClient.HasUsableKey(cloudConfig))
        {
            try
            {
                var cloudRes = await CloudAiDiagramClient.GenerateOrEditAsync(trimmed, null, currentElements, spawnX, spawnY, cloudConfig!);
                if (cloudRes.HasValue && cloudRes.Value.Elements.Count > 0)
                    return new AiPromptResponse(cloudRes.Value.Summary, cloudRes.Value.Elements, "AI Cloud chỉnh sửa hình");
            }
            catch
            {
                // Fall through cleanly below
            }
        }

        return new AiPromptResponse("Không nhận ra thao tác chỉnh sửa cụ thể (ví dụ hợp lệ: \"đổi tên A thành M\", \"ẩn O\", \"ẩn cạnh SO\", \"tô đỏ cạnh SA\", \"nét đứt cạnh AB\", \"xoay phải 30\").", updated, "Chưa đổi");
    }

    private static double NormalizeDeg(double deg)
    {
        while (deg > 180) deg -= 360;
        while (deg < -180) deg += 360;
        return deg;
    }

    private static string NormalizeSolidEdgeKey(string key)
    {
        if (key.Length == 2 && key[1] == 'S' && key[0] != 'S')
            return "S" + key[0];
        return key;
    }

    private static ShapeElement? Find2DSegmentForEdgeName(IReadOnlyList<BoardElement> elements, string edgeName)
    {
        if (edgeName.Length < 2) return null;
        string pA = edgeName[0].ToString();
        string pB = edgeName[1..];
        var texts = elements.OfType<TextElement>().ToList();
        var tA = texts.FirstOrDefault(t => string.Equals(t.Text.Trim(), pA, StringComparison.OrdinalIgnoreCase));
        var tB = texts.FirstOrDefault(t => string.Equals(t.Text.Trim(), pB, StringComparison.OrdinalIgnoreCase));
        if (tA == null || tB == null) return null;

        var cA = new Point(tA.X + tA.Width * 0.5, tA.Y + tA.Height * 0.5);
        var cB = new Point(tB.X + tB.Width * 0.5, tB.Y + tB.Height * 0.5);

        ShapeElement? best = null;
        double bestScore = 110.0;
        foreach (var sh in elements.OfType<ShapeElement>())
        {
            if (sh.ShapeKind is not (ShapeKind.Line or ShapeKind.DashedLine or ShapeKind.Arrow)) continue;
            var (ep1, ep2) = ObjectInspectorService.GetLineEndpoints(sh);
            double d1 = Math.Sqrt(Math.Pow(ep1.X - cA.X, 2) + Math.Pow(ep1.Y - cA.Y, 2)) +
                        Math.Sqrt(Math.Pow(ep2.X - cB.X, 2) + Math.Pow(ep2.Y - cB.Y, 2));
            double d2 = Math.Sqrt(Math.Pow(ep2.X - cA.X, 2) + Math.Pow(ep2.Y - cA.Y, 2)) +
                        Math.Sqrt(Math.Pow(ep1.X - cB.X, 2) + Math.Pow(ep1.Y - cB.Y, 2));
            double score = Math.Min(d1, d2);
            if (score < bestScore)
            {
                bestScore = score;
                best = sh;
            }
        }
        return best;
    }

    private static string? ParseColorKeyword(string lower)
    {
        if (lower.Contains("đỏ") || lower.Contains("red")) return "#FFDC2626";
        if (lower.Contains("xanh dương") || lower.Contains("xanh lam") || lower.Contains("blue")) return "#FF1D4ED8";
        if (lower.Contains("xanh lá") || lower.Contains("green")) return "#FF059669";
        if (lower.Contains("vàng") || lower.Contains("cam")) return "#FFD97706";
        if (lower.Contains("tím") || lower.Contains("purple")) return "#FF7C3AED";
        if (lower.Contains("đen") || lower.Contains("black")) return "#FF111827";
        return null;
    }

    private async Task<AiPromptResponse> AskAiLocallyAsync(
        string trimmed, string lower, BoardDocument doc, double spawnX, double spawnY, string colorHex, List<BoardElement> drawn)
    {
        // 1. Function Graph Request: "vẽ đồ thị y = ..." or contains "y =" / "đồ thị"
        if (lower.Contains("đồ thị") || Regex.IsMatch(lower, @"y\s*=\s*[0-9x\-\+\*/\^\(\)\.a-z]+"))
        {
            var eqMatch = Regex.Match(trimmed, @"y\s*=\s*[^\n,;]+", RegexOptions.IgnoreCase);
            string eq = eqMatch.Success ? eqMatch.Value.Trim() : "y = x^2";
            drawn.AddRange(FunctionGraphBuilder.BuildGraphElements(eq, spawnX, spawnY, 460, 380, 6.0, colorHex, 3.0));
            return new AiPromptResponse($"📈 Đã vẽ đồ thị {eq}.", drawn, $"Vẽ đồ thị {eq}");
        }

        // 2. 3D Solid Geometry - strictly matches user vertices & ONLY requested auxiliary lines
        if (lower.Contains("hình chóp") || lower.Contains("tứ diện") || Regex.IsMatch(trimmed, @"\b[A-Z]\.[A-Z]{3,4}\b"))
        {
            var m4 = Regex.Match(trimmed, @"\b([A-Z])\.([A-Z])([A-Z])([A-Z])([A-Z])\b");
            var m3 = Regex.Match(trimmed, @"\b([A-Z])\.([A-Z])([A-Z])([A-Z])\b");
            var mBareTet = !m4.Success && !m3.Success && lower.Contains("tứ diện")
                ? Regex.Match(trimmed, @"tứ\s+diện(?:\s+đều)?\s+([A-Z])([A-Z])([A-Z])([A-Z])\b", RegexOptions.IgnoreCase)
                : Match.Empty;

            bool isTri = lower.Contains("tam giác") || lower.Contains("tứ diện") || (m3.Success && !m4.Success) || mBareTet.Success;
            bool saPerp = lower.Contains("sa vuông") || lower.Contains("sa ⊥") || lower.Contains("sa perpendicular")
                || (m4.Success && lower.Contains($"{m4.Groups[1].Value.ToLowerInvariant()}{m4.Groups[2].Value.ToLowerInvariant()} vuông"));
            var kind = isTri
                ? DiagramKind.PyramidTriangleRegular
                : (saPerp ? DiagramKind.PyramidSquarePerpEdge : DiagramKind.PyramidSquareRegular);

            var items = GeometryAndPhysicsDiagramBuilder.Build(kind, spawnX, spawnY, 1.0, colorHex);
            if (items[0] is Solid3DElement s3d)
            {
                if (m4.Success)
                {
                    s3d.LabelOverrides["S"] = m4.Groups[1].Value;
                    s3d.LabelOverrides["A"] = m4.Groups[2].Value;
                    s3d.LabelOverrides["B"] = m4.Groups[3].Value;
                    s3d.LabelOverrides["C"] = m4.Groups[4].Value;
                    s3d.LabelOverrides["D"] = m4.Groups[5].Value;
                }
                else if (m3.Success)
                {
                    s3d.LabelOverrides["S"] = m3.Groups[1].Value;
                    s3d.LabelOverrides["A"] = m3.Groups[2].Value;
                    s3d.LabelOverrides["B"] = m3.Groups[3].Value;
                    s3d.LabelOverrides["C"] = m3.Groups[4].Value;
                }
                else if (mBareTet.Success)
                {
                    s3d.LabelOverrides["S"] = mBareTet.Groups[1].Value.ToUpperInvariant();
                    s3d.LabelOverrides["A"] = mBareTet.Groups[2].Value.ToUpperInvariant();
                    s3d.LabelOverrides["B"] = mBareTet.Groups[3].Value.ToUpperInvariant();
                    s3d.LabelOverrides["C"] = mBareTet.Groups[4].Value.ToUpperInvariant();
                }

                // Strictly ONLY draw O / G / AC / BD / SO / SG / BM if user requested them!
                bool wantsCenter = lower.Contains("đều") || lower.Contains("tâm") || lower.Contains("đường cao") ||
                                   lower.Contains("đường chéo") || lower.Contains("trọng tâm") || lower.Contains("trung tuyến") ||
                                   Regex.IsMatch(lower, @"\b(so|sg|ac|bd|bm)\b");
                s3d.ShowAuxiliaryLines = wantsCenter;
                if (!wantsCenter)
                {
                    s3d.HiddenLabels.Add("O");
                    s3d.HiddenLabels.Add("G");
                }
            }
            drawn.AddRange(items);
            return new AiPromptResponse("📐 Đã vẽ hình chóp theo yêu cầu.", drawn, "Vẽ hình chóp 3D");
        }
        bool wantsSolidAux = lower.Contains("tâm") || lower.Contains("bán kính") || lower.Contains("đường cao") ||
                             lower.Contains("trục") || Regex.IsMatch(lower, @"\b(r|h|so)\b");
        if (lower.Contains("hình nón") || lower.Contains("mặt nón"))
        {
            var items = GeometryAndPhysicsDiagramBuilder.Build(DiagramKind.Cone, spawnX, spawnY, 1.0, colorHex);
            if (items[0] is Solid3DElement s3d) s3d.ShowAuxiliaryLines = wantsSolidAux;
            drawn.AddRange(items);
            return new AiPromptResponse("🔺 Đã vẽ hình nón theo yêu cầu.", drawn, "Vẽ hình nón 3D");
        }
        if (lower.Contains("hình trụ") || lower.Contains("mặt trụ"))
        {
            var items = GeometryAndPhysicsDiagramBuilder.Build(DiagramKind.Cylinder, spawnX, spawnY, 1.0, colorHex);
            if (items[0] is Solid3DElement s3d) s3d.ShowAuxiliaryLines = wantsSolidAux;
            drawn.AddRange(items);
            return new AiPromptResponse("🛢 Đã vẽ hình trụ theo yêu cầu.", drawn, "Vẽ hình trụ 3D");
        }
        if (lower.Contains("hình cầu") || lower.Contains("mặt cầu"))
        {
            var items = GeometryAndPhysicsDiagramBuilder.Build(DiagramKind.Sphere, spawnX, spawnY, 1.0, colorHex);
            if (items[0] is Solid3DElement s3d) s3d.ShowAuxiliaryLines = wantsSolidAux;
            drawn.AddRange(items);
            return new AiPromptResponse("🌐 Đã vẽ hình cầu / mặt cầu theo yêu cầu.", drawn, "Vẽ hình cầu 3D");
        }
        if (lower.Contains("lăng trụ"))
        {
            drawn.AddRange(GeometryAndPhysicsDiagramBuilder.Build(DiagramKind.TriangularPrism, spawnX, spawnY, 1.0, colorHex));
            return new AiPromptResponse("🔷 Đã vẽ hình lăng trụ đứng tam giác.", drawn, "Vẽ lăng trụ 3D");
        }
        if (lower.Contains("lập phương") || lower.Contains("hình hộp"))
        {
            drawn.AddRange(GeometryAndPhysicsDiagramBuilder.Build(DiagramKind.Cuboid, spawnX, spawnY, 1.0, colorHex));
            return new AiPromptResponse("🧊 Đã vẽ hình hộp / lập phương theo yêu cầu.", drawn, "Vẽ hình hộp 3D");
        }

        // 3. 2D Plane Geometry Problems (STRICTLY match user vertex names & only draw altitude/diagonals/center if requested!)
        if (lower.Contains("tam giác") || Regex.IsMatch(trimmed, @"(?:Δ|\\triangle)\s*[A-Z]{3}"))
        {
            var triMatch = Regex.Match(trimmed, @"(?:tam giác|Δ|\\triangle)\s*([A-Z])([A-Z])([A-Z])");
            string v1 = triMatch.Success ? triMatch.Groups[1].Value : "A";
            string v2 = triMatch.Success ? triMatch.Groups[2].Value : "B";
            string v3 = triMatch.Success ? triMatch.Groups[3].Value : "C";

            bool isRight = lower.Contains("vuông");
            bool isIso = lower.Contains("cân");
            bool isEq = lower.Contains("đều");
            var rightAtM = Regex.Match(trimmed, @"vuông\s+tại\s+([A-Z])", RegexOptions.IgnoreCase);
            string rightV = rightAtM.Success ? rightAtM.Groups[1].Value.ToUpperInvariant() : v1;

            bool isRightTop = isRight && rightV == v1;
            bool isRightLeft = isRight && rightV == v2;
            bool isRightRight = isRight && rightV == v3;

            bool wantsAlt = lower.Contains("đường cao");
            string? altFoot = null;
            if (wantsAlt)
            {
                var altM = Regex.Match(trimmed, @"đường\s+cao\s+[A-Z]([A-Z])", RegexOptions.IgnoreCase);
                altFoot = altM.Success ? altM.Groups[1].Value.ToUpperInvariant() : "H";
            }

            // Reorder vertices cleanly if user specified cân tại v2/v3 so apex is top
            var isoAtM = Regex.Match(trimmed, @"cân\s+tại\s+([A-Z])", RegexOptions.IgnoreCase);
            string vTop = v1, vLeft = v2, vRight = v3;
            if (!isRight && isIso && isoAtM.Success)
            {
                string apex = isoAtM.Groups[1].Value.ToUpperInvariant();
                if (apex == v2) { vTop = v2; vLeft = v1; vRight = v3; }
                else if (apex == v3) { vTop = v3; vLeft = v1; vRight = v2; }
            }

            drawn.AddRange(GeometryAndPhysicsDiagramBuilder.BuildStrictTriangle(
                spawnX, spawnY, 1.0, colorHex, 2.4,
                vTop, vLeft, vRight,
                isRightAtTop: isRightTop, isRightAtLeft: isRightLeft, isRightAtRight: isRightRight,
                isIsosceles: isIso, isEquilateral: isEq,
                drawAltitudeFromTop: wantsAlt, altitudeFootLabel: altFoot));
            return new AiPromptResponse($"📐 Đã vẽ tam giác {v1}{v2}{v3} đúng theo đề bài.", drawn, $"Vẽ tam giác {v1}{v2}{v3}");
        }

        if (lower.Contains("hình thang") || lower.Contains("hình bình hành") || lower.Contains("hình thoi") ||
            lower.Contains("hình chữ nhật") || lower.Contains("hình vuông"))
        {
            var qMatch = Regex.Match(trimmed, @"(?:hình thang(?:\s+vuông)?|hình bình hành|hình thoi|hình chữ nhật|hình vuông)\s*([A-Z])([A-Z])([A-Z])([A-Z])", RegexOptions.IgnoreCase);
            string v1 = qMatch.Success ? qMatch.Groups[1].Value.ToUpperInvariant() : "A";
            string v2 = qMatch.Success ? qMatch.Groups[2].Value.ToUpperInvariant() : "B";
            string v3 = qMatch.Success ? qMatch.Groups[3].Value.ToUpperInvariant() : "C";
            string v4 = qMatch.Success ? qMatch.Groups[4].Value.ToUpperInvariant() : "D";

            var qKind = lower.Contains("hình vuông") ? GeometryAndPhysicsDiagramBuilder.StrictQuadKind.Square
                : lower.Contains("hình chữ nhật") ? GeometryAndPhysicsDiagramBuilder.StrictQuadKind.Rectangle
                : lower.Contains("hình thoi") ? GeometryAndPhysicsDiagramBuilder.StrictQuadKind.Rhombus
                : lower.Contains("hình bình hành") ? GeometryAndPhysicsDiagramBuilder.StrictQuadKind.Parallelogram
                : lower.Contains("thang vuông") ? GeometryAndPhysicsDiagramBuilder.StrictQuadKind.RightTrapezoid
                : GeometryAndPhysicsDiagramBuilder.StrictQuadKind.Trapezoid;

            bool wantsDiag = lower.Contains("đường chéo") || lower.Contains("tâm ") || Regex.IsMatch(lower, @"\bgiao điểm\b");
            string? centerLbl = null;
            if (lower.Contains("tâm ") || wantsDiag)
            {
                var cMatch = Regex.Match(trimmed, @"tâm\s+([A-Z])", RegexOptions.IgnoreCase);
                centerLbl = cMatch.Success ? cMatch.Groups[1].Value.ToUpperInvariant() : (lower.Contains("tâm") ? "O" : null);
            }
            bool wantsAlt = lower.Contains("đường cao");
            string? altFoot = wantsAlt
                ? (Regex.Match(trimmed, @"đường\s+cao\s+[A-Z]([A-Z])", RegexOptions.IgnoreCase) is { Success: true } am ? am.Groups[1].Value.ToUpperInvariant() : "H")
                : null;

            drawn.AddRange(GeometryAndPhysicsDiagramBuilder.BuildStrictQuad(
                spawnX, spawnY, 1.0, colorHex, 2.4,
                qKind, v1, v2, v3, v4,
                includeDiagonals: wantsDiag, centerLabel: centerLbl,
                includeAltitude: wantsAlt, altitudeFootLabel: altFoot));
            return new AiPromptResponse($"📐 Đã vẽ tứ giác {v1}{v2}{v3}{v4} đúng theo đề bài.", drawn, $"Vẽ tứ giác {v1}{v2}{v3}{v4}");
        }

        if (lower.Contains("đường tròn") || lower.Contains("hình tròn"))
        {
            var centerM = Regex.Match(trimmed, @"(?:đường tròn|hình tròn)\s*\(([A-Z])(?:[;,]|(?=\)))|tâm\s+([A-Z])", RegexOptions.IgnoreCase);
            string? centerLabel = centerM.Success
                ? (!string.IsNullOrEmpty(centerM.Groups[1].Value) ? centerM.Groups[1].Value.ToUpperInvariant() : centerM.Groups[2].Value.ToUpperInvariant())
                : (lower.Contains("tâm") || lower.Contains("(o)") || lower.Contains("tiếp tuyến") || lower.Contains("dây") ? "O" : null);

            double radiusPx = 100;
            var rMatch = Regex.Match(lower, @"(?:bán kính|r\s*=)\s*(\d{2,3})");
            if (rMatch.Success && double.TryParse(rMatch.Groups[1].Value, out double rVal))
                radiusPx = Math.Clamp(rVal, 35, 280);

            bool drawRadius = lower.Contains("bán kính");
            bool drawTangents = lower.Contains("tiếp tuyến");
            bool drawChord = !drawTangents && lower.Contains("dây");

            string outerPt = "M", tangA = "A", tangB = "B", chordA = "A", chordB = "B";
            if (drawTangents)
            {
                var pm = Regex.Match(trimmed, @"(?:điểm|từ)\s+([A-Z])\b");
                if (pm.Success) outerPt = pm.Groups[1].Value;
                var tm = Regex.Match(trimmed, @"tiếp tuyến\s+([A-Z])([A-Z])\s*[,và]+\s*([A-Z])([A-Z])", RegexOptions.IgnoreCase);
                if (tm.Success) { tangA = tm.Groups[2].Value.ToUpperInvariant(); tangB = tm.Groups[4].Value.ToUpperInvariant(); }
            }
            if (drawChord)
            {
                var cm = Regex.Match(trimmed, @"dây(?:\s+cung)?\s+([A-Z])([A-Z])", RegexOptions.IgnoreCase);
                if (cm.Success) { chordA = cm.Groups[1].Value.ToUpperInvariant(); chordB = cm.Groups[2].Value.ToUpperInvariant(); }
            }

            drawn.AddRange(GeometryAndPhysicsDiagramBuilder.BuildStrictCircle(
                spawnX, spawnY, radiusPx, colorHex, 2.4,
                centerLabel: centerLabel, showRadius: drawRadius,
                drawTangents: drawTangents, outerPointLabel: outerPt, tangA: tangA, tangB: tangB,
                drawChord: drawChord, chordA: chordA, chordB: chordB));
            return new AiPromptResponse($"⭕ Đã vẽ hình tròn đúng theo đề bài.", drawn, "Vẽ hình tròn");
        }

        // 4. Physics Diagram Requests
        if (lower.Contains("song song") && (lower.Contains("mạch") || lower.Contains("điện trở") || lower.Contains("r1")))
        {
            drawn.AddRange(GeometryAndPhysicsDiagramBuilder.Build(DiagramKind.ParallelCircuit, spawnX, spawnY, 1.0, colorHex));
            return new AiPromptResponse("⚡ Đã vẽ sơ đồ mạch điện mắc song song.", drawn, "Vẽ mạch song song");
        }
        if (lower.Contains("nối tiếp") && (lower.Contains("mạch") || lower.Contains("điện trở") || lower.Contains("r1")))
        {
            drawn.AddRange(GeometryAndPhysicsDiagramBuilder.Build(DiagramKind.SeriesCircuit, spawnX, spawnY, 1.0, colorHex));
            return new AiPromptResponse("⚡ Đã vẽ sơ đồ mạch điện mắc nối tiếp.", drawn, "Vẽ mạch nối tiếp");
        }
        if (lower.Contains("mạch điện") || lower.Contains("điện trở") || lower.Contains("bóng đèn"))
        {
            drawn.AddRange(PhysicsDiagramBuilder.BuildPhysicsSymbol(PhysicsSymbolKind.CircuitComplete, spawnX, spawnY, 1.0));
            return new AiPromptResponse("⚡ Đã vẽ sơ đồ mạch điện theo yêu cầu.", drawn, "Vẽ mạch điện");
        }
        if (lower.Contains("đòn bẩy") || lower.Contains("cánh tay đòn"))
        {
            drawn.AddRange(GeometryAndPhysicsDiagramBuilder.Build(DiagramKind.Lever, spawnX, spawnY, 1.0, colorHex));
            return new AiPromptResponse("⚖ Đã vẽ mô hình đòn bẩy.", drawn, "Vẽ đòn bẩy");
        }
        if (lower.Contains("ròng rọc"))
        {
            drawn.AddRange(GeometryAndPhysicsDiagramBuilder.Build(DiagramKind.Pulley, spawnX, spawnY, 1.0, colorHex));
            return new AiPromptResponse("⚙ Đã vẽ sơ đồ ròng rọc.", drawn, "Vẽ ròng rọc");
        }
        if (lower.Contains("khúc xạ"))
        {
            drawn.AddRange(GeometryAndPhysicsDiagramBuilder.Build(DiagramKind.LightRefraction, spawnX, spawnY, 1.0, colorHex));
            return new AiPromptResponse("🔆 Đã vẽ sơ đồ khúc xạ ánh sáng.", drawn, "Vẽ khúc xạ ánh sáng");
        }
        if (lower.Contains("phản xạ"))
        {
            drawn.AddRange(GeometryAndPhysicsDiagramBuilder.Build(DiagramKind.LightReflection, spawnX, spawnY, 1.0, colorHex));
            return new AiPromptResponse("🔆 Đã vẽ sơ đồ phản xạ ánh sáng.", drawn, "Vẽ phản xạ ánh sáng");
        }
        if ((lower.Contains("phân kỳ") || lower.Contains("phân kì")) && lower.Contains("thấu kính"))
        {
            drawn.AddRange(PhysicsDiagramBuilder.BuildPhysicsSymbol(PhysicsSymbolKind.DivergingLens, spawnX, spawnY, 1.0));
            return new AiPromptResponse("🔍 Đã vẽ thấu kính phân kỳ.", drawn, "Vẽ thấu kính phân kỳ");
        }
        if (lower.Contains("thấu kính hội tụ") && !(lower.Contains("vật") || lower.Contains("tạo ảnh") || lower.Contains("ảnh")))
        {
            drawn.AddRange(PhysicsDiagramBuilder.BuildPhysicsSymbol(PhysicsSymbolKind.ConvergingLens, spawnX, spawnY, 1.0));
            return new AiPromptResponse("🔍 Đã vẽ thấu kính hội tụ.", drawn, "Vẽ thấu kính hội tụ");
        }
        if (lower.Contains("vật sáng") || lower.Contains("tạo ảnh") || (lower.Contains("thấu kính") && lower.Contains("ab")))
        {
            drawn.AddRange(GeometryAndPhysicsDiagramBuilder.Build(DiagramKind.LensObjectImage, spawnX, spawnY, 1.0, colorHex));
            return new AiPromptResponse("🔍 Đã vẽ sơ đồ tạo ảnh qua thấu kính.", drawn, "Vẽ tạo ảnh thấu kính");
        }
        if (lower.Contains("bình thông nhau") || lower.Contains("áp suất chất lỏng"))
        {
            drawn.AddRange(GeometryAndPhysicsDiagramBuilder.Build(DiagramKind.CommunicatingVessels, spawnX, spawnY, 1.0, colorHex));
            return new AiPromptResponse("🧪 Đã vẽ bình thông nhau.", drawn, "Vẽ bình thông nhau");
        }
        if (lower.Contains("mặt phẳng nghiêng"))
        {
            drawn.AddRange(PhysicsDiagramBuilder.BuildPhysicsSymbol(PhysicsSymbolKind.InclinedPlane, spawnX, spawnY, 1.0));
            return new AiPromptResponse("📐 Đã vẽ mặt phẳng nghiêng.", drawn, "Vẽ mặt phẳng nghiêng");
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
