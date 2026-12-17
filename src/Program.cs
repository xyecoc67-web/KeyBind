using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using KeyBindStudio.Actions;
using KeyBindStudio.Engine;
using KeyBindStudio.Services;
using KeyBindStudio.UI;

[assembly: AssemblyTitle("KeyBind Studio")]
[assembly: AssemblyDescription("Менеджер глобальных комбинаций клавиш Windows 11 (630+ функций)")]
[assembly: AssemblyCompany("KeyBind Studio")]
[assembly: AssemblyProduct("KeyBind Studio")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace KeyBindStudio
{
    public static class Program
    {
        private const string SingleInstanceMutexName = "Local\\KeyBindStudio_SingleInstance_Mutex_v1";
        private const string ActivateEventName = "Local\\KeyBindStudio_ActivateWindow_Event_v1";

        [STAThread]
        public static void Main(string[] args)
        {
            bool createdNew;
            using (var mutex = new Mutex(true, SingleInstanceMutexName, out createdNew))
            {
                if (!createdNew)
                {
                    // Если программа уже работает в трее — сигнализируем ей показать главное окно
                    try
                    {
                        using (var ev = EventWaitHandle.OpenExisting(ActivateEventName))
                        {
                            ev.Set();
                        }
                    }
                    catch { }
                    return;
                }

                var app = new Application
                {
                    ShutdownMode = ShutdownMode.OnExplicitShutdown
                };
                app.Resources.MergedDictionaries.Add(Theme.BuildGlobalResources());

                var settings = new SettingsService();
                var hotkeyManager = new HotkeyManager(settings);
                var executor = new ActionExecutor(settings, app.Dispatcher);
                var tray = new TrayManager(settings, hotkeyManager);
                var mainWindow = new MainWindow(settings, hotkeyManager, executor, tray);

                // Фоновый слушатель повторного запуска ярлыка (разворачивает окно из трея)
                var activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEventName);
                var wakeThread = new Thread(() =>
                {
                    while (true)
                    {
                        activateEvent.WaitOne();
                        app.Dispatcher.BeginInvoke(new Action(() => mainWindow.RestoreFromTray()));
                    }
                });
                wakeThread.IsBackground = true;
                wakeThread.Start();

                bool startHidden = (args != null && args.Any(a =>
                    string.Equals(a, "--minimized", StringComparison.OrdinalIgnoreCase) ||
                    (string.Equals(a, "--autostart", StringComparison.OrdinalIgnoreCase) && settings.Current.StartMinimizedToTray)));

                if (startHidden)
                {
                    // Инициализируем HWND для глобального приёма WM_HOTKEY без показа окна на экране
                    mainWindow.WindowStartupLocation = WindowStartupLocation.Manual;
                    mainWindow.Left = -20000;
                    mainWindow.Top = -20000;
                    mainWindow.ShowInTaskbar = false;
                    mainWindow.Show();
                    mainWindow.Hide();
                    mainWindow.ShowInTaskbar = true;
                    mainWindow.Left = (SystemParameters.WorkArea.Width - mainWindow.Width) / 2;
                    mainWindow.Top = (SystemParameters.WorkArea.Height - mainWindow.Height) / 2;
                }
                else
                {
                    mainWindow.Show();
                }

                if (args != null && args.Length >= 2 && args[0] == "--export-screenshots")
                {
                    string outDir = args[1];
                    mainWindow.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ContextIdle, new Action(() =>
                    {
                        mainWindow.ExportDiagnosticScreenshots(outDir);
                        mainWindow.RequestRealExit();
                    }));
                }

                app.Run();
            }
        }
    }
}
