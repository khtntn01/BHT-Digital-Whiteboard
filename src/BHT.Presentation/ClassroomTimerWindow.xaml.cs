using System.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace BHT.Presentation;

public partial class ClassroomTimerWindow : Window
{
    private readonly DispatcherTimer _timer;
    private TimeSpan _targetDuration = TimeSpan.FromMinutes(5);
    private TimeSpan _current = TimeSpan.FromMinutes(5);
    private bool _running;

    public ClassroomTimerWindow()
    {
        InitializeComponent();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        _timer.Tick += Timer_Tick;
        UpdateDisplay();
    }

    private void Timer_Tick(object? sender, EventArgs e)
    {
        if (RbCountdown.IsChecked == true)
        {
            _current = _current.Subtract(TimeSpan.FromMilliseconds(200));
            if (_current <= TimeSpan.Zero)
            {
                _current = TimeSpan.Zero;
                _running = false;
                _timer.Stop();
                BtnStartPause.Content = "▶ Bắt đầu";
                SystemSounds.Exclamation.Play();
            }
        }
        else
        {
            _current = _current.Add(TimeSpan.FromMilliseconds(200));
        }
        UpdateDisplay();
    }

    private void UpdateDisplay()
    {
        TxtClock.Text = $"{(int)_current.TotalMinutes:00}:{_current.Seconds:00}";
        if (RbCountdown.IsChecked == true && _targetDuration.TotalSeconds > 0)
        {
            PrgRemaining.Visibility = Visibility.Visible;
            PrgRemaining.Value = Math.Clamp((_current.TotalSeconds / _targetDuration.TotalSeconds) * 100.0, 0, 100);
        }
        else
        {
            PrgRemaining.Visibility = Visibility.Collapsed;
        }
    }

    private void Mode_Changed(object sender, RoutedEventArgs e)
    {
        if (PresetsPanel == null) return;
        _running = false;
        _timer.Stop();
        BtnStartPause.Content = "▶ Bắt đầu";
        bool cd = RbCountdown.IsChecked == true;
        PresetsPanel.Visibility = cd ? Visibility.Visible : Visibility.Collapsed;
        _current = cd ? _targetDuration : TimeSpan.Zero;
        UpdateDisplay();
    }

    private void Preset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && int.TryParse(btn.Tag?.ToString(), out int secs))
        {
            _targetDuration = TimeSpan.FromSeconds(secs);
            _current = _targetDuration;
            UpdateDisplay();
        }
    }

    private void BtnStartPause_Click(object sender, RoutedEventArgs e)
    {
        _running = !_running;
        if (_running)
        {
            _timer.Start();
            BtnStartPause.Content = "⏸ Tạm dừng";
        }
        else
        {
            _timer.Stop();
            BtnStartPause.Content = "▶ Tiếp tục";
        }
    }

    private void BtnReset_Click(object sender, RoutedEventArgs e)
    {
        _running = false;
        _timer.Stop();
        BtnStartPause.Content = "▶ Bắt đầu";
        _current = RbCountdown.IsChecked == true ? _targetDuration : TimeSpan.Zero;
        UpdateDisplay();
    }
}
