using System.Windows.Input;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ScreenSave.Models;
using ScreenSave.ViewModels;

namespace ScreenSave.Views;

public partial class MainWindow : Window
{
    public MainWindow() => InitializeComponent();

    private void FilesDataGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (FindParent<CheckBox>(e.OriginalSource as DependencyObject) is not null) return;
        if (sender is not DataGrid dataGrid || FindDataGridRow(e.OriginalSource as DependencyObject)?.Item is not IndexedFile file) return;
        dataGrid.SelectedItem = file;
        if (DataContext is MainViewModel viewModel && viewModel.OpenFileCommand.CanExecute(null))
            viewModel.OpenFileCommand.Execute(null);
    }

    private static DataGridRow? FindDataGridRow(DependencyObject? source)
    {
        while (source is not null && source is not DataGridRow)
            source = VisualTreeHelper.GetParent(source);
        return source as DataGridRow;
    }

    private static T? FindParent<T>(DependencyObject? source) where T : DependencyObject
    {
        while (source is not null)
        {
            if (source is T result) return result;
            source = VisualTreeHelper.GetParent(source);
        }

        return null;
    }

    private async void FilesDataGrid_Drop(object sender, DragEventArgs e)
    {
        if (DataContext is not MainViewModel viewModel || !e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        if (e.Data.GetData(DataFormats.FileDrop) is string[] paths)
            await viewModel.RegisterFilesAsync(paths);
    }
}
