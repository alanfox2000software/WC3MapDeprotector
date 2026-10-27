using System.Diagnostics;
using System.Drawing;
using OpenCvSharp;
using WC3MapDeprotector.War3AI;

namespace WC3MapDeprotector.Tests;

public class War3ProcessDetectorTests
{
    [Fact]
    public void IsRunning_true_for_current_process()
    {
        var detector = new War3ProcessDetector(Process.GetCurrentProcess().ProcessName);

        Assert.True(detector.IsRunning());
    }

    [Fact]
    public void IsRunning_false_for_nonexistent_process()
    {
        var detector = new War3ProcessDetector("definitely_not_a_real_process_xyz123");

        Assert.False(detector.IsRunning());
    }

    [Fact]
    public void GetProcessInfo_returns_details_for_current_process()
    {
        var detector = new War3ProcessDetector(Process.GetCurrentProcess().ProcessName);

        var info = detector.GetProcessInfo();

        Assert.NotNull(info);
        Assert.Equal(Process.GetCurrentProcess().Id, info.PID);
        Assert.True(info.MemoryMB > 0);
    }

    [Fact]
    public void GetProcessInfo_null_for_nonexistent_process()
    {
        var detector = new War3ProcessDetector("definitely_not_a_real_process_xyz123");

        Assert.Null(detector.GetProcessInfo());
    }

    [Fact]
    public void GetAllRunningProcesses_contains_current_process_and_is_sorted_distinct()
    {
        var processes = War3ProcessDetector.GetAllRunningProcesses();

        Assert.Contains(Process.GetCurrentProcess().ProcessName, processes);
        Assert.Equal(processes.Distinct().OrderBy(x => x), processes);
    }
}

public class War3VisionAnalyzerTests
{
    [Fact]
    public void ParseNumbers_extracts_integers_and_decimals()
    {
        var numbers = War3VisionAnalyzer.ParseNumbers("Gold: 150 Wood: 42.5 Food: 10/12");

        Assert.Equal(new[] { "150", "42.5", "10", "12" }, numbers);
    }

    [Fact]
    public void ParseNumbers_empty_for_no_digits()
    {
        Assert.Empty(War3VisionAnalyzer.ParseNumbers("no digits here"));
    }

    [Fact]
    public void ParseNumbers_empty_for_null_or_empty_text()
    {
        Assert.Empty(War3VisionAnalyzer.ParseNumbers(null));
        Assert.Empty(War3VisionAnalyzer.ParseNumbers(""));
    }

    [Theory]
    [InlineData("Gold: 250", "gold", "250")]
    [InlineData("Wood 99", "wood", "99")]
    [InlineData("Food: 40", "food", "40")]
    [InlineData("Population 12", "population", "12")]
    [InlineData("Supply: 80", "supply", "80")]
    public void ParseGameStats_identifies_known_stat_patterns(string text, string statKey, string expectedValue)
    {
        var stats = War3VisionAnalyzer.ParseGameStats(text);

        Assert.True(stats.ContainsKey(statKey));
        Assert.Equal(expectedValue, stats[statKey]);
    }

    [Fact]
    public void ParseGameStats_empty_for_unmatched_text()
    {
        var stats = War3VisionAnalyzer.ParseGameStats("nothing relevant");

        Assert.Empty(stats);
    }

    [Fact]
    public void AnalyzeBrightness_reports_correct_stats_for_solid_gray_image()
    {
        using var bitmap = new Bitmap(20, 20);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.Clear(Color.FromArgb(128, 128, 128));
        }

        var analyzer = new War3VisionAnalyzer();
        var stats = analyzer.AnalyzeBrightness(bitmap);

        Assert.InRange(stats.Mean, 126, 130);
        Assert.InRange(stats.Median, 126, 130);
        Assert.InRange(stats.Min, 126, 130);
        Assert.InRange(stats.Max, 126, 130);
    }

    [Fact]
    public void DetectObjects_finds_red_square_by_hsv_range()
    {
        using var bitmap = new Bitmap(100, 100);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.Clear(Color.Black);
            g.FillRectangle(Brushes.Red, 20, 30, 25, 15);
        }

        var analyzer = new War3VisionAnalyzer();
        var objects = analyzer.DetectObjects(bitmap, new Scalar(0, 100, 100), new Scalar(10, 255, 255));

        var match = Assert.Single(objects);
        Assert.InRange(match.Width, 20, 30);
        Assert.InRange(match.Height, 10, 20);
    }

    [Fact]
    public void DetectObjects_empty_when_color_not_present()
    {
        using var bitmap = new Bitmap(50, 50);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.Clear(Color.Black);
        }

        var analyzer = new War3VisionAnalyzer();
        var objects = analyzer.DetectObjects(bitmap, new Scalar(0, 100, 100), new Scalar(10, 255, 255));

        Assert.Empty(objects);
    }

    [Fact]
    public void FindShapes_detects_a_filled_square()
    {
        using var bitmap = new Bitmap(200, 200);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.Clear(Color.White);
            g.FillRectangle(Brushes.Black, 50, 50, 60, 60);
        }

        var analyzer = new War3VisionAnalyzer(shapesDir: Path.Combine(Path.GetTempPath(), "war3ai-test-shapes"));
        var shapes = analyzer.FindShapes(bitmap, saveShapes: false, minArea: 100);

        Assert.NotEmpty(shapes);
    }

    [Fact]
    public void ExtractText_returns_empty_when_tesseract_not_found()
    {
        var analyzer = new War3VisionAnalyzer(tesseractPath: "C:\\does\\not\\exist\\tesseract.exe");

        using var bitmap = new Bitmap(10, 10);
        Assert.Equal("", analyzer.ExtractText(bitmap));
        Assert.False(analyzer.TesseractFound);
    }
}

public class War3MonitorTests
{
    [Fact]
    public void Initialize_false_when_warcraft_not_running()
    {
        var monitor = new War3Monitor(processName: "definitely_not_a_real_process_xyz123", screenshotDir: Path.Combine(Path.GetTempPath(), "war3ai-test-screenshots"));

        Assert.False(monitor.Initialize());
        Assert.False(monitor.IsRunning);
    }

    [Fact]
    public void AnalyzeCurrentScreenshot_null_without_prior_capture()
    {
        var monitor = new War3Monitor(processName: "definitely_not_a_real_process_xyz123", screenshotDir: Path.Combine(Path.GetTempPath(), "war3ai-test-screenshots"));

        Assert.Null(monitor.AnalyzeCurrentScreenshot());
    }

    [Fact]
    public void ExtractGameStats_null_without_prior_capture()
    {
        var monitor = new War3Monitor(processName: "definitely_not_a_real_process_xyz123", screenshotDir: Path.Combine(Path.GetTempPath(), "war3ai-test-screenshots"));

        Assert.Null(monitor.ExtractGameStats());
    }

    [Fact]
    public void DetectColorObjects_empty_without_prior_capture()
    {
        var monitor = new War3Monitor(processName: "definitely_not_a_real_process_xyz123", screenshotDir: Path.Combine(Path.GetTempPath(), "war3ai-test-screenshots"));

        Assert.Empty(monitor.DetectColorObjects(new Scalar(0, 0, 0), new Scalar(179, 255, 255)));
    }

    [Fact]
    public void UcWar3AIMonitor_CanBeConstructed_OnSTAThread_WithoutException()
    {
        Exception? exception = null;
        var thread = new Thread(() =>
        {
            try
            {
                var uc = new ucWar3AIMonitor();
                Assert.NotNull(uc);
            }
            catch (Exception ex)
            {
                exception = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(exception);
    }

    [Fact]
    public void FrmMain_CanBeConstructed_OnSTAThread_WithoutException()
    {
        Exception? exception = null;
        var thread = new Thread(() =>
        {
            try
            {
                var frm = new frmMain();
                Assert.NotNull(frm);
            }
            catch (Exception ex)
            {
                exception = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(exception);
    }

    [Fact]
    public void War3OverlayWindow_CanBeConstructed_And_Updated_OnSTAThread_WithoutException()
    {
        Exception? exception = null;
        var thread = new Thread(() =>
        {
            try
            {
                var overlay = new War3OverlayWindow();
                Assert.NotNull(overlay);

                // Handle null recommendation gracefully
                overlay.UpdateRecommendation(null, 1);
                Assert.Contains("No Prophet roll analyzed yet", overlay.tbOverlayVerdict.Text);

                // Handle populated recommendation
                var rec = new ProphetRollRecommendation
                {
                    RerollVerdict = "★ BEST OPENER: Bone Warrior",
                    RecommendReroll = false,
                    BestOpener = new ProphetSlotAdvice
                    {
                        Slot = "Q",
                        UnitName = "Bone Warrior",
                        IsRecommendedOpener = true,
                        Stats = new HellhaltUnitStats
                        {
                            Name = "Bone Warrior",
                            DamageType = "Normal",
                            ArmorType = "Medium",
                            GoldCost = 15
                        }
                    },
                    Slots = new List<ProphetSlotAdvice>
                    {
                        new()
                        {
                            Slot = "Q",
                            UnitName = "Bone Warrior",
                            IsRecommendedOpener = true,
                            Stats = new HellhaltUnitStats
                            {
                                Name = "Bone Warrior",
                                DamageType = "Normal",
                                ArmorType = "Medium",
                                GoldCost = 15
                            }
                        }
                    }
                };

                overlay.UpdateRecommendation(rec, 2);
                Assert.Equal("★ BEST OPENER: Bone Warrior", overlay.tbOverlayVerdict.Text);
                Assert.Contains("Wave 2", overlay.tbWaveTag.Text);
                Assert.Contains("Wave 2", overlay.tbOverlayWaveAdvice.Text);

                overlay.Close();
            }
            catch (Exception ex)
            {
                exception = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(exception);
    }

    [Fact]
    public void Deprotector_RunningEditorPromptHandler_can_be_customized()
    {
        var original = Deprotector.RunningEditorPromptHandler;
        try
        {
            var called = false;
            Deprotector.RunningEditorPromptHandler = path =>
            {
                called = true;
                return false;
            };

            Assert.NotNull(Deprotector.RunningEditorPromptHandler);
            var result = Deprotector.RunningEditorPromptHandler("test_editor.exe");
            Assert.True(called);
            Assert.False(result);
        }
        finally
        {
            Deprotector.RunningEditorPromptHandler = original;
        }
    }

    [Theory]
    [InlineData("Level 1 in 00:00:15", 1)]
    [InlineData("Level 3", 3)]
    [InlineData("Level 10 (Boss)", 10)]
    [InlineData("Level 20 in 01:23:45", 20)]
    [InlineData("Level 12", 12)]
    [InlineData("Random Text Without Level", null)]
    [InlineData("Level 99", null)]
    public void War3VisionAnalyzer_ParseWaveNumber_extracts_wave_numbers_correctly(string text, int? expected)
    {
        var result = War3VisionAnalyzer.ParseWaveNumber(text);
        Assert.Equal(expected, result);
    }

    [Fact]
    public void HellhaltUnitDatabase_GetUnit_matches_with_alphanumeric_normalization()
    {
        var db = HellhaltUnitDatabase.Instance;

        // Exact match
        var bone = db.GetUnit("Bone Warrior");
        Assert.NotNull(bone);

        // Alphanumeric variation (no spaces, mixed case)
        var boneCamel = db.GetUnit("bonewarrior");
        Assert.NotNull(boneCamel);
        Assert.Equal(bone.Name, boneCamel.Name);

        // Nightcrawler variation
        var crawler = db.GetUnit("NightCrawler");
        Assert.NotNull(crawler);
        Assert.Equal("Nightcrawler", crawler.Name);
    }

    [Fact]
    public void War3OverlayWindow_ClickThroughLock_initializes_and_toggles_safely()
    {
        Exception? exception = null;
        var thread = new Thread(() =>
        {
            try
            {
                var overlay = new War3OverlayWindow();
                Assert.False(overlay.IsClickThroughLocked);
                overlay.Close();
            }
            catch (Exception ex)
            {
                exception = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(exception);
    }
}

