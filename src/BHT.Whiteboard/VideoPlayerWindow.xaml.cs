using System.Windows;

namespace BHT.Whiteboard;

public partial class VideoPlayerWindow : Window
{
    public VideoPlayerWindow(string videoPath, string title)
    {
        InitializeComponent();
        Title = $"Video bài giảng: {title}";
        Player.Source = new Uri(videoPath, UriKind.Absolute);
        Player.Play();
    }

    private void BtnPlay_Click(object sender, RoutedEventArgs e) => Player.Play();
    private void BtnPause_Click(object sender, RoutedEventArgs e) => Player.Pause();
    private void BtnStop_Click(object sender, RoutedEventArgs e) => Player.Stop();
}
