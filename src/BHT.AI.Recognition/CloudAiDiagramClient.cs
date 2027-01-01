using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Windows.Media.Imaging;
using BHT.Core.Models;

namespace BHT.AI.Recognition;

public sealed record CloudAiConfig(
    string Provider,
    string GoogleApiKey,
    string GoogleModel,
    string OpenAiApiKey,
    string OpenAiModel);

/// <summary>
/// Optional cloud AI multimodal client for Google Gemini (v1beta generateContent) and OpenAI (chat/completions).
/// Strictly requests structured JSON primitives so AI draws ONLY what the user specified without extra clutter.
/// </summary>
public static class CloudAiDiagramClient
{
    public const string DefaultGoogleModel = "gemini-2.5-flash";
    public const string DefaultOpenAiModel = "gpt-4.1";

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(45) };

    public static string NormalizeGoogleModelId(string? model)
    {
        if (string.IsNullOrWhiteSpace(model)) return DefaultGoogleModel;
        string m = model.Trim();
        return m.StartsWith("gemini-3.", StringComparison.OrdinalIgnoreCase) ||
               m.StartsWith("gemini-4", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(m, "gemini-helium", StringComparison.OrdinalIgnoreCase)
            ? DefaultGoogleModel
            : m;
    }

    public static string NormalizeOpenAiModelId(string? model)
    {
        if (string.IsNullOrWhiteSpace(model)) return DefaultOpenAiModel;
        string m = model.Trim();
        return m.StartsWith("gpt-6", StringComparison.OrdinalIgnoreCase)
            ? DefaultOpenAiModel
            : m;
    }

    public static bool HasUsableKey(CloudAiConfig? cfg)
    {
        if (cfg == null || string.Equals(cfg.Provider, "Offline", StringComparison.OrdinalIgnoreCase))
            return false;
        if (string.Equals(cfg.Provider, "Google", StringComparison.OrdinalIgnoreCase))
            return !string.IsNullOrWhiteSpace(cfg.GoogleApiKey);
        if (string.Equals(cfg.Provider, "OpenAI", StringComparison.OrdinalIgnoreCase))
            return !string.IsNullOrWhiteSpace(cfg.OpenAiApiKey);
        return !string.IsNullOrWhiteSpace(cfg.GoogleApiKey) || !string.IsNullOrWhiteSpace(cfg.OpenAiApiKey);
    }

    public static async Task<List<string>> FetchLatestGoogleModelsAsync(string apiKey, CancellationToken ct = default)
    {
        var result = new List<string>();
        if (string.IsNullOrWhiteSpace(apiKey)) return result;

        string url = $"https://generativelanguage.googleapis.com/v1beta/models?key={Uri.EscapeDataString(apiKey.Trim())}";
        using var resp = await Http.GetAsync(url, ct);
        resp.EnsureSuccessStatusCode();
        using var doc = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        if (doc.RootElement.TryGetProperty("models", out var arr) && arr.ValueKind == JsonValueKind.Array)
        {
            foreach (var m in arr.EnumerateArray())
            {
                string name = m.TryGetProperty("name", out var nEl) ? nEl.GetString() ?? "" : "";
                if (name.StartsWith("models/", StringComparison.Ordinal)) name = name["models/".Length..];
                bool supportsGen = m.TryGetProperty("supportedGenerationMethods", out var meth) &&
                    meth.EnumerateArray().Any(x => string.Equals(x.GetString(), "generateContent", StringComparison.Ordinal));
                if (supportsGen &&
                    name.Contains("gemini", StringComparison.OrdinalIgnoreCase) &&
                    !name.Contains("embedding", StringComparison.OrdinalIgnoreCase) &&
                    !name.Contains("tts", StringComparison.OrdinalIgnoreCase) &&
                    !name.Contains("image-generation", StringComparison.OrdinalIgnoreCase))
                {
                    result.Add(name);
                }
            }
        }
        return result
            .OrderByDescending(m => m.Contains("2.5-flash", StringComparison.OrdinalIgnoreCase) && !m.Contains("lite", StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(m => m.Contains("2.5-pro", StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(m => m.Contains("2.0-flash", StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(s => s, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static async Task<List<string>> FetchLatestOpenAiModelsAsync(string apiKey, CancellationToken ct = default)
    {
        var result = new List<string>();
        if (string.IsNullOrWhiteSpace(apiKey)) return result;

        using var req = new HttpRequestMessage(HttpMethod.Get, "https://api.openai.com/v1/models");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey.Trim());
        using var resp = await Http.SendAsync(req, ct);
        resp.EnsureSuccessStatusCode();
        using var doc = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        if (doc.RootElement.TryGetProperty("data", out var arr) && arr.ValueKind == JsonValueKind.Array)
        {
            foreach (var m in arr.EnumerateArray())
            {
                string id = m.TryGetProperty("id", out var idEl) ? idEl.GetString() ?? "" : "";
                if ((id.StartsWith("gpt-4", StringComparison.OrdinalIgnoreCase) ||
                     id.StartsWith("gpt-5", StringComparison.OrdinalIgnoreCase) ||
                     id.StartsWith("o3", StringComparison.OrdinalIgnoreCase) ||
                     id.StartsWith("o4", StringComparison.OrdinalIgnoreCase)) &&
                    !id.Contains("audio", StringComparison.OrdinalIgnoreCase) &&
                    !id.Contains("realtime", StringComparison.OrdinalIgnoreCase) &&
                    !id.Contains("transcribe", StringComparison.OrdinalIgnoreCase) &&
                    !id.Contains("tts", StringComparison.OrdinalIgnoreCase) &&
                    !id.Contains("search", StringComparison.OrdinalIgnoreCase))
                {
                    result.Add(id);
                }
            }
        }
        return result
            .OrderByDescending(m => m.StartsWith("gpt-4.1", StringComparison.OrdinalIgnoreCase) && !m.Contains("nano"))
            .ThenByDescending(m => m.StartsWith("gpt-4o", StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(s => s, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static async Task<(string Summary, List<BoardElement> Elements)?> GenerateOrEditAsync(
        string prompt,
        BitmapSource? image,
        IReadOnlyList<BoardElement>? currentElements,
        double spawnX,
        double spawnY,
        CloudAiConfig cfg,
        CancellationToken ct = default)
    {
        bool useGoogle = string.Equals(cfg.Provider, "Google", StringComparison.OrdinalIgnoreCase) ||
            (string.Equals(cfg.Provider, "Auto", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(cfg.GoogleApiKey));
        bool useOpenAi = !useGoogle && !string.IsNullOrWhiteSpace(cfg.OpenAiApiKey) &&
            !string.Equals(cfg.Provider, "Offline", StringComparison.OrdinalIgnoreCase);

        if (!useGoogle && !useOpenAi) return null;

        bool isEdit = currentElements is { Count: > 0 };
        string systemPrompt = isEdit
            ? BuildStrictEditPatchSystemPrompt(currentElements!, spawnX, spawnY)
            : BuildStrictSystemPrompt(spawnX, spawnY);
        string? imageBase64 = image != null ? EncodePngBase64(image) : null;

        string rawJson = useGoogle
            ? await CallGoogleGeminiAsync(cfg.GoogleApiKey.Trim(), cfg.GoogleModel, systemPrompt, prompt, imageBase64, ct)
            : await CallOpenAiAsync(cfg.OpenAiApiKey.Trim(), cfg.OpenAiModel, systemPrompt, prompt, imageBase64, ct);

        return isEdit
            ? ApplyStructuredEditPatchJson(rawJson, currentElements!, spawnX, spawnY)
            : ParseStructuredDiagramJson(rawJson, spawnX, spawnY);
    }

    public static async Task<string?> RecognizeHandwritingAsync(
        BitmapSource image,
        CloudAiConfig cfg,
        CancellationToken ct = default)
    {
        if (!HasUsableKey(cfg)) return null;

        bool useGoogle = string.Equals(cfg.Provider, "Google", StringComparison.OrdinalIgnoreCase) ||
            (string.Equals(cfg.Provider, "Auto", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(cfg.GoogleApiKey));
        bool useOpenAi = !useGoogle && !string.IsNullOrWhiteSpace(cfg.OpenAiApiKey) &&
            !string.Equals(cfg.Provider, "Offline", StringComparison.OrdinalIgnoreCase);
        if (!useGoogle && !useOpenAi) return null;

        string sys = "You are a precise Vietnamese Handwriting OCR engine. " +
                     "Transcribe VERBATIM the exact handwritten Vietnamese words, numbers, and mathematical expressions visible in the image line by line. " +
                     "Preserve EVERY Vietnamese diacritic (ă, â, đ, ê, ô, ơ, ư, sắc, huyền, hỏi, ngã, nặng) and line breaks accurately. " +
                     "Do NOT solve, explain, translate, or add extra text. " +
                     "Respond ONLY with JSON matching schema: {\"text\": \"transcribed text with \\n line breaks\"}.";
        string pngBase64 = EncodePngBase64(image);

        string rawJson = useGoogle
            ? await CallGoogleGeminiAsync(cfg.GoogleApiKey.Trim(), cfg.GoogleModel, sys, "Transcribe the handwritten text in this whiteboard image verbatim.", pngBase64, ct)
            : await CallOpenAiAsync(cfg.OpenAiApiKey.Trim(), cfg.OpenAiModel, sys, "Transcribe the handwritten text in this whiteboard image verbatim.", pngBase64, ct);

        string cleaned = rawJson.Trim();
        if (cleaned.StartsWith("```"))
        {
            int firstNl = cleaned.IndexOf('\n');
            int lastFence = cleaned.LastIndexOf("```", StringComparison.Ordinal);
            if (firstNl >= 0 && lastFence > firstNl)
                cleaned = cleaned[(firstNl + 1)..lastFence].Trim();
        }
        using var doc = JsonDocument.Parse(cleaned);
        return doc.RootElement.TryGetProperty("text", out var tEl) ? tEl.GetString() : null;
    }

    private static string BuildStrictSystemPrompt(double spawnX, double spawnY)
    {
        var sb = new StringBuilder();
        sb.AppendLine("You are a precise Vietnamese Math & Physics Whiteboard Drawing Engine.");
        sb.AppendLine("ABSOLUTE STRICT RULES:");
        sb.AppendLine("1. Draw ONLY the exact geometric figures, vertices, edges, labels, angles, altitudes, tangents, or physics components explicitly present in the user's prompt/problem.");
        sb.AppendLine("2. STRICTLY FORBIDDEN: DO NOT invent unrequested diagonals (AC, BD), altitudes (SO, SG, AH, H), medians (BM), centers (O, G), radii (r, R), problem statements, formulas, solved numeric answers, or commentary text boxes.");
        sb.AppendLine("3. Use the exact vertex letters stated in the problem (e.g. if user says ΔMNP, label M, N, P — NOT A, B, C; if user says Tứ diện ABCD, map apex S->A, base B, C, D).");
        sb.AppendLine("4. Respond ONLY with raw valid JSON matching this schema (no markdown fences):");
        sb.AppendLine("{");
        sb.AppendLine("  \"summary\": \"short Vietnamese confirmation\",");
        sb.AppendLine("  \"answerText\": \"short confirmation of drawn figure ONLY (do NOT rewrite or expand the problem)\",");
        sb.AppendLine("  \"solid3d\": null or { \"kind\": \"PyramidSquareRegular|PyramidSquarePerpSA|PyramidTriangleRegular|Cuboid|TriangularPrism|Cone|Cylinder|Sphere\", \"yaw\": 28, \"pitch\": 22, \"roll\": 0, \"showAuxiliaryLines\": false, \"labelOverrides\": {\"A\":\"M\"}, \"hiddenLabels\": [\"O\"], \"hiddenEdges\": [], \"edgeStyles\": {\"SA\":{\"colorHex\":\"#FFDC2626\",\"thickness\":3.5,\"dashed\":false}} },");
        sb.AppendLine("  \"graphs\": [{ \"expression\": \"y = x^2\", \"colorHex\": \"#FFDC2626\", \"xRange\": 6 }],");
        sb.AppendLine("  \"shapes\": [{ \"shapeKind\": \"Line|DashedLine|Arrow|Circle|Ellipse|Square|Rectangle|Triangle|Polygon|Curve|CircularArc|CoordinateAxis\", \"x\": 0, \"y\": 0, \"width\": 120, \"height\": 80, \"p1\": [0,0], \"p2\": [120,80], \"colorHex\": \"#FF1E293B\", \"fillColorHex\": \"#00000000\", \"thickness\": 2.2, \"isDashed\": false, \"showCenter\": false, \"centerLabel\": \"O\", \"showRadius\": false }],");
        sb.AppendLine("  \"texts\": [{ \"text\": \"A\", \"x\": 0, \"y\": 0, \"fontSize\": 16, \"colorHex\": \"#FF1E293B\", \"isBold\": true }]");
        sb.AppendLine("}");
        sb.AppendLine($"Local origin anchor is (x={Math.Round(spawnX)}, y={Math.Round(spawnY)}); keep coordinates relative around ({Math.Round(spawnX)}..{Math.Round(spawnX + 420)}, {Math.Round(spawnY)}..{Math.Round(spawnY + 340)}).");
        return sb.ToString();
    }

    private static string BuildStrictEditPatchSystemPrompt(IReadOnlyList<BoardElement> existing, double spawnX, double spawnY)
    {
        var sb = new StringBuilder();
        sb.AppendLine("You are a SURGICAL EDIT ENGINE for an existing Math/Physics whiteboard drawing.");
        sb.AppendLine("CRITICAL RULES FOR EDIT MODE:");
        sb.AppendLine("1. Modify ONLY what the user explicitly asks to change. Leave every untouched element, position, size, color, thickness, angle, and label 100% UNCHANGED.");
        sb.AppendLine("2. DO NOT redraw, re-center, re-color, or add extra lines/labels/explanations that the user did not ask for.");
        sb.AppendLine("3. Return ONLY raw valid JSON matching this DELTA PATCH schema (no markdown fences):");
        sb.AppendLine("{");
        sb.AppendLine("  \"summary\": \"short confirmation of ONLY the applied edit\",");
        sb.AppendLine("  \"patchSolid3D\": null or { \"yaw\": null, \"pitch\": null, \"roll\": null, \"yawDelta\": 0, \"pitchDelta\": 0, \"rollDelta\": 0, \"strokeColorHex\": null, \"fillColorHex\": null, \"strokeThickness\": null, \"showLabels\": null, \"showAuxiliaryLines\": null, \"labelOverrides\": {}, \"hideLabels\": [], \"showLabelsList\": [], \"hideEdges\": [], \"showEdges\": [], \"edgeStyles\": {} },");
        sb.AppendLine("  \"patchElements\": [ { \"index\": 0, \"text\": null, \"strokeColorHex\": null, \"fillColorHex\": null, \"colorHex\": null, \"strokeThickness\": null, \"isDashed\": null, \"showCenter\": null, \"centerLabel\": null, \"showRadius\": null, \"dx\": 0, \"dy\": 0 } ],");
        sb.AppendLine("  \"removeIndices\": [],");
        sb.AppendLine("  \"addShapes\": [],");
        sb.AppendLine("  \"addTexts\": []");
        sb.AppendLine("}");
        sb.AppendLine($"Anchor reference: (x={Math.Round(spawnX)}, y={Math.Round(spawnY)}). EXISTING ELEMENTS BY INDEX:");
        for (int i = 0; i < existing.Count; i++)
        {
            sb.AppendLine($"[{i}] {JsonSerializer.Serialize<BoardElement>(existing[i])}");
        }
        return sb.ToString();
    }

    private static async Task<string> CallGoogleGeminiAsync(
        string apiKey, string model, string systemPrompt, string userPrompt, string? pngBase64, CancellationToken ct)
    {
        string modelId = NormalizeGoogleModelId(model);
        var (ok, statusCode, respText) = await SendGoogleRequestAsync(apiKey, modelId, systemPrompt, userPrompt, pngBase64, ct);

        if (!ok && (statusCode == 404 || (statusCode == 400 && respText.Contains("not found", StringComparison.OrdinalIgnoreCase))))
        {
            var available = await FetchLatestGoogleModelsAsync(apiKey, ct);
            string? fallback = available.FirstOrDefault(m => !string.Equals(m, modelId, StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrEmpty(fallback))
                (ok, statusCode, respText) = await SendGoogleRequestAsync(apiKey, fallback, systemPrompt, userPrompt, pngBase64, ct);
        }

        if (!ok)
            throw new InvalidOperationException($"Google Gemini API {statusCode}: {respText}");

        using var doc = JsonDocument.Parse(respText);
        return doc.RootElement.GetProperty("candidates")[0].GetProperty("content").GetProperty("parts")[0].GetProperty("text").GetString() ?? "{}";
    }

    private static async Task<(bool Ok, int StatusCode, string Body)> SendGoogleRequestAsync(
        string apiKey, string modelId, string systemPrompt, string userPrompt, string? pngBase64, CancellationToken ct)
    {
        string url = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(modelId)}:generateContent?key={Uri.EscapeDataString(apiKey)}";

        var parts = new List<object> { new { text = $"{systemPrompt}\n\nUSER REQUEST:\n{userPrompt}" } };
        if (!string.IsNullOrEmpty(pngBase64))
            parts.Add(new { inline_data = new { mime_type = "image/png", data = pngBase64 } });

        var body = new
        {
            contents = new[] { new { parts } },
            generationConfig = new { responseMimeType = "application/json", temperature = 0.05 }
        };

        using var req = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
        };
        using var resp = await Http.SendAsync(req, ct);
        string respText = await resp.Content.ReadAsStringAsync(ct);
        return (resp.IsSuccessStatusCode, (int)resp.StatusCode, respText);
    }

    private static async Task<string> CallOpenAiAsync(
        string apiKey, string model, string systemPrompt, string userPrompt, string? pngBase64, CancellationToken ct)
    {
        string modelId = NormalizeOpenAiModelId(model);
        var (ok, statusCode, respText) = await SendOpenAiRequestAsync(apiKey, modelId, systemPrompt, userPrompt, pngBase64, ct);

        if (!ok && (statusCode == 404 || respText.Contains("model_not_found", StringComparison.OrdinalIgnoreCase)))
        {
            var available = await FetchLatestOpenAiModelsAsync(apiKey, ct);
            string? fallback = available.FirstOrDefault(m => !string.Equals(m, modelId, StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrEmpty(fallback))
                (ok, statusCode, respText) = await SendOpenAiRequestAsync(apiKey, fallback, systemPrompt, userPrompt, pngBase64, ct);
        }

        if (!ok)
            throw new InvalidOperationException($"OpenAI API {statusCode}: {respText}");

        using var doc = JsonDocument.Parse(respText);
        return doc.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString() ?? "{}";
    }

    private static async Task<(bool Ok, int StatusCode, string Body)> SendOpenAiRequestAsync(
        string apiKey, string modelId, string systemPrompt, string userPrompt, string? pngBase64, CancellationToken ct)
    {
        var userContent = new List<object> { new { type = "text", text = userPrompt } };
        if (!string.IsNullOrEmpty(pngBase64))
            userContent.Add(new { type = "image_url", image_url = new { url = $"data:image/png;base64,{pngBase64}", detail = "high" } });

        var body = new
        {
            model = modelId,
            temperature = 0.05,
            response_format = new { type = "json_object" },
            messages = new object[]
            {
                new { role = "system", content = systemPrompt },
                new { role = "user", content = userContent }
            }
        };

        using var req = new HttpRequestMessage(HttpMethod.Post, "https://api.openai.com/v1/chat/completions")
        {
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        using var resp = await Http.SendAsync(req, ct);
        string respText = await resp.Content.ReadAsStringAsync(ct);
        return (resp.IsSuccessStatusCode, (int)resp.StatusCode, respText);
    }

    public static (string Summary, List<BoardElement> Elements) ParseStructuredDiagramJson(string rawJson, double spawnX, double spawnY)
    {
        string cleaned = rawJson.Trim();
        if (cleaned.StartsWith("```"))
        {
            int firstNl = cleaned.IndexOf('\n');
            int lastFence = cleaned.LastIndexOf("```", StringComparison.Ordinal);
            if (firstNl >= 0 && lastFence > firstNl)
                cleaned = cleaned[(firstNl + 1)..lastFence].Trim();
        }

        using var doc = JsonDocument.Parse(cleaned);
        var root = doc.RootElement;
        string summary = root.TryGetProperty("answerText", out var ansEl) && !string.IsNullOrWhiteSpace(ansEl.GetString())
            ? ansEl.GetString()!
            : (root.TryGetProperty("summary", out var sumEl) ? sumEl.GetString() ?? "AI đã vẽ theo yêu cầu." : "AI đã vẽ theo yêu cầu.");

        var list = new List<BoardElement>();

        if (root.TryGetProperty("solid3d", out var s3dEl) && s3dEl.ValueKind == JsonValueKind.Object)
        {
            string kindStr = s3dEl.TryGetProperty("kind", out var kEl) ? kEl.GetString() ?? "" : "";
            if (Enum.TryParse<Solid3DKind>(kindStr, true, out var sKind))
            {
                var solid = GeometryAndPhysicsDiagramBuilder.CreateSolid3D(sKind, spawnX, spawnY, 1.0, "#FF1E293B", 2.6);
                solid.ShowAuxiliaryLines = s3dEl.TryGetProperty("showAuxiliaryLines", out var auxEl) && auxEl.ValueKind == JsonValueKind.True;
                if (s3dEl.TryGetProperty("yaw", out var yEl) && yEl.TryGetDouble(out double yaw)) solid.YawDegrees = yaw;
                if (s3dEl.TryGetProperty("pitch", out var pEl) && pEl.TryGetDouble(out double pitch)) solid.PitchDegrees = pitch;
                if (s3dEl.TryGetProperty("roll", out var rEl) && rEl.TryGetDouble(out double roll)) solid.RollDegrees = roll;
                if (s3dEl.TryGetProperty("labelOverrides", out var loEl) && loEl.ValueKind == JsonValueKind.Object)
                {
                    foreach (var prop in loEl.EnumerateObject())
                        solid.LabelOverrides[prop.Name] = prop.Value.GetString() ?? prop.Name;
                }
                if (s3dEl.TryGetProperty("hiddenLabels", out var hlEl) && hlEl.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in hlEl.EnumerateArray())
                    {
                        string? name = item.GetString();
                        if (!string.IsNullOrWhiteSpace(name)) solid.HiddenLabels.Add(name);
                    }
                }
                if (s3dEl.TryGetProperty("hiddenEdges", out var heEl) && heEl.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in heEl.EnumerateArray())
                    {
                        string? eName = item.GetString();
                        if (!string.IsNullOrWhiteSpace(eName)) solid.HiddenEdges.Add(eName);
                    }
                }
                if (s3dEl.TryGetProperty("edgeStyles", out var esEl) && esEl.ValueKind == JsonValueKind.Object)
                {
                    foreach (var prop in esEl.EnumerateObject())
                    {
                        var st = new Solid3DEdgeStyle();
                        if (prop.Value.TryGetProperty("colorHex", out var cEl)) st.ColorHex = cEl.GetString();
                        if (prop.Value.TryGetProperty("thickness", out var tEl) && tEl.TryGetDouble(out double th)) st.Thickness = th;
                        if (prop.Value.TryGetProperty("dashed", out var dEl) && dEl.ValueKind is JsonValueKind.True or JsonValueKind.False) st.DashOverride = dEl.GetBoolean();
                        solid.EdgeStyles[prop.Name] = st;
                    }
                }
                list.Add(solid);
            }
        }

        if (root.TryGetProperty("graphs", out var gArr) && gArr.ValueKind == JsonValueKind.Array)
        {
            var funcs = new List<(string Expr, string ColorHex)>();
            double range = 6.0;
            foreach (var g in gArr.EnumerateArray())
            {
                string expr = g.TryGetProperty("expression", out var eEl) ? eEl.GetString() ?? "" : "";
                string col = g.TryGetProperty("colorHex", out var cEl) ? cEl.GetString() ?? "#FFDC2626" : "#FFDC2626";
                if (g.TryGetProperty("xRange", out var rEl) && rEl.TryGetDouble(out double xr)) range = Math.Clamp(xr, 2, 20);
                if (!string.IsNullOrWhiteSpace(expr)) funcs.Add((expr, col));
            }
            if (funcs.Count > 0)
                list.AddRange(FunctionGraphBuilder.BuildMultiGraphElements(funcs, spawnX, spawnY, 460, 380, range));
        }

        if (root.TryGetProperty("shapes", out var shArr) && shArr.ValueKind == JsonValueKind.Array)
        {
            foreach (var s in shArr.EnumerateArray())
            {
                string kindStr = s.TryGetProperty("shapeKind", out var skEl) ? skEl.GetString() ?? "Rectangle" : "Rectangle";
                Enum.TryParse<ShapeKind>(kindStr, true, out var sk);
                var sh = new ShapeElement
                {
                    ShapeKind = sk,
                    X = s.TryGetProperty("x", out var xEl) && xEl.TryGetDouble(out double vx) ? vx : spawnX,
                    Y = s.TryGetProperty("y", out var yEl) && yEl.TryGetDouble(out double vy) ? vy : spawnY,
                    Width = s.TryGetProperty("width", out var wEl) && wEl.TryGetDouble(out double vw) ? Math.Max(4, vw) : 120,
                    Height = s.TryGetProperty("height", out var hEl) && hEl.TryGetDouble(out double vh) ? Math.Max(4, vh) : 80,
                    StrokeColorHex = s.TryGetProperty("colorHex", out var cEl) ? cEl.GetString() ?? "#FF1E293B" : "#FF1E293B",
                    FillColorHex = s.TryGetProperty("fillColorHex", out var fEl) ? fEl.GetString() ?? "#00000000" : "#00000000",
                    StrokeThickness = s.TryGetProperty("thickness", out var tEl) && tEl.TryGetDouble(out double vt) ? vt : 2.6,
                    IsDashed = s.TryGetProperty("isDashed", out var dEl) && dEl.ValueKind == JsonValueKind.True,
                    ShowCenter = s.TryGetProperty("showCenter", out var scEl) && scEl.ValueKind == JsonValueKind.True,
                    CenterLabel = s.TryGetProperty("centerLabel", out var clEl) ? clEl.GetString() ?? "O" : "O",
                    ShowRadius = s.TryGetProperty("showRadius", out var srEl) && srEl.ValueKind == JsonValueKind.True
                };
                if (s.TryGetProperty("p1", out var p1El) && p1El.ValueKind == JsonValueKind.Array && p1El.GetArrayLength() >= 2 &&
                    s.TryGetProperty("p2", out var p2El) && p2El.ValueKind == JsonValueKind.Array && p2El.GetArrayLength() >= 2)
                {
                    double x1 = p1El[0].GetDouble(), y1 = p1El[1].GetDouble();
                    double x2 = p2El[0].GetDouble(), y2 = p2El[1].GetDouble();
                    sh.ControlPoints.Add(new InkPoint(x1, y1));
                    sh.ControlPoints.Add(new InkPoint(x2, y2));
                    sh.X = Math.Min(x1, x2);
                    sh.Y = Math.Min(y1, y2);
                    sh.Width = Math.Max(2, Math.Abs(x2 - x1));
                    sh.Height = Math.Max(2, Math.Abs(y2 - y1));
                }
                list.Add(sh);
            }
        }

        if (root.TryGetProperty("texts", out var txArr) && txArr.ValueKind == JsonValueKind.Array)
        {
            foreach (var t in txArr.EnumerateArray())
            {
                string txt = t.TryGetProperty("text", out var txtEl) ? txtEl.GetString() ?? "" : "";
                if (string.IsNullOrEmpty(txt)) continue;
                double fs = t.TryGetProperty("fontSize", out var fsEl) && fsEl.TryGetDouble(out double fsv) ? fsv : 16;
                list.Add(new TextElement
                {
                    Text = txt,
                    X = t.TryGetProperty("x", out var xEl) && xEl.TryGetDouble(out double vx) ? vx : spawnX,
                    Y = t.TryGetProperty("y", out var yEl) && yEl.TryGetDouble(out double vy) ? vy : spawnY,
                    Width = Math.Max(36, txt.Length * fs * 0.7 + 16),
                    Height = fs + 12,
                    FontSize = fs,
                    ColorHex = t.TryGetProperty("colorHex", out var cEl) ? cEl.GetString() ?? "#FF1E293B" : "#FF1E293B",
                    IsBold = !t.TryGetProperty("isBold", out var bEl) || bEl.ValueKind != JsonValueKind.False
                });
            }
        }

        return (summary, list);
    }

    public static (string Summary, List<BoardElement> Elements) ApplyStructuredEditPatchJson(
        string rawJson,
        IReadOnlyList<BoardElement> existing,
        double spawnX,
        double spawnY)
    {
        string cleaned = StripJsonCodeFence(rawJson);
        using var doc = JsonDocument.Parse(cleaned);
        var root = doc.RootElement;

        // If model unexpectedly ignored delta schema and sent full solid3d/shapes instead, guard against losing untouched props
        if (!root.TryGetProperty("patchSolid3D", out _) &&
            !root.TryGetProperty("patchElements", out _) &&
            !root.TryGetProperty("removeIndices", out _) &&
            (root.TryGetProperty("shapes", out _) || root.TryGetProperty("solid3d", out _)))
        {
            var fallback = ParseStructuredDiagramJson(cleaned, spawnX, spawnY);
            if (existing.OfType<Solid3DElement>().FirstOrDefault() is Solid3DElement origS3d &&
                fallback.Elements.OfType<Solid3DElement>().FirstOrDefault() is Solid3DElement parsedS3d)
            {
                parsedS3d.Id = origS3d.Id;
                parsedS3d.X = origS3d.X;
                parsedS3d.Y = origS3d.Y;
                parsedS3d.Width = origS3d.Width;
                parsedS3d.Height = origS3d.Height;
            }
            return fallback;
        }

        string summary = root.TryGetProperty("summary", out var sumEl) && !string.IsNullOrWhiteSpace(sumEl.GetString())
            ? sumEl.GetString()!
            : "Đã chỉnh sửa đúng nội dung yêu cầu.";

        var updated = existing.Select(e => e.Clone(newId: false)).ToList();

        if (root.TryGetProperty("patchSolid3D", out var ps) && ps.ValueKind == JsonValueKind.Object)
        {
            foreach (var s3d in updated.OfType<Solid3DElement>())
            {
                if (ps.TryGetProperty("yaw", out var yEl) && yEl.ValueKind == JsonValueKind.Number) s3d.YawDegrees = yEl.GetDouble();
                if (ps.TryGetProperty("pitch", out var pEl) && pEl.ValueKind == JsonValueKind.Number) s3d.PitchDegrees = pEl.GetDouble();
                if (ps.TryGetProperty("roll", out var rEl) && rEl.ValueKind == JsonValueKind.Number) s3d.RollDegrees = rEl.GetDouble();
                if (ps.TryGetProperty("yawDelta", out var ydEl) && ydEl.ValueKind == JsonValueKind.Number) s3d.YawDegrees += ydEl.GetDouble();
                if (ps.TryGetProperty("pitchDelta", out var pdEl) && pdEl.ValueKind == JsonValueKind.Number) s3d.PitchDegrees += pdEl.GetDouble();
                if (ps.TryGetProperty("rollDelta", out var rdEl) && rdEl.ValueKind == JsonValueKind.Number) s3d.RollDegrees += rdEl.GetDouble();
                if (ps.TryGetProperty("strokeColorHex", out var scEl) && scEl.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(scEl.GetString()))
                    s3d.StrokeColorHex = scEl.GetString()!;
                if (ps.TryGetProperty("fillColorHex", out var fcEl) && fcEl.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(fcEl.GetString()))
                    s3d.FillColorHex = fcEl.GetString()!;
                if (ps.TryGetProperty("strokeThickness", out var stEl) && stEl.ValueKind == JsonValueKind.Number)
                    s3d.StrokeThickness = Math.Clamp(stEl.GetDouble(), 0.8, 12);
                if (ps.TryGetProperty("showLabels", out var slEl) && slEl.ValueKind is JsonValueKind.True or JsonValueKind.False)
                    s3d.ShowLabels = slEl.GetBoolean();
                if (ps.TryGetProperty("showAuxiliaryLines", out var salEl) && salEl.ValueKind is JsonValueKind.True or JsonValueKind.False)
                    s3d.ShowAuxiliaryLines = salEl.GetBoolean();

                if (ps.TryGetProperty("labelOverrides", out var loEl) && loEl.ValueKind == JsonValueKind.Object)
                {
                    foreach (var prop in loEl.EnumerateObject())
                        s3d.LabelOverrides[prop.Name] = prop.Value.GetString() ?? prop.Name;
                }
                if (ps.TryGetProperty("hideLabels", out var hlEl) && hlEl.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in hlEl.EnumerateArray())
                        if (!string.IsNullOrWhiteSpace(item.GetString())) s3d.HiddenLabels.Add(item.GetString()!);
                }
                if (ps.TryGetProperty("showLabelsList", out var shlEl) && shlEl.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in shlEl.EnumerateArray())
                        if (!string.IsNullOrWhiteSpace(item.GetString())) s3d.HiddenLabels.Remove(item.GetString()!);
                }
                if (ps.TryGetProperty("hideEdges", out var heEl) && heEl.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in heEl.EnumerateArray())
                        if (!string.IsNullOrWhiteSpace(item.GetString())) s3d.HiddenEdges.Add(item.GetString()!);
                }
                if (ps.TryGetProperty("showEdges", out var seEl) && seEl.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in seEl.EnumerateArray())
                        if (!string.IsNullOrWhiteSpace(item.GetString())) s3d.HiddenEdges.Remove(item.GetString()!);
                }
                if (ps.TryGetProperty("edgeStyles", out var esEl) && esEl.ValueKind == JsonValueKind.Object)
                {
                    foreach (var prop in esEl.EnumerateObject())
                    {
                        if (!s3d.EdgeStyles.TryGetValue(prop.Name, out var style))
                        {
                            style = new Solid3DEdgeStyle();
                            s3d.EdgeStyles[prop.Name] = style;
                        }
                        if (prop.Value.TryGetProperty("colorHex", out var cEl) && cEl.ValueKind == JsonValueKind.String) style.ColorHex = cEl.GetString();
                        if (prop.Value.TryGetProperty("thickness", out var tEl) && tEl.ValueKind == JsonValueKind.Number) style.Thickness = tEl.GetDouble();
                        if (prop.Value.TryGetProperty("dashed", out var dEl) && dEl.ValueKind is JsonValueKind.True or JsonValueKind.False) style.DashOverride = dEl.GetBoolean();
                    }
                }
            }
        }

        if (root.TryGetProperty("patchElements", out var peArr) && peArr.ValueKind == JsonValueKind.Array)
        {
            foreach (var pe in peArr.EnumerateArray())
            {
                if (!pe.TryGetProperty("index", out var idxEl) || !idxEl.TryGetInt32(out int idx)) continue;
                if (idx < 0 || idx >= updated.Count) continue;

                var el = updated[idx];
                double dx = pe.TryGetProperty("dx", out var dxEl) && dxEl.ValueKind == JsonValueKind.Number ? dxEl.GetDouble() : 0;
                double dy = pe.TryGetProperty("dy", out var dyEl) && dyEl.ValueKind == JsonValueKind.Number ? dyEl.GetDouble() : 0;
                if (Math.Abs(dx) > 1e-6 || Math.Abs(dy) > 1e-6)
                {
                    el.X += dx;
                    el.Y += dy;
                    if (el is ShapeElement shMv && shMv.ControlPoints.Count > 0)
                    {
                        for (int k = 0; k < shMv.ControlPoints.Count; k++)
                            shMv.ControlPoints[k] = shMv.ControlPoints[k] with { X = shMv.ControlPoints[k].X + dx, Y = shMv.ControlPoints[k].Y + dy };
                    }
                }

                if (el is TextElement te)
                {
                    if (pe.TryGetProperty("text", out var txtEl) && txtEl.ValueKind == JsonValueKind.String && txtEl.GetString() != null)
                        te.Text = txtEl.GetString()!;
                    if (pe.TryGetProperty("colorHex", out var tcEl) && tcEl.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(tcEl.GetString()))
                        te.ColorHex = tcEl.GetString()!;
                }
                else if (el is ShapeElement sh)
                {
                    if (pe.TryGetProperty("strokeColorHex", out var scEl) && scEl.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(scEl.GetString()))
                        sh.StrokeColorHex = scEl.GetString()!;
                    else if (pe.TryGetProperty("colorHex", out var cEl) && cEl.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(cEl.GetString()))
                        sh.StrokeColorHex = cEl.GetString()!;
                    if (pe.TryGetProperty("fillColorHex", out var fcEl) && fcEl.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(fcEl.GetString()))
                        sh.FillColorHex = fcEl.GetString()!;
                    if (pe.TryGetProperty("strokeThickness", out var stEl) && stEl.ValueKind == JsonValueKind.Number)
                        sh.StrokeThickness = Math.Clamp(stEl.GetDouble(), 0.5, 16);
                    if (pe.TryGetProperty("isDashed", out var dEl) && dEl.ValueKind is JsonValueKind.True or JsonValueKind.False)
                    {
                        bool dash = dEl.GetBoolean();
                        sh.IsDashed = dash;
                        sh.LineDashPattern = dash ? "Dash" : "Solid";
                        if (sh.ShapeKind is ShapeKind.Line or ShapeKind.DashedLine)
                            sh.ShapeKind = dash ? ShapeKind.DashedLine : ShapeKind.Line;
                    }
                    if (pe.TryGetProperty("showCenter", out var sc2El) && sc2El.ValueKind is JsonValueKind.True or JsonValueKind.False)
                        sh.ShowCenter = sc2El.GetBoolean();
                    if (pe.TryGetProperty("centerLabel", out var clEl) && clEl.ValueKind == JsonValueKind.String && clEl.GetString() != null)
                        sh.CenterLabel = clEl.GetString()!;
                    if (pe.TryGetProperty("showRadius", out var srEl) && srEl.ValueKind is JsonValueKind.True or JsonValueKind.False)
                        sh.ShowRadius = srEl.GetBoolean();
                }
            }
        }

        if (root.TryGetProperty("removeIndices", out var remArr) && remArr.ValueKind == JsonValueKind.Array)
        {
            var toRemove = new HashSet<int>();
            foreach (var r in remArr.EnumerateArray())
                if (r.TryGetInt32(out int ri) && ri >= 0 && ri < updated.Count) toRemove.Add(ri);
            if (toRemove.Count > 0)
                updated = updated.Where((_, idx) => !toRemove.Contains(idx)).ToList();
        }

        if (root.TryGetProperty("addShapes", out var addSh) && addSh.ValueKind == JsonValueKind.Array && addSh.GetArrayLength() > 0)
        {
            var extra = ParseStructuredDiagramJson(JsonSerializer.Serialize(new { shapes = addSh }), spawnX, spawnY);
            updated.AddRange(extra.Elements);
        }
        if (root.TryGetProperty("addTexts", out var addTx) && addTx.ValueKind == JsonValueKind.Array && addTx.GetArrayLength() > 0)
        {
            var extra = ParseStructuredDiagramJson(JsonSerializer.Serialize(new { texts = addTx }), spawnX, spawnY);
            updated.AddRange(extra.Elements);
        }

        return (summary, updated);
    }

    private static string StripJsonCodeFence(string rawJson)
    {
        string cleaned = rawJson.Trim();
        if (cleaned.StartsWith("```"))
        {
            int firstNl = cleaned.IndexOf('\n');
            int lastFence = cleaned.LastIndexOf("```", StringComparison.Ordinal);
            if (firstNl >= 0 && lastFence > firstNl)
                cleaned = cleaned[(firstNl + 1)..lastFence].Trim();
        }
        return cleaned;
    }

    private static string EncodePngBase64(BitmapSource image)
    {
        using var ms = new MemoryStream();
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));
        encoder.Save(ms);
        return Convert.ToBase64String(ms.ToArray());
    }
}
