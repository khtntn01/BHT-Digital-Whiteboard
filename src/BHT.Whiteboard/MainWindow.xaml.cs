using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using BHT.AI.Handwriting;
using BHT.AI.Recognition;
using BHT.Core.Canvas;
using BHT.Core.Models;
using BHT.Core.UndoRedo;
using BHT.DocumentManager;
using BHT.DrawingTools;
using BHT.ExportEngine;
using BHT.InkEngine;
using BHT.PdfAndMedia;
using BHT.Presentation;
using BHT.Settings;

namespace BHT.Whiteboard;

public partial class MainWindow : Window
{
    private readonly SettingsService _settingsService = new();
    private readonly List<BoardDocument> _openBoards = new();
    private readonly Dictionary<Guid, string?> _boardFilePaths = new();
    private readonly Dictionary<Guid, UndoRedoManager> _pageUndoManagers = new();
    private readonly BoardCanvasController _canvasController;
    private readonly AutoSaveService _autoSaveService;
    private readonly HandwritingBeautifierService _beautifierService = new();
    private readonly MathExpressionRecognizer _mathRecognizer = new();
    private readonly TeachingAssistantService _teachingAssistant = new();
    private readonly PresentationRevealController _revealController = new();
    private readonly LectureRecorderService _recorderService = new();

    private int _activeBoardIndex;
    private bool _hasUnsavedChanges;
    private bool _isFullscreen;
    private WindowState _prevWindowState;
    private WindowStyle _prevWindowStyle;
    private bool _isInitializing = true;
    private bool _isUpdatingInspector;
    private System.Windows.Media.Imaging.BitmapSource? _pendingAiImage;
    private Point _presetDragStart;
    private CasioCalculatorWindow? _casioCalculator;
    private List<BoardElement> _lastAiDrawnElements = new();
    private char _nextPointLetter = 'A';
    private double _lastGraphAxisX, _lastGraphAxisY, _lastGraphAxisW = 460, _lastGraphAxisH = 380;
    private double _lastGraphPxPerUnit = 32.0;
    private bool _hasLastGraphAxis;
    private List<Guid> _lastGraphElementIds = new();
    private readonly List<GraphFunctionSpec> _workingGraphFunctions = new();
    private readonly List<GraphPointSpec> _workingGraphPoints = new();
    private char _nextGraphPointLetter = 'A';
    private string _activeToolPanelKey = "Pen";
    private string? _inspectorTargetKey;

    private BoardDocument ActiveBoard => _openBoards[_activeBoardIndex];
    private BoardPage ActivePage => ActiveBoard.ActivePage;

    public MainWindow()
    {
        InitializeComponent();

        _canvasController = new BoardCanvasController(InkSurface)
        {
            ElementExtraRenderer = ElementVisualRenderer.RenderElement,
            InterceptWorldClickHook = TryHandleGraphPointPickClick
        };
        _canvasController.SelectionChanged += (_, _) => UpdateSelectionSizeReadout();
        _openBoards.Add(new BoardDocument { Title = "Bảng giảng dạy 1" });
        ThemeManager.ApplyTheme(_settingsService.Current.Theme);

        _autoSaveService = new AutoSaveService(
            () => _openBoards,
            () => _hasUnsavedChanges,
            _settingsService.Current.AutoSaveIntervalSeconds);
        _autoSaveService.AutoSaved += (_, dt) =>
        {
            TxtSaveStatus.Text = $"● Tự động lưu lúc {dt:HH:mm:ss}";
        };

        PopulateTypedFontsCombo();
        BuildColorSwatches();
        BuildInspectorColorSwatches();
        BuildPenPresets();
        SyncSettingsToUi();
        SyncGeometryToolHighlights();
        InitializeDefaultGraphState();
        BindCurrentPageToSurface();
        RebuildBoardTabs();
        ShowRightPropertiesFor("Pen");

        InkSurface.ViewportChanged += (_, _) => UpdateZoomLabel();
        InkSurface.BoardContentModified += (_, _) => MarkDirty();
        InkSurface.LassoCompleted += InkSurface_LassoCompleted;
        QuickPenBlack.IsChecked = true;

        KeyDown += MainWindow_KeyDown;
        Drop += MainWindow_Drop;
        InkSurface.PreviewMouseLeftButtonDown += (s, args) =>
        {
            if (args.ClickCount == 2) InkSurface_MouseDoubleClick(s, args);
        };
        Loaded += MainWindow_Loaded;
        Closing += MainWindow_Closing;

        _isInitializing = false;
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        // Only offer recovery if previous session ended unexpectedly (active_session.lock remained on disk)
        var recovered = _autoSaveService.BeginSessionAndConsumeCrashRecovery();
        if (recovered.Count > 0)
        {
            var res = MessageBox.Show(
                $"Phát hiện {recovered.Count} bảng viết chưa lưu do phiên trước tắt đột ngột. Bạn có muốn khôi phục không?",
                "Khôi phục dữ liệu tự động lưu",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (res == MessageBoxResult.Yes)
            {
                _openBoards.Clear();
                foreach (var (_, doc) in recovered)
                    _openBoards.Add(doc);
                _activeBoardIndex = 0;
                RebuildBoardTabs();
                BindCurrentPageToSurface();
                TxtSaveStatus.Text = "● Đã khôi phục bản tự động lưu";
            }
        }

        _ = CheckGitHubUpdateQuietlyAsync();
    }

    private void BtnRestoreLastSession_Click(object sender, RoutedEventArgs e)
    {
        CloseAllPopups();
        var lastDocs = _autoSaveService.LoadLastSessionDocuments();
        if (lastDocs.Count == 0)
        {
            MessageBox.Show("Chưa có dữ liệu phiên làm việc trước để khôi phục.", "Khôi phục phiên trước", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        foreach (var (_, doc) in lastDocs)
            _openBoards.Add(doc);
        _activeBoardIndex = _openBoards.Count - 1;
        RebuildBoardTabs();
        BindCurrentPageToSurface();
        TxtSaveStatus.Text = "● Đã mở lại phiên làm việc trước";
    }

    private async Task CheckGitHubUpdateQuietlyAsync()
    {
        var info = await GitHubUpdateService.CheckForUpdateAsync();
        if (info != null && info.IsNewerThanCurrent)
        {
            TxtSaveStatus.Text = $"🔔 Có phiên bản mới {info.TagName} trên GitHub (Mở ☕ Mời Cafe để cập nhật)";
            BtnCoffeeAbout.Content = $"☕ Mời Cafe • Mới {info.TagName}";
        }
    }

    private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_recorderService.IsRecording) _recorderService.Stop();
        _recorderService.Dispose();
        _autoSaveService.EndSessionCleanly();
        _autoSaveService.Dispose();
        _settingsService.Save();
    }

    private void MarkDirty()
    {
        _hasUnsavedChanges = true;
        TxtSaveStatus.Text = "● Có thay đổi chưa lưu";
        UpdateUndoRedoButtons();
    }

    private UndoRedoManager GetUndoManager(BoardPage page)
    {
        if (!_pageUndoManagers.TryGetValue(page.Id, out var mgr))
        {
            mgr = new UndoRedoManager();
            mgr.HistoryChanged += (_, _) =>
            {
                _hasUnsavedChanges = true;
                UpdateUndoRedoButtons();
            };
            _pageUndoManagers[page.Id] = mgr;
        }
        return mgr;
    }

    private void BindCurrentPageToSurface()
    {
        var page = ActivePage;
        var undo = GetUndoManager(page);
        _canvasController.Selection.Clear();
        InkSurface.BindPage(page, undo);

        RefreshPageSelectorUi();
        UpdateZoomLabel();
        UpdateUndoRedoButtons();

        foreach (ComboBoxItem item in CmbBackground.Items)
        {
            if (item.Tag?.ToString() == page.BackgroundStyle.ToString())
            {
                CmbBackground.SelectedItem = item;
                break;
            }
        }
    }

    private void RefreshPageSelectorUi()
    {
        _isInitializing = true;
        CmbPages.Items.Clear();
        for (int i = 0; i < ActiveBoard.Pages.Count; i++)
        {
            CmbPages.Items.Add($"{i + 1}. {ActiveBoard.Pages[i].Title}");
        }
        CmbPages.SelectedIndex = ActiveBoard.ActivePageIndex;
        TxtPageIndicator.Text = $"({ActiveBoard.ActivePageIndex + 1} / {ActiveBoard.Pages.Count})";
        _isInitializing = false;
    }

    private void UpdateZoomLabel() => TxtZoom.Text = $"{Math.Round(InkSurface.Transform.Zoom * 100)}%";

    private void UpdateUndoRedoButtons()
    {
        var undo = GetUndoManager(ActivePage);
        BtnUndo.IsEnabled = undo.CanUndo;
        BtnRedo.IsEnabled = undo.CanRedo;
    }

    private void BuildColorSwatches()
    {
        ColorSwatchesPanel.Children.Clear();
        foreach (var hex in _settingsService.Current.CustomColorPalette)
        {
            var color = StrokeGeometryBuilder.ParseColor(hex, 1.0);
            var btn = new Button
            {
                Width = 26,
                Height = 26,
                Margin = new Thickness(0, 0, 5, 5),
                Background = new SolidColorBrush(color),
                BorderBrush = Brushes.Gray,
                BorderThickness = new Thickness(1),
                Tag = hex,
                ToolTip = hex
            };
            btn.Click += (_, _) =>
            {
                InkSurface.CurrentColorHex = hex;
                if (_canvasController.Selection.HasSelection)
                {
                    _canvasController.Selection.RecolorSelection(ActivePage, hex);
                    InkSurface.RedrawAll();
                    MarkDirty();
                }
            };
            ColorSwatchesPanel.Children.Add(btn);
        }
        BuildInspectorColorSwatches();
    }

    private void BuildInspectorColorSwatches()
    {
        if (SelShapeStrokeColors == null || SelShapeFillColors == null || SelTextColors == null || SelStrokeColors == null)
            return;

        string[] strokePalette = { "#FF111827", "#FF1E40AF", "#FFDC2626", "#FF059669", "#FFD97706", "#FF7C3AED", "#FF0891B2", "#FFFFFFFF" };
        string[] fillPalette = { "#00000000", "#FFDBEAFE", "#FFFEF9C3", "#FFD1FAE5", "#FFFCE7F3", "#FFE2E8F0", "#FFFFFFFF" };
        string[] textBgPalette = { "#00FFFFFF", "#FFFFFFFF", "#FFFEF9C3", "#FFDBEAFE", "#FFD1FAE5", "#FFFCE7F3" };

        PopulateMiniSwatches(SelShapeStrokeColors, strokePalette, hex => ApplySelectedShapeColor(hex, isFill: false));
        PopulateMiniSwatches(SelShapeFillColors, fillPalette, hex => ApplySelectedShapeColor(hex, isFill: true));
        PopulateMiniSwatches(SelTextColors, strokePalette, ApplySelectedTextColor);
        if (SelTextBgColors != null)
            PopulateMiniSwatches(SelTextBgColors, textBgPalette, ApplySelectedTextBgColor);
        PopulateMiniSwatches(SelStrokeColors, strokePalette, ApplySelectedStrokeColor);
        if (Sel3DColors != null)
            PopulateMiniSwatches(Sel3DColors, strokePalette, ApplySelected3DColor);
        if (Sel3DFillColors != null)
            PopulateMiniSwatches(Sel3DFillColors, fillPalette, ApplySelected3DFillColor);
        if (Sel3DEdgeColors != null)
            PopulateMiniSwatches(Sel3DEdgeColors, strokePalette, ApplySelected3DEdgeColor);
        if (SelMathColors != null)
            PopulateMiniSwatches(SelMathColors, strokePalette, ApplySelectedMathColor);
        if (SelMaskColors != null)
        {
            string[] maskPalette = { "#FF1E293B", "#FF0F172A", "#FF1E40AF", "#FF059669", "#FF7C3AED", "#FF991B1B", "#FFD97706" };
            PopulateMiniSwatches(SelMaskColors, maskPalette, ApplySelectedMaskColor);
        }
    }

    private static void PopulateMiniSwatches(Panel host, string[] palette, Action<string> onPick)
    {
        host.Children.Clear();
        foreach (var hex in palette)
        {
            bool transparent = hex.StartsWith("#00", StringComparison.OrdinalIgnoreCase);
            var btn = new Button
            {
                Width = 22,
                Height = 22,
                Margin = new Thickness(0, 0, 4, 4),
                Background = transparent ? Brushes.White : new SolidColorBrush(StrokeGeometryBuilder.ParseColor(hex, 1.0)),
                Content = transparent ? "∅" : null,
                FontSize = 11,
                Padding = new Thickness(0),
                BorderBrush = Brushes.Gray,
                BorderThickness = new Thickness(1),
                ToolTip = transparent ? "Không tô nền" : hex
            };
            btn.Click += (_, _) => onPick(hex);
            host.Children.Add(btn);
        }
    }

    private void BuildPenPresets()
    {
        PenPresetsPanel.Children.Clear();
        if (_settingsService.Current.FavoritePens.Count == 0)
        {
            PenPresetsPanel.Children.Add(new TextBlock
            {
                Text = "Chưa có bút yêu thích. Bấm '+ Lưu bút' để thêm.",
                FontSize = 11,
                Foreground = Brushes.SlateGray,
                Margin = new Thickness(2)
            });
            return;
        }

        foreach (var preset in _settingsService.Current.FavoritePens)
        {
            var chip = new Border
            {
                CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(Color.FromRgb(203, 213, 225)),
                Background = new SolidColorBrush(Color.FromRgb(248, 250, 252)),
                Margin = new Thickness(0, 0, 5, 5),
                Padding = new Thickness(2, 1, 2, 1)
            };

            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            var dot = new Border
            {
                Width = 9,
                Height = 9,
                CornerRadius = new CornerRadius(4.5),
                Margin = new Thickness(4, 0, 4, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            try { dot.Background = (SolidColorBrush)new BrushConverter().ConvertFromString(preset.ColorHex)!; }
            catch { dot.Background = Brushes.Black; }

            var btnSelect = new Button
            {
                Content = preset.Name,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(2, 3, 4, 3),
                FontSize = 11.5,
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center
            };
            btnSelect.Click += (_, _) => ApplyPenPreset(preset);

            var btnDelete = new Button
            {
                Content = "✕",
                Width = 18,
                Height = 18,
                FontSize = 10,
                Padding = new Thickness(0),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = new SolidColorBrush(Color.FromRgb(100, 116, 139)),
                Cursor = Cursors.Hand,
                ToolTip = $"Xóa bút yêu thích \"{preset.Name}\"",
                VerticalAlignment = VerticalAlignment.Center
            };
            var presetToRemove = preset;
            btnDelete.Click += (_, _) =>
            {
                _settingsService.Current.FavoritePens.Remove(presetToRemove);
                _settingsService.Save();
                BuildPenPresets();
                TxtSaveStatus.Text = $"● Đã xóa bút yêu thích: {presetToRemove.Name}";
            };

            row.Children.Add(dot);
            row.Children.Add(btnSelect);
            row.Children.Add(btnDelete);
            chip.Child = row;
            PenPresetsPanel.Children.Add(chip);
        }
    }

    private void ApplyPenPreset(PenPreset preset)
    {
        InkSurface.CurrentTool = ActiveTool.Pen;
        InkSurface.CurrentPenType = preset.PenType;
        InkSurface.CurrentColorHex = preset.ColorHex;
        InkSurface.CurrentThickness = preset.Thickness;
        InkSurface.CurrentOpacity = preset.Opacity;
        InkSurface.UsePressure = preset.UsePressure;
        InkSurface.UseTilt = preset.UseTilt;

        SldThickness.Value = preset.Thickness;
        SldOpacity.Value = preset.Opacity * 100.0;
        ChkPressure.IsChecked = preset.UsePressure;
        ChkTilt.IsChecked = preset.UseTilt;

        SelectLeftToolToggle(ToolPen);
        HighlightPenTypeToggle(preset.PenType);
    }

    private void SyncSettingsToUi()
    {
        var s = _settingsService.Current;
        ChkPalmRejection.IsChecked = s.PalmRejectionEnabled;
        InkSurface.PalmRejectionEnabled = s.PalmRejectionEnabled;
        SldEraserSize.Value = s.EraserRadius;
        InkSurface.EraserRadius = s.EraserRadius;

        // Default ballpoint thickness on launch: 1.0 px
        InkSurface.CurrentThickness = 1.0;
        if (SldThickness != null) SldThickness.Value = 1.0;
        if (TxtThickness != null) TxtThickness.Text = "1.0 px";

        foreach (ComboBoxItem item in CmbTheme.Items)
        {
            if (item.Tag?.ToString() == s.Theme.ToString())
            {
                CmbTheme.SelectedItem = item;
                break;
            }
        }
    }

    private void RebuildBoardTabs()
    {
        BoardTabsPanel.Children.Clear();
        for (int i = 0; i < _openBoards.Count; i++)
        {
            int index = i;
            var doc = _openBoards[i];
            var btn = new ToggleButton
            {
                Content = doc.Title,
                IsChecked = i == _activeBoardIndex,
                Style = (Style)FindResource("PillToggleStyle"),
                Margin = new Thickness(0, 0, 4, 0),
                Padding = new Thickness(10, 3, 10, 3)
            };
            btn.Click += (_, _) =>
            {
                _activeBoardIndex = index;
                RebuildBoardTabs();
                BindCurrentPageToSurface();
            };
            BoardTabsPanel.Children.Add(btn);
        }
    }

    #region Event Handlers

    private void BtnCoffeeAbout_Click(object sender, RoutedEventArgs e)
    {
        CloseAllPopups();
        var win = new AboutCoffeeWindow(_settingsService) { Owner = this };
        win.ShowDialog();
    }

    private void BtnCalculator_Click(object sender, RoutedEventArgs e)
    {
        CloseAllPopups();
        if (_casioCalculator == null || !_casioCalculator.IsLoaded)
        {
            _casioCalculator = new CasioCalculatorWindow(text =>
            {
                GetViewportCenterWorld(out double wx, out double wy);
                var te = MediaImportService.CreateTextElement(text, wx, wy, InkSurface.CurrentColorHex, 24, GetSelectedTypedFont());
                GetUndoManager(ActivePage).ExecuteCommand(new AddElementCommand(ActivePage, te, "Dán kết quả Casio"));
                InkSurface.RefreshElements();
                MarkDirty();
                TxtSaveStatus.Text = "● Đã dán kết quả máy tính lên bảng";
            })
            { Owner = this };
            _casioCalculator.Show();
        }
        else if (_casioCalculator.IsVisible)
        {
            _casioCalculator.Hide();
        }
        else
        {
            _casioCalculator.DockToOwnerRight();
            _casioCalculator.Show();
            _casioCalculator.Activate();
        }
    }

    private void MainWindow_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F11) { ToggleFullscreen(); return; }
        if (Keyboard.FocusedElement is System.Windows.Controls.Primitives.TextBoxBase) return;

        var mods = Keyboard.Modifiers;
        if (mods == ModifierKeys.Control && e.Key == Key.Z) { BtnUndo_Click(sender, e); return; }
        if (mods == ModifierKeys.Control && e.Key == Key.Y) { BtnRedo_Click(sender, e); return; }
        if (mods == ModifierKeys.Control && e.Key == Key.S) { BtnSaveDoc_Click(sender, e); return; }
        if (mods == ModifierKeys.Control && e.Key == Key.O) { BtnOpenDoc_Click(sender, e); return; }
        if (mods == ModifierKeys.Control && e.Key == Key.C) { BtnCopy_Click(sender, e); return; }
        if (mods == ModifierKeys.Control && e.Key == Key.X) { BtnCut_Click(sender, e); return; }
        if (mods == ModifierKeys.Control && e.Key == Key.V) { BtnPaste_Click(sender, e); return; }
        if (mods == ModifierKeys.Control && e.Key == Key.G) { BtnGroupSelection_Click(sender, e); return; }
        if (mods == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.G) { BtnUngroupSelection_Click(sender, e); return; }
        if (e.Key == Key.Delete) { BtnDeleteSelection_Click(sender, e); return; }

        if (mods != ModifierKeys.None) return;
        switch (e.Key)
        {
            case Key.P: HorizontalTool_Click(ToolPen, e); break;
            case Key.E: HorizontalTool_Click(ToolEraser, e); break;
            case Key.S: HorizontalTool_Click(ToolSelect, e); break;
            case Key.L: ActivateQuickShapeShortcut(ShapeKind.Line, "Đường thẳng"); break;
            case Key.D: ActivateQuickShapeShortcut(ShapeKind.DashedLine, "Đường nét đứt"); break;
            case Key.A: ActivateQuickShapeShortcut(ShapeKind.Arrow, "Mũi tên"); break;
            case Key.C: ActivateQuickShapeShortcut(ShapeKind.Circle, "Đường tròn"); break;
            case Key.R: ActivateQuickShapeShortcut(ShapeKind.Rectangle, "Hình chữ nhật"); break;
            case Key.T: ActivateQuickShapeShortcut(ShapeKind.Triangle, "Tam giác"); break;
        }
    }

    private void ActivateQuickShapeShortcut(ShapeKind kind, string label)
    {
        CloseAllPopups();
        _canvasController.ActiveShapeKind = kind;
        _canvasController.Selection.Clear();
        InkSurface.CurrentTool = ActiveTool.Shape;
        SelectLeftToolToggle(ToolShape);
        ShowRightPropertiesFor("Geometry");
        SyncGeometryToolHighlights();
        InkSurface.RefreshOverlay();
        TxtSaveStatus.Text = $"● Công cụ nhanh: {label} (giữ Shift để khóa góc 15° / hình đều)";
    }

    private void HorizontalTool_Click(object sender, RoutedEventArgs e)
    {
        CloseAllPopups();
        if (sender is not ToggleButton tb) return;
        string key = tb.Tag?.ToString() ?? "Pen";

        SelectLeftToolToggle(tb);
        ClearQuickPenChecks();
        _activeToolPanelKey = key;
        ShowRightPropertiesFor(key);

        if (key != "Select" && _canvasController.Selection.HasSelection)
            _canvasController.Selection.Clear();

        switch (key)
        {
            case "Pen":
                InkSurface.CurrentTool = ActiveTool.Pen;
                break;
            case "Eraser":
                InkSurface.CurrentTool = ActiveTool.Eraser;
                break;
            case "Select":
                InkSurface.CurrentTool = ActiveTool.Select;
                UpdateSelectionSizeReadout();
                break;
            case "HandPan":
                InkSurface.CurrentTool = ActiveTool.HandPan;
                break;
            case "Geometry":
                _canvasController.ActiveShapeKind = null;
                InkSurface.CurrentTool = ActiveTool.Shape;
                SyncGeometryToolHighlights();
                break;
            case "Graph":
            case "Physics":
                InkSurface.CurrentTool = ActiveTool.Select;
                break;
            case "Text":
                InkSurface.CurrentTool = ActiveTool.Select;
                OpenTextOrMathDialog(false, 120, 120);
                break;
            case "AI":
                InkSurface.CurrentTool = ActiveTool.BeautifyLasso;
                break;
        }
        InkSurface.RefreshOverlay();
    }

    private void ShowRightPropertiesFor(string key)
    {
        if (key != "Graph" && BtnPickPointOnGraph?.IsChecked == true)
            BtnPickPointOnGraph.IsChecked = false;

        StackPanel[] panels = { PropPen, PropEraser, PropSelect, PropGeometry, PropGraph, PropPhysics, PropText, PropAi };
        foreach (var p in panels)
            if (p != null) p.Visibility = Visibility.Collapsed;

        switch (key)
        {
            case "Pen":
                PropPen.Visibility = Visibility.Visible;
                TxtPropHeader.Text = "THUỘC TÍNH: BÚT VIẾT";
                break;
            case "Eraser":
                PropEraser.Visibility = Visibility.Visible;
                TxtPropHeader.Text = "THUỘC TÍNH: TẨY NÉT";
                break;
            case "Select":
            case "HandPan":
                PropSelect.Visibility = Visibility.Visible;
                TxtPropHeader.Text = "THUỘC TÍNH: CHỌN & KÍCH THƯỚC";
                break;
            case "Geometry":
                PropGeometry.Visibility = Visibility.Visible;
                TxtPropHeader.Text = "CÔNG CỤ TOÁN HỌC & HÌNH";
                break;
            case "Graph":
                PropGraph.Visibility = Visibility.Visible;
                TxtPropHeader.Text = "CÔNG CỤ VẼ ĐỒ THỊ";
                break;
            case "Physics":
                PropPhysics.Visibility = Visibility.Visible;
                TxtPropHeader.Text = "CÔNG CỤ VẬT LÝ";
                break;
            case "Text":
                PropText.Visibility = Visibility.Visible;
                TxtPropHeader.Text = "VĂN BẢN & CÔNG THỨC";
                break;
            case "AI":
                PropAi.Visibility = Visibility.Visible;
                TxtPropHeader.Text = "TRỢ LÝ AI & ĐÁNH MÁY";
                break;
        }
    }

    private void BtnToggleRightPanel_Click(object sender, RoutedEventArgs e)
    {
        bool isVisible = RightPropertiesPanel.Visibility == Visibility.Visible;
        RightPropertiesPanel.Visibility = isVisible ? Visibility.Collapsed : Visibility.Visible;
        BtnToggleRightPanel.IsChecked = !isVisible;
    }

    private void PopulateTypedFontsCombo()
    {
        CmbTypedFont.Items.Clear();
        CmbSelTextFont?.Items.Clear();
        string[] preferred =
        {
            "Segoe UI", "Times New Roman", "Arial", "Tahoma",
            "Cambria", "Calibri", "Consolas", "Segoe Print", "Segoe Script"
        };
        var added = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in preferred)
        {
            CmbTypedFont.Items.Add(p);
            CmbSelTextFont?.Items.Add(p);
            added.Add(p);
        }
        foreach (var ff in Fonts.SystemFontFamilies.OrderBy(f => f.Source))
        {
            if (added.Add(ff.Source))
            {
                CmbTypedFont.Items.Add(ff.Source);
                CmbSelTextFont?.Items.Add(ff.Source);
            }
        }

        string def = _settingsService.Current.DefaultTypedFontFamily;
        for (int i = 0; i < CmbTypedFont.Items.Count; i++)
        {
            if (string.Equals(CmbTypedFont.Items[i]?.ToString(), def, StringComparison.OrdinalIgnoreCase))
            {
                CmbTypedFont.SelectedIndex = i;
                return;
            }
        }
        CmbTypedFont.SelectedIndex = 0;
    }

    private void CmbTypedFont_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing || CmbTypedFont.SelectedItem == null) return;
        _settingsService.Current.DefaultTypedFontFamily = CmbTypedFont.SelectedItem.ToString() ?? "Segoe UI";
        _settingsService.Save();
    }

    private string GetSelectedTypedFont() =>
        CmbTypedFont?.SelectedItem?.ToString() ?? _settingsService.Current.DefaultTypedFontFamily;

    private double GetSelectedTypedFontSize() =>
        double.TryParse((CmbTypedSize?.SelectedItem as ComboBoxItem)?.Content?.ToString(),
            System.Globalization.CultureInfo.InvariantCulture, out double v) ? v : 26;

    private void PopupToggle_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleButton tb) return;
        string? popupName = tb.Tag?.ToString();
        if (string.IsNullOrEmpty(popupName)) return;
        if (FindName(popupName) is Popup popup)
        {
            bool next = !popup.IsOpen;
            CloseAllPopups(except: popup);
            popup.IsOpen = next;
        }
        tb.IsChecked = false;
    }

    private void QuickPenSlot_Click(object sender, RoutedEventArgs e)
    {
        CloseAllPopups();
        if (sender is not ToggleButton tb) return;
        var parts = (tb.Tag?.ToString() ?? "").Split('|');
        if (parts.Length < 4) return;

        if (Enum.TryParse<PenType>(parts[0], out var penType) &&
            double.TryParse(parts[2], System.Globalization.CultureInfo.InvariantCulture, out double thickness) &&
            double.TryParse(parts[3], System.Globalization.CultureInfo.InvariantCulture, out double opacity))
        {
            InkSurface.CurrentTool = ActiveTool.Pen;
            InkSurface.CurrentPenType = penType;
            InkSurface.CurrentColorHex = parts[1];
            InkSurface.CurrentThickness = thickness;
            InkSurface.CurrentOpacity = opacity;

            SldThickness.Value = thickness;
            SldOpacity.Value = opacity * 100.0;
            HighlightPenTypeToggle(penType);
            SelectLeftToolToggle(ToolPen);
            ShowRightPropertiesFor("Pen");

            ClearQuickPenChecks();
            tb.IsChecked = true;
        }
    }

    private void QuickThickness_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b && double.TryParse(b.Tag?.ToString(), System.Globalization.CultureInfo.InvariantCulture, out double val))
        {
            SldThickness.Value = val;
        }
    }

    private void ClearQuickPenChecks()
    {
        ToggleButton[] dots = { QuickPenBlack, QuickPenBlue, QuickPenRed, QuickPenHighlight };
        foreach (var d in dots) d.IsChecked = false;
    }

    private void CloseAllPopups(Popup? except = null)
    {
        Popup[] all = { PopupFile, PopupInsert, PopupClassroom, PopupPages };
        foreach (var p in all)
        {
            if (p != null && !ReferenceEquals(p, except))
                p.IsOpen = false;
        }
    }

    private void SelectLeftToolToggle(ToggleButton active)
    {
        ToggleButton[] all = { ToolPen, ToolEraser, ToolSelect, ToolHandPan, ToolShape, ToolGraph, ToolPhysics, ToolText, ToolBeautify };
        foreach (var b in all) b.IsChecked = ReferenceEquals(b, active);
    }

    private void PenType_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleButton tb) return;
        if (Enum.TryParse<PenType>(tb.Tag?.ToString(), out var penType))
        {
            InkSurface.CurrentTool = ActiveTool.Pen;
            InkSurface.CurrentPenType = penType;
            SelectLeftToolToggle(ToolPen);
            HighlightPenTypeToggle(penType);
            if (penType == PenType.Highlighter && SldOpacity.Value > 60)
                SldOpacity.Value = 42;
            else if (penType != PenType.Highlighter && SldOpacity.Value < 60)
                SldOpacity.Value = 100;
        }
    }

    private void HighlightPenTypeToggle(PenType penType)
    {
        ToggleButton[] all = { PenRegular, PenFountain, PenHighlighter };
        foreach (var b in all) b.IsChecked = b.Tag?.ToString() == penType.ToString();
    }

    private void EraserMode_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleButton tb) return;
        if (Enum.TryParse<EraserMode>(tb.Tag?.ToString(), out var mode))
        {
            InkSurface.CurrentTool = ActiveTool.Eraser;
            InkSurface.CurrentEraserMode = mode;
            SelectLeftToolToggle(ToolEraser);
            ToggleButton[] all = { ErasePartial, EraseWhole, EraseLasso };
            foreach (var b in all) b.IsChecked = ReferenceEquals(b, tb);
        }
    }

    private void SyncGeometryToolHighlights()
    {
        if (GeometryShapeButtonsPanel != null)
        {
            string? activeShape = _canvasController.ActiveShapeKind?.ToString();
            foreach (var child in GeometryShapeButtonsPanel.Children.OfType<ToggleButton>())
                child.IsChecked = activeShape != null && string.Equals(child.Tag?.ToString(), activeShape, StringComparison.Ordinal);
        }

        if (GeometryInstrumentButtonsPanel != null)
        {
            string? activeInst = _canvasController.Instrument.IsVisible
                ? _canvasController.Instrument.Kind.ToString()
                : null;
            foreach (var child in GeometryInstrumentButtonsPanel.Children.OfType<ToggleButton>())
                child.IsChecked = activeInst != null && string.Equals(child.Tag?.ToString(), activeInst, StringComparison.Ordinal);
        }
    }

    private void ShapeSelect_Click(object sender, RoutedEventArgs e)
    {
        if (sender is ToggleButton btn && Enum.TryParse<ShapeKind>(btn.Tag?.ToString(), out var kind))
        {
            _canvasController.ActiveShapeKind = _canvasController.ActiveShapeKind == kind ? null : kind;
            _canvasController.Selection.Clear();
            InkSurface.CurrentTool = ActiveTool.Shape;
            SelectLeftToolToggle(ToolShape);
            SyncGeometryToolHighlights();
            InkSurface.RefreshOverlay();
            CloseAllPopups();
        }
    }

    private void Instrument_Click(object sender, RoutedEventArgs e)
    {
        if (sender is ToggleButton btn && Enum.TryParse<InstrumentKind>(btn.Tag?.ToString(), out var kind))
        {
            // Clicking an already-active instrument hides it; clicking another shows & highlights it
            if (_canvasController.Instrument.IsVisible && _canvasController.Instrument.Kind == kind)
            {
                _canvasController.Instrument.IsVisible = false;
                InkSurface.CurrentTool = ActiveTool.Shape;
                SelectLeftToolToggle(ToolShape);
            }
            else
            {
                _canvasController.Instrument.Kind = kind;
                _canvasController.Instrument.IsVisible = true;
                _canvasController.Selection.Clear();
                InkSurface.CurrentTool = ActiveTool.Select;
            }
            SyncGeometryToolHighlights();
            InkSurface.RefreshOverlay();
            CloseAllPopups();
        }
    }

    private void BtnCompassDraw_Click(object sender, RoutedEventArgs e)
    {
        _canvasController.Instrument.Kind = InstrumentKind.Compass;
        _canvasController.Instrument.IsVisible = true;
        var circle = _canvasController.Instrument.CreateCircleFromCompass(
            InkSurface.CurrentColorHex, InkSurface.CurrentThickness);
        GetUndoManager(ActivePage).ExecuteCommand(new AddElementCommand(ActivePage, circle, "Vẽ đường tròn bằng Compa"));
        _canvasController.Selection.Clear();
        SyncGeometryToolHighlights();
        InkSurface.RefreshElements();
        MarkDirty();
        CloseAllPopups();
    }

    private void BtnHideInstrument_Click(object sender, RoutedEventArgs e)
    {
        _canvasController.Instrument.IsVisible = false;
        SyncGeometryToolHighlights();
        InkSurface.RefreshOverlay();
        CloseAllPopups();
    }

    private void BtnClearPage_Click(object sender, RoutedEventArgs e)
    {
        CloseAllPopups();
        var res = PartialEraserEngine.ClearAll(ActivePage);
        if (res.HasChanges)
        {
            GetUndoManager(ActivePage).ExecuteCommand(new ReplaceStrokesCommand(ActivePage, res.Removed, res.Added, "Xóa hết nét bút"));
            InkSurface.RefreshBakedStrokes();
            MarkDirty();
        }
    }

    private void BtnCut_Click(object sender, RoutedEventArgs e)
    {
        _canvasController.Selection.CutSelection(ActivePage, GetUndoManager(ActivePage));
        InkSurface.RedrawAll();
        UpdateSelectionSizeReadout();
        MarkDirty();
    }

    private void BtnCopy_Click(object sender, RoutedEventArgs e)
    {
        _canvasController.Selection.CopySelection(ActivePage);
    }

    private void BtnPaste_Click(object sender, RoutedEventArgs e)
    {
        _canvasController.Selection.Paste(ActivePage, GetUndoManager(ActivePage));
        InkSurface.RedrawAll();
        UpdateSelectionSizeReadout();
        MarkDirty();
    }

    private void BtnDeleteSelection_Click(object sender, RoutedEventArgs e)
    {
        if (!_canvasController.Selection.HasSelection) return;
        _canvasController.Selection.DeleteSelection(ActivePage, GetUndoManager(ActivePage));
        InkSurface.RedrawAll();
        UpdateSelectionSizeReadout();
        MarkDirty();
    }

    private void BtnBackToActiveTool_Click(object sender, RoutedEventArgs e)
    {
        _canvasController.Selection.Clear();
        _inspectorTargetKey = null;
        InkSurface.RefreshOverlay();
        ShowRightPropertiesFor(_activeToolPanelKey);
    }

    private IEnumerable<BoardElement> GetInspectedElements()
    {
        var sel = ActivePage.Elements.Where(el => _canvasController.Selection.SelectedElementIds.Contains(el.Id));
        if (!string.IsNullOrEmpty(_inspectorTargetKey) && _inspectorTargetKey != ObjectInspectorService.AllTargetKey)
        {
            if (_inspectorTargetKey == ObjectInspectorService.StrokesTargetKey)
                return Enumerable.Empty<BoardElement>();
            return sel.Where(el => ObjectInspectorService.MakeElementKey(el.Id) == _inspectorTargetKey);
        }
        return sel;
    }

    private IEnumerable<StrokeData> GetInspectedStrokes()
    {
        if (!string.IsNullOrEmpty(_inspectorTargetKey) &&
            _inspectorTargetKey != ObjectInspectorService.AllTargetKey &&
            _inspectorTargetKey != ObjectInspectorService.StrokesTargetKey)
            return Enumerable.Empty<StrokeData>();
        return ActivePage.Strokes.Where(s => _canvasController.Selection.SelectedStrokeIds.Contains(s.Id));
    }

    private WorldRect GetInspectedBounds()
    {
        WorldRect rect = WorldRect.Empty;
        foreach (var el in GetInspectedElements())
            rect = WorldRect.Union(rect, el.Bounds);
        foreach (var st in GetInspectedStrokes())
            rect = WorldRect.Union(rect, st.Bounds);
        return rect;
    }

    private void SyncPositionAndSizeFieldsFromTarget()
    {
        var bounds = GetInspectedBounds();
        if (bounds.IsEmpty) return;
        bool prev = _isUpdatingInspector;
        _isUpdatingInspector = true;
        try
        {
            TxtSelWidth.Text = Math.Round(bounds.Width).ToString(System.Globalization.CultureInfo.InvariantCulture);
            TxtSelHeight.Text = Math.Round(bounds.Height).ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (TxtSelPosX != null) TxtSelPosX.Text = Math.Round(bounds.X).ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (TxtSelPosY != null) TxtSelPosY.Text = Math.Round(bounds.Y).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        finally
        {
            _isUpdatingInspector = prev;
        }
    }

    private void CmbSelInspectTarget_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing || _isUpdatingInspector) return;
        if (CmbSelInspectTarget.SelectedItem is ComboBoxItem item && item.Tag is string key)
        {
            _inspectorTargetKey = key;
            UpdateSelectionSizeReadout();
        }
    }

    private void BtnFocusInspectTarget_Click(object sender, RoutedEventArgs e)
    {
        if (_canvasController == null || !_canvasController.Selection.HasSelection) return;
        if (string.IsNullOrEmpty(_inspectorTargetKey) || _inspectorTargetKey == ObjectInspectorService.AllTargetKey)
            return;

        if (_inspectorTargetKey == ObjectInspectorService.StrokesTargetKey)
        {
            _canvasController.Selection.SelectedElementIds.Clear();
        }
        else
        {
            var matched = ActivePage.Elements.FirstOrDefault(el => ObjectInspectorService.MakeElementKey(el.Id) == _inspectorTargetKey);
            if (matched == null) return;
            _canvasController.Selection.Clear();
            _canvasController.Selection.SelectedElementIds.Add(matched.Id);
        }
        _inspectorTargetKey = null;
        InkSurface.RefreshOverlay();
        UpdateSelectionSizeReadout();
    }

    private void UpdateSelectionSizeReadout()
    {
        if (TxtSelWidth == null || TxtSelHeight == null || TxtSelInfo == null) return;
        _isUpdatingInspector = true;
        try
        {
            if (SelMultiComponentRow != null) SelMultiComponentRow.Visibility = Visibility.Collapsed;
            if (Sel3DProps != null) Sel3DProps.Visibility = Visibility.Collapsed;
            SelShapeProps.Visibility = Visibility.Collapsed;
            if (TxtSelMixedShapeHint != null) TxtSelMixedShapeHint.Visibility = Visibility.Collapsed;
            if (SelSquareProps != null) SelSquareProps.Visibility = Visibility.Collapsed;
            SelCircleProps.Visibility = Visibility.Collapsed;
            if (SelCircleMetricsRow != null) SelCircleMetricsRow.Visibility = Visibility.Collapsed;
            if (SelEllipseMetricsRow != null) SelEllipseMetricsRow.Visibility = Visibility.Collapsed;
            if (SelCircleCenterRow != null) SelCircleCenterRow.Visibility = Visibility.Collapsed;
            ChkSelCircleRadiusLine.Visibility = Visibility.Collapsed;
            SelLineProps.Visibility = Visibility.Collapsed;
            SelArrowExtra.Visibility = Visibility.Collapsed;
            SelArcProps.Visibility = Visibility.Collapsed;
            SelPolygonProps.Visibility = Visibility.Collapsed;
            if (TxtSelPolygonCustomInfo != null) TxtSelPolygonCustomInfo.Visibility = Visibility.Collapsed;
            SelCurveProps.Visibility = Visibility.Collapsed;
            if (TxtSelCurveMultiInfo != null) TxtSelCurveMultiInfo.Visibility = Visibility.Collapsed;
            SelAxisProps.Visibility = Visibility.Collapsed;
            if (SelGraphProps != null) SelGraphProps.Visibility = Visibility.Collapsed;
            SelShapeFillRow.Visibility = Visibility.Collapsed;
            SelShapeRotationRow.Visibility = Visibility.Collapsed;
            if (ChkSelSpecialPoints != null) ChkSelSpecialPoints.Visibility = Visibility.Collapsed;
            SelTextProps.Visibility = Visibility.Collapsed;
            SelStrokeProps.Visibility = Visibility.Collapsed;
            if (BtnSelStrokeRevert != null) BtnSelStrokeRevert.Visibility = Visibility.Collapsed;
            SelMathMediaProps.Visibility = Visibility.Collapsed;
            SelMathEditRow.Visibility = Visibility.Collapsed;
            SelImageOpacityRow.Visibility = Visibility.Collapsed;
            if (SelPdfRow != null) SelPdfRow.Visibility = Visibility.Collapsed;
            if (SelVideoRow != null) SelVideoRow.Visibility = Visibility.Collapsed;
            SelMaskRow.Visibility = Visibility.Collapsed;
            if (SelElementRotationRow != null) SelElementRotationRow.Visibility = Visibility.Collapsed;
            SelOrderLockRow.Visibility = Visibility.Collapsed;
            SelBoxPositionAndSize.Visibility = Visibility.Collapsed;
            BtnBackToActiveTool.Visibility = Visibility.Collapsed;

            if (!_canvasController.Selection.HasSelection)
            {
                _inspectorTargetKey = null;
                _canvasController.Is3DFreeRotateMode = false;
                if (BtnSel3DFreeRotate != null) BtnSel3DFreeRotate.IsChecked = false;
                if (_activeToolPanelKey != "Select" && _activeToolPanelKey != "HandPan")
                {
                    ShowRightPropertiesFor(_activeToolPanelKey);
                    return;
                }
                TxtSelInfo.Text = "Chưa chọn đối tượng. Chạm trực tiếp vào đối tượng trên bảng để chỉnh thuộc tính riêng.";
                TxtPropHeader.Text = "THUỘC TÍNH: CHỌN & KÍCH THƯỚC";
                return;
            }

            // Show object inspector in right panel WITHOUT changing top active tool menu
            if (RightPropertiesPanel.Visibility != Visibility.Visible)
            {
                RightPropertiesPanel.Visibility = Visibility.Visible;
                BtnToggleRightPanel.IsChecked = true;
            }
            if (PropSelect.Visibility != Visibility.Visible)
                ShowRightPropertiesFor("Select");

            BtnBackToActiveTool.Visibility = (_activeToolPanelKey != "Select" && _activeToolPanelKey != "HandPan")
                ? Visibility.Visible
                : Visibility.Collapsed;

            var selElements = ActivePage.Elements
                .Where(el => _canvasController.Selection.SelectedElementIds.Contains(el.Id))
                .ToList();
            var selStrokes = ActivePage.Strokes
                .Where(s => _canvasController.Selection.SelectedStrokeIds.Contains(s.Id))
                .ToList();

            var state = ObjectInspectorService.Inspect(selElements, selStrokes, _inspectorTargetKey);
            _inspectorTargetKey = state.ActiveTargetKey;

            TxtSelInfo.Text = state.SummaryText;
            TxtPropHeader.Text = state.HeaderTitle;

            if (SelMultiComponentRow != null && CmbSelInspectTarget != null)
            {
                SelMultiComponentRow.Visibility = state.ShowComponentSelector ? Visibility.Visible : Visibility.Collapsed;
                if (state.ShowComponentSelector)
                {
                    CmbSelInspectTarget.Items.Clear();
                    foreach (var comp in state.Components)
                    {
                        var item = new ComboBoxItem { Content = comp.DisplayName, Tag = comp.Key };
                        CmbSelInspectTarget.Items.Add(item);
                        if (string.Equals(comp.Key, state.ActiveTargetKey, StringComparison.Ordinal))
                            CmbSelInspectTarget.SelectedItem = item;
                    }
                    if (BtnFocusInspectTarget != null)
                        BtnFocusInspectTarget.IsEnabled = state.ActiveTargetKey != ObjectInspectorService.AllTargetKey;
                }
            }

            WorldRect bounds = WorldRect.Empty;
            foreach (var el in state.TargetElements) bounds = WorldRect.Union(bounds, el.Bounds);
            foreach (var strokeItem in state.TargetStrokes) bounds = WorldRect.Union(bounds, strokeItem.Bounds);
            if (bounds.IsEmpty) bounds = _canvasController.Selection.GetSelectionBounds(ActivePage);

            TxtSelWidth.Text = Math.Round(bounds.Width).ToString(System.Globalization.CultureInfo.InvariantCulture);
            TxtSelHeight.Text = Math.Round(bounds.Height).ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (TxtSelPosX != null) TxtSelPosX.Text = Math.Round(bounds.X).ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (TxtSelPosY != null) TxtSelPosY.Text = Math.Round(bounds.Y).ToString(System.Globalization.CultureInfo.InvariantCulture);

            if (TxtSelWidthLabel != null) TxtSelWidthLabel.Text = state.WidthLabel;
            if (TxtSelHeightLabel != null) TxtSelHeightLabel.Text = state.HeightLabel;

            if (_canvasController.Selection.SelectedElementIds.Count == 1)
            {
                TxtShapeW.Text = TxtSelWidth.Text;
                TxtShapeH.Text = TxtSelHeight.Text;
            }

            if (state.ShowPositionAndSize)
            {
                SelBoxPositionAndSize.Visibility = Visibility.Visible;
                SelBoxWH.Visibility = state.ShowWidthHeightBoxes ? Visibility.Visible : Visibility.Collapsed;
            }

            if (state.ShowOrderLock || state.ShowRevealOrder)
            {
                SelOrderLockRow.Visibility = Visibility.Visible;
                if (SelOrderButtonsWrap != null)
                    SelOrderButtonsWrap.Visibility = state.ShowOrderLock ? Visibility.Visible : Visibility.Collapsed;
                if (SelRevealOrderRow != null)
                    SelRevealOrderRow.Visibility = state.ShowRevealOrder ? Visibility.Visible : Visibility.Collapsed;
                if (state.TargetElements.Count > 0)
                {
                    ChkSelLocked.IsChecked = state.TargetElements.All(e => e.IsLocked);
                    if (TxtSelRevealOrder != null)
                        TxtSelRevealOrder.Text = state.TargetElements[0].RevealOrder.ToString(System.Globalization.CultureInfo.InvariantCulture);
                }
                else if (state.TargetStrokes.Count > 0 && TxtSelRevealOrder != null)
                {
                    TxtSelRevealOrder.Text = state.TargetStrokes[0].RevealOrder.ToString(System.Globalization.CultureInfo.InvariantCulture);
                }
            }

            if (!state.ShowSolid3D)
            {
                _canvasController.Is3DFreeRotateMode = false;
                if (BtnSel3DFreeRotate != null) BtnSel3DFreeRotate.IsChecked = false;
            }

            if (state.ShowSolid3D && state.PrimarySolid3D is Solid3DElement s3d && Sel3DProps != null)
            {
                Sel3DProps.Visibility = Visibility.Visible;
                TxtSel3DInfo.Text = $"HÌNH KHÔNG GIAN 3D ({ObjectInspectorService.GetSolid3DKindName(s3d.SolidKind)})";
                if (CmbSel3DSolidKind != null)
                {
                    foreach (ComboBoxItem item in CmbSel3DSolidKind.Items)
                    {
                        if (string.Equals(item.Tag?.ToString(), s3d.SolidKind.ToString(), StringComparison.Ordinal))
                        {
                            CmbSel3DSolidKind.SelectedItem = item;
                            break;
                        }
                    }
                }
                SldSel3DYaw.Value = Math.Clamp(s3d.YawDegrees, -180, 180);
                SldSel3DPitch.Value = Math.Clamp(s3d.PitchDegrees, -180, 180);
                if (SldSel3DRoll != null) SldSel3DRoll.Value = Math.Clamp(s3d.RollDegrees, -180, 180);
                if (TxtSel3DYawBox != null) TxtSel3DYawBox.Text = $"{Math.Round(s3d.YawDegrees)}";
                if (TxtSel3DPitchBox != null) TxtSel3DPitchBox.Text = $"{Math.Round(s3d.PitchDegrees)}";
                if (TxtSel3DRollBox != null) TxtSel3DRollBox.Text = $"{Math.Round(s3d.RollDegrees)}";
                if (BtnSel3DFreeRotate != null) BtnSel3DFreeRotate.IsChecked = _canvasController.Is3DFreeRotateMode;
                ChkSel3DLabels.IsChecked = s3d.ShowLabels;
                if (ChkSel3DAuxLines != null) ChkSel3DAuxLines.IsChecked = s3d.ShowAuxiliaryLines;
                SldSel3DThickness.Value = Math.Clamp(s3d.StrokeThickness, 1, 10);
                if (TxtSel3DThickVal != null) TxtSel3DThickVal.Text = $"{s3d.StrokeThickness:0.0}";
                if (SldSel3DOpacity != null) SldSel3DOpacity.Value = Math.Clamp(s3d.Opacity, 0.1, 1.0);
                if (TxtSel3DOpacityVal != null) TxtSel3DOpacityVal.Text = $"{Math.Round(Math.Clamp(s3d.Opacity, 0.1, 1.0) * 100)}%";

                string? prevEdge = (CmbSel3DEdge.SelectedItem as ComboBoxItem)?.Tag?.ToString();
                CmbSel3DEdge.Items.Clear();
                foreach (var (eKey, eName) in Solid3DRenderer.GetEdgeDefinitions(s3d.SolidKind))
                    CmbSel3DEdge.Items.Add(new ComboBoxItem { Content = eName, Tag = eKey });
                int targetIdx = 0;
                if (!string.IsNullOrEmpty(prevEdge))
                {
                    for (int i = 0; i < CmbSel3DEdge.Items.Count; i++)
                    {
                        if (string.Equals(((ComboBoxItem)CmbSel3DEdge.Items[i]).Tag?.ToString(), prevEdge, StringComparison.Ordinal))
                        {
                            targetIdx = i;
                            break;
                        }
                    }
                }
                if (CmbSel3DEdge.Items.Count > 0)
                {
                    CmbSel3DEdge.SelectedIndex = targetIdx;
                    SyncSelected3DEdgeControls(s3d);
                }

                string? prevPt = (CmbSel3DPoint.SelectedItem as ComboBoxItem)?.Tag?.ToString();
                CmbSel3DPoint.Items.Clear();
                foreach (var vKey in Solid3DRenderer.GetVertexKeys(s3d.SolidKind))
                {
                    string display = s3d.LabelOverrides.TryGetValue(vKey, out var ov) ? $"{vKey} ({ov})" : vKey;
                    CmbSel3DPoint.Items.Add(new ComboBoxItem { Content = display, Tag = vKey });
                }
                int ptIdx = 0;
                if (!string.IsNullOrEmpty(prevPt))
                {
                    for (int i = 0; i < CmbSel3DPoint.Items.Count; i++)
                    {
                        if (string.Equals(((ComboBoxItem)CmbSel3DPoint.Items[i]).Tag?.ToString(), prevPt, StringComparison.Ordinal))
                        {
                            ptIdx = i;
                            break;
                        }
                    }
                }
                if (CmbSel3DPoint.Items.Count > 0)
                {
                    CmbSel3DPoint.SelectedIndex = ptIdx;
                    SyncSelected3DPointControls(s3d);
                }
            }

            if (state.ShowShape && state.PrimaryShape is ShapeElement sh)
            {
                string typeName = ObjectInspectorService.GetShapeKindName(sh.ShapeKind);
                SelShapeProps.Visibility = Visibility.Visible;
                TxtSelShapeLabel.Text = state.HasMixedShapeKinds
                    ? "THUỘC TÍNH CHUNG CÁC HÌNH"
                    : $"THUỘC TÍNH {typeName}";
                if (TxtSelMixedShapeHint != null)
                    TxtSelMixedShapeHint.Visibility = state.HasMixedShapeKinds ? Visibility.Visible : Visibility.Collapsed;

                if (state.ShowShapeSquareSide && SelSquareProps != null && TxtSelSquareSide != null)
                {
                    SelSquareProps.Visibility = Visibility.Visible;
                    TxtSelSquareSide.Text = ObjectInspectorService.FormatNum(Math.Min(sh.Width, sh.Height));
                }

                if (state.ShowShapeCircleMetrics || state.ShowShapeEllipseAxes || state.ShowShapeCircleCenter)
                {
                    SelCircleProps.Visibility = Visibility.Visible;
                    if (SelCircleMetricsRow != null)
                        SelCircleMetricsRow.Visibility = state.ShowShapeCircleMetrics ? Visibility.Visible : Visibility.Collapsed;
                    if (SelEllipseMetricsRow != null)
                        SelEllipseMetricsRow.Visibility = state.ShowShapeEllipseAxes ? Visibility.Visible : Visibility.Collapsed;
                    if (SelCircleCenterRow != null)
                        SelCircleCenterRow.Visibility = state.ShowShapeCircleCenter ? Visibility.Visible : Visibility.Collapsed;
                    ChkSelCircleRadiusLine.Visibility = state.ShowShapeCircleRadiusLine ? Visibility.Visible : Visibility.Collapsed;

                    if (state.ShowShapeCircleMetrics)
                    {
                        double r = Math.Round(Math.Min(sh.Width, sh.Height) * 0.5, 1);
                        TxtSelCircleRadius.Text = ObjectInspectorService.FormatNum(r);
                        TxtSelCircleDiameter.Text = ObjectInspectorService.FormatNum(r * 2);
                        ChkSelCircleRadiusLine.IsChecked = sh.ShowRadius;
                    }
                    if (state.ShowShapeEllipseAxes && TxtSelEllipseRx != null && TxtSelEllipseRy != null)
                    {
                        TxtSelEllipseRx.Text = ObjectInspectorService.FormatNum(sh.Width * 0.5);
                        TxtSelEllipseRy.Text = ObjectInspectorService.FormatNum(sh.Height * 0.5);
                    }
                    if (state.ShowShapeCircleCenter)
                    {
                        ChkSelShowCenter.IsChecked = sh.ShowCenter;
                        TxtSelCenterLabel.Text = sh.CenterLabel ?? "O";
                    }
                }

                if (state.ShowShapeArcAngles)
                {
                    SelArcProps.Visibility = Visibility.Visible;
                    TxtSelArcStart.Text = ObjectInspectorService.FormatNum(sh.ArcStartAngle);
                    TxtSelArcSweep.Text = ObjectInspectorService.FormatNum(sh.ArcSweepAngle);
                }

                if (state.ShowShapeLineMetrics)
                {
                    SelLineProps.Visibility = Visibility.Visible;
                    var (p1, p2) = ObjectInspectorService.GetLineEndpoints(sh);
                    TxtSelLineLen.Text = Math.Round(ObjectInspectorService.GetLineLength(sh)).ToString(System.Globalization.CultureInfo.InvariantCulture);
                    TxtSelLineDeg.Text = Math.Round(ObjectInspectorService.GetLineAngleDegrees(sh)).ToString(System.Globalization.CultureInfo.InvariantCulture);
                    if (TxtSelLineX1 != null) TxtSelLineX1.Text = ObjectInspectorService.FormatNum(p1.X);
                    if (TxtSelLineY1 != null) TxtSelLineY1.Text = ObjectInspectorService.FormatNum(p1.Y);
                    if (TxtSelLineX2 != null) TxtSelLineX2.Text = ObjectInspectorService.FormatNum(p2.X);
                    if (TxtSelLineY2 != null) TxtSelLineY2.Text = ObjectInspectorService.FormatNum(p2.Y);

                    if (state.ShowShapeArrowExtra)
                    {
                        SelArrowExtra.Visibility = Visibility.Visible;
                        SldSelArrowHead.Value = Math.Clamp(sh.ArrowHeadSize, 6, 32);
                        TxtSelArrowHeadVal.Text = $"{Math.Round(SldSelArrowHead.Value)} px";
                        ChkSelArrowBoth.IsChecked = sh.ShowArrowAtStart;
                        SelectColorComboItem(CmbSelArrowStartStyle, ShapeRenderer.ResolveArrowStyle(sh, isEnd: false));
                        SelectColorComboItem(CmbSelArrowEndStyle, ShapeRenderer.ResolveArrowStyle(sh, isEnd: true));
                    }
                }

                if (state.ShowShapePolygonSides)
                {
                    SelPolygonProps.Visibility = Visibility.Visible;
                    TxtSelPolySides.Text = Math.Clamp(sh.PolygonSides, 3, 24).ToString(System.Globalization.CultureInfo.InvariantCulture);
                }
                else if (state.ShowShapePolygonCustomInfo && TxtSelPolygonCustomInfo != null)
                {
                    TxtSelPolygonCustomInfo.Visibility = Visibility.Visible;
                    TxtSelPolygonCustomInfo.Text = $"Đa giác tùy chỉnh ({sh.ControlPoints.Count} đỉnh)";
                }

                if (state.ShowShapeCurveBulge)
                {
                    SelCurveProps.Visibility = Visibility.Visible;
                    SldSelCurveBulge.Value = Math.Clamp(sh.CurveBulge, -1.4, 1.4);
                    TxtSelCurveBulgeVal.Text = $"{SldSelCurveBulge.Value:0.00}";
                }
                else if (state.ShowShapeCurveMultiInfo && TxtSelCurveMultiInfo != null)
                {
                    TxtSelCurveMultiInfo.Visibility = Visibility.Visible;
                    TxtSelCurveMultiInfo.Text = $"Đường cong / đồ thị đa điểm ({sh.ControlPoints.Count} điểm)";
                }

                if (state.ShowShapeAxisOptions)
                {
                    SelAxisProps.Visibility = Visibility.Visible;
                    ChkSelAxisNumbers.IsChecked = sh.ShowGridNumbers;
                    ChkSelAxisGrid.IsChecked = sh.ShowGridLines;
                    ChkSelAxisNames.IsChecked = sh.ShowAxisNames;
                    if (ChkSelAxisOrigin != null) ChkSelAxisOrigin.IsChecked = sh.ShowOriginLabel;
                    TxtSelAxisStep.Text = Math.Round(Math.Clamp(sh.AxisPixelsPerUnit <= 0 ? 32 : sh.AxisPixelsPerUnit, 14, 96))
                        .ToString(System.Globalization.CultureInfo.InvariantCulture);

                    if (TxtSelAxisXMin != null) TxtSelAxisXMin.Text = ObjectInspectorService.FormatNum(sh.GraphXMin);
                    if (TxtSelAxisXMax != null) TxtSelAxisXMax.Text = ObjectInspectorService.FormatNum(sh.GraphXMax > sh.GraphXMin ? sh.GraphXMax : sh.GraphXMin + 12);
                    if (TxtSelAxisStepX != null) TxtSelAxisStepX.Text = ObjectInspectorService.FormatNum(sh.AxisTickStepX > 1e-6 ? sh.AxisTickStepX : 1.0);
                    if (TxtSelAxisYMin != null) TxtSelAxisYMin.Text = ObjectInspectorService.FormatNum(sh.AxisYMin);
                    if (TxtSelAxisYMax != null) TxtSelAxisYMax.Text = ObjectInspectorService.FormatNum(sh.AxisYMax > sh.AxisYMin ? sh.AxisYMax : sh.AxisYMin + 10);
                    if (TxtSelAxisStepY != null) TxtSelAxisStepY.Text = ObjectInspectorService.FormatNum(sh.AxisTickStepY > 1e-6 ? sh.AxisTickStepY : 1.0);
                }

                if (state.ShowFunctionGraph && state.PrimaryGraphAxis is ShapeElement gAxis && SelGraphProps != null)
                {
                    SelGraphProps.Visibility = Visibility.Visible;
                    var (funcs, _, _, cThick, cDashed) = ObjectInspectorService.ExtractGraphSpec(state.TargetElements, gAxis);

                    if (ListSelGraphFunctionsPanel != null)
                    {
                        var editFuncs = funcs.Select(f => f.Clone()).ToList();
                        GraphEditorHelper.PopulateFunctionList(
                            ListSelGraphFunctionsPanel,
                            editFuncs,
                            idx =>
                            {
                                string expr = editFuncs[idx].Expression;
                                string col = editFuncs[idx].ColorHex;
                                if (GraphEditorHelper.PromptEditFunction(this, ref expr, ref col))
                                {
                                    editFuncs[idx] = new GraphFunctionSpec { Expression = expr, ColorHex = col };
                                    gAxis.GraphFunctions = editFuncs;
                                    RebuildSelectedGraph();
                                }
                            },
                            idx =>
                            {
                                editFuncs.RemoveAt(idx);
                                gAxis.GraphFunctions = editFuncs;
                                RebuildSelectedGraph();
                            });
                    }

                    if (ListSelGraphPointsPanel != null)
                    {
                        var editPts = gAxis.GraphPoints.Select(p => p.Clone()).ToList();
                        GraphEditorHelper.PopulatePointList(
                            ListSelGraphPointsPanel,
                            editPts,
                            idx =>
                            {
                                if (GraphEditorHelper.PromptEditPoint(this, editPts[idx]))
                                {
                                    gAxis.GraphPoints = editPts;
                                    RebuildSelectedGraph();
                                }
                            },
                            idx =>
                            {
                                editPts.RemoveAt(idx);
                                gAxis.GraphPoints = editPts;
                                RebuildSelectedGraph();
                            },
                            idx =>
                            {
                                editPts[idx].IsVisible = !editPts[idx].IsVisible;
                                gAxis.GraphPoints = editPts;
                                RebuildSelectedGraph();
                            });
                    }

                    SelectColorComboItem(CmbSelGraphConnectMode, string.IsNullOrWhiteSpace(gAxis.GraphConnectPointsMode) ? "None" : gAxis.GraphConnectPointsMode);
                    if (SldSelGraphCurveThick != null) SldSelGraphCurveThick.Value = Math.Clamp(cThick, 1.0, 10.0);
                    if (TxtSelGraphCurveThickVal != null) TxtSelGraphCurveThickVal.Text = $"{Math.Clamp(cThick, 1.0, 10.0):0.0}";
                    if (ChkSelGraphCurveDashed != null) ChkSelGraphCurveDashed.IsChecked = cDashed;
                }

                SelShapeFillRow.Visibility = state.ShowShapeFill ? Visibility.Visible : Visibility.Collapsed;
                SelShapeRotationRow.Visibility = state.ShowShapeRotation ? Visibility.Visible : Visibility.Collapsed;
                if (ChkSelSpecialPoints != null)
                {
                    ChkSelSpecialPoints.Visibility = state.ShowShapeSpecialPoints ? Visibility.Visible : Visibility.Collapsed;
                    if (state.ShowShapeSpecialPoints)
                        ChkSelSpecialPoints.IsChecked = sh.ShowSpecialPoints;
                }

                SldSelShapeThickness.Value = Math.Clamp(sh.StrokeThickness, 0.5, 16);
                if (TxtSelShapeThickVal != null) TxtSelShapeThickVal.Text = $"{sh.StrokeThickness:0.0} px";
                SldSelShapeOpacity.Value = Math.Clamp(sh.Opacity, 0.1, 1.0);
                TxtSelShapeOpacityVal.Text = $"{Math.Round(sh.Opacity * 100)}%";
                SldSelShapeAngle.Value = Math.Clamp(sh.RotationDegrees, -180, 180);
                TxtSelShapeAngleVal.Text = $"{Math.Round(sh.RotationDegrees)}°";
                string dashPat = ObjectInspectorService.GetEffectiveDashPattern(sh);
                foreach (ComboBoxItem item in CmbSelShapeDashStyle.Items)
                {
                    if (string.Equals(item.Tag?.ToString(), dashPat, StringComparison.OrdinalIgnoreCase))
                    {
                        CmbSelShapeDashStyle.SelectedItem = item;
                        break;
                    }
                }
            }

            if (state.ShowText && state.PrimaryText is TextElement te)
            {
                SelTextProps.Visibility = Visibility.Visible;
                TxtSelTextContent.Text = te.Text;
                TxtSelTextSize.Text = Math.Round(te.FontSize).ToString(System.Globalization.CultureInfo.InvariantCulture);
                ChkSelTextBold.IsChecked = te.IsBold;
                ChkSelTextItalic.IsChecked = te.IsItalic;
                ChkSelTextUnderline.IsChecked = te.IsUnderline;

                for (int i = 0; i < CmbSelTextFont.Items.Count; i++)
                {
                    if (string.Equals(CmbSelTextFont.Items[i]?.ToString(), te.FontFamily, StringComparison.OrdinalIgnoreCase))
                    {
                        CmbSelTextFont.SelectedIndex = i;
                        break;
                    }
                }
                foreach (ComboBoxItem item in CmbSelTextAlign.Items)
                {
                    if (string.Equals(item.Tag?.ToString(), te.Alignment, StringComparison.OrdinalIgnoreCase))
                    {
                        CmbSelTextAlign.SelectedItem = item;
                        break;
                    }
                }
            }

            if (state.ShowMath || state.ShowImage || state.ShowPdf || state.ShowVideo || state.ShowMask)
            {
                SelMathMediaProps.Visibility = Visibility.Visible;
                if (state.ShowMath && state.PrimaryMath is MathElement me)
                {
                    SelMathEditRow.Visibility = Visibility.Visible;
                    TxtSelMathMediaLabel.Text = "CÔNG THỨC TOÁN HỌC (LATEX)";
                    TxtSelLatex.Text = me.Latex;
                    TxtSelMathSize.Text = Math.Round(me.FontSize).ToString(System.Globalization.CultureInfo.InvariantCulture);
                }
                if (state.ShowImage && state.PrimaryImage is ImageElement ie)
                {
                    SelImageOpacityRow.Visibility = Visibility.Visible;
                    TxtSelMathMediaLabel.Text = "HÌNH ẢNH CHÈN TRÊN BẢNG";
                    if (TxtSelImageInfo != null)
                    {
                        string src = !string.IsNullOrWhiteSpace(ie.SourcePath)
                            ? $"Tệp: {Path.GetFileName(ie.SourcePath)}"
                            : (!string.IsNullOrWhiteSpace(ie.SvgContent) ? "Đồ họa vector SVG" : "Ảnh nhúng PNG/Bitmap");
                        TxtSelImageInfo.Text = src;
                    }
                    SldSelMediaOpacity.Value = Math.Clamp(ie.Opacity, 0.1, 1.0);
                    if (TxtSelMediaOpacityVal != null)
                        TxtSelMediaOpacityVal.Text = $"{Math.Round(Math.Clamp(ie.Opacity, 0.1, 1.0) * 100)}%";
                }
                if (state.ShowPdf && state.PrimaryPdf is PdfPageElement pe)
                {
                    if (SelPdfRow != null) SelPdfRow.Visibility = Visibility.Visible;
                    TxtSelMathMediaLabel.Text = $"TRANG PDF (Trang {pe.PageNumber})";
                    if (TxtSelPdfInfo != null)
                    {
                        string pdfFile = string.IsNullOrWhiteSpace(pe.SourcePdfPath) ? "(tài liệu nhúng)" : Path.GetFileName(pe.SourcePdfPath);
                        TxtSelPdfInfo.Text = $"Tệp: {pdfFile} • Trang #{pe.PageNumber} — Bật 🔒 Khóa để viết đè không trượt.";
                    }
                }
                if (state.ShowVideo && state.PrimaryVideo is VideoElement ve)
                {
                    if (SelVideoRow != null) SelVideoRow.Visibility = Visibility.Visible;
                    TxtSelMathMediaLabel.Text = "VIDEO BÀI GIẢNG";
                    if (TxtSelVideoTitle != null) TxtSelVideoTitle.Text = ve.Title;
                    if (TxtSelVideoPath != null)
                        TxtSelVideoPath.Text = string.IsNullOrWhiteSpace(ve.SourcePath) ? "(chưa rõ đường dẫn)" : $"Tệp: {ve.SourcePath}";
                }
                if (state.ShowMask && state.PrimaryMask is MaskCurtainElement mk)
                {
                    SelMaskRow.Visibility = Visibility.Visible;
                    TxtSelMathMediaLabel.Text = "RÈM CHE ĐÁP ÁN TRÊN BẢNG";
                    TxtSelMaskLabel.Text = mk.Label;
                    ChkSelMaskRevealed.IsChecked = mk.IsRevealed;
                }
            }

            if (state.ShowElementRotation && SelElementRotationRow != null && SldSelElemAngle != null)
            {
                var rotEl = state.TargetElements.FirstOrDefault(e => e is TextElement or MathElement or ImageElement or PdfPageElement or VideoElement or MaskCurtainElement);
                if (rotEl != null)
                {
                    SelElementRotationRow.Visibility = Visibility.Visible;
                    SldSelElemAngle.Value = Math.Clamp(rotEl.RotationDegrees, -180, 180);
                    if (TxtSelElemAngleVal != null) TxtSelElemAngleVal.Text = $"{Math.Round(rotEl.RotationDegrees)}°";
                }
            }

            if (state.ShowStrokes && state.PrimaryStroke is StrokeData st)
            {
                SelStrokeProps.Visibility = Visibility.Visible;
                SldSelStrokeThickness.Value = Math.Clamp(st.Thickness, 0.5, 24);
                if (TxtSelStrokeThickVal != null) TxtSelStrokeThickVal.Text = $"{st.Thickness:0.0} px";
                SldSelStrokeOpacity.Value = Math.Clamp(st.Opacity, 0.15, 1.0);
                if (TxtSelStrokeOpacityVal != null) TxtSelStrokeOpacityVal.Text = $"{Math.Round(st.Opacity * 100)}%";
                if (ChkSelStrokePressure != null) ChkSelStrokePressure.IsChecked = st.UsePressure;
                if (ChkSelStrokeTilt != null) ChkSelStrokeTilt.IsChecked = st.UseTilt;
                if (BtnSelStrokeRevert != null)
                    BtnSelStrokeRevert.Visibility = state.TargetStrokes.Any(s => s.IsBeautified) ? Visibility.Visible : Visibility.Collapsed;
                foreach (ComboBoxItem item in CmbSelStrokePenType.Items)
                {
                    if (string.Equals(item.Tag?.ToString(), st.PenType.ToString(), StringComparison.OrdinalIgnoreCase))
                    {
                        CmbSelStrokePenType.SelectedItem = item;
                        break;
                    }
                }
            }
        }
        finally
        {
            _isUpdatingInspector = false;
        }
    }

    private void ApplySelectedTextBgColor(string hex)
    {
        if (!_canvasController.Selection.HasSelection) return;
        foreach (var el in GetInspectedElements().OfType<TextElement>())
            el.BackgroundHex = hex;
        InkSurface.RefreshElements();
        MarkDirty();
    }

    private void ApplySelectedShapeColor(string hex, bool isFill)
    {
        if (!_canvasController.Selection.HasSelection) return;
        foreach (var el in GetInspectedElements().OfType<ShapeElement>())
        {
            if (SelGraphProps?.Visibility == Visibility.Visible && el.ShapeKind != ShapeKind.CoordinateAxis)
                continue;
            if (isFill) el.FillColorHex = hex;
            else el.StrokeColorHex = hex;
        }
        InkSurface.RefreshElements();
        MarkDirty();
    }

    private void ApplySelectedTextColor(string hex)
    {
        if (!_canvasController.Selection.HasSelection) return;
        foreach (var el in GetInspectedElements().OfType<TextElement>())
            el.ColorHex = hex;
        InkSurface.RefreshElements();
        MarkDirty();
    }

    private void ApplySelectedStrokeColor(string hex)
    {
        if (!_canvasController.Selection.HasSelection) return;
        foreach (var st in GetInspectedStrokes())
            st.ColorHex = hex;
        InkSurface.RefreshBakedStrokes();
        MarkDirty();
    }

    private void ApplySelected3DColor(string hex)
    {
        if (_canvasController == null || !_canvasController.Selection.HasSelection) return;
        foreach (var s3d in GetInspectedElements().OfType<Solid3DElement>())
            s3d.StrokeColorHex = hex;
        InkSurface.RefreshElements();
        MarkDirty();
    }

    private void ApplySelected3DFillColor(string hex)
    {
        if (_canvasController == null || !_canvasController.Selection.HasSelection) return;
        foreach (var s3d in GetInspectedElements().OfType<Solid3DElement>())
            s3d.FillColorHex = hex;
        InkSurface.RefreshElements();
        MarkDirty();
    }

    private void ApplySelectedMathColor(string hex)
    {
        if (!_canvasController.Selection.HasSelection) return;
        foreach (var me in GetInspectedElements().OfType<MathElement>())
            me.ColorHex = hex;
        InkSurface.RefreshElements();
        MarkDirty();
    }

    private void ApplySelectedMaskColor(string hex)
    {
        if (!_canvasController.Selection.HasSelection) return;
        foreach (var mk in GetInspectedElements().OfType<MaskCurtainElement>())
            mk.CoverColorHex = hex;
        InkSurface.RefreshElements();
        MarkDirty();
    }

    private string? GetSelected3DEdgeKey() => (CmbSel3DEdge?.SelectedItem as ComboBoxItem)?.Tag?.ToString();

    private void SyncSelected3DEdgeControls(Solid3DElement s3d)
    {
        string? edgeKey = GetSelected3DEdgeKey();
        if (string.IsNullOrEmpty(edgeKey)) return;

        s3d.EdgeStyles.TryGetValue(edgeKey, out var style);
        SldSel3DEdgeThickness.Value = Math.Clamp(style?.Thickness ?? s3d.StrokeThickness, 1, 10);
        string dashTag = style?.DashOverride switch
        {
            false => "Solid",
            true => "Dashed",
            _ => "Auto"
        };
        foreach (ComboBoxItem item in CmbSel3DEdgeDash.Items)
        {
            if (string.Equals(item.Tag?.ToString(), dashTag, StringComparison.Ordinal))
            {
                CmbSel3DEdgeDash.SelectedItem = item;
                break;
            }
        }
    }

    private void CmbSel3DEdge_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!CanApplyInspectorChanges()) return;
        if (GetInspectedElements().OfType<Solid3DElement>().FirstOrDefault() is Solid3DElement s3d)
        {
            _isUpdatingInspector = true;
            try { SyncSelected3DEdgeControls(s3d); }
            finally { _isUpdatingInspector = false; }
        }
    }

    private void ApplySelected3DEdgeColor(string hex)
    {
        string? edgeKey = GetSelected3DEdgeKey();
        if (string.IsNullOrEmpty(edgeKey) || _canvasController == null || !_canvasController.Selection.HasSelection) return;
        foreach (var s3d in GetInspectedElements().OfType<Solid3DElement>())
        {
            if (!s3d.EdgeStyles.TryGetValue(edgeKey, out var st))
            {
                st = new Solid3DEdgeStyle();
                s3d.EdgeStyles[edgeKey] = st;
            }
            st.ColorHex = hex;
        }
        InkSurface.RefreshElements();
        MarkDirty();
        TxtSaveStatus.Text = $"● Đã đổi màu thành phần {edgeKey}";
    }

    private void Sel3DEdgeProp_Changed(object sender, RoutedEventArgs e)
    {
        if (!CanApplyInspectorChanges()) return;
        string? edgeKey = GetSelected3DEdgeKey();
        if (string.IsNullOrEmpty(edgeKey)) return;

        string dashTag = (CmbSel3DEdgeDash.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Auto";
        bool? dashOverride = dashTag switch
        {
            "Solid" => false,
            "Dashed" => true,
            _ => null
        };
        double thick = Math.Round(SldSel3DEdgeThickness.Value, 1);

        foreach (var s3d in GetInspectedElements().OfType<Solid3DElement>())
        {
            if (!s3d.EdgeStyles.TryGetValue(edgeKey, out var st))
            {
                st = new Solid3DEdgeStyle();
                s3d.EdgeStyles[edgeKey] = st;
            }
            st.DashOverride = dashOverride;
            st.Thickness = thick;
        }
        InkSurface.RefreshElements();
        MarkDirty();
    }

    private string? GetSelected3DPointKey() =>
        (CmbSel3DPoint?.SelectedItem as ComboBoxItem)?.Tag?.ToString();

    private void SyncSelected3DPointControls(Solid3DElement s3d)
    {
        string? vKey = GetSelected3DPointKey();
        if (string.IsNullOrEmpty(vKey)) return;

        TxtSel3DPointRename.Text = s3d.LabelOverrides.TryGetValue(vKey, out var ov) ? ov : vKey;
        ChkSel3DPointVisible.IsChecked = !s3d.HiddenLabels.Contains(vKey);
    }

    private void CmbSel3DPoint_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!CanApplyInspectorChanges()) return;
        if (GetInspectedElements().OfType<Solid3DElement>().FirstOrDefault() is Solid3DElement s3d)
        {
            _isUpdatingInspector = true;
            try { SyncSelected3DPointControls(s3d); }
            finally { _isUpdatingInspector = false; }
        }
    }

    private void BtnRename3DPoint_Click(object sender, RoutedEventArgs e)
    {
        string? vKey = GetSelected3DPointKey();
        if (string.IsNullOrEmpty(vKey) || _canvasController == null || !_canvasController.Selection.HasSelection) return;
        string newLabel = TxtSel3DPointRename.Text.Trim();
        if (string.IsNullOrEmpty(newLabel)) newLabel = vKey;

        foreach (var s3d in GetInspectedElements().OfType<Solid3DElement>())
        {
            if (newLabel == vKey)
                s3d.LabelOverrides.Remove(vKey);
            else
                s3d.LabelOverrides[vKey] = newLabel;
        }
        UpdateSelectionSizeReadout();
        InkSurface.RefreshElements();
        MarkDirty();
        TxtSaveStatus.Text = $"● Đã đổi tên điểm {vKey} thành {newLabel}";
    }

    private void ChkSel3DPointVisible_Changed(object sender, RoutedEventArgs e)
    {
        if (!CanApplyInspectorChanges()) return;
        string? vKey = GetSelected3DPointKey();
        if (string.IsNullOrEmpty(vKey)) return;
        bool visible = ChkSel3DPointVisible.IsChecked == true;

        foreach (var s3d in GetInspectedElements().OfType<Solid3DElement>())
        {
            if (visible)
                s3d.HiddenLabels.Remove(vKey);
            else
                s3d.HiddenLabels.Add(vKey);
        }
        InkSurface.RefreshElements();
        MarkDirty();
    }

    private void StepSlider_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b || b.Tag is not string raw) return;
        var parts = raw.Split('|');
        if (parts.Length != 2 || !double.TryParse(parts[1], System.Globalization.CultureInfo.InvariantCulture, out double delta)) return;

        switch (parts[0])
        {
            case "Yaw":
                SldSel3DYaw.Value = Math.Clamp(SldSel3DYaw.Value + delta, SldSel3DYaw.Minimum, SldSel3DYaw.Maximum);
                break;
            case "Pitch":
                SldSel3DPitch.Value = Math.Clamp(SldSel3DPitch.Value + delta, SldSel3DPitch.Minimum, SldSel3DPitch.Maximum);
                break;
            case "Roll":
                if (SldSel3DRoll != null)
                    SldSel3DRoll.Value = Math.Clamp(SldSel3DRoll.Value + delta, SldSel3DRoll.Minimum, SldSel3DRoll.Maximum);
                break;
            case "Thick3D":
                SldSel3DThickness.Value = Math.Clamp(SldSel3DThickness.Value + delta, SldSel3DThickness.Minimum, SldSel3DThickness.Maximum);
                break;
            case "EdgeThick":
                SldSel3DEdgeThickness.Value = Math.Clamp(SldSel3DEdgeThickness.Value + delta, SldSel3DEdgeThickness.Minimum, SldSel3DEdgeThickness.Maximum);
                break;
            case "ShapeThick":
                SldSelShapeThickness.Value = Math.Clamp(SldSelShapeThickness.Value + delta, SldSelShapeThickness.Minimum, SldSelShapeThickness.Maximum);
                break;
            case "ShapeAngle":
                SldSelShapeAngle.Value = Math.Clamp(SldSelShapeAngle.Value + delta, SldSelShapeAngle.Minimum, SldSelShapeAngle.Maximum);
                break;
            case "ElemAngle":
                if (SldSelElemAngle != null)
                    SldSelElemAngle.Value = Math.Clamp(SldSelElemAngle.Value + delta, SldSelElemAngle.Minimum, SldSelElemAngle.Maximum);
                break;
            case "StrokeThick":
                SldSelStrokeThickness.Value = Math.Clamp(SldSelStrokeThickness.Value + delta, SldSelStrokeThickness.Minimum, SldSelStrokeThickness.Maximum);
                break;
            case "PhysicsScale":
                SldPhysicsScale.Value = Math.Clamp(SldPhysicsScale.Value + delta, SldPhysicsScale.Minimum, SldPhysicsScale.Maximum);
                break;
        }
    }

    private void StepBox_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b || b.Tag is not string raw) return;
        var parts = raw.Split('|');
        if (parts.Length != 2 || !double.TryParse(parts[1], System.Globalization.CultureInfo.InvariantCulture, out double delta)) return;

        TextBox? target = parts[0] switch
        {
            "SelW" => TxtSelWidth,
            "SelH" => TxtSelHeight,
            "SelX" => TxtSelPosX,
            "SelY" => TxtSelPosY,
            "ShapeW" => TxtShapeW,
            "ShapeH" => TxtShapeH,
            "GraphW" => TxtGraphW,
            "GraphH" => TxtGraphH,
            "AngleLen" => TxtAngleLen,
            "AngleDeg" => TxtAngleDeg,
            "SquareSide" => TxtSelSquareSide,
            "CircleR" => TxtSelCircleRadius,
            "CircleD" => TxtSelCircleDiameter,
            "EllipseRx" => TxtSelEllipseRx,
            "EllipseRy" => TxtSelEllipseRy,
            "LineLen" => TxtSelLineLen,
            "LineDeg" => TxtSelLineDeg,
            "ArcStart" => TxtSelArcStart,
            "ArcSweep" => TxtSelArcSweep,
            "PolySides" => TxtSelPolySides,
            "AxisStep" => TxtSelAxisStep,
            "TextSize" => TxtSelTextSize,
            "MathSize" => TxtSelMathSize,
            "RevealOrder" => TxtSelRevealOrder,
            _ => null
        };
        if (target == null) return;

        double cur = double.TryParse(target.Text, System.Globalization.CultureInfo.InvariantCulture, out double v) ? v : 0;
        double min = parts[0] switch
        {
            "SelX" or "SelY" or "LineDeg" => -10000,
            "ArcStart" or "RevealOrder" => 0,
            "ArcSweep" => 1,
            "PolySides" => 3,
            "AxisStep" or "GraphPx" => 14,
            "TextSize" or "MathSize" => 8,
            _ => 5
        };
        double max = parts[0] switch
        {
            "PolySides" => 24,
            "ArcSweep" => 359,
            "ArcStart" => 360,
            "AxisStep" or "GraphPx" => 96,
            "TextSize" or "MathSize" => 120,
            "RevealOrder" => 999,
            _ => 10000
        };
        double next = Math.Clamp(Math.Round(cur + delta, 1), min, max);
        target.Text = next.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);

        if (parts[0] is "SelW" or "SelH" or "SelX" or "SelY")
            BtnApplySelectedSize_Click(sender, e);
        else if (parts[0] is "GraphW" or "GraphH")
        {
            if (ActivePage.Elements.Any(el => _lastGraphElementIds.Contains(el.Id)))
                BtnUpdateLastGraph_Click(sender, e);
        }
        else if (parts[0] == "SquareSide")
            SelSquareMetric_Commit(sender, e);
        else if (parts[0] == "CircleR")
            SelCircleMetric_Commit(sender, e);
        else if (parts[0] == "CircleD")
            SelCircleDiameter_Commit(sender, e);
        else if (parts[0] is "EllipseRx" or "EllipseRy")
            SelEllipseMetric_Commit(sender, e);
        else if (parts[0] is "LineLen" or "LineDeg")
            SelLineMetric_Commit(sender, e);
        else if (parts[0] is "ArcStart" or "ArcSweep" or "PolySides" or "AxisStep")
            SelShapeProp_Changed(sender, e);
        else if (parts[0] == "TextSize")
            SelTextProp_Changed(sender, e);
        else if (parts[0] == "MathSize")
            SelMathProp_Changed(sender, e);
        else if (parts[0] == "RevealOrder")
            SelRevealOrder_Commit(sender, e);
    }

    private void InspectorBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        if (sender is not TextBox tb) return;
        string? tag = tb.Tag?.ToString();
        e.Handled = true;
        switch (tag)
        {
            case "ApplySize": BtnApplySelectedSize_Click(sender, e); break;
            case "Rename3DPoint": BtnRename3DPoint_Click(sender, e); break;
            case "Sel3DYaw":
            case "Sel3DPitch":
            case "Sel3DRoll": Sel3DAngleBox_Commit(sender, e); break;
            case "SquareSide": SelSquareMetric_Commit(sender, e); break;
            case "CircleR": SelCircleMetric_Commit(sender, e); break;
            case "CircleD": SelCircleDiameter_Commit(sender, e); break;
            case "EllipseRx":
            case "EllipseRy": SelEllipseMetric_Commit(sender, e); break;
            case "LineMetric": SelLineMetric_Commit(sender, e); break;
            case "LineEndpoints": SelLineEndpoints_Commit(sender, e); break;
            case "ShapeProp": SelShapeProp_Changed(sender, e); break;
            case "SelGraph": RebuildSelectedGraph(); break;
            case "TextSize": SelTextProp_Changed(sender, e); break;
            case "MathSize": SelMathProp_Changed(sender, e); break;
            case "RevealOrder": SelRevealOrder_Commit(sender, e); break;
        }
    }

    private void BtnBakeSolid3D_Click(object sender, RoutedEventArgs e)
    {
        if (_canvasController == null || !_canvasController.Selection.HasSelection) return;
        var targets = GetInspectedElements().OfType<Solid3DElement>().ToList();
        if (targets.Count == 0) return;

        var cmds = new List<IUndoableCommand>
        {
            new RemoveElementsCommand(ActivePage, targets)
        };
        foreach (var s3d in targets)
        {
            var baked = Solid3DRenderer.BakeToElements(s3d);
            foreach (var bEl in baked)
                cmds.Add(new AddElementCommand(ActivePage, bEl, "Tách cạnh rời"));
        }

        GetUndoManager(ActivePage).ExecuteCommand(new CompositeCommand("Tách khối 3D thành từng cạnh rời", cmds));
        _canvasController.Selection.Clear();
        _inspectorTargetKey = null;
        InkSurface.RefreshElements();
        UpdateSelectionSizeReadout();
        MarkDirty();
        TxtSaveStatus.Text = "● Đã tách khối 3D thành từng cạnh/nhãn độc lập";
    }

    private void Sel3DKind_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!CanApplyInspectorChanges() || CmbSel3DSolidKind == null) return;
        if (CmbSel3DSolidKind.SelectedItem is ComboBoxItem item &&
            Enum.TryParse<Solid3DKind>(item.Tag?.ToString(), out var kind))
        {
            foreach (var s3d in GetInspectedElements().OfType<Solid3DElement>())
            {
                if (s3d.SolidKind != kind)
                {
                    s3d.SolidKind = kind;
                    s3d.EdgeStyles.Clear();
                    s3d.LabelOverrides.Clear();
                    s3d.HiddenLabels.Clear();
                }
            }
            UpdateSelectionSizeReadout();
            InkSurface.RefreshElements();
            MarkDirty();
        }
    }

    private void BtnSel3DFreeRotate_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing || _isUpdatingInspector || _canvasController == null) return;
        _canvasController.Is3DFreeRotateMode = BtnSel3DFreeRotate?.IsChecked == true;
        if (_canvasController.Is3DFreeRotateMode)
        {
            InkSurface.CurrentTool = ActiveTool.Select;
            SelectLeftToolToggle(ToolSelect);
            TxtSaveStatus.Text = "🔄 Đang bật Xoay 3D tự do: kéo chuột/bút trực tiếp trên khối để xoay Yaw/Pitch (giữ Shift để xoay trục Z)";
        }
        else
        {
            TxtSaveStatus.Text = "● Đã tắt chế độ kéo xoay 3D trực tiếp (kéo khối để di chuyển, kéo nút 🔄 3D để xoay)";
        }
    }

    private void Sel3DAngleBox_Commit(object sender, RoutedEventArgs e)
    {
        if (!CanApplyInspectorChanges()) return;
        if (TryParseInvariant(TxtSel3DYawBox?.Text, out double yVal))
            SldSel3DYaw.Value = Math.Clamp(yVal, -180, 180);
        if (TryParseInvariant(TxtSel3DPitchBox?.Text, out double pVal))
            SldSel3DPitch.Value = Math.Clamp(pVal, -180, 180);
        if (SldSel3DRoll != null && TryParseInvariant(TxtSel3DRollBox?.Text, out double rVal))
            SldSel3DRoll.Value = Math.Clamp(rVal, -180, 180);
    }

    private void Sel3DProp_Changed(object sender, RoutedEventArgs e)
    {
        if (!CanApplyInspectorChanges() || Sel3DProps == null) return;
        double yaw = Math.Round(SldSel3DYaw.Value, 1);
        double pitch = Math.Round(SldSel3DPitch.Value, 1);
        double roll = Math.Round(SldSel3DRoll?.Value ?? 0.0, 1);
        if (TxtSel3DYawBox != null) TxtSel3DYawBox.Text = $"{yaw:0.#}";
        if (TxtSel3DPitchBox != null) TxtSel3DPitchBox.Text = $"{pitch:0.#}";
        if (TxtSel3DRollBox != null) TxtSel3DRollBox.Text = $"{roll:0.#}";
        bool showLabels = ChkSel3DLabels.IsChecked == true;
        bool showAux = ChkSel3DAuxLines?.IsChecked != false;
        double t = Math.Round(SldSel3DThickness.Value, 1);
        if (TxtSel3DThickVal != null) TxtSel3DThickVal.Text = $"{t:0.0}";
        double op = Math.Round(SldSel3DOpacity?.Value ?? 1.0, 2);
        if (TxtSel3DOpacityVal != null) TxtSel3DOpacityVal.Text = $"{Math.Round(op * 100)}%";

        foreach (var s3d in GetInspectedElements().OfType<Solid3DElement>())
        {
            s3d.YawDegrees = yaw;
            s3d.PitchDegrees = pitch;
            s3d.RollDegrees = roll;
            s3d.ShowLabels = showLabels;
            s3d.ShowAuxiliaryLines = showAux;
            s3d.StrokeThickness = t;
            s3d.Opacity = op;
        }
        InkSurface.RefreshElements();
        MarkDirty();
    }

    private void Sel3DPreset_Click(object sender, RoutedEventArgs e)
    {
        if (!CanApplyInspectorChanges() || sender is not Button b) return;
        var parts = (b.Tag?.ToString() ?? "28|22|0").Split('|');
        if (parts.Length >= 2 &&
            double.TryParse(parts[0], System.Globalization.CultureInfo.InvariantCulture, out double yaw) &&
            double.TryParse(parts[1], System.Globalization.CultureInfo.InvariantCulture, out double pitch))
        {
            double roll = parts.Length >= 3 && double.TryParse(parts[2], System.Globalization.CultureInfo.InvariantCulture, out double rv) ? rv : 0.0;
            _isUpdatingInspector = true;
            try
            {
                SldSel3DYaw.Value = Math.Clamp(yaw, -180, 180);
                SldSel3DPitch.Value = Math.Clamp(pitch, -180, 180);
                if (SldSel3DRoll != null) SldSel3DRoll.Value = Math.Clamp(roll, -180, 180);
            }
            finally { _isUpdatingInspector = false; }
            Sel3DProp_Changed(sender, e);
        }
    }

    private void InsertSolid3D_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b || !Enum.TryParse<Solid3DKind>(b.Tag?.ToString(), out var kind))
            return;
        GetViewportCenterWorld(out double wx, out double wy);
        var solid = GeometryAndPhysicsDiagramBuilder.CreateSolid3D(kind, wx, wy, 1.0, InkSurface.CurrentColorHex, Math.Max(2.2, InkSurface.CurrentThickness));
        GetUndoManager(ActivePage).ExecuteCommand(new AddElementCommand(ActivePage, solid, $"Chèn hình 3D ({kind})"));
        InkSurface.CurrentTool = ActiveTool.Select;
        SelectLeftToolToggle(ToolSelect);
        _activeToolPanelKey = "Select";
        _canvasController.Selection.Clear();
        _canvasController.Selection.SelectedElementIds.Add(solid.Id);
        _inspectorTargetKey = null;
        ShowRightPropertiesFor("Select");
        UpdateSelectionSizeReadout();
        InkSurface.RefreshElements();
        InkSurface.RefreshOverlay();
        MarkDirty();
        TxtSaveStatus.Text = $"● Đã chèn khối 3D {kind} — kéo nút 🔄 3D hoặc chỉnh góc Yaw/Pitch/Roll bên phải";
    }

    private bool CanApplyInspectorChanges() =>
        !_isInitializing && !_isUpdatingInspector && _canvasController != null && _canvasController.Selection.HasSelection;

    private void SelShapeProp_Changed(object sender, RoutedEventArgs e)
    {
        if (!CanApplyInspectorChanges()) return;
        double thick = Math.Round(SldSelShapeThickness.Value, 1);
        if (TxtSelShapeThickVal != null) TxtSelShapeThickVal.Text = $"{thick:0.0} px";
        double ang = Math.Round(SldSelShapeAngle.Value, 1);
        if (TxtSelShapeAngleVal != null) TxtSelShapeAngleVal.Text = $"{ang:0}°";
        double opacity = Math.Round(SldSelShapeOpacity?.Value ?? 1.0, 2);
        if (TxtSelShapeOpacityVal != null) TxtSelShapeOpacityVal.Text = $"{Math.Round(opacity * 100)}%";
        string dashPat = (CmbSelShapeDashStyle?.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Solid";
        double arrowSz = Math.Round(SldSelArrowHead?.Value ?? 12.0, 1);
        if (TxtSelArrowHeadVal != null) TxtSelArrowHeadVal.Text = $"{arrowSz:0} px";
        double bulge = Math.Round(SldSelCurveBulge?.Value ?? -0.35, 2);
        if (TxtSelCurveBulgeVal != null) TxtSelCurveBulgeVal.Text = $"{bulge:0.00}";

        foreach (var sh in GetInspectedElements().OfType<ShapeElement>())
        {
            sh.StrokeThickness = thick;
            sh.Opacity = opacity;
            if (ObjectInspectorService.SupportsShapeRotation(sh.ShapeKind))
                sh.RotationDegrees = ang;
            ObjectInspectorService.ApplyShapeDashPattern(sh, dashPat);

            if (sh.ShapeKind is ShapeKind.Circle or ShapeKind.Ellipse or ShapeKind.CircularArc)
            {
                sh.ShowCenter = ChkSelShowCenter?.IsChecked == true;
                sh.CenterLabel = TxtSelCenterLabel?.Text.Trim() ?? "O";
                if (sh.ShapeKind == ShapeKind.Circle)
                    sh.ShowRadius = ChkSelCircleRadiusLine?.IsChecked == true;
            }
            if (sh.ShapeKind is ShapeKind.Line or ShapeKind.DashedLine or ShapeKind.Arrow)
            {
                sh.ArrowHeadSize = arrowSz;
                string startTag = (CmbSelArrowStartStyle?.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "None";
                string endTag = (CmbSelArrowEndStyle?.SelectedItem as ComboBoxItem)?.Tag?.ToString()
                    ?? (sh.ShapeKind == ShapeKind.Arrow ? "Triangle" : "None");
                sh.ArrowStartStyle = startTag;
                sh.ArrowEndStyle = endTag;
                sh.ShowArrowAtStart = !string.Equals(startTag, "None", StringComparison.OrdinalIgnoreCase);
            }
            if (sh.ShapeKind is ShapeKind.Square or ShapeKind.Rectangle or ShapeKind.Triangle or ShapeKind.Polygon)
            {
                sh.ShowSpecialPoints = ChkSelSpecialPoints?.IsChecked == true;
            }
            if (sh.ShapeKind == ShapeKind.CircularArc)
            {
                if (double.TryParse(TxtSelArcStart?.Text, System.Globalization.CultureInfo.InvariantCulture, out double stA))
                    sh.ArcStartAngle = stA;
                if (double.TryParse(TxtSelArcSweep?.Text, System.Globalization.CultureInfo.InvariantCulture, out double swA))
                    sh.ArcSweepAngle = Math.Clamp(swA, 1, 359);
            }
            if (sh.ShapeKind == ShapeKind.Polygon && sh.ControlPoints.Count < 3)
            {
                if (int.TryParse(TxtSelPolySides?.Text, System.Globalization.CultureInfo.InvariantCulture, out int sides))
                    sh.PolygonSides = Math.Clamp(sides, 3, 24);
            }
            if (sh.ShapeKind == ShapeKind.Curve && sh.ControlPoints.Count <= 3)
            {
                sh.CurveBulge = bulge;
            }
            if (sh.ShapeKind == ShapeKind.CoordinateAxis)
            {
                sh.ShowGridNumbers = ChkSelAxisNumbers?.IsChecked != false;
                sh.ShowGridLines = ChkSelAxisGrid?.IsChecked == true;
                sh.ShowAxisNames = ChkSelAxisNames?.IsChecked != false;
                sh.ShowOriginLabel = ChkSelAxisOrigin?.IsChecked != false;
                if (double.TryParse(TxtSelAxisStep?.Text, System.Globalization.CultureInfo.InvariantCulture, out double axStep))
                    sh.AxisPixelsPerUnit = Math.Clamp(axStep, 14, 96);
                if (double.TryParse(TxtSelAxisXMin?.Text.Trim().Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture, out double xMn))
                    sh.GraphXMin = xMn;
                if (double.TryParse(TxtSelAxisXMax?.Text.Trim().Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture, out double xMx) && xMx > sh.GraphXMin)
                    sh.GraphXMax = xMx;
                if (double.TryParse(TxtSelAxisStepX?.Text.Trim().Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture, out double sx) && sx > 1e-6)
                    sh.AxisTickStepX = sx;
                if (double.TryParse(TxtSelAxisYMin?.Text.Trim().Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture, out double yMn))
                    sh.AxisYMin = yMn;
                if (double.TryParse(TxtSelAxisYMax?.Text.Trim().Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture, out double yMx) && yMx > sh.AxisYMin)
                    sh.AxisYMax = yMx;
                if (double.TryParse(TxtSelAxisStepY?.Text.Trim().Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture, out double sy) && sy > 1e-6)
                    sh.AxisTickStepY = sy;
            }
        }
        if ((SelAxisProps?.Visibility == Visibility.Visible || SelGraphProps?.Visibility == Visibility.Visible) &&
            GetInspectedElements().OfType<ShapeElement>().Any(s => s.ShapeKind == ShapeKind.CoordinateAxis))
        {
            RebuildSelectedGraph();
            return;
        }
        InkSurface.RefreshElements();
        MarkDirty();
    }

    private static void SelectColorComboItem(ComboBox? cmb, string? hex)
    {
        if (cmb == null || string.IsNullOrWhiteSpace(hex)) return;
        foreach (ComboBoxItem item in cmb.Items)
        {
            if (string.Equals(item.Tag?.ToString(), hex, StringComparison.OrdinalIgnoreCase))
            {
                cmb.SelectedItem = item;
                return;
            }
        }
    }

    private void SelGraphProp_Changed(object sender, RoutedEventArgs e)
    {
        if (TxtSelGraphCurveThickVal != null && SldSelGraphCurveThick != null)
            TxtSelGraphCurveThickVal.Text = $"{Math.Round(SldSelGraphCurveThick.Value, 1):0.0}";
        if (!CanApplyInspectorChanges()) return;
        RebuildSelectedGraph();
    }

    private void SelGraphText_Commit(object sender, RoutedEventArgs e)
    {
        if (!CanApplyInspectorChanges()) return;
        RebuildSelectedGraph();
    }

    private void BtnApplySelGraph_Click(object sender, RoutedEventArgs e)
    {
        if (!CanApplyInspectorChanges()) return;
        RebuildSelectedGraph();
    }

    private void BtnAddSelGraphFunction_Click(object sender, RoutedEventArgs e)
    {
        if (!CanApplyInspectorChanges()) return;
        var axis = GetInspectedElements().OfType<ShapeElement>().FirstOrDefault(s => s.ShapeKind == ShapeKind.CoordinateAxis);
        if (axis == null) return;
        string expr = TxtSelGraphAddExpr?.Text.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(expr)) return;
        axis.GraphFunctions.Add(new GraphFunctionSpec
        {
            Expression = expr,
            ColorHex = GetComboTagColor(CmbSelGraphCol1, "#FF1D4ED8")
        });
        if (TxtSelGraphAddExpr != null) TxtSelGraphAddExpr.Text = string.Empty;
        RebuildSelectedGraph();
    }

    private void BtnAddSelGraphPoint_Click(object sender, RoutedEventArgs e)
    {
        if (!CanApplyInspectorChanges()) return;
        var axis = GetInspectedElements().OfType<ShapeElement>().FirstOrDefault(s => s.ShapeKind == ShapeKind.CoordinateAxis);
        if (axis == null) return;
        if (!TryParseInvariant(TxtSelGraphPtX?.Text, out double px) || !TryParseInvariant(TxtSelGraphPtY?.Text, out double py))
            return;
        string lbl = string.IsNullOrWhiteSpace(TxtSelGraphPtLabel?.Text) ? "M" : TxtSelGraphPtLabel.Text.Trim();
        axis.GraphPoints.Add(new GraphPointSpec { Label = lbl, X = px, Y = py, ColorHex = "#FF7C3AED" });
        if (TxtSelGraphPtLabel != null && lbl.Length == 1 && char.IsLetter(lbl[0]) && lbl[0] < 'Z')
            TxtSelGraphPtLabel.Text = ((char)(lbl[0] + 1)).ToString();
        RebuildSelectedGraph();
    }

    private void SelGraphZoom_Click(object sender, RoutedEventArgs e)
    {
        if (!CanApplyInspectorChanges() || sender is not Button b) return;
        if (!double.TryParse(b.Tag?.ToString(), System.Globalization.CultureInfo.InvariantCulture, out double scale)) return;
        if (TryParseInvariant(TxtSelAxisXMin?.Text, out double xMin) && TryParseInvariant(TxtSelAxisXMax?.Text, out double xMax) &&
            TryParseInvariant(TxtSelAxisYMin?.Text, out double yMin) && TryParseInvariant(TxtSelAxisYMax?.Text, out double yMax))
        {
            double cx = 0.5 * (xMin + xMax), hx = Math.Max(0.5, 0.5 * (xMax - xMin) * scale);
            double cy = 0.5 * (yMin + yMax), hy = Math.Max(0.5, 0.5 * (yMax - yMin) * scale);
            if (TxtSelAxisXMin != null) TxtSelAxisXMin.Text = (cx - hx).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            if (TxtSelAxisXMax != null) TxtSelAxisXMax.Text = (cx + hx).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            if (TxtSelAxisYMin != null) TxtSelAxisYMin.Text = (cy - hy).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            if (TxtSelAxisYMax != null) TxtSelAxisYMax.Text = (cy + hy).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        }
        RebuildSelectedGraph();
    }

    private static bool TryParseInvariant(string? raw, out double value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(raw)) return false;
        return double.TryParse(raw.Trim().Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out value);
    }

    private void RebuildSelectedGraph(double? overrideX = null, double? overrideY = null, double? overrideW = null, double? overrideH = null)
    {
        if (!_canvasController.Selection.HasSelection) return;
        var oldItems = GetInspectedElements().ToList();
        var axis = oldItems.OfType<ShapeElement>().FirstOrDefault(s => s.ShapeKind == ShapeKind.CoordinateAxis);
        if (axis == null) return;

        double targetX = overrideX ?? axis.X;
        double targetY = overrideY ?? axis.Y;
        double targetW = Math.Clamp(overrideW ?? axis.Width, 220, 2400);
        double targetH = Math.Clamp(overrideH ?? axis.Height, 180, 2400);

        double stepPx = TryParseInvariant(TxtSelAxisStep?.Text, out double axStep)
            ? Math.Clamp(axStep, 14, 96)
            : Math.Clamp(axis.AxisPixelsPerUnit <= 0 ? 32 : axis.AxisPixelsPerUnit, 14, 96);
        bool showNums = ChkSelAxisNumbers?.IsChecked != false;
        bool showGrid = ChkSelAxisGrid?.IsChecked == true;
        bool showNames = ChkSelAxisNames?.IsChecked != false;
        bool showOrigin = ChkSelAxisOrigin?.IsChecked != false;

        double xMin = TryParseInvariant(TxtSelAxisXMin?.Text, out double mnX) ? mnX : axis.GraphXMin;
        double xMax = TryParseInvariant(TxtSelAxisXMax?.Text, out double mxX) ? mxX : axis.GraphXMax;
        if (xMin >= xMax) { xMin = -6; xMax = 6; }
        double stepX = TryParseInvariant(TxtSelAxisStepX?.Text, out double stX) && stX > 1e-6 ? stX : 1.0;

        double yMin = TryParseInvariant(TxtSelAxisYMin?.Text, out double mnY) ? mnY : axis.AxisYMin;
        double yMax = TryParseInvariant(TxtSelAxisYMax?.Text, out double mxY) ? mxY : axis.AxisYMax;
        if (yMin >= yMax) { yMin = -5; yMax = 5; }
        double stepY = TryParseInvariant(TxtSelAxisStepY?.Text, out double stY) && stY > 1e-6 ? stY : 1.0;

        double curveThick = Math.Round(SldSelGraphCurveThick?.Value ?? 3.2, 1);
        bool curveDashed = ChkSelGraphCurveDashed?.IsChecked == true;
        string connectMode = (CmbSelGraphConnectMode?.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? axis.GraphConnectPointsMode;

        var functions = axis.GraphFunctions.Select(f => (f.Expression, f.ColorHex)).ToList();
        var points = axis.GraphPoints.Select(p => p.Clone()).ToList();

        string axisDash = ObjectInspectorService.GetEffectiveDashPattern(axis);
        double xRange = Math.Max(Math.Abs(xMin), Math.Abs(xMax));
        var newItems = FunctionGraphBuilder.BuildMultiGraphElements(
            functions, targetX, targetY, targetW, targetH, xRange, curveThick,
            showNums, showGrid, showNames, stepPx, curveDashed, xMin, xMax,
            axis.StrokeColorHex, axis.StrokeThickness, axis.Opacity, axisDash,
            yMin, yMax, stepX, stepY, points, connectMode, axis.GraphConnectColorHex, showOrigin);

        foreach (var item in newItems)
        {
            item.IsLocked = axis.IsLocked;
            item.RevealOrder = axis.RevealOrder;
        }
        if (newItems.Count > 1)
            BoardElement.AssignGroup(newItems);

        var cmds = new List<IUndoableCommand>
        {
            new RemoveElementsCommand(ActivePage, oldItems)
        };
        foreach (var ne in newItems)
            cmds.Add(new AddElementCommand(ActivePage, ne, "Cập nhật thông số đồ thị"));

        GetUndoManager(ActivePage).ExecuteCommand(new CompositeCommand("Cập nhật đồ thị đang chọn", cmds));

        _canvasController.Selection.Clear();
        foreach (var ne in newItems)
            _canvasController.Selection.SelectedElementIds.Add(ne.Id);

        _lastGraphAxisX = targetX;
        _lastGraphAxisY = targetY;
        _lastGraphAxisW = targetW;
        _lastGraphAxisH = targetH;
        _lastGraphPxPerUnit = stepPx;
        _hasLastGraphAxis = true;
        _lastGraphElementIds = newItems.Select(i => i.Id).ToList();
        _inspectorTargetKey = null;

        InkSurface.RedrawAll();
        UpdateSelectionSizeReadout();
        MarkDirty();
        TxtSaveStatus.Text = $"● Đã cập nhật đồ thị ({targetW:0}×{targetH:0} px, Ox:[{xMin};{xMax}], Oy:[{yMin};{yMax}])";
    }

    private void SelShapeProp_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!CanApplyInspectorChanges()) return;
        SelShapeProp_Changed(sender, e);
    }

    private void SelSquareMetric_Commit(object sender, RoutedEventArgs e)
    {
        if (!CanApplyInspectorChanges() || TxtSelSquareSide == null) return;
        if (!double.TryParse(TxtSelSquareSide.Text, System.Globalization.CultureInfo.InvariantCulture, out double side)) return;
        side = Math.Clamp(side, 8, 2500);
        TxtSelSquareSide.Text = ObjectInspectorService.FormatNum(side);

        foreach (var sh in GetInspectedElements().OfType<ShapeElement>())
        {
            if (sh.ShapeKind == ShapeKind.Square)
                ObjectInspectorService.ApplySquareSide(sh, side);
        }
        SyncPositionAndSizeFieldsFromTarget();
        InkSurface.RefreshElements();
        InkSurface.RefreshOverlay();
        MarkDirty();
    }

    private void SelCircleMetric_Commit(object sender, RoutedEventArgs e)
    {
        if (!CanApplyInspectorChanges()) return;
        if (!double.TryParse(TxtSelCircleRadius.Text, System.Globalization.CultureInfo.InvariantCulture, out double r)) return;
        r = Math.Clamp(r, 5, 1200);
        TxtSelCircleRadius.Text = ObjectInspectorService.FormatNum(r);
        TxtSelCircleDiameter.Text = ObjectInspectorService.FormatNum(r * 2);

        foreach (var sh in GetInspectedElements().OfType<ShapeElement>())
        {
            if (sh.ShapeKind is ShapeKind.Circle or ShapeKind.CircularArc)
                ObjectInspectorService.ApplyCircleRadius(sh, r);
        }
        SyncPositionAndSizeFieldsFromTarget();
        InkSurface.RefreshElements();
        InkSurface.RefreshOverlay();
        MarkDirty();
    }

    private void SelCircleDiameter_Commit(object sender, RoutedEventArgs e)
    {
        if (!CanApplyInspectorChanges()) return;
        if (!double.TryParse(TxtSelCircleDiameter.Text, System.Globalization.CultureInfo.InvariantCulture, out double d)) return;
        double r = Math.Clamp(d * 0.5, 5, 1200);
        TxtSelCircleRadius.Text = ObjectInspectorService.FormatNum(r);
        TxtSelCircleDiameter.Text = ObjectInspectorService.FormatNum(r * 2);

        foreach (var sh in GetInspectedElements().OfType<ShapeElement>())
        {
            if (sh.ShapeKind is ShapeKind.Circle or ShapeKind.CircularArc)
                ObjectInspectorService.ApplyCircleRadius(sh, r);
        }
        SyncPositionAndSizeFieldsFromTarget();
        InkSurface.RefreshElements();
        InkSurface.RefreshOverlay();
        MarkDirty();
    }

    private void SelEllipseMetric_Commit(object sender, RoutedEventArgs e)
    {
        if (!CanApplyInspectorChanges() || TxtSelEllipseRx == null || TxtSelEllipseRy == null) return;
        if (!double.TryParse(TxtSelEllipseRx.Text, System.Globalization.CultureInfo.InvariantCulture, out double rx)) return;
        if (!double.TryParse(TxtSelEllipseRy.Text, System.Globalization.CultureInfo.InvariantCulture, out double ry)) return;
        rx = Math.Clamp(rx, 4, 1500);
        ry = Math.Clamp(ry, 4, 1500);
        TxtSelEllipseRx.Text = ObjectInspectorService.FormatNum(rx);
        TxtSelEllipseRy.Text = ObjectInspectorService.FormatNum(ry);

        foreach (var sh in GetInspectedElements().OfType<ShapeElement>())
        {
            if (sh.ShapeKind == ShapeKind.Ellipse)
                ObjectInspectorService.ApplyEllipseRadii(sh, rx, ry);
        }
        SyncPositionAndSizeFieldsFromTarget();
        InkSurface.RefreshElements();
        InkSurface.RefreshOverlay();
        MarkDirty();
    }

    private void SelLineMetric_Commit(object sender, RoutedEventArgs e)
    {
        if (!CanApplyInspectorChanges()) return;
        if (!double.TryParse(TxtSelLineLen.Text, System.Globalization.CultureInfo.InvariantCulture, out double len)) return;
        if (!double.TryParse(TxtSelLineDeg.Text, System.Globalization.CultureInfo.InvariantCulture, out double deg)) return;

        ShapeElement? updated = null;
        foreach (var sh in GetInspectedElements().OfType<ShapeElement>())
        {
            if (sh.ShapeKind is ShapeKind.Line or ShapeKind.DashedLine or ShapeKind.Arrow)
            {
                ObjectInspectorService.ApplyLineLengthAndAngle(sh, len, deg);
                updated ??= sh;
            }
        }
        if (updated != null)
        {
            var (p1, p2) = ObjectInspectorService.GetLineEndpoints(updated);
            bool prev = _isUpdatingInspector;
            _isUpdatingInspector = true;
            try
            {
                if (TxtSelLineX1 != null) TxtSelLineX1.Text = ObjectInspectorService.FormatNum(p1.X);
                if (TxtSelLineY1 != null) TxtSelLineY1.Text = ObjectInspectorService.FormatNum(p1.Y);
                if (TxtSelLineX2 != null) TxtSelLineX2.Text = ObjectInspectorService.FormatNum(p2.X);
                if (TxtSelLineY2 != null) TxtSelLineY2.Text = ObjectInspectorService.FormatNum(p2.Y);
            }
            finally { _isUpdatingInspector = prev; }
        }
        SyncPositionAndSizeFieldsFromTarget();
        InkSurface.RefreshElements();
        InkSurface.RefreshOverlay();
        MarkDirty();
    }

    private void SelLineEndpoints_Commit(object sender, RoutedEventArgs e)
    {
        if (!CanApplyInspectorChanges() || TxtSelLineX1 == null || TxtSelLineY1 == null || TxtSelLineX2 == null || TxtSelLineY2 == null) return;
        if (!double.TryParse(TxtSelLineX1.Text, System.Globalization.CultureInfo.InvariantCulture, out double x1) ||
            !double.TryParse(TxtSelLineY1.Text, System.Globalization.CultureInfo.InvariantCulture, out double y1) ||
            !double.TryParse(TxtSelLineX2.Text, System.Globalization.CultureInfo.InvariantCulture, out double x2) ||
            !double.TryParse(TxtSelLineY2.Text, System.Globalization.CultureInfo.InvariantCulture, out double y2))
            return;

        ShapeElement? updated = null;
        foreach (var sh in GetInspectedElements().OfType<ShapeElement>())
        {
            if (sh.ShapeKind is ShapeKind.Line or ShapeKind.DashedLine or ShapeKind.Arrow)
            {
                ObjectInspectorService.ApplyLineEndpoints(sh, x1, y1, x2, y2);
                updated ??= sh;
            }
        }
        if (updated != null)
        {
            bool prev = _isUpdatingInspector;
            _isUpdatingInspector = true;
            try
            {
                TxtSelLineLen.Text = Math.Round(ObjectInspectorService.GetLineLength(updated)).ToString(System.Globalization.CultureInfo.InvariantCulture);
                TxtSelLineDeg.Text = Math.Round(ObjectInspectorService.GetLineAngleDegrees(updated)).ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            finally { _isUpdatingInspector = prev; }
        }
        SyncPositionAndSizeFieldsFromTarget();
        InkSurface.RefreshElements();
        InkSurface.RefreshOverlay();
        MarkDirty();
    }

    private void SelMathProp_Changed(object sender, RoutedEventArgs e)
    {
        if (!CanApplyInspectorChanges()) return;
        if (!double.TryParse(TxtSelMathSize.Text, System.Globalization.CultureInfo.InvariantCulture, out double fs)) return;
        fs = Math.Clamp(fs, 10, 120);
        foreach (var me in GetInspectedElements().OfType<MathElement>())
        {
            me.FontSize = fs;
            var measured = ElementVisualRenderer.MeasureMath(me.Latex, me.FontSize);
            me.Width = Math.Max(40, measured.Width + 16);
            me.Height = Math.Max(28, measured.Height + 16);
        }
        SyncPositionAndSizeFieldsFromTarget();
        InkSurface.RefreshElements();
        InkSurface.RefreshOverlay();
        MarkDirty();
    }

    private void SelMaskProp_Changed(object sender, RoutedEventArgs e)
    {
        if (!CanApplyInspectorChanges()) return;
        foreach (var mk in GetInspectedElements().OfType<MaskCurtainElement>())
        {
            mk.Label = TxtSelMaskLabel.Text;
            mk.IsRevealed = ChkSelMaskRevealed.IsChecked == true;
        }
        InkSurface.RefreshElements();
        MarkDirty();
    }

    private void SelVideoProp_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!CanApplyInspectorChanges() || TxtSelVideoTitle == null) return;
        foreach (var ve in GetInspectedElements().OfType<VideoElement>())
            ve.Title = TxtSelVideoTitle.Text;
        InkSurface.RefreshElements();
        MarkDirty();
    }

    private void BtnPlaySelectedVideo_Click(object sender, RoutedEventArgs e)
    {
        var vid = GetInspectedElements().OfType<VideoElement>().FirstOrDefault();
        if (vid == null) return;
        if (string.IsNullOrWhiteSpace(vid.SourcePath) || !File.Exists(vid.SourcePath))
        {
            MessageBox.Show($"Không tìm thấy tệp video:\n{vid.SourcePath}", "Phát video", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        new VideoPlayerWindow(vid.SourcePath, vid.Title) { Owner = this }.Show();
    }

    private void SelElemAngle_Changed(object sender, RoutedEventArgs e)
    {
        if (!CanApplyInspectorChanges() || SldSelElemAngle == null) return;
        double ang = Math.Round(SldSelElemAngle.Value, 1);
        if (TxtSelElemAngleVal != null) TxtSelElemAngleVal.Text = $"{ang:0}°";
        foreach (var el in GetInspectedElements())
        {
            if (el is TextElement or MathElement or ImageElement or PdfPageElement or VideoElement or MaskCurtainElement)
                el.RotationDegrees = ang;
        }
        InkSurface.RefreshElements();
        MarkDirty();
    }

    private void SelElemAnglePreset_Click(object sender, RoutedEventArgs e)
    {
        if (!CanApplyInspectorChanges() || sender is not Button b || SldSelElemAngle == null) return;
        if (double.TryParse(b.Tag?.ToString(), System.Globalization.CultureInfo.InvariantCulture, out double deg))
            SldSelElemAngle.Value = Math.Clamp(deg, -180, 180);
    }

    private void BtnBringForward_Click(object sender, RoutedEventArgs e)
    {
        if (!_canvasController.Selection.HasSelection) return;
        var ids = GetInspectedElements().Select(el => el.Id).ToList();
        foreach (var id in ids)
        {
            int idx = ActivePage.Elements.FindIndex(el => el.Id == id);
            if (idx >= 0 && idx < ActivePage.Elements.Count - 1)
            {
                var item = ActivePage.Elements[idx];
                ActivePage.Elements.RemoveAt(idx);
                ActivePage.Elements.Add(item);
            }
        }
        InkSurface.RefreshElements();
        MarkDirty();
    }

    private void BtnSendBackward_Click(object sender, RoutedEventArgs e)
    {
        if (!_canvasController.Selection.HasSelection) return;
        var ids = GetInspectedElements().Select(el => el.Id).ToList();
        foreach (var id in ids)
        {
            int idx = ActivePage.Elements.FindIndex(el => el.Id == id);
            if (idx > 0)
            {
                var item = ActivePage.Elements[idx];
                ActivePage.Elements.RemoveAt(idx);
                ActivePage.Elements.Insert(0, item);
            }
        }
        InkSurface.RefreshElements();
        MarkDirty();
    }

    private void ChkSelLocked_Changed(object sender, RoutedEventArgs e)
    {
        if (!CanApplyInspectorChanges()) return;
        bool locked = ChkSelLocked.IsChecked == true;
        foreach (var el in GetInspectedElements())
            el.IsLocked = locked;
        InkSurface.RefreshOverlay();
        MarkDirty();
    }

    private void SelRevealOrder_Commit(object sender, RoutedEventArgs e)
    {
        if (!CanApplyInspectorChanges() || TxtSelRevealOrder == null) return;
        if (!int.TryParse(TxtSelRevealOrder.Text, System.Globalization.CultureInfo.InvariantCulture, out int step)) return;
        step = Math.Clamp(step, 0, 999);
        TxtSelRevealOrder.Text = step.ToString(System.Globalization.CultureInfo.InvariantCulture);
        foreach (var el in GetInspectedElements())
            el.RevealOrder = step;
        foreach (var st in GetInspectedStrokes())
            st.RevealOrder = step;
        InkSurface.RedrawAll();
        MarkDirty();
    }

    private void SelShapeAnglePreset_Click(object sender, RoutedEventArgs e)
    {
        if (!CanApplyInspectorChanges() || sender is not Button b) return;
        if (double.TryParse(b.Tag?.ToString(), System.Globalization.CultureInfo.InvariantCulture, out double deg))
            SldSelShapeAngle.Value = Math.Clamp(deg, -180, 180);
    }

    private void BtnGroupSelection_Click(object sender, RoutedEventArgs e)
    {
        if (_canvasController == null || !_canvasController.Selection.HasSelection) return;
        if (_canvasController.Selection.GroupSelected(ActivePage) != null)
        {
            InkSurface.RefreshOverlay();
            MarkDirty();
            TxtSaveStatus.Text = "● Đã gộp nhóm các đối tượng đang chọn (Ctrl+Shift+G để tách)";
        }
    }

    private void BtnUngroupSelection_Click(object sender, RoutedEventArgs e)
    {
        if (_canvasController == null || !_canvasController.Selection.HasSelection) return;
        int n = _canvasController.Selection.UngroupSelected(ActivePage);
        if (n > 0)
        {
            _canvasController.Selection.Clear();
            _inspectorTargetKey = null;
            InkSurface.RefreshOverlay();
            UpdateSelectionSizeReadout();
            MarkDirty();
            TxtSaveStatus.Text = $"● Đã tách {n} thành phần khỏi nhóm — giờ bạn có thể chọn/chỉnh từng phần riêng.";
        }
    }

    private void BtnInsertAngleLine_Click(object sender, RoutedEventArgs e)
    {
        double len = double.TryParse(TxtAngleLen.Text, System.Globalization.CultureInfo.InvariantCulture, out double l) ? Math.Clamp(l, 20, 1200) : 180;
        double deg = double.TryParse(TxtAngleDeg.Text, System.Globalization.CultureInfo.InvariantCulture, out double d) ? d : 60;
        double rad = -deg * Math.PI / 180.0; // standard math CCW angle from positive Ox
        GetViewportCenterWorld(out double wx, out double wy);
        var p1 = new Point(wx - len * 0.5 * Math.Cos(rad), wy - len * 0.5 * Math.Sin(rad));
        var p2 = new Point(wx + len * 0.5 * Math.Cos(rad), wy + len * 0.5 * Math.Sin(rad));
        var seg = ShapeRenderer.CreateFromDrag(ShapeKind.Line, p1, p2, InkSurface.CurrentColorHex, "#00000000", Math.Max(1.5, InkSurface.CurrentThickness), false);
        GetUndoManager(ActivePage).ExecuteCommand(new AddElementCommand(ActivePage, seg, $"Chèn đoạn thẳng góc {deg}°"));
        InkSurface.RefreshElements();
        MarkDirty();
        TxtSaveStatus.Text = $"● Đã chèn đoạn thẳng dài {len:0} px nghiêng {deg:0}°";
    }

    private void BtnInsertAngleFigure_Click(object sender, RoutedEventArgs e)
    {
        double len = double.TryParse(TxtAngleLen.Text, System.Globalization.CultureInfo.InvariantCulture, out double l) ? Math.Clamp(l, 50, 800) : 180;
        double deg = double.TryParse(TxtAngleDeg.Text, System.Globalization.CultureInfo.InvariantCulture, out double d) ? Math.Clamp(d, 5, 355) : 60;
        double rad = -deg * Math.PI / 180.0;
        GetViewportCenterWorld(out double wx, out double wy);
        var o = new Point(wx - len * 0.35, wy + len * 0.2);
        var pA = new Point(o.X + len, o.Y);
        var pB = new Point(o.X + len * Math.Cos(rad), o.Y + len * Math.Sin(rad));

        var ray1 = ShapeRenderer.CreateFromDrag(ShapeKind.Arrow, o, pA, InkSurface.CurrentColorHex, "#00000000", Math.Max(2.2, InkSurface.CurrentThickness), false);
        var ray2 = ShapeRenderer.CreateFromDrag(ShapeKind.Arrow, o, pB, InkSurface.CurrentColorHex, "#00000000", Math.Max(2.2, InkSurface.CurrentThickness), false);

        double arcR = Math.Min(48, len * 0.35);
        var arc = new ShapeElement
        {
            ShapeKind = ShapeKind.CircularArc,
            X = o.X - arcR,
            Y = o.Y - arcR,
            Width = arcR * 2,
            Height = arcR * 2,
            ArcStartAngle = -deg,
            ArcSweepAngle = deg,
            StrokeColorHex = "#FFDC2626",
            StrokeThickness = 2.0
        };
        double midRad = -deg * 0.5 * Math.PI / 180.0;
        var label = new TextElement
        {
            Text = $"{deg:0}°",
            X = o.X + (arcR + 12) * Math.Cos(midRad) - 10,
            Y = o.Y + (arcR + 12) * Math.Sin(midRad) - 12,
            Width = 58,
            Height = 26,
            FontSize = 16,
            IsBold = true,
            ColorHex = "#FFDC2626"
        };

        var items = new BoardElement[] { ray1, ray2, arc, label };
        BoardElement.AssignGroup(items);
        var cmds = items.Select(el => new AddElementCommand(ActivePage, el, $"Chèn góc {deg}°")).ToList();
        GetUndoManager(ActivePage).ExecuteCommand(new CompositeCommand($"Chèn góc {deg}°", cmds));
        InkSurface.RefreshElements();
        MarkDirty();
        TxtSaveStatus.Text = $"● Đã chèn góc {deg:0}° (đã gộp nhóm)";
    }

    private void BtnInsertSymbol_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b || b.Tag is not string sym) return;
        GetViewportCenterWorld(out double wx, out double wy);
        var te = MediaImportService.CreateTextElement(sym, wx, wy, InkSurface.CurrentColorHex, 30, "Segoe UI Symbol");
        te.IsBold = true;
        te.Width = Math.Max(42, sym.Length * 24 + 16);
        te.Height = 46;
        GetUndoManager(ActivePage).ExecuteCommand(new AddElementCommand(ActivePage, te, $"Chèn ký hiệu {sym}"));
        InkSurface.RefreshElements();
        MarkDirty();
        TxtSaveStatus.Text = $"● Đã chèn ký hiệu {sym}";
    }

    private void SelTextContent_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!CanApplyInspectorChanges()) return;
        foreach (var te in GetInspectedElements().OfType<TextElement>())
            te.Text = TxtSelTextContent.Text;
        InkSurface.RefreshElements();
        MarkDirty();
    }

    private void SelTextProp_Changed(object sender, RoutedEventArgs e)
    {
        if (!CanApplyInspectorChanges()) return;
        string font = CmbSelTextFont.SelectedItem?.ToString() ?? "Segoe UI";
        double size = double.TryParse(TxtSelTextSize.Text, System.Globalization.CultureInfo.InvariantCulture, out double fs) ? Math.Clamp(fs, 8, 120) : 24;
        string align = (CmbSelTextAlign.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Left";
        bool bold = ChkSelTextBold.IsChecked == true;
        bool italic = ChkSelTextItalic.IsChecked == true;
        bool underline = ChkSelTextUnderline.IsChecked == true;

        foreach (var te in GetInspectedElements().OfType<TextElement>())
        {
            te.FontFamily = font;
            te.FontSize = size;
            te.Alignment = align;
            te.IsBold = bold;
            te.IsItalic = italic;
            te.IsUnderline = underline;
        }
        InkSurface.RefreshElements();
        MarkDirty();
    }

    private void SelStrokeProp_Changed(object sender, RoutedEventArgs e)
    {
        if (!CanApplyInspectorChanges()) return;
        string? penTag = (CmbSelStrokePenType.SelectedItem as ComboBoxItem)?.Tag?.ToString();
        Enum.TryParse<PenType>(penTag, out var penType);
        double thick = Math.Round(SldSelStrokeThickness.Value, 1);
        double opacity = Math.Round(SldSelStrokeOpacity.Value, 2);
        if (TxtSelStrokeThickVal != null) TxtSelStrokeThickVal.Text = $"{thick:0.0} px";
        if (TxtSelStrokeOpacityVal != null) TxtSelStrokeOpacityVal.Text = $"{Math.Round(opacity * 100)}%";
        bool usePressure = ChkSelStrokePressure?.IsChecked != false;
        bool useTilt = ChkSelStrokeTilt?.IsChecked != false;

        foreach (var st in GetInspectedStrokes())
        {
            st.PenType = penType;
            st.Thickness = thick;
            st.Opacity = opacity;
            st.UsePressure = usePressure;
            st.UseTilt = useTilt;
        }
        InkSurface.RefreshBakedStrokes();
        MarkDirty();
    }

    private void BtnSelStrokeRevert_Click(object sender, RoutedEventArgs e)
    {
        if (!CanApplyInspectorChanges()) return;
        var targets = GetInspectedStrokes().Where(s => s.IsBeautified).ToList();
        if (targets.Count == 0) return;

        var reverted = HandwritingBeautifierService.RevertToOriginal(targets);
        GetUndoManager(ActivePage).ExecuteCommand(new ReplaceStrokesCommand(ActivePage, targets, reverted, "Hoàn nguyên nét chữ gốc"));
        InkSurface.RefreshBakedStrokes();
        UpdateSelectionSizeReadout();
        MarkDirty();
    }

    private void SelMathLatex_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!CanApplyInspectorChanges()) return;
        foreach (var me in GetInspectedElements().OfType<MathElement>())
        {
            me.Latex = TxtSelLatex.Text;
            var measured = ElementVisualRenderer.MeasureMath(me.Latex, me.FontSize);
            me.Width = Math.Max(40, measured.Width + 16);
            me.Height = Math.Max(28, measured.Height + 16);
        }
        SyncPositionAndSizeFieldsFromTarget();
        InkSurface.RefreshElements();
        InkSurface.RefreshOverlay();
        MarkDirty();
    }

    private void SelMediaOpacity_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!CanApplyInspectorChanges()) return;
        double op = Math.Round(e.NewValue, 2);
        if (TxtSelMediaOpacityVal != null) TxtSelMediaOpacityVal.Text = $"{Math.Round(op * 100)}%";
        foreach (var ie in GetInspectedElements().OfType<ImageElement>())
            ie.Opacity = op;
        InkSurface.RefreshElements();
        MarkDirty();
    }

    private void BtnApplySelectedSize_Click(object sender, RoutedEventArgs e)
    {
        if (!_canvasController.Selection.HasSelection)
        {
            MessageBox.Show("Hãy chọn ít nhất 1 hình học hoặc đối tượng trên bảng trước khi chỉnh kích thước.", "Chỉnh kích thước", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var b = GetInspectedBounds();
        if (b.IsEmpty || b.Width < 1 || b.Height < 1) return;

        if (SelGraphProps?.Visibility == Visibility.Visible &&
            GetInspectedElements().OfType<ShapeElement>().FirstOrDefault(s => s.ShapeKind == ShapeKind.CoordinateAxis) is ShapeElement graphAxis)
        {
            double gx = double.TryParse(TxtSelPosX?.Text, System.Globalization.CultureInfo.InvariantCulture, out double px) ? px : graphAxis.X;
            double gy = double.TryParse(TxtSelPosY?.Text, System.Globalization.CultureInfo.InvariantCulture, out double py) ? py : graphAxis.Y;
            double gw = double.TryParse(TxtSelWidth.Text, System.Globalization.CultureInfo.InvariantCulture, out double pw) ? Math.Clamp(pw, 220, 2400) : graphAxis.Width;
            double gh = double.TryParse(TxtSelHeight.Text, System.Globalization.CultureInfo.InvariantCulture, out double ph) ? Math.Clamp(ph, 180, 2400) : graphAxis.Height;
            RebuildSelectedGraph(gx, gy, gw, gh);
            return;
        }

        var targetElements = GetInspectedElements().ToList();
        var targetStrokes = GetInspectedStrokes().ToList();

        if (double.TryParse(TxtSelPosX?.Text, System.Globalization.CultureInfo.InvariantCulture, out double targetX) &&
            double.TryParse(TxtSelPosY?.Text, System.Globalization.CultureInfo.InvariantCulture, out double targetY))
        {
            double dx = targetX - b.X;
            double dy = targetY - b.Y;
            if (Math.Abs(dx) > 0.1 || Math.Abs(dy) > 0.1)
            {
                foreach (var s in targetStrokes) s.Translate(dx, dy);
                foreach (var el in targetElements)
                {
                    el.X += dx;
                    el.Y += dy;
                    if (el is ShapeElement sh && sh.ControlPoints.Count > 0)
                    {
                        for (int i = 0; i < sh.ControlPoints.Count; i++)
                            sh.ControlPoints[i] = sh.ControlPoints[i] with { X = sh.ControlPoints[i].X + dx, Y = sh.ControlPoints[i].Y + dy };
                    }
                }
                b = GetInspectedBounds();
            }
        }

        if (SelBoxWH.Visibility == Visibility.Visible &&
            double.TryParse(TxtSelWidth.Text, System.Globalization.CultureInfo.InvariantCulture, out double newW) &&
            double.TryParse(TxtSelHeight.Text, System.Globalization.CultureInfo.InvariantCulture, out double newH))
        {
            newW = Math.Clamp(newW, 12, 3000);
            newH = Math.Clamp(newH, 12, 3000);
            double sx = newW / Math.Max(1, b.Width);
            double sy = newH / Math.Max(1, b.Height);
            foreach (var s in targetStrokes) s.ScaleAround(b.X, b.Y, sx, sy);
            foreach (var el in targetElements)
            {
                el.X = b.X + (el.X - b.X) * sx;
                el.Y = b.Y + (el.Y - b.Y) * sy;
                el.Width = Math.Max(8, el.Width * sx);
                el.Height = Math.Max(8, el.Height * sy);
                if (el is ShapeElement sh && sh.ControlPoints.Count > 0)
                {
                    for (int i = 0; i < sh.ControlPoints.Count; i++)
                    {
                        var p = sh.ControlPoints[i];
                        sh.ControlPoints[i] = p with { X = b.X + (p.X - b.X) * sx, Y = b.Y + (p.Y - b.Y) * sy };
                    }
                }
            }
            TxtSaveStatus.Text = $"● Đã cập nhật kích thước: {newW:0} × {newH:0} px";
        }
        else
        {
            TxtSaveStatus.Text = $"● Đã cập nhật vị trí ({b.X:0}; {b.Y:0})";
        }

        InkSurface.RedrawAll();
        MarkDirty();
    }

    private void BtnInsertSizedShape_Click(object sender, RoutedEventArgs e)
    {
        if (!_canvasController.ActiveShapeKind.HasValue)
        {
            TxtSaveStatus.Text = "⚠ Vui lòng chọn một loại hình ở bảng bên phải trước khi chèn.";
            return;
        }
        double w = double.TryParse(TxtShapeW.Text, System.Globalization.CultureInfo.InvariantCulture, out double pw) ? Math.Clamp(pw, 16, 2000) : 220;
        double h = double.TryParse(TxtShapeH.Text, System.Globalization.CultureInfo.InvariantCulture, out double ph) ? Math.Clamp(ph, 16, 2000) : 160;
        GetViewportCenterWorld(out double wx, out double wy);

        var shape = ShapeRenderer.CreateFromDrag(
            _canvasController.ActiveShapeKind.Value,
            new Point(wx, wy),
            new Point(wx + w, wy + h),
            InkSurface.CurrentColorHex,
            _canvasController.ActiveFillColorHex,
            InkSurface.CurrentThickness,
            false);

        GetUndoManager(ActivePage).ExecuteCommand(new AddElementCommand(ActivePage, shape, "Chèn hình học theo kích thước"));
        InkSurface.RefreshElements();
        MarkDirty();
    }

    private void BtnInsertNamedPoint_Click(object sender, RoutedEventArgs e)
    {
        GetViewportCenterWorld(out double wx, out double wy);
        string label = string.IsNullOrWhiteSpace(TxtPointLabel.Text) ? _nextPointLetter.ToString() : TxtPointLabel.Text.Trim();

        var dot = new ShapeElement
        {
            ShapeKind = ShapeKind.Circle,
            X = wx - 4,
            Y = wy - 4,
            Width = 8,
            Height = 8,
            StrokeColorHex = InkSurface.CurrentColorHex,
            FillColorHex = InkSurface.CurrentColorHex,
            StrokeThickness = 1.5
        };
        var txt = new TextElement
        {
            Text = label,
            X = wx + 8,
            Y = wy - 20,
            Width = Math.Max(30, label.Length * 14),
            Height = 28,
            FontFamily = "Segoe UI",
            FontSize = 18,
            IsBold = true,
            ColorHex = InkSurface.CurrentColorHex
        };

        var cmds = new IUndoableCommand[]
        {
            new AddElementCommand(ActivePage, dot, $"Đặt điểm {label}"),
            new AddElementCommand(ActivePage, txt, $"Nhãn điểm {label}")
        };
        BoardElement.AssignGroup(new BoardElement[] { dot, txt });
        GetUndoManager(ActivePage).ExecuteCommand(new CompositeCommand($"Đặt điểm {label}", cmds));
        InkSurface.RefreshElements();
        MarkDirty();
        TxtSaveStatus.Text = $"● Đã đặt điểm {label} lên bảng";

        if (label.Length == 1 && char.IsLetter(label[0]))
        {
            char ch = label[0];
            _nextPointLetter = ch == 'Z' ? 'A' : (char)(ch + 1);
            TxtPointLabel.Text = _nextPointLetter.ToString();
        }
    }

    private void SldInstrumentSize_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_isInitializing || _canvasController == null) return;
        double val = e.NewValue;
        switch (_canvasController.Instrument.Kind)
        {
            case InstrumentKind.Ruler:
                _canvasController.Instrument.RulerLength = Math.Clamp(val * 1.5, 160, 900);
                break;
            case InstrumentKind.Compass:
                _canvasController.Instrument.CompassRadius = Math.Clamp(val * 0.5, 25, 420);
                break;
            case InstrumentKind.Protractor:
                _canvasController.Instrument.ProtractorRadius = Math.Clamp(val * 0.65, 80, 320);
                break;
            case InstrumentKind.SetSquare3060:
            case InstrumentKind.SetSquare45:
                _canvasController.Instrument.SetSquareSize = Math.Clamp(val, 100, 520);
                break;
        }
        InkSurface.RefreshOverlay();
    }

    private void InitializeDefaultGraphState()
    {
        RefreshGraphListsUi();
    }

    private void RefreshGraphListsUi()
    {
        if (ListGraphFunctionsPanel != null)
        {
            GraphEditorHelper.PopulateFunctionList(
                ListGraphFunctionsPanel,
                _workingGraphFunctions,
                idx =>
                {
                    string expr = _workingGraphFunctions[idx].Expression;
                    string col = _workingGraphFunctions[idx].ColorHex;
                    if (GraphEditorHelper.PromptEditFunction(this, ref expr, ref col))
                    {
                        _workingGraphFunctions[idx] = new GraphFunctionSpec { Expression = expr, ColorHex = col };
                        RefreshGraphListsUi();
                        if (ActivePage.Elements.Any(el => _lastGraphElementIds.Contains(el.Id)))
                            BtnUpdateLastGraph_Click(this, new RoutedEventArgs());
                    }
                },
                idx =>
                {
                    _workingGraphFunctions.RemoveAt(idx);
                    RefreshGraphListsUi();
                    if (ActivePage.Elements.Any(el => _lastGraphElementIds.Contains(el.Id)))
                        BtnUpdateLastGraph_Click(this, new RoutedEventArgs());
                });
        }

        if (ListGraphPointsPanel != null)
        {
            GraphEditorHelper.PopulatePointList(
                ListGraphPointsPanel,
                _workingGraphPoints,
                idx =>
                {
                    if (GraphEditorHelper.PromptEditPoint(this, _workingGraphPoints[idx]))
                    {
                        RefreshGraphListsUi();
                        if (ActivePage.Elements.Any(el => _lastGraphElementIds.Contains(el.Id)))
                            BtnUpdateLastGraph_Click(this, new RoutedEventArgs());
                    }
                },
                idx =>
                {
                    _workingGraphPoints.RemoveAt(idx);
                    RefreshGraphListsUi();
                    if (ActivePage.Elements.Any(el => _lastGraphElementIds.Contains(el.Id)))
                        BtnUpdateLastGraph_Click(this, new RoutedEventArgs());
                },
                idx =>
                {
                    _workingGraphPoints[idx].IsVisible = !_workingGraphPoints[idx].IsVisible;
                    RefreshGraphListsUi();
                    if (ActivePage.Elements.Any(el => _lastGraphElementIds.Contains(el.Id)))
                        BtnUpdateLastGraph_Click(this, new RoutedEventArgs());
                });
        }
    }

    private string GetComboTagColor(ComboBox? cmb, string fallbackHex) =>
        (cmb?.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? fallbackHex;

    private void SldGraphThickness_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (TxtGraphThickVal == null) return;
        TxtGraphThickVal.Text = $"{e.NewValue:0.0}";
        if (!_isInitializing && ActivePage.Elements.Any(el => _lastGraphElementIds.Contains(el.Id)))
            BtnUpdateLastGraph_Click(sender, e);
    }

    private void PropGraphOption_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing || _canvasController == null) return;
        if (ActivePage.Elements.Any(el => _lastGraphElementIds.Contains(el.Id)))
            BtnUpdateLastGraph_Click(sender, e);
    }

    private void GraphPropBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        if (ActivePage.Elements.Any(el => _lastGraphElementIds.Contains(el.Id)))
            BtnUpdateLastGraph_Click(sender, e);
        else
            BtnPlotGraph_Click(sender, e);
    }

    private (double w, double h, double xMin, double xMax, double stepX, double yMin, double yMax, double stepY, double thick, bool isDashed, bool showGrid, bool showNumbers, bool showAxisNames, string connectMode) ReadGraphSettings()
    {
        double w = TryParseInvariant(TxtGraphW?.Text, out double pw) ? Math.Clamp(pw, 220, 1600) : 460;
        double h = TryParseInvariant(TxtGraphH?.Text, out double ph) ? Math.Clamp(ph, 180, 1400) : 380;
        double xMin = TryParseInvariant(TxtGraphXMin?.Text, out double mnX) ? mnX : -6.0;
        double xMax = TryParseInvariant(TxtGraphXMax?.Text, out double mxX) ? mxX : 6.0;
        if (xMin >= xMax) { xMin = -6; xMax = 6; }
        double stepX = TryParseInvariant(TxtGraphStepX?.Text, out double stX) && stX > 1e-6 ? stX : 1.0;

        double yMin = TryParseInvariant(TxtGraphYMin?.Text, out double mnY) ? mnY : -5.0;
        double yMax = TryParseInvariant(TxtGraphYMax?.Text, out double mxY) ? mxY : 5.0;
        if (yMin >= yMax) { yMin = -5; yMax = 5; }
        double stepY = TryParseInvariant(TxtGraphStepY?.Text, out double stY) && stY > 1e-6 ? stY : 1.0;

        double thick = Math.Round(SldGraphThickness?.Value ?? 2.5, 1);
        bool dashed = ChkGraphDashed?.IsChecked == true;
        bool grid = ChkGraphGridLines?.IsChecked != false;
        bool nums = ChkGraphAxisNumbers?.IsChecked != false;
        bool names = ChkGraphAxisNames?.IsChecked != false;
        string connectMode = (CmbGraphConnectMode?.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "None";
        return (w, h, xMin, xMax, stepX, yMin, yMax, stepY, thick, dashed, grid, nums, names, connectMode);
    }

    private List<(string Expression, string ColorHex)> ReadGraphFunctions()
    {
        if (_workingGraphFunctions.Count > 0)
            return _workingGraphFunctions
                .Where(f => !string.IsNullOrWhiteSpace(f.Expression))
                .Select(f => (f.Expression.Trim(), f.ColorHex))
                .ToList();

        var fallback = new List<(string Expression, string ColorHex)>();
        string expr1 = TxtGraphExpr.Text.Trim();
        if (!string.IsNullOrWhiteSpace(expr1))
            fallback.Add((expr1, GetComboTagColor(CmbGraphCol1, "#FF1D4ED8")));
        return fallback;
    }

    private List<BoardElement> BuildCurrentGraphItems(double axisX, double axisY)
    {
        var s = ReadGraphSettings();
        var functions = ReadGraphFunctions();
        if (functions.Count == 0 && _workingGraphPoints.Count == 0)
            return new List<BoardElement>();

        bool showOrigin = ChkGraphOriginO?.IsChecked != false;
        double xRange = Math.Max(Math.Abs(s.xMin), Math.Abs(s.xMax));
        return FunctionGraphBuilder.BuildMultiGraphElements(
            functions, axisX, axisY, s.w, s.h, xRange, s.thick,
            s.showNumbers, s.showGrid, s.showAxisNames, _lastGraphPxPerUnit, s.isDashed,
            s.xMin, s.xMax, "#FF1E293B", 2.2, 1.0, "Solid",
            s.yMin, s.yMax, s.stepX, s.stepY, _workingGraphPoints, s.connectMode, "#FF7C3AED", showOrigin);
    }

    private void BtnAddGraphFunction_Click(object sender, RoutedEventArgs e)
    {
        string expr = TxtGraphExpr.Text.Trim();
        if (string.IsNullOrWhiteSpace(expr)) return;
        _workingGraphFunctions.Add(new GraphFunctionSpec
        {
            Expression = expr,
            ColorHex = GetComboTagColor(CmbGraphCol1, "#FF1D4ED8")
        });
        RefreshGraphListsUi();
        if (ActivePage.Elements.Any(el => _lastGraphElementIds.Contains(el.Id)))
            BtnUpdateLastGraph_Click(sender, e);
        else
            BtnPlotGraph_Click(sender, e);
    }

    private void BtnAddGraphPoint_Click(object sender, RoutedEventArgs e)
    {
        if (!TryParseInvariant(TxtGraphPtX?.Text, out double px) || !TryParseInvariant(TxtGraphPtY?.Text, out double py))
        {
            TxtSaveStatus.Text = "⚠ Vui lòng nhập số hợp lệ cho tọa độ x₀, y₀.";
            return;
        }
        string lbl = string.IsNullOrWhiteSpace(TxtGraphPtLabel?.Text) ? AdvanceNextPointLabel() : TxtGraphPtLabel.Text.Trim();
        AddWorkingPointAndRefresh(lbl, px, py);
    }

    private string AdvanceNextPointLabel()
    {
        string res = _nextGraphPointLetter.ToString();
        _nextGraphPointLetter = _nextGraphPointLetter < 'Z' ? (char)(_nextGraphPointLetter + 1) : 'A';
        return res;
    }

    private void AddWorkingPointAndRefresh(string label, double mx, double my)
    {
        _workingGraphPoints.Add(new GraphPointSpec
        {
            Label = label,
            X = mx,
            Y = my,
            ColorHex = "#FF7C3AED",
            ShowProjections = true
        });
        if (TxtGraphPtLabel != null && label.Length == 1 && char.IsLetter(label[0]))
        {
            char next = label[0] < 'Z' ? (char)(label[0] + 1) : 'A';
            _nextGraphPointLetter = next;
            TxtGraphPtLabel.Text = next.ToString();
        }
        RefreshGraphListsUi();

        if (ActivePage.Elements.Any(el => _lastGraphElementIds.Contains(el.Id)))
            BtnUpdateLastGraph_Click(this, new RoutedEventArgs());
        else
            BtnPlotGraph_Click(this, new RoutedEventArgs());
    }

    private void BtnConnectGraphPoints_Click(object sender, RoutedEventArgs e)
    {
        if (_workingGraphPoints.Count < 2)
        {
            TxtSaveStatus.Text = "⚠ Cần ít nhất 2 điểm để nối thành đường.";
            return;
        }
        if ((CmbGraphConnectMode?.SelectedItem as ComboBoxItem)?.Tag?.ToString() == "None" && CmbGraphConnectMode != null)
            CmbGraphConnectMode.SelectedIndex = 1; // Default to Polyline when clicking Nối

        if (ActivePage.Elements.Any(el => _lastGraphElementIds.Contains(el.Id)))
            BtnUpdateLastGraph_Click(sender, e);
        else
            BtnPlotGraph_Click(sender, e);
    }

    private void BtnClearGraphPoints_Click(object sender, RoutedEventArgs e)
    {
        _workingGraphPoints.Clear();
        _nextGraphPointLetter = 'A';
        if (TxtGraphPtLabel != null) TxtGraphPtLabel.Text = "A";
        RefreshGraphListsUi();
        if (ActivePage.Elements.Any(el => _lastGraphElementIds.Contains(el.Id)))
            BtnUpdateLastGraph_Click(sender, e);
    }

    private void BtnPickPointOnGraph_Changed(object sender, RoutedEventArgs e)
    {
        bool active = BtnPickPointOnGraph?.IsChecked == true;
        TxtSaveStatus.Text = active
            ? "● Đang bật Chấm điểm: Bấm trực tiếp lên hệ trục tọa độ Oxy để thêm điểm"
            : "● Đã tắt chế độ chấm điểm trực tiếp";
    }

    private bool TryHandleGraphPointPickClick(Point worldPt)
    {
        if (BtnPickPointOnGraph?.IsChecked != true || PropGraph?.Visibility != Visibility.Visible)
            return false;

        var axis = FindTargetCoordinateAxis(worldPt);
        if (axis == null)
        {
            EnsureLastGraphAxis();
            var items = BuildCurrentGraphItems(_lastGraphAxisX, _lastGraphAxisY);
            if (items.Count == 0)
            {
                var s = ReadGraphSettings();
                items = FunctionGraphBuilder.BuildMultiGraphElements(
                    Array.Empty<(string, string)>(), _lastGraphAxisX, _lastGraphAxisY, s.w, s.h,
                    Math.Max(Math.Abs(s.xMin), Math.Abs(s.xMax)), s.thick, s.showNumbers, s.showGrid,
                    s.showAxisNames, _lastGraphPxPerUnit, s.isDashed, s.xMin, s.xMax,
                    "#FF1E293B", 2.2, 1.0, "Solid", s.yMin, s.yMax, s.stepX, s.stepY,
                    null, "None", "#FF7C3AED", ChkGraphOriginO?.IsChecked != false);
            }
            BoardElement.AssignGroup(items);
            var cmds = items.Select(el => new AddElementCommand(ActivePage, el, "Tạo hệ trục Oxy")).ToList();
            GetUndoManager(ActivePage).ExecuteCommand(new CompositeCommand("Tạo hệ trục Oxy", cmds));
            _lastGraphElementIds = items.Select(i => i.Id).ToList();
            axis = items.OfType<ShapeElement>().FirstOrDefault(s => s.ShapeKind == ShapeKind.CoordinateAxis);
        }

        if (axis == null) return false;
        var map = GraphAxisMapping.FromAxis(axis);
        if (!map.ContainsWorld(worldPt.X, worldPt.Y, 24.0)) return false;

        var (mx, my) = map.ToMath(worldPt.X, worldPt.Y);
        if (ChkSnapGraphPoint?.IsChecked == true)
        {
            double gx = Math.Max(0.25, map.TickStepX * 0.5);
            double gy = Math.Max(0.25, map.TickStepY * 0.5);
            mx = Math.Round(mx / gx) * gx;
            my = Math.Round(my / gy) * gy;
        }
        mx = Math.Round(mx, 2);
        my = Math.Round(my, 2);
        if (Math.Abs(mx) < 1e-6) mx = 0;
        if (Math.Abs(my) < 1e-6) my = 0;

        string nextLabel = AdvanceNextPointLabel();
        AddWorkingPointAndRefresh(nextLabel, mx, my);
        return true;
    }

    private ShapeElement? FindTargetCoordinateAxis(Point? hintPt = null)
    {
        if (hintPt.HasValue)
        {
            var hit = ActivePage.Elements
                .OfType<ShapeElement>()
                .LastOrDefault(s => s.ShapeKind == ShapeKind.CoordinateAxis && GraphAxisMapping.FromAxis(s).ContainsWorld(hintPt.Value.X, hintPt.Value.Y, 24.0));
            if (hit != null) return hit;
        }

        var lastAxis = ActivePage.Elements
            .OfType<ShapeElement>()
            .FirstOrDefault(s => s.ShapeKind == ShapeKind.CoordinateAxis && _lastGraphElementIds.Contains(s.Id));
        if (lastAxis != null) return lastAxis;

        return ActivePage.Elements.OfType<ShapeElement>().LastOrDefault(s => s.ShapeKind == ShapeKind.CoordinateAxis);
    }

    private GraphAxisMapping GetActiveGraphAxisMapping()
    {
        var axis = FindTargetCoordinateAxis();
        if (axis != null) return GraphAxisMapping.FromAxis(axis);
        EnsureLastGraphAxis();
        var s = ReadGraphSettings();
        return GraphAxisMapping.FromExplicit(_lastGraphAxisX, _lastGraphAxisY, s.w, s.h, s.xMin, s.xMax, s.yMin, s.yMax, s.stepX, s.stepY);
    }

    private void BtnPlotGraph_Click(object sender, RoutedEventArgs e)
    {
        if (_workingGraphFunctions.Count == 0 && !string.IsNullOrWhiteSpace(TxtGraphExpr.Text))
        {
            _workingGraphFunctions.Add(new GraphFunctionSpec
            {
                Expression = TxtGraphExpr.Text.Trim(),
                ColorHex = GetComboTagColor(CmbGraphCol1, "#FF1D4ED8")
            });
            RefreshGraphListsUi();
        }

        var s = ReadGraphSettings();
        var functions = ReadGraphFunctions();
        GetViewportCenterWorld(out double wx, out double wy);
        double axisX = wx - s.w / 2.0;
        double axisY = wy - s.h / 2.0;

        var items = BuildCurrentGraphItems(axisX, axisY);
        if (items.Count == 0)
        {
            items = FunctionGraphBuilder.BuildMultiGraphElements(
                Array.Empty<(string, string)>(), axisX, axisY, s.w, s.h,
                Math.Max(Math.Abs(s.xMin), Math.Abs(s.xMax)), s.thick,
                s.showNumbers, s.showGrid, s.showAxisNames, _lastGraphPxPerUnit, s.isDashed,
                s.xMin, s.xMax, "#FF1E293B", 2.2, 1.0, "Solid", s.yMin, s.yMax, s.stepX, s.stepY,
                null, "None", "#FF7C3AED", ChkGraphOriginO?.IsChecked != false);
        }
        BoardElement.AssignGroup(items);

        string title = functions.Count > 0 ? functions[0].Expression : "Hệ trục Oxy";
        var cmds = items.Select(el => new AddElementCommand(ActivePage, el, $"Vẽ đồ thị {title}")).ToList();
        if (cmds.Count > 0)
        {
            _lastGraphAxisX = axisX;
            _lastGraphAxisY = axisY;
            _lastGraphAxisW = s.w;
            _lastGraphAxisH = s.h;
            _hasLastGraphAxis = true;
            _lastGraphElementIds = items.Select(i => i.Id).ToList();

            GetUndoManager(ActivePage).ExecuteCommand(new CompositeCommand($"Vẽ đồ thị {title}", cmds));
            _canvasController.Selection.Clear();
            InkSurface.RefreshElements();
            InkSurface.RefreshOverlay();
            MarkDirty();
            TxtSaveStatus.Text = $"● Đã vẽ đồ thị ({functions.Count} hàm, {_workingGraphPoints.Count} điểm, bước Ox={s.stepX}, Oy={s.stepY})";
        }
    }

    private void BtnUpdateLastGraph_Click(object sender, RoutedEventArgs e)
    {
        EnsureLastGraphAxis();
        var s = ReadGraphSettings();

        var oldItems = ActivePage.Elements.Where(el => _lastGraphElementIds.Contains(el.Id)).ToList();
        double anchorX = _lastGraphAxisX;
        double anchorY = _lastGraphAxisY;
        if (oldItems.FirstOrDefault(el => el is ShapeElement sh && sh.ShapeKind == ShapeKind.CoordinateAxis) is ShapeElement oldAxis)
        {
            anchorX = oldAxis.X;
            anchorY = oldAxis.Y;
        }

        var newItems = BuildCurrentGraphItems(anchorX, anchorY);
        if (newItems.Count == 0)
        {
            newItems = FunctionGraphBuilder.BuildMultiGraphElements(
                Array.Empty<(string, string)>(), anchorX, anchorY, s.w, s.h,
                Math.Max(Math.Abs(s.xMin), Math.Abs(s.xMax)), s.thick,
                s.showNumbers, s.showGrid, s.showAxisNames, _lastGraphPxPerUnit, s.isDashed,
                s.xMin, s.xMax, "#FF1E293B", 2.2, 1.0, "Solid", s.yMin, s.yMax, s.stepX, s.stepY,
                null, "None", "#FF7C3AED", ChkGraphOriginO?.IsChecked != false);
        }
        BoardElement.AssignGroup(newItems);

        var cmds = new List<IUndoableCommand>();
        if (oldItems.Count > 0)
            cmds.Add(new RemoveElementsCommand(ActivePage, oldItems));
        foreach (var ne in newItems)
            cmds.Add(new AddElementCommand(ActivePage, ne, "Cập nhật đồ thị"));

        _lastGraphAxisX = anchorX;
        _lastGraphAxisY = anchorY;
        _lastGraphAxisW = s.w;
        _lastGraphAxisH = s.h;
        _lastGraphElementIds = newItems.Select(i => i.Id).ToList();

        GetUndoManager(ActivePage).ExecuteCommand(new CompositeCommand("Cập nhật đồ thị", cmds));
        _canvasController.Selection.Clear();
        InkSurface.RefreshElements();
        InkSurface.RefreshOverlay();
        MarkDirty();
        TxtSaveStatus.Text = $"● Đã cập nhật đồ thị (Ox:[{s.xMin};{s.xMax}] Δ={s.stepX}, Oy:[{s.yMin};{s.yMax}] Δ={s.stepY})";
    }

    private void BtnGraphZoomIn_Click(object sender, RoutedEventArgs e)
    {
        ScalePropGraphBounds(0.8);
    }

    private void BtnGraphZoomOut_Click(object sender, RoutedEventArgs e)
    {
        ScalePropGraphBounds(1.25);
    }

    private void ScalePropGraphBounds(double factor)
    {
        var s = ReadGraphSettings();
        double cx = 0.5 * (s.xMin + s.xMax), hx = Math.Max(0.5, 0.5 * (s.xMax - s.xMin) * factor);
        double cy = 0.5 * (s.yMin + s.yMax), hy = Math.Max(0.5, 0.5 * (s.yMax - s.yMin) * factor);
        if (TxtGraphXMin != null) TxtGraphXMin.Text = (cx - hx).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        if (TxtGraphXMax != null) TxtGraphXMax.Text = (cx + hx).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        if (TxtGraphYMin != null) TxtGraphYMin.Text = (cy - hy).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        if (TxtGraphYMax != null) TxtGraphYMax.Text = (cy + hy).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        if (ActivePage.Elements.Any(el => _lastGraphElementIds.Contains(el.Id)))
            BtnUpdateLastGraph_Click(this, new RoutedEventArgs());
    }

    private void BtnGraphExpandFrame_Click(object sender, RoutedEventArgs e)
    {
        double w = TryParseInvariant(TxtGraphW.Text, out double pw) ? pw : 460;
        double h = TryParseInvariant(TxtGraphH.Text, out double ph) ? ph : 380;
        TxtGraphW.Text = Math.Clamp(w + 60, 220, 1400).ToString("0", System.Globalization.CultureInfo.InvariantCulture);
        TxtGraphH.Text = Math.Clamp(h + 50, 180, 1200).ToString("0", System.Globalization.CultureInfo.InvariantCulture);
        if (_lastGraphElementIds.Count > 0) BtnUpdateLastGraph_Click(sender, e);
    }

    private void EnsureLastGraphAxis()
    {
        if (_hasLastGraphAxis) return;
        GetViewportCenterWorld(out double wx, out double wy);
        _lastGraphAxisX = wx - _lastGraphAxisW / 2.0;
        _lastGraphAxisY = wy - _lastGraphAxisH / 2.0;
        _hasLastGraphAxis = true;
    }

    private void CommitGroupedGraphAddon(List<BoardElement> items, string actionName, string statusMsg)
    {
        if (items.Count == 0)
        {
            TxtSaveStatus.Text = $"⚠ Không có kết quả cho thao tác: {actionName}";
            return;
        }
        BoardElement.AssignGroup(items);
        var cmds = items.Select(el => new AddElementCommand(ActivePage, el, actionName)).ToList();
        GetUndoManager(ActivePage).ExecuteCommand(new CompositeCommand(actionName, cmds));
        InkSurface.RefreshElements();
        MarkDirty();
        TxtSaveStatus.Text = statusMsg;
    }

    private void BtnInsertBlankGrid_Click(object sender, RoutedEventArgs e)
    {
        var s = ReadGraphSettings();
        GetViewportCenterWorld(out double wx, out double wy);
        _lastGraphAxisX = wx - s.w / 2.0;
        _lastGraphAxisY = wy - s.h / 2.0;
        _lastGraphAxisW = s.w;
        _lastGraphAxisH = s.h;
        _hasLastGraphAxis = true;

        var items = FunctionGraphBuilder.BuildMultiGraphElements(
            Array.Empty<(string, string)>(), _lastGraphAxisX, _lastGraphAxisY, s.w, s.h,
            Math.Max(Math.Abs(s.xMin), Math.Abs(s.xMax)), s.thick, s.showNumbers, s.showGrid,
            s.showAxisNames, _lastGraphPxPerUnit, s.isDashed, s.xMin, s.xMax,
            "#FF1E293B", 2.2, 1.0, "Solid", s.yMin, s.yMax, s.stepX, s.stepY,
            null, "None", "#FF7C3AED", ChkGraphOriginO?.IsChecked != false);
        _lastGraphElementIds = items.Select(i => i.Id).ToList();
        CommitGroupedGraphAddon(items, "Chèn lưới tọa độ Oxy", "● Đã chèn lưới tọa độ Oxy với bước chia tùy chỉnh");
    }

    private void BtnPlotGraphPoint_Click(object sender, RoutedEventArgs e)
    {
        var map = GetActiveGraphAxisMapping();
        double mx = TryParseInvariant(TxtGraphPtX.Text, out double px) ? px : 0;
        double my = TryParseInvariant(TxtGraphPtY.Text, out double py) ? py : 0;
        string lbl = string.IsNullOrWhiteSpace(TxtGraphPtLabel.Text) ? "M" : TxtGraphPtLabel.Text.Trim();
        var items = FunctionGraphBuilder.BuildPointMarker(map, mx, my, lbl, "#FF7C3AED");
        CommitGroupedGraphAddon(items, $"Đánh dấu điểm {lbl}", $"● Đã đánh dấu điểm {lbl}({mx}; {my})");
    }

    private void BtnPlotCurvePoint_Click(object sender, RoutedEventArgs e)
    {
        var funcs = ReadGraphFunctions();
        string expr = funcs.Count > 0 ? funcs[0].Expression : TxtGraphExpr.Text.Trim();
        if (string.IsNullOrWhiteSpace(expr)) return;
        var map = GetActiveGraphAxisMapping();
        double mx = TryParseInvariant(TxtGraphPtX.Text, out double px) ? px : 1.0;
        string lbl = string.IsNullOrWhiteSpace(TxtGraphPtLabel.Text) ? "M" : TxtGraphPtLabel.Text.Trim();
        var items = FunctionGraphBuilder.BuildCurvePointMarker(expr, mx, map.AxisX, map.AxisY, map.AxisW, map.AxisH, lbl, "#FF7C3AED", _lastGraphPxPerUnit, map);
        CommitGroupedGraphAddon(items, $"Điểm trên đồ thị {lbl}", $"● Đã đánh dấu {lbl} tại x₀ = {mx} trên đồ thị {expr}");
    }

    private void BtnInsertGraphTable_Click(object sender, RoutedEventArgs e)
    {
        var funcs = ReadGraphFunctions();
        string expr = funcs.Count > 0 ? funcs[0].Expression : TxtGraphExpr.Text.Trim();
        if (string.IsNullOrWhiteSpace(expr)) return;
        double a = TryParseInvariant(TxtGraphParamA?.Text, out double pa) ? pa : -2;
        double step = TryParseInvariant(TxtGraphTableStep?.Text, out double ps) && ps > 0 ? ps : 1;
        GetViewportCenterWorld(out double wx, out double wy);
        var items = FunctionGraphBuilder.BuildValueTableElements(expr, a, step, 5, wx + 60, wy - 40, GetComboTagColor(CmbGraphCol1, "#FF1E40AF"));
        CommitGroupedGraphAddon(items, $"Bảng giá trị {expr}", $"● Đã chèn bảng giá trị cho {expr} (từ x={a}, bước {step})");
    }

    private void BtnPlotTangent_Click(object sender, RoutedEventArgs e)
    {
        var funcs = ReadGraphFunctions();
        string expr = funcs.Count > 0 ? funcs[0].Expression : TxtGraphExpr.Text.Trim();
        if (string.IsNullOrWhiteSpace(expr)) return;
        var map = GetActiveGraphAxisMapping();
        double x0 = TryParseInvariant(TxtGraphPtX.Text, out double px) ? px : 1.0;
        var items = FunctionGraphBuilder.BuildTangentLineElements(expr, x0, map.AxisX, map.AxisY, map.AxisW, map.AxisH, Math.Max(Math.Abs(map.XMin), Math.Abs(map.XMax)), "#FF059669", _lastGraphPxPerUnit, map);
        CommitGroupedGraphAddon(items, $"Tiếp tuyến tại x={x0}", $"● Đã vẽ tiếp tuyến của {expr} tại x₀ = {x0}");
    }

    private void BtnPlotAsymptoteV_Click(object sender, RoutedEventArgs e)
    {
        var map = GetActiveGraphAxisMapping();
        double x0 = TryParseInvariant(TxtGraphPtX.Text, out double px) ? px : 1.0;
        var items = FunctionGraphBuilder.BuildAsymptoteElements(true, x0, map.AxisX, map.AxisY, map.AxisW, map.AxisH, "#FFEA580C", _lastGraphPxPerUnit, map);
        CommitGroupedGraphAddon(items, $"Tiệm cận đứng x={x0}", $"● Đã vẽ tiệm cận đứng x = {x0}");
    }

    private void BtnPlotAsymptoteH_Click(object sender, RoutedEventArgs e)
    {
        var map = GetActiveGraphAxisMapping();
        double y0 = TryParseInvariant(TxtGraphPtY.Text, out double py) ? py : 1.0;
        var items = FunctionGraphBuilder.BuildAsymptoteElements(false, y0, map.AxisX, map.AxisY, map.AxisW, map.AxisH, "#FFEA580C", _lastGraphPxPerUnit, map);
        CommitGroupedGraphAddon(items, $"Tiệm cận ngang y={y0}", $"● Đã vẽ tiệm cận ngang y = {y0}");
    }

    private void BtnPlotRoots_Click(object sender, RoutedEventArgs e)
    {
        var funcs = ReadGraphFunctions();
        string expr1 = funcs.Count > 0 ? funcs[0].Expression : TxtGraphExpr.Text.Trim();
        if (string.IsNullOrWhiteSpace(expr1)) return;
        var map = GetActiveGraphAxisMapping();
        var items = FunctionGraphBuilder.BuildRootsElements(expr1, map.AxisX, map.AxisY, map.AxisW, map.AxisH, Math.Max(Math.Abs(map.XMin), Math.Abs(map.XMax)), "#FF0891B2", _lastGraphPxPerUnit, map);
        CommitGroupedGraphAddon(items, "Giao điểm Ox", $"● Đã đánh dấu nghiệm f(x)=0 của {expr1}");
    }

    private void BtnPlotYIntercept_Click(object sender, RoutedEventArgs e)
    {
        var funcs = ReadGraphFunctions();
        string expr1 = funcs.Count > 0 ? funcs[0].Expression : TxtGraphExpr.Text.Trim();
        if (string.IsNullOrWhiteSpace(expr1)) return;
        var map = GetActiveGraphAxisMapping();
        var items = FunctionGraphBuilder.BuildYInterceptElements(expr1, map.AxisX, map.AxisY, map.AxisW, map.AxisH, "#FF0891B2", _lastGraphPxPerUnit, map);
        CommitGroupedGraphAddon(items, "Giao điểm Oy", $"● Đã đánh dấu giao điểm trục tung Oy của {expr1}");
    }

    private void BtnPlotIntersections_Click(object sender, RoutedEventArgs e)
    {
        var funcs = ReadGraphFunctions();
        if (funcs.Count < 2)
        {
            TxtSaveStatus.Text = "⚠ Vui lòng thêm ít nhất 2 hàm vào danh sách để tìm giao điểm.";
            return;
        }
        var map = GetActiveGraphAxisMapping();
        var items = FunctionGraphBuilder.BuildIntersectionPointsElements(funcs[0].Expression, funcs[1].Expression, map.AxisX, map.AxisY, map.AxisW, map.AxisH, Math.Max(Math.Abs(map.XMin), Math.Abs(map.XMax)), "#FF7C3AED", _lastGraphPxPerUnit, "I", map);
        CommitGroupedGraphAddon(items, "Giao điểm đồ thị", $"● Đã đánh dấu giao điểm giữa {funcs[0].Expression} và {funcs[1].Expression}");
    }

    private void BtnPlotExtrema_Click(object sender, RoutedEventArgs e)
    {
        var funcs = ReadGraphFunctions();
        string expr1 = funcs.Count > 0 ? funcs[0].Expression : TxtGraphExpr.Text.Trim();
        if (string.IsNullOrWhiteSpace(expr1)) return;
        var map = GetActiveGraphAxisMapping();
        var items = FunctionGraphBuilder.BuildExtremaPointsElements(expr1, map.AxisX, map.AxisY, map.AxisW, map.AxisH, Math.Max(Math.Abs(map.XMin), Math.Abs(map.XMax)), "#FFDC2626", _lastGraphPxPerUnit, map);
        CommitGroupedGraphAddon(items, "Cực trị đồ thị", $"● Đã tìm và đánh dấu cực trị của {expr1}");
    }

    private void BtnPlotShadedArea_Click(object sender, RoutedEventArgs e)
    {
        var funcs = ReadGraphFunctions();
        string expr1 = funcs.Count > 0 ? funcs[0].Expression : TxtGraphExpr.Text.Trim();
        if (string.IsNullOrWhiteSpace(expr1)) return;
        var map = GetActiveGraphAxisMapping();
        double a = TryParseInvariant(TxtGraphParamA?.Text, out double pa) ? pa : 0;
        double b = TryParseInvariant(TxtGraphParamB?.Text, out double pb) ? pb : 2;
        var items = FunctionGraphBuilder.BuildShadedAreaElements(expr1, a, b, map.AxisX, map.AxisY, map.AxisW, map.AxisH, "#553B82F6", _lastGraphPxPerUnit, map);
        CommitGroupedGraphAddon(items, $"Tô tích phân [{a}; {b}]", $"● Đã tô miền diện tích của {expr1} trên [{a}; {b}]");
    }

    private void BtnPlotGraphSegment_Click(object sender, RoutedEventArgs e)
    {
        var map = GetActiveGraphAxisMapping();
        double x1 = TryParseInvariant(TxtGraphPtX.Text, out double px) ? px : 0;
        double y1 = TryParseInvariant(TxtGraphPtY.Text, out double py) ? py : 0;
        double x2 = TryParseInvariant(TxtGraphParamA?.Text, out double pa) ? pa : 2;
        double y2 = TryParseInvariant(TxtGraphParamB?.Text, out double pb) ? pb : 2;
        var items = FunctionGraphBuilder.BuildSegmentBetweenPointsElements(
            x1, y1, x2, y2, map.AxisX, map.AxisY, map.AxisW, map.AxisH,
            GetComboTagColor(CmbGraphCol1, "#FF1E40AF"), ChkGraphDashed?.IsChecked == true, _lastGraphPxPerUnit, map);
        CommitGroupedGraphAddon(items, "Đoạn nối trên Oxy", $"● Đã vẽ đoạn thẳng nối ({x1}; {y1}) và ({x2}; {y2})");
    }

    private void PhysicsDiagramPreset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b || !Enum.TryParse<DiagramKind>(b.Tag?.ToString(), out var kind))
            return;

        GetViewportCenterWorld(out double wx, out double wy);
        double scale = SldPhysicsScale?.Value ?? 1.0;
        var items = GeometryAndPhysicsDiagramBuilder.Build(kind, wx, wy, scale, InkSurface.CurrentColorHex);
        BoardElement.AssignGroup(items);
        var cmds = items.Select(el => new AddElementCommand(ActivePage, el, $"Chèn sơ đồ {kind}")).ToList();
        if (cmds.Count > 0)
        {
            GetUndoManager(ActivePage).ExecuteCommand(new CompositeCommand($"Chèn sơ đồ Vật lý {kind}", cmds));
            _canvasController.Selection.Clear();
            InkSurface.RefreshElements();
            MarkDirty();
            TxtSaveStatus.Text = $"● Đã chèn mẫu sơ đồ Vật lý ({kind})";
        }
    }

    private void SldPhysicsScale_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (TxtPhysicsScale == null) return;
        TxtPhysicsScale.Text = $"{e.NewValue:0.0}x";
    }

    private void PhysicsSymbol_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b || !Enum.TryParse<PhysicsSymbolKind>(b.Tag?.ToString(), out var kind))
            return;

        GetViewportCenterWorld(out double wx, out double wy);
        double scale = SldPhysicsScale?.Value ?? 1.0;
        var items = PhysicsDiagramBuilder.BuildPhysicsSymbol(kind, wx, wy, scale, InkSurface.CurrentColorHex, Math.Max(2.2, InkSurface.CurrentThickness));
        BoardElement.AssignGroup(items);
        var cmds = items.Select(el => new AddElementCommand(ActivePage, el, $"Chèn hình Vật lý ({kind})")).ToList();
        if (cmds.Count > 0)
        {
            GetUndoManager(ActivePage).ExecuteCommand(new CompositeCommand($"Chèn hình Vật lý {kind}", cmds));
            InkSurface.RefreshElements();
            MarkDirty();
            TxtSaveStatus.Text = $"● Đã chèn sơ đồ Vật lý ({kind})";
        }
    }

    private void BtnAddCustomColor_Click(object sender, RoutedEventArgs e)
    {
        var hex = Microsoft.VisualBasic.Interaction.InputBox(
            "Nhập mã màu Hex (ví dụ #FF0EA5E9 hoặc #FFE11D48):",
            "Thêm màu tùy chỉnh",
            InkSurface.CurrentColorHex);
        if (string.IsNullOrWhiteSpace(hex)) return;
        if (!hex.StartsWith('#')) hex = "#" + hex;
        if (hex.Length == 7) hex = "#FF" + hex.Substring(1);
        _settingsService.Current.CustomColorPalette.Add(hex.ToUpperInvariant());
        _settingsService.Save();
        BuildColorSwatches();
        InkSurface.CurrentColorHex = hex;
    }

    private void SldThickness_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_isInitializing || TxtThickness == null) return;
        InkSurface.CurrentThickness = Math.Round(e.NewValue, 1);
        TxtThickness.Text = $"{InkSurface.CurrentThickness:0.0} px";
    }

    private void SldOpacity_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_isInitializing || TxtOpacity == null) return;
        InkSurface.CurrentOpacity = e.NewValue / 100.0;
        TxtOpacity.Text = $"{Math.Round(e.NewValue)}%";
    }

    private void SldEraserSize_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_isInitializing) return;
        InkSurface.EraserRadius = e.NewValue;
        _settingsService.Current.EraserRadius = e.NewValue;
    }

    private void InkOption_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        InkSurface.UsePressure = ChkPressure.IsChecked == true;
        InkSurface.UseTilt = ChkTilt.IsChecked == true;
        InkSurface.PalmRejectionEnabled = ChkPalmRejection.IsChecked == true;
        _settingsService.Current.PalmRejectionEnabled = InkSurface.PalmRejectionEnabled;
        _settingsService.Save();
    }

    private void BtnSavePenPreset_Click(object sender, RoutedEventArgs e)
    {
        var preset = new PenPreset
        {
            Name = $"Bút {InkSurface.CurrentPenType} ({InkSurface.CurrentThickness:0}px)",
            PenType = InkSurface.CurrentPenType,
            ColorHex = InkSurface.CurrentColorHex,
            Thickness = InkSurface.CurrentThickness,
            Opacity = InkSurface.CurrentOpacity,
            UsePressure = InkSurface.UsePressure,
            UseTilt = InkSurface.UseTilt
        };
        _settingsService.Current.FavoritePens.Add(preset);
        _settingsService.Save();
        BuildPenPresets();
    }

    private void BtnUndo_Click(object sender, RoutedEventArgs e)
    {
        if (GetUndoManager(ActivePage).Undo())
        {
            InkSurface.RedrawAll();
            UpdateUndoRedoButtons();
            UpdateSelectionSizeReadout();
        }
    }

    private void BtnRedo_Click(object sender, RoutedEventArgs e)
    {
        if (GetUndoManager(ActivePage).Redo())
        {
            InkSurface.RedrawAll();
            UpdateUndoRedoButtons();
            UpdateSelectionSizeReadout();
        }
    }

    private void CmbBackground_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;
        if (CmbBackground.SelectedItem is ComboBoxItem item &&
            Enum.TryParse<BoardBackgroundStyle>(item.Tag?.ToString(), out var style))
        {
            if (style == BoardBackgroundStyle.Custom)
            {
                var choice = MessageBox.Show(
                    "Chọn YES để chọn ảnh nền từ máy tính.\nChọn NO để nhập mã màu nền Hex tùy chỉnh.",
                    "Nền bảng tùy chỉnh", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
                if (choice == MessageBoxResult.Cancel) return;
                if (choice == MessageBoxResult.Yes)
                {
                    var dlg = new OpenFileDialog { Filter = "Ảnh nền (*.png;*.jpg;*.bmp)|*.png;*.jpg;*.bmp" };
                    if (dlg.ShowDialog() == true)
                    {
                        ActivePage.CustomBackgroundImagePath = dlg.FileName;
                    }
                    else return;
                }
                else
                {
                    var hex = Microsoft.VisualBasic.Interaction.InputBox("Nhập mã màu Hex cho nền bảng:", "Màu nền tùy chỉnh", "#FFF0FDF4");
                    if (string.IsNullOrWhiteSpace(hex)) return;
                    ActivePage.CustomBackgroundImagePath = null;
                    ActivePage.CustomBackgroundColorHex = hex.StartsWith('#') ? hex : "#" + hex;
                }
            }
            ActivePage.BackgroundStyle = style;
            InkSurface.RedrawAll();
            MarkDirty();
        }
    }

    private void CmbTheme_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;
        if (CmbTheme.SelectedItem is ComboBoxItem item &&
            Enum.TryParse<AppTheme>(item.Tag?.ToString(), out var theme))
        {
            ThemeManager.ApplyTheme(theme);
            _settingsService.Current.Theme = theme;
            _settingsService.Save();
        }
    }

    private void BtnTogglePanels_Click(object sender, RoutedEventArgs e)
    {
        CloseAllPopups();
        bool show = TopFloatingChrome.Visibility != Visibility.Visible;
        TopFloatingChrome.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        BottomStatusBar.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        BtnRestoreChrome.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
    }

    private void BtnFullscreen_Click(object sender, RoutedEventArgs e) => ToggleFullscreen();

    private void ToggleFullscreen()
    {
        if (!_isFullscreen)
        {
            _prevWindowState = WindowState;
            _prevWindowStyle = WindowStyle;
            WindowStyle = WindowStyle.None;
            WindowState = WindowState.Maximized;
            _isFullscreen = true;
        }
        else
        {
            WindowStyle = _prevWindowStyle;
            WindowState = _prevWindowState;
            _isFullscreen = false;
        }
    }

    private void BtnNewDoc_Click(object sender, RoutedEventArgs e)
    {
        _openBoards.Add(new BoardDocument { Title = $"Bảng mới {_openBoards.Count + 1}" });
        _activeBoardIndex = _openBoards.Count - 1;
        RebuildBoardTabs();
        BindCurrentPageToSurface();
    }

    private void BtnNewBoardTab_Click(object sender, RoutedEventArgs e) => BtnNewDoc_Click(sender, e);

    private void BtnOpenDoc_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Filter = "Dự án BHT Whiteboard (*.bhtwb)|*.bhtwb|Tất cả tệp (*.*)|*.*",
            Title = "Mở dự án bảng viết BHT"
        };
        if (dlg.ShowDialog() != true) return;
        OpenProjectFile(dlg.FileName);
    }

    public void OpenProjectFile(string filePath)
    {
        try
        {
            var doc = ProjectSerializer.Load(filePath);
            doc.Title = Path.GetFileNameWithoutExtension(filePath);
            _openBoards.Add(doc);
            _boardFilePaths[doc.Id] = filePath;
            _activeBoardIndex = _openBoards.Count - 1;
            _settingsService.AddRecentFile(filePath);
            RebuildBoardTabs();
            BindCurrentPageToSurface();
            TxtSaveStatus.Text = $"● Đã mở: {Path.GetFileName(filePath)}";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Không thể mở dự án: {ex.Message}", "Lỗi mở tệp", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void BtnSaveDoc_Click(object sender, RoutedEventArgs e)
    {
        if (_boardFilePaths.TryGetValue(ActiveBoard.Id, out var path) && !string.IsNullOrEmpty(path))
        {
            SaveProjectTo(path);
        }
        else
        {
            BtnSaveAsDoc_Click(sender, e);
        }
    }

    private void BtnSaveAsDoc_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            Filter = "Dự án BHT Whiteboard (*.bhtwb)|*.bhtwb",
            FileName = $"{ActiveBoard.Title}.bhtwb",
            Title = "Lưu dự án bảng viết BHT"
        };
        if (dlg.ShowDialog() == true)
        {
            SaveProjectTo(dlg.FileName);
        }
    }

    private void SaveProjectTo(string path)
    {
        try
        {
            ActiveBoard.Title = Path.GetFileNameWithoutExtension(path);
            ProjectSerializer.Save(ActiveBoard, path);
            _boardFilePaths[ActiveBoard.Id] = path;
            _hasUnsavedChanges = false;
            _autoSaveService.ClearRecoveryFiles();
            _settingsService.AddRecentFile(path);
            RebuildBoardTabs();
            TxtSaveStatus.Text = $"● Đã lưu lúc {DateTime.Now:HH:mm:ss}";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Lỗi khi lưu dự án: {ex.Message}", "Lỗi lưu tệp", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void CmbPages_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing || CmbPages.SelectedIndex < 0) return;
        ActiveBoard.ActivePageIndex = CmbPages.SelectedIndex;
        BindCurrentPageToSurface();
    }

    private void BtnAddPage_Click(object sender, RoutedEventArgs e)
    {
        PageManager.AddPage(ActiveBoard);
        BindCurrentPageToSurface();
        MarkDirty();
    }

    private void BtnDuplicatePage_Click(object sender, RoutedEventArgs e)
    {
        PageManager.DuplicateActivePage(ActiveBoard);
        BindCurrentPageToSurface();
        MarkDirty();
    }

    private void BtnMovePageLeft_Click(object sender, RoutedEventArgs e)
    {
        if (PageManager.MovePage(ActiveBoard, ActiveBoard.ActivePageIndex, ActiveBoard.ActivePageIndex - 1))
        {
            BindCurrentPageToSurface();
            MarkDirty();
        }
    }

    private void BtnMovePageRight_Click(object sender, RoutedEventArgs e)
    {
        if (PageManager.MovePage(ActiveBoard, ActiveBoard.ActivePageIndex, ActiveBoard.ActivePageIndex + 1))
        {
            BindCurrentPageToSurface();
            MarkDirty();
        }
    }

    private void BtnDeletePage_Click(object sender, RoutedEventArgs e)
    {
        if (PageManager.DeletePage(ActiveBoard, ActiveBoard.ActivePageIndex))
        {
            BindCurrentPageToSurface();
            MarkDirty();
        }
    }

    private void BtnPrevPage_Click(object sender, RoutedEventArgs e)
    {
        if (ActiveBoard.ActivePageIndex > 0)
        {
            ActiveBoard.ActivePageIndex--;
            BindCurrentPageToSurface();
        }
    }

    private void BtnNextPage_Click(object sender, RoutedEventArgs e)
    {
        if (ActiveBoard.ActivePageIndex < ActiveBoard.Pages.Count - 1)
        {
            ActiveBoard.ActivePageIndex++;
            BindCurrentPageToSurface();
        }
    }

    private void BtnZoomIn_Click(object sender, RoutedEventArgs e) => InkSurface.ZoomBy(1.15);
    private void BtnZoomOut_Click(object sender, RoutedEventArgs e) => InkSurface.ZoomBy(1.0 / 1.15);
    private void BtnZoomReset_Click(object sender, RoutedEventArgs e) => InkSurface.ResetView();
    private void BtnFitContent_Click(object sender, RoutedEventArgs e) => InkSurface.FitContentToView();

    #endregion

    #region Phase 3: Insert Media, PDF, Word, Math, Drag-Drop & Export

    private void GetViewportCenterWorld(out double wx, out double wy)
    {
        InkSurface.Transform.ScreenToWorld(
            Math.Max(120, InkSurface.ActualWidth * 0.25),
            Math.Max(100, InkSurface.ActualHeight * 0.2),
            out wx, out wy);
    }

    private void BtnInsertImage_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Filter = "Hình ảnh (*.png;*.jpg;*.jpeg;*.svg;*.bmp)|*.png;*.jpg;*.jpeg;*.svg;*.bmp",
            Title = "Chèn hình ảnh lên bảng"
        };
        if (dlg.ShowDialog() != true) return;
        GetViewportCenterWorld(out double wx, out double wy);
        ImportFileAtWorldPoint(dlg.FileName, wx, wy);
    }

    private void BtnInsertPdf_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Filter = "Tài liệu PDF (*.pdf)|*.pdf",
            Title = "Nhập file PDF nhiều trang để viết bài tập trực tiếp"
        };
        if (dlg.ShowDialog() != true) return;
        GetViewportCenterWorld(out double wx, out double wy);
        ImportFileAtWorldPoint(dlg.FileName, wx, wy);
    }

    private void BtnInsertWord_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Filter = "Tài liệu Word (*.docx)|*.docx",
            Title = "Nhập tài liệu Word (.docx)"
        };
        if (dlg.ShowDialog() != true) return;
        GetViewportCenterWorld(out double wx, out double wy);
        ImportFileAtWorldPoint(dlg.FileName, wx, wy);
    }

    private void BtnInsertVideo_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Filter = "Video (*.mp4;*.wmv;*.avi;*.mov)|*.mp4;*.wmv;*.avi;*.mov",
            Title = "Chèn Video bài giảng"
        };
        if (dlg.ShowDialog() != true) return;
        GetViewportCenterWorld(out double wx, out double wy);
        ImportFileAtWorldPoint(dlg.FileName, wx, wy);
    }

    private void BtnInsertTextMath_Click(object sender, RoutedEventArgs e)
    {
        GetViewportCenterWorld(out double wx, out double wy);
        OpenTextOrMathDialog(false, wx, wy);
    }

    private void OpenTextOrMathDialog(bool startWithMath, double wx, double wy)
    {
        var dlg = new TextAndMathDialog(startWithMath) { Owner = this };
        if (dlg.ShowDialog() != true) return;

        BoardElement element = dlg.IsMathMode
            ? MediaImportService.CreateMathElement(dlg.ResultLatex, wx, wy, InkSurface.CurrentColorHex, 32)
            : MediaImportService.CreateTextElement(
                dlg.ResultText, wx, wy, InkSurface.CurrentColorHex,
                dlg.SelectedFontSize, dlg.SelectedFontFamily,
                dlg.IsBoldSelected, dlg.IsItalicSelected, dlg.IsUnderlineSelected,
                dlg.SelectedAlignment);

        GetUndoManager(ActivePage).ExecuteCommand(new AddElementCommand(ActivePage, element, "Chèn văn bản/công thức"));
        InkSurface.RefreshElements();
        MarkDirty();
    }

    private void PresetBtn_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        _presetDragStart = e.GetPosition(this);
    }

    private void PresetBtn_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed) return;
        if (sender is not Button btn || btn.Tag is not string payload || string.IsNullOrWhiteSpace(payload)) return;

        var pos = e.GetPosition(this);
        if (Math.Abs(pos.X - _presetDragStart.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(pos.Y - _presetDragStart.Y) < SystemParameters.MinimumVerticalDragDistance)
            return;

        var data = new DataObject("BHT_PRESET", payload);
        DragDrop.DoDragDrop(btn, data, DragDropEffects.Copy);
    }

    private void PresetDragHint_Click(object sender, RoutedEventArgs e)
    {
        TxtSaveStatus.Text = "✋ Hãy giữ chuột trái và KÉO THẢ hình mẫu này vào đúng vị trí trên bảng viết.";
    }

    private void DropPresetAtWorldPoint(string payload, double wx, double wy)
    {
        int sep = payload.IndexOf(':');
        if (sep <= 0 || sep >= payload.Length - 1) return;
        string category = payload[..sep];
        string name = payload[(sep + 1)..];
        double scale = SldPhysicsScale?.Value ?? 1.0;

        var items = new List<BoardElement>();
        if (category == "Solid3D" && Enum.TryParse<Solid3DKind>(name, out var sKind))
        {
            items.Add(GeometryAndPhysicsDiagramBuilder.CreateSolid3D(sKind, wx - 110, wy - 110, 1.0, InkSurface.CurrentColorHex, Math.Max(2.2, InkSurface.CurrentThickness)));
        }
        else if (category == "Diagram" && Enum.TryParse<DiagramKind>(name, out var dKind))
        {
            items.AddRange(GeometryAndPhysicsDiagramBuilder.Build(dKind, wx - 140, wy - 100, scale, InkSurface.CurrentColorHex));
        }
        else if (category == "Physics" && Enum.TryParse<PhysicsSymbolKind>(name, out var pKind))
        {
            items.AddRange(PhysicsDiagramBuilder.BuildPhysicsSymbol(pKind, wx - 50, wy - 35, scale, InkSurface.CurrentColorHex, Math.Max(2.2, InkSurface.CurrentThickness)));
        }

        if (items.Count == 0) return;
        BoardElement.AssignGroup(items);
        var cmds = items.Select(el => new AddElementCommand(ActivePage, el, $"Thả mẫu {name}")).ToList();
        GetUndoManager(ActivePage).ExecuteCommand(new CompositeCommand($"Thả mẫu {name}", cmds));

        if (category == "Solid3D" && items[0] is Solid3DElement droppedSolid)
        {
            InkSurface.CurrentTool = ActiveTool.Select;
            SelectLeftToolToggle(ToolSelect);
            _activeToolPanelKey = "Select";
            _canvasController.Selection.Clear();
            _canvasController.Selection.SelectedElementIds.Add(droppedSolid.Id);
            _inspectorTargetKey = null;
            ShowRightPropertiesFor("Select");
            UpdateSelectionSizeReadout();
        }

        InkSurface.RefreshElements();
        InkSurface.RefreshOverlay();
        MarkDirty();
        TxtSaveStatus.Text = category == "Solid3D"
            ? $"● Đã thêm khối 3D {name} — kéo nút 🔄 3D hoặc chỉnh góc xoay tùy ý bên phải"
            : $"● Đã thả mẫu {name} (đã gộp nhóm — click để chọn/chỉnh hoặc bấm 🔓 Tách nhóm)";
    }

    private void MainWindow_Drop(object sender, DragEventArgs e)
    {
        var pos = e.GetPosition(InkSurface);
        InkSurface.Transform.ScreenToWorld(pos.X, pos.Y, out double wx, out double wy);

        if (e.Data.GetDataPresent("BHT_PRESET") && e.Data.GetData("BHT_PRESET") is string payload)
        {
            DropPresetAtWorldPoint(payload, wx, wy);
            e.Handled = true;
            return;
        }

        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        var files = e.Data.GetData(DataFormats.FileDrop) as string[];
        if (files == null || files.Length == 0) return;

        foreach (var file in files)
        {
            ImportFileAtWorldPoint(file, wx, wy);
            wx += 30;
            wy += 30;
        }
    }

    private void ImportFileAtWorldPoint(string filePath, double wx, double wy)
    {
        string ext = Path.GetExtension(filePath).ToLowerInvariant();
        try
        {
            if (ext == ".bhtwb")
            {
                OpenProjectFile(filePath);
                return;
            }

            if (ext == ".pdf")
            {
                int pageCount = PdfImportService.GetPageCount(filePath);
                var ask = MessageBox.Show(
                    $"Tệp PDF có {pageCount} trang.\n\nChọn YES để tách mỗi trang PDF thành một trang bảng riêng (khuyên dùng khi giải bài tập).\nChọn NO để chèn toàn bộ vào trang hiện tại.",
                    "Nhập tài liệu PDF",
                    MessageBoxButton.YesNoCancel,
                    MessageBoxImage.Question);

                if (ask == MessageBoxResult.Cancel) return;
                if (ask == MessageBoxResult.Yes)
                {
                    var pdfPages = PdfImportService.ImportPdfAsBoardPages(filePath);
                    foreach (var p in pdfPages) ActiveBoard.Pages.Add(p);
                    ActiveBoard.ActivePageIndex = ActiveBoard.Pages.Count - pdfPages.Count;
                    BindCurrentPageToSurface();
                    MarkDirty();
                }
                else
                {
                    var items = PdfImportService.ImportPdfOntoPage(ActivePage, filePath, wx, wy);
                    InkSurface.RefreshElements();
                    MarkDirty();
                }
                return;
            }

            if (ext == ".docx")
            {
                var elements = WordImportService.ImportDocxToTextElements(filePath, wx, wy);
                var cmds = elements.Select(el => new AddElementCommand(ActivePage, el, "Nhập Word")).ToList();
                if (cmds.Count > 0)
                    GetUndoManager(ActivePage).ExecuteCommand(new CompositeCommand("Nhập tài liệu Word", cmds));
                InkSurface.RefreshElements();
                MarkDirty();
                return;
            }

            if (ext is ".png" or ".jpg" or ".jpeg" or ".svg" or ".bmp")
            {
                var img = MediaImportService.CreateImageElementFromFile(filePath, wx, wy);
                GetUndoManager(ActivePage).ExecuteCommand(new AddElementCommand(ActivePage, img, "Chèn hình ảnh"));
                InkSurface.RefreshElements();
                MarkDirty();
                return;
            }

            if (ext is ".mp4" or ".wmv" or ".avi" or ".mov")
            {
                var vid = MediaImportService.CreateVideoElement(filePath, wx, wy);
                GetUndoManager(ActivePage).ExecuteCommand(new AddElementCommand(ActivePage, vid, "Chèn video"));
                InkSurface.RefreshElements();
                MarkDirty();
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Không thể nhập tệp '{Path.GetFileName(filePath)}': {ex.Message}",
                "Lỗi nhập tài liệu", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void InkSurface_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        var pos = e.GetPosition(InkSurface);
        InkSurface.Transform.ScreenToWorld(pos.X, pos.Y, out double wx, out double wy);

        for (int i = ActivePage.Elements.Count - 1; i >= 0; i--)
        {
            var el = ActivePage.Elements[i];
            if (!el.Bounds.Contains(wx, wy)) continue;

            if (el is VideoElement vid && File.Exists(vid.SourcePath))
            {
                new VideoPlayerWindow(vid.SourcePath, vid.Title) { Owner = this }.Show();
                return;
            }
            if (el is MaskCurtainElement mask)
            {
                mask.IsRevealed = !mask.IsRevealed;
                InkSurface.RefreshElements();
                return;
            }
        }
    }

    private void BtnExportPdf_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            Filter = "Tài liệu PDF (*.pdf)|*.pdf",
            FileName = $"{ActiveBoard.Title}.pdf",
            Title = "Xuất tài liệu ra PDF"
        };
        if (dlg.ShowDialog() != true) return;

        try
        {
            bool activeOnly = ActiveBoard.Pages.Count > 1 && MessageBox.Show(
                "Bạn muốn xuất TẤT CẢ các trang trong tài liệu?\n(Chọn No để chỉ xuất trang hiện tại)",
                "Xuất PDF", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.No;

            PdfExportService.ExportDocumentToPdf(ActiveBoard, dlg.FileName, activeOnly);
            TxtSaveStatus.Text = $"● Đã xuất PDF: {Path.GetFileName(dlg.FileName)}";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Lỗi xuất PDF: {ex.Message}", "Lỗi xuất dữ liệu", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void BtnExportImage_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            Filter = "Ảnh PNG (*.png)|*.png|Ảnh JPEG (*.jpg)|*.jpg",
            FileName = $"{ActivePage.Title}.png",
            Title = "Xuất trang bảng ra ảnh PNG/JPG"
        };
        if (dlg.ShowDialog() != true) return;

        try
        {
            if (Path.GetExtension(dlg.FileName).Equals(".jpg", StringComparison.OrdinalIgnoreCase))
                ImageExportService.ExportPageToJpg(ActivePage, dlg.FileName);
            else
                ImageExportService.ExportPageToPng(ActivePage, dlg.FileName);

            TxtSaveStatus.Text = $"● Đã xuất ảnh: {Path.GetFileName(dlg.FileName)}";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Lỗi xuất ảnh: {ex.Message}", "Lỗi xuất dữ liệu", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    #endregion

    #region Phase 4: AI Handwriting Beautifier

    private BeautifyMode GetSelectedBeautifyMode()
    {
        if (CmbBeautifyMode?.SelectedItem is ComboBoxItem item &&
            Enum.TryParse<BeautifyMode>(item.Tag?.ToString(), out var mode))
            return mode;
        return BeautifyMode.HandwritingToText;
    }

    private double GetBeautifyIntensity() => (SldBeautifyIntensity?.Value ?? 75.0) / 100.0;

    private void CmbBeautifyMode_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;
        _settingsService.Current.DefaultBeautifyMode = GetSelectedBeautifyMode();
        _settingsService.Save();
    }

    private void SldBeautifyIntensity_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_isInitializing) return;
        _settingsService.Current.DefaultBeautifyIntensity = e.NewValue / 100.0;
    }

    private void InkSurface_LassoCompleted(object? sender, IReadOnlyList<InkPoint> polygon)
    {
        if (InkSurface.CurrentTool != ActiveTool.BeautifyLasso) return;
        var matched = ActivePage.Strokes
            .Where(s => s.PenType != PenType.Highlighter && StrokeMath.DoesStrokeIntersectPolygon(s, polygon))
            .ToList();

        if (matched.Count == 0)
        {
            MessageBox.Show("Không tìm thấy nét chữ viết tay nào trong vùng đã khoanh.", "AI Làm đẹp chữ", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        OpenBeautifyPreviewForStrokes(matched);
    }

    private void BtnBeautifyLasso_Click(object sender, RoutedEventArgs e)
    {
        CloseAllPopups();
        InkSurface.CurrentTool = ActiveTool.BeautifyLasso;
        SelectLeftToolToggle(ToolBeautify);
    }

    private async void BtnQuickBeautifulHandwriting_Click(object sender, RoutedEventArgs e)
    {
        CloseAllPopups();
        var targets = GetBeautifyTargetStrokes();
        if (targets.Count == 0)
        {
            MessageBox.Show("Hãy viết chữ lên bảng trước khi làm đẹp.", "Chữ viết tay rất đẹp", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var result = await _beautifierService.BeautifyAsync(targets, BeautifyMode.TeacherBoard, Math.Max(0.85, GetBeautifyIntensity()));
        ApplyBeautifyResultToPage(targets, result, null);
    }

    private void BtnQuickTypedStyle_Click(object sender, RoutedEventArgs e)
    {
        CloseAllPopups();
        var targets = GetBeautifyTargetStrokes();
        if (targets.Count == 0)
        {
            MessageBox.Show("Hãy viết chữ lên bảng trước khi chuyển sang kiểu đẹp như đánh máy.", "Đẹp như đánh máy", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        OpenBeautifyPreviewForStrokes(targets, BeautifyMode.NeatAligned);
    }

    private List<StrokeData> GetBeautifyTargetStrokes() =>
        _canvasController.Selection.SelectedStrokeIds.Count > 0
            ? ActivePage.Strokes.Where(s => _canvasController.Selection.SelectedStrokeIds.Contains(s.Id)).ToList()
            : ActivePage.Strokes.Where(s => s.PenType != PenType.Highlighter).ToList();

    private void BtnBeautifyPreview_Click(object sender, RoutedEventArgs e)
    {
        CloseAllPopups();
        var targets = GetBeautifyTargetStrokes();

        if (targets.Count == 0)
        {
            MessageBox.Show("Hãy viết chữ lên bảng hoặc chọn vùng chữ viết trước khi sử dụng AI làm đẹp.",
                "AI Handwriting Beautifier", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        OpenBeautifyPreviewForStrokes(targets);
    }

    private Func<IReadOnlyList<StrokeData>, Task<(string? Text, string EngineName)>>? BuildCloudHandwritingOcrDelegate()
    {
        var cfg = BuildCloudAiConfig();
        if (!CloudAiDiagramClient.HasUsableKey(cfg))
            return null;

        return async strokes =>
        {
            WorldRect union = WorldRect.Empty;
            foreach (var s in strokes) union = WorldRect.Union(union, s.Bounds);
            if (union.IsEmpty) return (null, string.Empty);

            var bmp = Dispatcher.Invoke(() => BeautifierPreviewWindow.RenderStrokesToPreviewBitmap(strokes, union, null, 2.8, true));
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(8));
            string? text = await CloudAiDiagramClient.RecognizeHandwritingAsync(bmp, cfg, cts.Token);
            string model = cfg.Provider == "OpenAI" ? cfg.OpenAiModel : cfg.GoogleModel;
            return (text, model);
        };
    }

    private void OpenBeautifyPreviewForStrokes(List<StrokeData> targets, BeautifyMode? overrideMode = null)
    {
        var preview = new BeautifierPreviewWindow(
            targets,
            overrideMode ?? GetSelectedBeautifyMode(),
            GetBeautifyIntensity(),
            GetSelectedTypedFont(),
            GetSelectedTypedFontSize(),
            BuildCloudHandwritingOcrDelegate())
        {
            Owner = this
        };
        if (preview.ShowDialog() != true) return;

        if (preview.RevertRequested)
        {
            var reverted = HandwritingBeautifierService.RevertToOriginal(targets);
            GetUndoManager(ActivePage).ExecuteCommand(new ReplaceStrokesCommand(ActivePage, targets, reverted, "Hoàn nguyên chữ viết gốc"));
            InkSurface.RefreshBakedStrokes();
            MarkDirty();
            return;
        }

        if (preview.CurrentResult != null)
        {
            ApplyBeautifyResultToPage(
                targets,
                preview.CurrentResult,
                preview.EditedRecognizedText,
                preview.SelectedOutputFontFamily,
                preview.SelectedOutputFontSize,
                preview.SelectedLineSpacing,
                preview.SelectedBold,
                preview.SelectedItalic,
                preview.SelectedAlignment);
        }
    }

    private void ApplyBeautifyResultToPage(
        List<StrokeData> targets,
        BeautifyResult result,
        string? editedText,
        string outputFontFamily = "Segoe UI",
        double outputFontSize = 26,
        double lineSpacing = 1.45,
        bool isBold = false,
        bool isItalic = false,
        string alignment = "Left")
    {
        if (result.Mode == BeautifyMode.HandwritingToText)
        {
            string text = !string.IsNullOrWhiteSpace(editedText) ? editedText : (result.RecognizedText ?? string.Empty);
            if (string.IsNullOrWhiteSpace(text)) return;

            WorldRect union = WorldRect.Empty;
            foreach (var s in targets) union = WorldRect.Union(union, s.Bounds);

            double anchorX = result.AnchorLeftX > 0 ? result.AnchorLeftX : union.X;
            double anchorY = result.AnchorTopY > 0 ? result.AnchorTopY : union.Y;

            var alignedRows = HandwritingBeautifierService.BuildAlignedTypedRowElements(
                text,
                anchorX,
                anchorY,
                targets[0].ColorHex,
                outputFontFamily,
                outputFontSize,
                lineSpacing,
                isBold,
                isItalic,
                alignment);

            HandwritingRowAligner.SnapTypedBlockToExistingRows(
                alignedRows,
                ActivePage.Elements,
                outputFontSize,
                lineSpacing,
                ActivePage.BackgroundStyle);

            var cmds = new List<IUndoableCommand>
            {
                new ReplaceStrokesCommand(ActivePage, targets, Array.Empty<StrokeData>(), "Xóa nét tay chuyển thành chữ đánh máy")
            };
            foreach (var rowEl in alignedRows)
                cmds.Add(new AddElementCommand(ActivePage, rowEl, "Chữ đánh máy ngay ngắn thẳng hàng"));

            GetUndoManager(ActivePage).ExecuteCommand(new CompositeCommand("AI Chuyển chữ viết thành đánh máy thẳng hàng", cmds));
            InkSurface.RedrawAll();
            MarkDirty();
            TxtSaveStatus.Text = $"● Đã chuyển {alignedRows.Count} hàng chữ sang font '{outputFontFamily}'";
        }
        else
        {
            GetUndoManager(ActivePage).ExecuteCommand(new ReplaceStrokesCommand(
                ActivePage, targets, result.BeautifiedStrokes, $"AI Làm đẹp chữ ({result.Mode})"));
            InkSurface.RefreshBakedStrokes();
            MarkDirty();
            TxtSaveStatus.Text = $"● Đã làm đẹp {result.BeautifiedStrokes.Count} nét chữ ({result.Mode})";
        }
    }

    private void TxtAiPrompt_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.V && Clipboard.ContainsImage())
        {
            var bmp = Clipboard.GetImage();
            if (bmp != null)
            {
                AttachAiImage(bmp, "Ảnh chụp từ Clipboard");
                e.Handled = true;
            }
        }
    }

    private void BtnPasteAiInput_Click(object sender, RoutedEventArgs e)
    {
        if (Clipboard.ContainsImage())
        {
            var bmp = Clipboard.GetImage();
            if (bmp != null)
                AttachAiImage(bmp, "Ảnh chụp từ Clipboard");
        }
        else if (Clipboard.ContainsText())
        {
            TxtAiPrompt.Text = Clipboard.GetText().Trim();
        }
        else
        {
            MessageBox.Show("Clipboard hiện chưa có chữ hoặc ảnh chụp màn hình.", "Dán đề bài cho AI", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void BtnPickAiImage_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Filter = "Hình ảnh đề bài|*.png;*.jpg;*.jpeg;*.bmp",
            Title = "Chọn ảnh chụp câu hỏi / bài tập"
        };
        if (dlg.ShowDialog() == true)
        {
            var bmp = new System.Windows.Media.Imaging.BitmapImage(new Uri(dlg.FileName));
            AttachAiImage(bmp, System.IO.Path.GetFileName(dlg.FileName));
        }
    }

    private void BtnClearAiImage_Click(object sender, RoutedEventArgs e)
    {
        _pendingAiImage = null;
        ImgAiPreview.Source = null;
        BorderAiImagePreview.Visibility = Visibility.Collapsed;
    }

    private void AttachAiImage(System.Windows.Media.Imaging.BitmapSource bmp, string label)
    {
        _pendingAiImage = bmp;
        ImgAiPreview.Source = bmp;
        TxtAiImageInfo.Text = $"{label} ({bmp.PixelWidth}×{bmp.PixelHeight} px)";
        BorderAiImagePreview.Visibility = Visibility.Visible;
    }

    private CloudAiConfig BuildCloudAiConfig()
    {
        var s = _settingsService.Current;
        return new CloudAiConfig(s.AiProvider, s.GoogleApiKey, s.GoogleModel, s.OpenAiApiKey, s.OpenAiModel);
    }

    private async void BtnAskAiPrompt_Click(object sender, RoutedEventArgs e)
    {
        string prompt = TxtAiPrompt.Text.Trim();
        GetViewportCenterWorld(out double wx, out double wy);
        var cloudCfg = BuildCloudAiConfig();
        AiPromptResponse resp = _pendingAiImage != null
            ? await _teachingAssistant.AnalyzeImageAndDrawAsync(_pendingAiImage, prompt, ActiveBoard, wx, wy, InkSurface.CurrentColorHex, cloudCfg)
            : await _teachingAssistant.AskAiAndDrawAsync(prompt, ActiveBoard, wx, wy, InkSurface.CurrentColorHex, cloudCfg);

        TxtAiReply.Text = resp.AnswerText;
        if (resp.DrawnElements.Count > 0)
        {
            BoardElement.AssignGroup(resp.DrawnElements);
            var cmds = resp.DrawnElements.Select(el => new AddElementCommand(ActivePage, el, resp.ActionSummary)).ToList();
            GetUndoManager(ActivePage).ExecuteCommand(new CompositeCommand(resp.ActionSummary, cmds));
            _lastAiDrawnElements = resp.DrawnElements.ToList();
            PanelAiFollowUp.Visibility = Visibility.Visible;
            InkSurface.RefreshElements();
            MarkDirty();
            TxtSaveStatus.Text = $"● AI đã thực hiện: {resp.ActionSummary}";
        }
    }

    private async void BtnEditAiDrawn_Click(object sender, RoutedEventArgs e)
    {
        string editPrompt = TxtAiFollowUpEdit.Text.Trim();
        if (string.IsNullOrWhiteSpace(editPrompt)) return;
        if (_lastAiDrawnElements.Count == 0)
        {
            TxtAiReply.Text = "Chưa có hình AI nào vừa vẽ để chỉnh sửa.";
            return;
        }

        double anchorX = _lastAiDrawnElements[0].X;
        double anchorY = _lastAiDrawnElements[0].Y;
        var cloudCfg = BuildCloudAiConfig();
        var resp = await _teachingAssistant.EditAiDrawnElementsAsync(editPrompt, _lastAiDrawnElements, anchorX, anchorY, cloudCfg);
        TxtAiReply.Text = resp.AnswerText;

        if (resp.DrawnElements.Count > 0)
        {
            BoardElement.AssignGroup(resp.DrawnElements);
            var toRemove = ActivePage.Elements.Where(x => _lastAiDrawnElements.Any(old => old.Id == x.Id)).ToList();
            var cmds = new List<IUndoableCommand>();
            if (toRemove.Count > 0)
                cmds.Add(new RemoveElementsCommand(ActivePage, toRemove));
            foreach (var ne in resp.DrawnElements)
                cmds.Add(new AddElementCommand(ActivePage, ne, resp.ActionSummary));
            GetUndoManager(ActivePage).ExecuteCommand(new CompositeCommand(resp.ActionSummary, cmds));
            _lastAiDrawnElements = resp.DrawnElements.ToList();

            _canvasController.Selection.Clear();
            InkSurface.RefreshElements();
            UpdateSelectionSizeReadout();
            MarkDirty();
            TxtAiFollowUpEdit.Clear();
            TxtSaveStatus.Text = $"● {resp.ActionSummary}";
        }
    }

    private void BtnPasteAiReply_Click(object sender, RoutedEventArgs e)
    {
        string text = TxtAiReply.Text.Trim();
        if (string.IsNullOrWhiteSpace(text)) return;
        GetViewportCenterWorld(out double wx, out double wy);
        var te = MediaImportService.CreateTextElement(text, wx, wy, "#FF0F172A", 20, GetSelectedTypedFont());
        te.BackgroundHex = "#FFF8FAFC";
        GetUndoManager(ActivePage).ExecuteCommand(new AddElementCommand(ActivePage, te, "Dán câu trả lời AI"));
        InkSurface.RefreshElements();
        MarkDirty();
    }

    private void BtnBeautifyRevert_Click(object sender, RoutedEventArgs e)
    {
        var targets = _canvasController.Selection.SelectedStrokeIds.Count > 0
            ? ActivePage.Strokes.Where(s => _canvasController.Selection.SelectedStrokeIds.Contains(s.Id) && s.IsBeautified).ToList()
            : ActivePage.Strokes.Where(s => s.IsBeautified).ToList();

        if (targets.Count == 0)
        {
            MessageBox.Show("Không có nét chữ đã làm đẹp nào để hoàn nguyên.", "Hoàn nguyên", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var reverted = HandwritingBeautifierService.RevertToOriginal(targets);
        GetUndoManager(ActivePage).ExecuteCommand(new ReplaceStrokesCommand(ActivePage, targets, reverted, "Hoàn nguyên chữ viết gốc"));
        InkSurface.RefreshBakedStrokes();
        MarkDirty();
    }

    #endregion

    #region Phase 5: Teaching AI & Classroom Tools

    private List<StrokeData> GetTargetStrokesOrRecent(int fallbackRecentCount = 3)
    {
        if (_canvasController.Selection.SelectedStrokeIds.Count > 0)
            return ActivePage.Strokes.Where(s => _canvasController.Selection.SelectedStrokeIds.Contains(s.Id)).ToList();

        if (ActivePage.Strokes.Count == 0) return new List<StrokeData>();
        int take = Math.Min(fallbackRecentCount, ActivePage.Strokes.Count);
        return ActivePage.Strokes.Skip(ActivePage.Strokes.Count - take).ToList();
    }

    private void BtnRecognizeShape_Click(object sender, RoutedEventArgs e)
    {
        var targets = GetTargetStrokesOrRecent(1);
        if (targets.Count == 0)
        {
            MessageBox.Show("Hãy vẽ tay một hình học (tròn, tam giác, vuông, đường thẳng...) rồi thử lại.", "Nhận diện hình vẽ", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var res = HandDrawnShapeRecognizer.RecognizeFromStrokes(targets);
        if (res == null)
        {
            MessageBox.Show("Chưa nhận diện được hình học chuẩn từ nét vẽ này.", "Nhận diện hình vẽ", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var cmds = new IUndoableCommand[]
        {
            new ReplaceStrokesCommand(ActivePage, targets, Array.Empty<StrokeData>(), "Xóa nét phác thảo"),
            new AddElementCommand(ActivePage, res.Shape, $"Chuẩn hóa {res.Label}")
        };
        GetUndoManager(ActivePage).ExecuteCommand(new CompositeCommand($"Chuẩn hóa {res.Label}", cmds));
        InkSurface.RedrawAll();
        MarkDirty();
        TxtSaveStatus.Text = $"● AI nhận diện: {res.Label} ({res.Confidence:P0})";
    }

    private async void BtnRecognizeMath_Click(object sender, RoutedEventArgs e)
    {
        var targets = _canvasController.Selection.SelectedStrokeIds.Count > 0
            ? ActivePage.Strokes.Where(s => _canvasController.Selection.SelectedStrokeIds.Contains(s.Id)).ToList()
            : ActivePage.Strokes.ToList();

        if (targets.Count == 0)
        {
            MessageBox.Show("Hãy viết công thức toán lên bảng hoặc chọn nét công thức trước.", "Nhận diện công thức", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var res = await _mathRecognizer.RecognizeToLatexAsync(targets);
        WorldRect union = WorldRect.Empty;
        foreach (var s in targets) union = WorldRect.Union(union, s.Bounds);

        var mathEl = MediaImportService.CreateMathElement(res.Latex, union.X, union.Y, targets[0].ColorHex, 34);
        var cmds = new IUndoableCommand[]
        {
            new ReplaceStrokesCommand(ActivePage, targets, Array.Empty<StrokeData>(), "Chuyển nét thành LaTeX"),
            new AddElementCommand(ActivePage, mathEl, "Chuyển công thức viết tay thành LaTeX")
        };
        GetUndoManager(ActivePage).ExecuteCommand(new CompositeCommand("Nhận diện công thức LaTeX", cmds));
        InkSurface.RedrawAll();
        MarkDirty();
        TxtSaveStatus.Text = $"● Đã chuyển sang LaTeX: {res.Latex}";
    }

    private void BtnRecognizeDiagram_Click(object sender, RoutedEventArgs e)
    {
        var targets = _canvasController.Selection.SelectedStrokeIds.Count > 0
            ? ActivePage.Strokes.Where(s => _canvasController.Selection.SelectedStrokeIds.Contains(s.Id)).ToList()
            : ActivePage.Strokes.ToList();

        var res = ScienceDiagramRecognizer.RecognizeScienceSketch(targets);
        if (res.GeneratedElements.Count == 0)
        {
            MessageBox.Show(res.Description, "Nhận diện sơ đồ khoa học", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var cmds = new List<IUndoableCommand>
        {
            new ReplaceStrokesCommand(ActivePage, targets, Array.Empty<StrokeData>(), "Chuẩn hóa sơ đồ khoa học")
        };
        foreach (var el in res.GeneratedElements)
            cmds.Add(new AddElementCommand(ActivePage, el, res.DiagramType));

        GetUndoManager(ActivePage).ExecuteCommand(new CompositeCommand(res.DiagramType, cmds));
        InkSurface.RedrawAll();
        MarkDirty();
        TxtSaveStatus.Text = $"● {res.DiagramType}";
    }

    private void BtnAutoAlign_Click(object sender, RoutedEventArgs e)
    {
        int count = BoardAutoAligner.AutoAlignElements(ActivePage, _canvasController.Selection.SelectedElementIds);
        if (count == 0)
        {
            MessageBox.Show("Cần ít nhất 2 đối tượng trên bảng để căn chỉnh tự động.", "Căn chỉnh bảng", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        InkSurface.RedrawAll();
        MarkDirty();
        TxtSaveStatus.Text = $"● Đã tự động căn chỉnh {count} đối tượng";
    }

    private async void BtnSummarizeBoard_Click(object sender, RoutedEventArgs e)
    {
        string summary = await _teachingAssistant.SummarizeBoardAsync(ActiveBoard);
        ShowAiResultWindow("Tóm tắt nội dung bài giảng", summary);
    }

    private async void BtnGenerateQuestions_Click(object sender, RoutedEventArgs e)
    {
        string questions = await _teachingAssistant.GenerateLessonQuestionsAsync(ActiveBoard);
        ShowAiResultWindow("Câu hỏi ôn tập từ nội dung bảng", questions);
    }

    private async void BtnExplainFormula_Click(object sender, RoutedEventArgs e)
    {
        string content = await _teachingAssistant.ExtractBoardTextContentAsync(ActivePage);
        if (string.IsNullOrWhiteSpace(content))
        {
            content = Microsoft.VisualBasic.Interaction.InputBox(
                "Nhập công thức hoặc hiện tượng khoa học cần AI giải thích (VD: Định lý Pytago, Định luật Ôm, H2SO4...):",
                "Giải thích Công thức & Khoa học", "Định luật Ôm I = U/R");
        }
        string explanation = _teachingAssistant.ExplainFormulaOrConcept(content);
        ShowAiResultWindow("Giải thích Công thức & Hiện tượng Khoa học", explanation);
    }

    private void ShowAiResultWindow(string title, string content)
    {
        var win = new AiAssistantWindow(title, content) { Owner = this };
        if (win.ShowDialog() == true && win.InsertRequested)
        {
            GetViewportCenterWorld(out double wx, out double wy);
            var te = MediaImportService.CreateTextElement(win.ResultText, wx, wy, "#FF0F172A", 18);
            te.BackgroundHex = "#FFF8FAFC";
            GetUndoManager(ActivePage).ExecuteCommand(new AddElementCommand(ActivePage, te, title));
            InkSurface.RefreshElements();
            MarkDirty();
        }
    }

    private void BtnTimer_Click(object sender, RoutedEventArgs e)
    {
        new ClassroomTimerWindow { Owner = this }.Show();
    }

    private void BtnStudentPicker_Click(object sender, RoutedEventArgs e)
    {
        new StudentPickerWindow(_settingsService) { Owner = this }.Show();
    }

    private void BtnInsertMask_Click(object sender, RoutedEventArgs e)
    {
        CloseAllPopups();
        GetViewportCenterWorld(out double wx, out double wy);
        var mask = new MaskCurtainElement
        {
            X = wx - 180,
            Y = wy - 70,
            Width = 360,
            Height = 140,
            Label = "Nhấp đúp để mở nội dung ẩn"
        };
        GetUndoManager(ActivePage).ExecuteCommand(new AddElementCommand(ActivePage, mask, "Thêm rèm che câu hỏi"));

        InkSurface.CurrentTool = ActiveTool.Select;
        SelectLeftToolToggle(ToolSelect);
        _activeToolPanelKey = "Select";
        _canvasController.Selection.Clear();
        _canvasController.Selection.SelectedElementIds.Add(mask.Id);
        _inspectorTargetKey = null;
        ShowRightPropertiesFor("Select");
        UpdateSelectionSizeReadout();
        InkSurface.RefreshElements();
        InkSurface.RefreshOverlay();
        MarkDirty();
        TxtSaveStatus.Text = "● Đã thêm Rèm che đáp án (đang ở chế độ Chọn để kéo điều chỉnh kích thước)";
    }

    private void BtnSnapshot_Click(object sender, RoutedEventArgs e)
    {
        string pics = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "BHTDigitalWhiteboard");
        Directory.CreateDirectory(pics);
        string outPath = Path.Combine(pics, $"BangViet_{DateTime.Now:yyyyMMdd_HHmmss}.png");
        ImageExportService.ExportPageToPng(ActivePage, outPath);
        TxtSaveStatus.Text = $"● Đã chụp bảng: {outPath}";
        MessageBox.Show($"Đã lưu ảnh chụp bảng tại:\n{outPath}", "Chụp ảnh bảng", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void BtnRecordVideo_Click(object sender, RoutedEventArgs e)
    {
        if (_recorderService.IsRecording)
        {
            _recorderService.Stop();
            BtnRecordVideo.Content = "🔴 Ghi hình";
            TxtSaveStatus.Text = $"● Đã lưu video ({_recorderService.FramesCaptured} khung hình)";
            MessageBox.Show($"Đã lưu video bài giảng tại:\n{_recorderService.OutputPath}", "Ghi hình bài giảng", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var dlg = new SaveFileDialog
        {
            Filter = "Video bài giảng (*.avi)|*.avi",
            FileName = $"BaiGiang_{DateTime.Now:yyyyMMdd_HHmmss}.avi",
            Title = "Chọn nơi lưu Video bài giảng"
        };
        if (dlg.ShowDialog() != true) return;

        _recorderService.Start(dlg.FileName, InkSurface, fps: 8);
        BtnRecordVideo.Content = "⏹ Dừng ghi";
        TxtSaveStatus.Text = "● Đang ghi hình bài giảng...";
    }

    private void BtnStartReveal_Click(object sender, RoutedEventArgs e)
    {
        _revealController.StartStepByStepReveal(ActivePage);
        InkSurface.PresentationRevealStep = _revealController.CurrentStep;
        InkSurface.RedrawAll();
        TxtSaveStatus.Text = $"● Trình chiếu bước {_revealController.CurrentStep}/{_revealController.MaxSteps}";
    }

    private void BtnNextReveal_Click(object sender, RoutedEventArgs e)
    {
        if (!_revealController.IsRevealModeActive) return;
        InkSurface.PresentationRevealStep = _revealController.NextStep();
        InkSurface.RedrawAll();
        TxtSaveStatus.Text = $"● Trình chiếu bước {_revealController.CurrentStep}/{_revealController.MaxSteps}";
    }

    private void BtnPrevReveal_Click(object sender, RoutedEventArgs e)
    {
        if (!_revealController.IsRevealModeActive) return;
        InkSurface.PresentationRevealStep = _revealController.PreviousStep();
        InkSurface.RedrawAll();
        TxtSaveStatus.Text = $"● Trình chiếu bước {_revealController.CurrentStep}/{_revealController.MaxSteps}";
    }

    private void BtnExitReveal_Click(object sender, RoutedEventArgs e)
    {
        _revealController.ExitRevealMode(ActivePage);
        InkSurface.PresentationRevealStep = int.MaxValue;
        InkSurface.RedrawAll();
        TxtSaveStatus.Text = "● Đã hiển thị toàn bộ nội dung";
    }

    #endregion
}
