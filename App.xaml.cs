using System.Windows;
using System.Windows.Threading;

namespace FileIndexer;

/// <summary>
/// Глобальный перехватчик необработанных исключений,
/// чтобы программа не падала молча.
/// </summary>
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += (_, args) =>
        {
            MessageBox.Show(
                "Произошла ошибка:\n\n" + args.Exception.Message,
                "FileIndexer — ошибка",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            args.Handled = true; // не завершать приложение
        };

        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex)
            {
                MessageBox.Show(
                    "Критическая ошибка:\n\n" + ex.Message,
                    "FileIndexer",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        };
    }
}