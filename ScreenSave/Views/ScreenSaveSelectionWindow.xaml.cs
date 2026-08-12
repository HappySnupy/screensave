using System.Windows;

namespace ScreenSave.Views;

public partial class ScreenSaveSelectionWindow : Window
{
    public ScreenSaveSelectionWindow() => InitializeComponent();

    private void SaveSelected_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}
