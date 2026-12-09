using System.Windows;
using System.Windows.Threading;
using LumenPlayer.App.Infrastructure;
using LumenPlayer.App.ViewModels;
using LumenPlayer.Core.Localization;

namespace LumenPlayer.App;

/// <summary>
/// Punkt startowy aplikacji. Tworzy usługi, model widoku i okno główne,
/// a także przechwytuje nieobsłużone wyjątki, aby nie zamykały odtwarzacza bez śladu.
/// </summary>
public partial class App : Application
{
    private AppServices? _services;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

        ShutdownMode = ShutdownMode.OnMainWindowClose;

        if (Uninstaller.IsRequested(e.Args))
        {
            Shutdown(Uninstaller.Run(e.Args));
            return;
        }

        try
        {
            _services = AppServices.Create();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Nie można uruchomić aplikacji:\n{ex.Message}",
                AppInfo.Name,
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        LocalizationService.Instance.Initialize(LocalizationService.Parse(_services.Settings.UiLanguage));
        ThemeService.Apply(_services.Settings);

        var startupFiles = e.Args
            .Where(argument => !argument.StartsWith('-') && (File.Exists(argument) || Directory.Exists(argument)))
            .ToList();

        var viewModel = new MainViewModel(_services, startupFiles);
        var window = new MainWindow(viewModel, _services);
        MainWindow = window;
        window.Show();
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _services?.Logger.Error("Nieobsłużony wyjątek interfejsu.", e.Exception);
        e.Handled = true;

        var owner = MainWindow;
        var message = LocalizationService.Instance.F(
                          "Wystąpił nieoczekiwany błąd: {0}\n\nSzczegóły zapisano w dzienniku aplikacji.",
                          e.Exception.Message);
        if (owner is null)
        {
            MessageBox.Show(message, AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        else
        {
            MessageBox.Show(owner, message, AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        var exception = e.ExceptionObject as Exception;
        _services?.Logger.Error("Nieobsłużony wyjątek procesu.", exception);
    }

    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        _services?.Logger.Error("Nieobsłużony wyjątek zadania w tle.", e.Exception);
        e.SetObserved();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            _services?.Dispose();
        }
        catch
        {
            // Zamykanie nie może blokować wyjścia.
        }

        base.OnExit(e);
    }
}
