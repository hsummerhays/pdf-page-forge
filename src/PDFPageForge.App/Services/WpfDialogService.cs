using System.Diagnostics;
using System.Windows;
using Microsoft.Win32;

namespace PDFPageForge.App.Services;

public sealed class WpfDialogService : IDialogService
{
    public IReadOnlyList<string>? ShowOpenFilesDialog(string filter)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Add PDF and Image Files",
            Filter = filter,
            Multiselect = true,
            CheckFileExists = true
        };

        return dialog.ShowDialog(Application.Current?.MainWindow) == true
            ? dialog.FileNames
            : null;
    }

    public string? ShowSavePdfDialog(string defaultFileName)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Save Combined PDF",
            Filter = "PDF Document (*.pdf)|*.pdf",
            DefaultExt = ".pdf",
            AddExtension = true,
            OverwritePrompt = true,
            FileName = defaultFileName
        };

        return dialog.ShowDialog(Application.Current?.MainWindow) == true
            ? dialog.FileName
            : null;
    }

    public void ShowError(string title, string message)
    {
        MessageBox.Show(
            Application.Current?.MainWindow,
            message,
            title,
            MessageBoxButton.OK,
            MessageBoxImage.Error);
    }

    public void ShowWarning(string title, string message)
    {
        MessageBox.Show(
            Application.Current?.MainWindow,
            message,
            title,
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
    }

    public bool Confirm(string title, string message)
    {
        MessageBoxResult result = MessageBox.Show(
            Application.Current?.MainWindow,
            message,
            title,
            MessageBoxButton.YesNo,
            MessageBoxImage.Question,
            MessageBoxResult.No);

        return result == MessageBoxResult.Yes;
    }

    public void OpenFileWithDefaultApp(string filePath)
    {
        Process.Start(new ProcessStartInfo
        {
            FileName = filePath,
            UseShellExecute = true
        });
    }
}
