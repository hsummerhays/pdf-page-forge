using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using PDFPageForge.App.Services;
using PDFPageForge.App.ViewModels;
using PDFPageForge.Core.Interfaces;
using PDFPageForge.Core.Services;

namespace PDFPageForge.App;

public partial class App : Application
{
    private ServiceProvider? _serviceProvider;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += OnDispatcherUnhandledException;

        var services = new ServiceCollection();
        ConfigureServices(services);
        _serviceProvider = services.BuildServiceProvider();

        MainWindow mainWindow = _serviceProvider.GetRequiredService<MainWindow>();
        mainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _serviceProvider?.Dispose();
        base.OnExit(e);
    }

    private static void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<IDocumentImportService, DocumentImportService>();
        services.AddSingleton<IPdfExportService, PdfExportService>();
        services.AddSingleton<IThumbnailService, ThumbnailService>();
        services.AddSingleton<IDialogService, WpfDialogService>();

        services.AddTransient<MainWindowViewModel>();
        services.AddTransient<MainWindow>();
    }

    private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show(
            $"An unexpected error occurred:\n\n{e.Exception.Message}",
            "PDFPageForge — Unexpected Error",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        e.Handled = true;
    }
}
