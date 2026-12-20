using System.Windows;

namespace BHT.Whiteboard;

public partial class AiAssistantWindow : Window
{
    public bool InsertRequested { get; private set; }
    public string ResultText => TxtContent.Text;

    public AiAssistantWindow(string title, string content)
    {
        InitializeComponent();
        TxtHeader.Text = title;
        TxtContent.Text = content;
    }

    private void BtnCopy_Click(object sender, RoutedEventArgs e)
    {
        Clipboard.SetText(TxtContent.Text);
        MessageBox.Show("Đã sao chép nội dung vào khay nhớ tạm!", "Trợ lý AI", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void BtnInsertToBoard_Click(object sender, RoutedEventArgs e)
    {
        InsertRequested = true;
        DialogResult = true;
        Close();
    }

    private void BtnClose_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
