using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using BHT.Core.Models;

namespace BHT.Whiteboard;

internal static class GraphEditorHelper
{
    public static readonly (string Name, string Hex)[] StandardColors =
    {
        ("Xanh", "#FF1D4ED8"),
        ("Đỏ", "#FFDC2626"),
        ("Xanh lá", "#FF059669"),
        ("Tím", "#FF7C3AED"),
        ("Đen", "#FF111827"),
        ("Cam", "#FFEA580C")
    };

    public static bool PromptEditFunction(Window owner, ref string expression, ref string colorHex)
    {
        var win = new Window
        {
            Title = "Chỉnh sửa hàm số",
            Width = 340,
            Height = 185,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = owner,
            ResizeMode = ResizeMode.NoResize
        };
        var panel = new StackPanel { Margin = new Thickness(14) };
        panel.Children.Add(new TextBlock { Text = "Biểu thức hàm số y = f(x):", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
        var tbExpr = new TextBox { Text = expression, FontFamily = new FontFamily("Consolas"), FontSize = 13, Padding = new Thickness(6, 4, 6, 4), Margin = new Thickness(0, 0, 0, 8) };
        panel.Children.Add(tbExpr);

        var cmbCol = new ComboBox { Margin = new Thickness(0, 0, 0, 12) };
        int selIdx = 0;
        for (int i = 0; i < StandardColors.Length; i++)
        {
            cmbCol.Items.Add(new ComboBoxItem { Content = StandardColors[i].Name, Tag = StandardColors[i].Hex });
            if (string.Equals(StandardColors[i].Hex, colorHex, StringComparison.OrdinalIgnoreCase))
                selIdx = i;
        }
        cmbCol.SelectedIndex = selIdx;
        panel.Children.Add(cmbCol);

        var btnOk = new Button { Content = "Lưu thay đổi", Width = 100, IsDefault = true, HorizontalAlignment = HorizontalAlignment.Right, Padding = new Thickness(8, 4, 8, 4) };
        btnOk.Click += (_, _) => win.DialogResult = true;
        panel.Children.Add(btnOk);

        win.Content = panel;
        tbExpr.Focus();
        tbExpr.SelectAll();
        if (win.ShowDialog() != true) return false;

        string nextExpr = tbExpr.Text.Trim();
        if (string.IsNullOrWhiteSpace(nextExpr)) return false;
        expression = nextExpr;
        colorHex = (cmbCol.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? colorHex;
        return true;
    }

    public static bool PromptEditPoint(Window owner, GraphPointSpec pt)
    {
        var win = new Window
        {
            Title = "Chỉnh sửa điểm trên đồ thị",
            Width = 320,
            Height = 235,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = owner,
            ResizeMode = ResizeMode.NoResize
        };
        var panel = new StackPanel { Margin = new Thickness(14) };

        var tbLabel = new TextBox { Text = pt.Label, Width = 70, Padding = new Thickness(4, 3, 4, 3) };
        var tbX = new TextBox { Text = pt.X.ToString("0.###", CultureInfo.InvariantCulture), Width = 80, Padding = new Thickness(4, 3, 4, 3) };
        var tbY = new TextBox { Text = pt.Y.ToString("0.###", CultureInfo.InvariantCulture), Width = 80, Padding = new Thickness(4, 3, 4, 3) };

        var row1 = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        row1.Children.Add(new TextBlock { Text = "Tên điểm: ", VerticalAlignment = VerticalAlignment.Center, Width = 80 });
        row1.Children.Add(tbLabel);
        panel.Children.Add(row1);

        var row2 = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        row2.Children.Add(new TextBlock { Text = "Tọa độ x: ", VerticalAlignment = VerticalAlignment.Center, Width = 80 });
        row2.Children.Add(tbX);
        panel.Children.Add(row2);

        var row3 = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        row3.Children.Add(new TextBlock { Text = "Tọa độ y: ", VerticalAlignment = VerticalAlignment.Center, Width = 80 });
        row3.Children.Add(tbY);
        panel.Children.Add(row3);

        var chkProj = new CheckBox { Content = "Vẽ đường gióng nét đứt xuống Ox, Oy", IsChecked = pt.ShowProjections, Margin = new Thickness(0, 0, 0, 10) };
        panel.Children.Add(chkProj);

        var btnOk = new Button { Content = "Lưu điểm", Width = 100, IsDefault = true, HorizontalAlignment = HorizontalAlignment.Right, Padding = new Thickness(8, 4, 8, 4) };
        btnOk.Click += (_, _) => win.DialogResult = true;
        panel.Children.Add(btnOk);

        win.Content = panel;
        if (win.ShowDialog() != true) return false;

        if (!double.TryParse(tbX.Text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double nx) ||
            !double.TryParse(tbY.Text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double ny))
            return false;

        pt.Label = string.IsNullOrWhiteSpace(tbLabel.Text) ? pt.Label : tbLabel.Text.Trim();
        pt.X = nx;
        pt.Y = ny;
        pt.ShowProjections = chkProj.IsChecked == true;
        return true;
    }

    public static void PopulateFunctionList(
        StackPanel container,
        IList<GraphFunctionSpec> items,
        Action<int> onEditIndex,
        Action<int> onRemoveIndex)
    {
        container.Children.Clear();
        if (items.Count == 0)
        {
            container.Children.Add(new TextBlock
            {
                Text = "Chưa có hàm trong danh sách (nhập hàm ở trên rồi bấm ➕ Thêm hoặc 📈 Vẽ).",
                FontSize = 10.5,
                Foreground = Brushes.SlateGray,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(2)
            });
            return;
        }

        for (int i = 0; i < items.Count; i++)
        {
            int idx = i;
            var spec = items[i];
            var row = new DockPanel { Margin = new Thickness(0, 1, 0, 2) };

            var btnDel = new Button { Content = "✕", Width = 22, Height = 20, FontSize = 10, Padding = new Thickness(0), Margin = new Thickness(3, 0, 0, 0), ToolTip = "Xóa hàm này" };
            DockPanel.SetDock(btnDel, Dock.Right);
            btnDel.Click += (_, _) => onRemoveIndex(idx);

            var btnEdit = new Button { Content = "✎", Width = 22, Height = 20, FontSize = 10, Padding = new Thickness(0), Margin = new Thickness(3, 0, 0, 0), ToolTip = "Sửa hàm hoặc màu" };
            DockPanel.SetDock(btnEdit, Dock.Right);
            btnEdit.Click += (_, _) => onEditIndex(idx);

            var dot = new Border
            {
                Width = 10,
                Height = 10,
                CornerRadius = new CornerRadius(5),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 5, 0)
            };
            try { dot.Background = (SolidColorBrush)new BrushConverter().ConvertFromString(spec.ColorHex)!; }
            catch { dot.Background = Brushes.RoyalBlue; }
            DockPanel.SetDock(dot, Dock.Left);

            var label = new TextBlock
            {
                Text = spec.Expression,
                FontFamily = new FontFamily("Consolas"),
                FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };

            row.Children.Add(btnDel);
            row.Children.Add(btnEdit);
            row.Children.Add(dot);
            row.Children.Add(label);
            container.Children.Add(row);
        }
    }

    public static void PopulatePointList(
        StackPanel container,
        IList<GraphPointSpec> points,
        Action<int> onEditIndex,
        Action<int> onRemoveIndex,
        Action<int>? onToggleVisibleIndex = null)
    {
        container.Children.Clear();
        if (points.Count == 0)
        {
            container.Children.Add(new TextBlock
            {
                Text = "Chưa có điểm nào. Nhập tọa độ (x; y) hoặc bật 🖱 Chấm trực tiếp lên đồ thị.",
                FontSize = 10.5,
                Foreground = Brushes.SlateGray,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(2)
            });
            return;
        }

        for (int i = 0; i < points.Count; i++)
        {
            int idx = i;
            var pt = points[i];
            var row = new DockPanel { Margin = new Thickness(0, 1, 0, 2) };

            var btnDel = new Button { Content = "✕", Width = 22, Height = 20, FontSize = 10, Padding = new Thickness(0), Margin = new Thickness(3, 0, 0, 0), ToolTip = "Xóa điểm" };
            DockPanel.SetDock(btnDel, Dock.Right);
            btnDel.Click += (_, _) => onRemoveIndex(idx);

            var btnEdit = new Button { Content = "✎", Width = 22, Height = 20, FontSize = 10, Padding = new Thickness(0), Margin = new Thickness(3, 0, 0, 0), ToolTip = "Sửa tên hoặc tọa độ điểm" };
            DockPanel.SetDock(btnEdit, Dock.Right);
            btnEdit.Click += (_, _) => onEditIndex(idx);

            Button? btnVis = null;
            if (onToggleVisibleIndex != null)
            {
                btnVis = new Button
                {
                    Content = pt.IsVisible ? "👁" : "🚫",
                    Width = 24,
                    Height = 20,
                    FontSize = 10,
                    Padding = new Thickness(0),
                    Margin = new Thickness(3, 0, 0, 0),
                    ToolTip = pt.IsVisible ? "Ẩn điểm này trên đồ thị" : "Hiện lại điểm này trên đồ thị"
                };
                DockPanel.SetDock(btnVis, Dock.Right);
                btnVis.Click += (_, _) => onToggleVisibleIndex(idx);
            }

            var label = new TextBlock
            {
                Text = pt.IsVisible ? $"{pt.Label}({pt.X:0.##}; {pt.Y:0.##})" : $"[Ẩn] {pt.Label}({pt.X:0.##}; {pt.Y:0.##})",
                FontFamily = new FontFamily("Consolas"),
                FontSize = 11,
                Opacity = pt.IsVisible ? 1.0 : 0.48,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };

            row.Children.Add(btnDel);
            row.Children.Add(btnEdit);
            if (btnVis != null) row.Children.Add(btnVis);
            row.Children.Add(label);
            container.Children.Add(row);
        }
    }
}
