using System.Media;
using System.Windows;
using System.Windows.Threading;
using BHT.Settings;

namespace BHT.Presentation;

public partial class StudentPickerWindow : Window
{
    private readonly SettingsService _settings;
    private readonly HashSet<string> _calledThisRound = new();
    private readonly Random _rng = new();
    private readonly DispatcherTimer _rollTimer;
    private int _rollTicks;
    private List<string> _candidates = new();

    public StudentPickerWindow(SettingsService settings)
    {
        InitializeComponent();
        _settings = settings;
        TxtRoster.Text = string.Join(Environment.NewLine, settings.Current.StudentRoster);
        UpdateRemainingLabel();

        _rollTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(75) };
        _rollTimer.Tick += RollTimer_Tick;
    }

    private List<string> ParseRoster() =>
        TxtRoster.Text
            .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(s => s.Trim())
            .Where(s => !string.IsNullOrEmpty(s))
            .Distinct()
            .ToList();

    private void UpdateRemainingLabel()
    {
        var all = ParseRoster();
        int left = all.Count(s => !_calledThisRound.Contains(s));
        TxtRemaining.Text = $"Còn {left} / {all.Count} học sinh chưa gọi trong lượt này";
    }

    private void BtnPick_Click(object sender, RoutedEventArgs e)
    {
        var all = ParseRoster();
        if (all.Count == 0)
        {
            TxtChosen.Text = "Danh sách trống!";
            return;
        }

        _candidates = all.Where(s => !_calledThisRound.Contains(s)).ToList();
        if (_candidates.Count == 0)
        {
            _calledThisRound.Clear();
            _candidates = all;
        }

        _rollTicks = 0;
        BtnPick.IsEnabled = false;
        _rollTimer.Start();
    }

    private void RollTimer_Tick(object? sender, EventArgs e)
    {
        _rollTicks++;
        if (_candidates.Count == 0)
        {
            _rollTimer.Stop();
            BtnPick.IsEnabled = true;
            return;
        }

        string preview = _candidates[_rng.Next(_candidates.Count)];
        TxtChosen.Text = preview;

        if (_rollTicks >= 12)
        {
            _rollTimer.Stop();
            BtnPick.IsEnabled = true;
            _calledThisRound.Add(preview);
            UpdateRemainingLabel();
            SystemSounds.Asterisk.Play();
        }
    }

    private void BtnResetRound_Click(object sender, RoutedEventArgs e)
    {
        _calledThisRound.Clear();
        UpdateRemainingLabel();
        TxtChosen.Text = "Đã làm mới lượt gọi!";
    }

    private void BtnSaveRoster_Click(object sender, RoutedEventArgs e)
    {
        _settings.Current.StudentRoster = ParseRoster();
        _settings.Save();
        UpdateRemainingLabel();
        MessageBox.Show("Đã lưu danh sách học sinh!", "BHT Whiteboard", MessageBoxButton.OK, MessageBoxImage.Information);
    }
}
