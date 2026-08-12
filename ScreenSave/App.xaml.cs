using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using ScreenSave.Data;
using ScreenSave.Services;
using ScreenSave.Plugins;
using ScreenSave.ViewModels;
using ScreenSave.Views;
using Hardcodet.Wpf.TaskbarNotification;

namespace ScreenSave;

public partial class App : Application
{
    private FileWatchService? _fileWatchService;
    private TaskbarIcon? _trayIcon;
    private SettingsViewModel? _settings;
    private SessionService? _sessionService;
    private DialogService? _dialogService;
    private bool _isExplicitExit;
    private int _uiExceptionHandled;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
        var log = new FileLogService();
        try
        {
            await log.LogAsync("INFO", "Application starting.");
            var databaseInitializer = new DatabaseInitializer();
            await databaseInitializer.InitializeAsync();
            var fileIndexService = new FileIndexService(databaseInitializer, new FileMetadataService());
            await fileIndexService.ReindexAllAsync();
            var fileLauncherService = new FileLauncherService(fileIndexService);
            var settingsService = new SettingsService();
            _dialogService = new DialogService(settingsService);
            var pluginService = new DocumentPluginService([new MicrosoftWordPlugin(), new AutoCadPlugin(), new GenericDocumentPlugin(fileIndexService)]);
            _sessionService = new SessionService(databaseInitializer, fileLauncherService, pluginService);
            _fileWatchService = new FileWatchService(fileIndexService);
            _settings = new SettingsViewModel(settingsService, new StartupRegistrationService(), new LocalizationService());
            var screenSaveService = new ScreenSaveService(pluginService, fileIndexService, _sessionService);
            var viewModel = new MainViewModel(fileIndexService, fileLauncherService, _dialogService, _sessionService, _fileWatchService, _settings, screenSaveService);
            var mainWindow = new MainWindow { DataContext = viewModel };
            mainWindow.Closing += MainWindow_Closing;
            MainWindow = mainWindow;
            mainWindow.Show();
            await viewModel.LoadAsync();
            await _fileWatchService.StartAsync();
            CreateTrayIcon(viewModel);
            if (_settings.PromptForRecentSession)
                await new StartupService(_sessionService, _dialogService).OfferRecentSessionRestoreAsync(_settings.RestoreDelayMilliseconds);
        }
        catch (Exception exception)
        {
            await log.LogAsync("ERROR", "Startup failed.", exception);
            MessageBox.Show("ScreenSave could not start. See the log file for details.", "ScreenSave", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(-1);
        }
    }

    private void CreateTrayIcon(MainViewModel viewModel)
    {
        var menu = new ContextMenu();
        menu.Items.Add(CreateMenuItem("Open", (_, _) => RestoreMainWindow()));
        menu.Items.Add(CreateMenuItem("Restore recent session", async (_, _) => await RestoreRecentSessionAsync()));
        menu.Items.Add(CreateMenuItem("Save current session", (_, _) => viewModel.CreateSessionCommand.Execute(null)));
        menu.Items.Add(new Separator());
        menu.Items.Add(CreateMenuItem("Exit", (_, _) => ExitApplication()));
        _trayIcon = new TaskbarIcon
        {
            ToolTipText = "ScreenSave",
            IconSource = Imaging.CreateBitmapSourceFromHIcon(System.Drawing.SystemIcons.Application.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()),
            ContextMenu = menu
        };
        _trayIcon.TrayLeftMouseDown += (_, _) => RestoreMainWindow();
    }

    private static MenuItem CreateMenuItem(string text, RoutedEventHandler handler)
    {
        var item = new MenuItem { Header = text };
        item.Click += handler;
        return item;
    }

    private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_isExplicitExit || _settings?.CloseToTray != true) return;
        e.Cancel = true;
        MainWindow?.Hide();
    }

    private void RestoreMainWindow()
    {
        if (MainWindow is null) return;
        MainWindow.Show();
        MainWindow.WindowState = WindowState.Normal;
        MainWindow.Activate();
    }

    private async Task RestoreRecentSessionAsync()
    {
        if (_sessionService is null || _dialogService is null) return;
        var session = await _sessionService.GetMostRecentAsync();
        if (session is null) { _dialogService.ShowInformation("No saved session is available."); return; }
        var result = await _sessionService.RestoreAsync(session, _settings?.RestoreDelayMilliseconds ?? 400);
        _dialogService.ShowInformation(result.Summary, "Session restore");
    }

    private void ExitApplication()
    {
        _isExplicitExit = true;
        Shutdown();
    }

    private void OnDispatcherUnhandledException(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
    {
        if (Interlocked.Exchange(ref _uiExceptionHandled, 1) == 0)
            new FileLogService().Log("ERROR", "Unhandled UI exception.", e.Exception);
        e.Handled = true;
    }

    private void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception exception)
            new FileLogService().Log("FATAL", "Unhandled application exception.", exception);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        new FileLogService().LogAsync("INFO", "Application exiting.").GetAwaiter().GetResult();
        _trayIcon?.Dispose();
        _fileWatchService?.Dispose();
        base.OnExit(e);
    }
}
