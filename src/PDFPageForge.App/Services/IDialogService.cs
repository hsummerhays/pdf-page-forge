namespace PDFPageForge.App.Services;

public interface IDialogService
{
    IReadOnlyList<string>? ShowOpenFilesDialog(string filter);

    string? ShowSavePdfDialog(string defaultFileName);

    void ShowError(string title, string message);

    void ShowWarning(string title, string message);

    bool Confirm(string title, string message);

    void OpenFileWithDefaultApp(string filePath);
}
