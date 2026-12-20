using System.Diagnostics;
using System.IO;
using BHT.AI.Handwriting;
using BHT.Core.Models;
using BHT.DocumentManager;
using BHT.ExportEngine;
using BHT.InkEngine;

namespace BHT.Tests;

public class Phase6PerformanceAndSamplesTests
{
    [Fact]
    public void SampleLessonsGenerator_CreatesValidSampleDataset()
    {
        string tempSamples = Path.Combine(Path.GetTempPath(), $"bht_samples_{Guid.NewGuid():N}");
        try
        {
            SampleLessonsGenerator.GenerateAllSamples(tempSamples);

            string pytagoPath = Path.Combine(tempSamples, "Bai_1_Dinh_Ly_Pytago_Toan_8.bhtwb");
            string ohmPath = Path.Combine(tempSamples, "Bai_2_Dinh_Luat_Om_Vat_Ly_9.bhtwb");
            string pdfPath = Path.Combine(tempSamples, "Phieu_Bai_Tap_Mau_THCS.pdf");

            Assert.True(File.Exists(pytagoPath));
            Assert.True(File.Exists(ohmPath));
            Assert.True(File.Exists(pdfPath));

            var loaded = ProjectSerializer.Load(pytagoPath);
            Assert.Equal(3, loaded.Pages.Count);
            Assert.True(loaded.Pages[1].Strokes.Count >= 6);
        }
        finally
        {
            if (Directory.Exists(tempSamples)) Directory.Delete(tempSamples, true);
        }
    }

    [Fact]
    public void MultiPageStressTest_20Pages_2000Strokes_PerformsFastAndCleanly()
    {
        var doc = new BoardDocument { Title = "Stress Test 20 Trang" };
        doc.Pages.Clear();

        for (int p = 0; p < 20; p++)
        {
            var page = new BoardPage { Title = $"Trang {p + 1}" };
            for (int s = 0; s < 100; s++)
            {
                var stroke = new StrokeData
                {
                    PenType = (PenType)(s % 6),
                    Thickness = 3.0,
                    Points =
                    {
                        new InkPoint(50 + (s % 10) * 60, 50 + (s / 10) * 45, 0.5f),
                        new InkPoint(70 + (s % 10) * 60, 62 + (s / 10) * 45, 0.7f),
                        new InkPoint(90 + (s % 10) * 60, 54 + (s / 10) * 45, 0.6f)
                    }
                };
                page.Strokes.Add(stroke);
            }
            doc.Pages.Add(page);
        }

        string path = Path.Combine(Path.GetTempPath(), $"bht_stress_{Guid.NewGuid():N}.bhtwb");
        try
        {
            var sw = Stopwatch.StartNew();
            ProjectSerializer.Save(doc, path);
            var reloaded = ProjectSerializer.Load(path);
            sw.Stop();

            Assert.Equal(20, reloaded.Pages.Count);
            Assert.Equal(100, reloaded.Pages[19].Strokes.Count);
            Assert.True(sw.ElapsedMilliseconds < 4000, $"Save+Load took {sw.ElapsedMilliseconds}ms");

            // Partial erase & AI beautify on page 0
            var eraseRes = PartialEraserEngine.ErasePartial(reloaded.Pages[0], 70, 56, 20);
            Assert.True(eraseRes.HasChanges);

            var beautifyRes = new HandwritingBeautifierService()
                .BeautifyVectorStrokes(reloaded.Pages[1].Strokes.Take(20).ToList(), BeautifyMode.Standard, 0.8);
            Assert.Equal(20, beautifyRes.BeautifiedStrokes.Count);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
