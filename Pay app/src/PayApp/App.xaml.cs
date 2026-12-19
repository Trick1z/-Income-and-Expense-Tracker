using System.Windows;
using System.Windows.Threading;

namespace PayApp;

public partial class App : Application
{
    public App()
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show(
            $"เกิดข้อผิดพลาดในระบบ:\n{e.Exception.Message}",
            "PayApp — แจ้งเตือนข้อผิดพลาด",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        e.Handled = true;
    }

    private void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception ex)
        {
            MessageBox.Show(
                $"เกิดข้อผิดพลาดร้ายแรง:\n{ex.Message}",
                "PayApp — แจ้งเตือนข้อผิดพลาด",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }
}
