using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Serilog;

namespace MusicOverlay.Services;

public static class CrashReporter
{
    public static void Initialize()
    {
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
        Application.Current.DispatcherUnhandledException += OnDispatcherUnhandledException;
        TaskScheduler.UnobservedTaskException += OnTaskException;
    }

    private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        LogCrash("AppDomain.UnhandledException", e.ExceptionObject as Exception);
    }

    private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        LogCrash("Dispatcher.UnhandledException", e.Exception);
        e.Handled = true;
    }

    private static void OnTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        LogCrash("TaskScheduler.UnobservedTaskException", e.Exception);
    }

    private static void LogCrash(string source, Exception? ex)
    {
        try
        {
            var crashDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs");
            Directory.CreateDirectory(crashDir);

            var crashFile = Path.Combine(crashDir, $"crash-{DateTime.Now:yyyyMMdd-HHmmss}.txt");
            var content = $"=== CRASH REPORT ===\n" +
                         $"Time: {DateTime.Now}\n" +
                         $"Source: {source}\n" +
                         $"Exception: {ex?.ToString()}\n" +
                         $"Stack Trace:\n{ex?.StackTrace}\n";

            File.WriteAllText(crashFile, content);
            Log.Error(ex, "Application crash: {Source}", source);
        }
        catch
        {
        }
    }
}
