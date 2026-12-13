using System.Windows;
using System.Windows.Threading;

namespace GestionTiendas.Desktop;

public partial class App : Application
{
    public App()
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
    }

    private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Console.Error.WriteLine($"[WPF Error UI] {e.Exception}");
        MessageBox.Show(
            $"Ocurrió un error inesperado en la interfaz:\n{e.Exception.Message}",
            "Gestión de tiendas",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        e.Handled = true;
    }

    private static void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        Console.Error.WriteLine($"[WPF Error Fatal] {e.ExceptionObject}");
    }
}
