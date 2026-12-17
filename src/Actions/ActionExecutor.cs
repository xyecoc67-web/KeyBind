using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using KeyBindStudio.Engine;
using KeyBindStudio.Models;
using KeyBindStudio.Services;

namespace KeyBindStudio.Actions
{
    public partial class ActionExecutor
    {
        private readonly SettingsService _settings;
        private readonly Dispatcher _dispatcher;
        private readonly HashSet<IntPtr> _modifiedWindows;
        private readonly Dictionary<IntPtr, int> _savedStyles;
        private readonly List<DispatcherTimer> _activeTimers;
        private bool _isAwakeActive;

        public event Action<string, string> ShowOsdNotification;
        public event Action<string> AppCommandRequested;

        public ActionExecutor(SettingsService settings, Dispatcher dispatcher)
        {
            _settings = settings;
            _dispatcher = dispatcher;
            _modifiedWindows = new HashSet<IntPtr>();
            _savedStyles = new Dictionary<IntPtr, int>();
            _activeTimers = new List<DispatcherTimer>();
            _isAwakeActive = false;
        }

        public void Execute(ActionItem action, string triggerCombo)
        {
            if (action == null) return;

            string statusMsg = "Выполнено";
            bool ok = true;

            try
            {
                if (action.Kind != ActionKind.BuiltIn)
                {
                    statusMsg = ExecuteCustomAction(action);
                }
                else
                {
                    statusMsg = ExecuteBuiltInPayload(action);
                }
            }
            catch (Exception ex)
            {
                ok = false;
                statusMsg = "Ошибка: " + ex.Message;
            }

            _settings.AddLog(string.IsNullOrEmpty(triggerCombo) ? "Ручной запуск" : triggerCombo, action.Title, statusMsg, ok);

            if (_settings.Current.PlaySoundOnTrigger)
            {
                int hz = Math.Max(200, Math.Min(3000, _settings.Current.SoundToneHz));
                Task.Run(() => { try { Console.Beep(hz, 55); } catch { } });
            }

            if (_settings.Current.ShowOsdOnTrigger && ShowOsdNotification != null)
            {
                ShowOsdNotification(action.Title, statusMsg);
            }
        }

        private string ExecuteCustomAction(ActionItem a)
        {
            switch (a.Kind)
            {
                case ActionKind.LaunchProcess:
                    StartProcess(a.Payload, a.Arguments, a.RunAsAdmin);
                    return "Запущен процесс: " + Path.GetFileName(a.Payload);
                case ActionKind.OpenTarget:
                    StartShellOpen(a.Payload);
                    return "Открыто: " + a.Payload;
                case ActionKind.RunPowerShell:
                    StartProcess("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -Command \"" + (a.Payload ?? "").Replace("\"", "\\\"") + "\"", a.RunAsAdmin);
                    return "Команда PowerShell выполнена";
                case ActionKind.RunCmd:
                    StartProcess("cmd.exe", "/c " + a.Payload, a.RunAsAdmin);
                    return "Команда CMD выполнена";
                case ActionKind.PasteText:
                    PasteSnippetText(a.Payload ?? "");
                    return "Вставлен пользовательский текст";
                case ActionKind.SendKeysMacro:
                    SendKeysMacroString(a.Payload ?? "");
                    return "Отправлен макрос клавиш";
                default:
                    return "Готово";
            }
        }

        private string ExecuteBuiltInPayload(ActionItem action)
        {
            string p = action.Payload ?? "";
            int colon = p.IndexOf(':');
            if (colon <= 0) return "Неизвестная команда";

            string prefix = p.Substring(0, colon);
            string arg = p.Substring(colon + 1);

            switch (prefix)
            {
                case "proc":
                    return RunProcToken(arg, false);
                case "admin_proc":
                    return RunProcToken(arg, true);
                case "open":
                    StartShellOpen(arg);
                    return "Открыто: " + arg;
                case "open_if_exists":
                    if (!Directory.Exists(arg) && !File.Exists(arg))
                        return "Путь не найден на этом ПК: " + arg;
                    StartShellOpen(arg);
                    return "Открыто: " + arg;
                case "special":
                    return OpenSpecialFolder(arg);
                case "cmd_console":
                    StartProcess("cmd.exe", "/k " + arg, false);
                    return "Открыта консоль: " + arg;
                case "admin_cmd":
                    StartProcess("cmd.exe", "/k " + arg, true);
                    return "Запущено от имени Администратора";
                case "builtin":
                    return ExecuteBuiltInToken(arg);
                case "win":
                    return ExecuteWindowToken(arg);
                case "audio":
                    return ExecuteAudioToken(arg);
                case "media":
                    return ExecuteMediaToken(arg);
                case "power":
                    return ExecutePowerToken(arg, action.Title);
                case "display":
                    return ExecuteDisplayToken(arg);
                case "clip":
                    return ExecuteClipboardToken(arg);
                case "net":
                    return ExecuteNetworkToken(arg);
                case "color":
                    return ExecuteColorToken(arg);
                case "mouse":
                    return ExecuteMouseToken(arg);
                case "timer":
                    return ExecuteTimerToken(arg);
                case "web_search":
                    return ExecuteWebSearch(arg);
                case "sendchord":
                    return ExecuteSendChord(arg);
                case "snippet":
                    return ExecuteSnippet(arg);
                case "app":
                    if (AppCommandRequested != null) AppCommandRequested(arg);
                    return "Команда KeyBind Studio выполнена";
                default:
                    return "Выполнено";
            }
        }

        private static string RunProcToken(string arg, bool admin)
        {
            string file = arg;
            string arguments = "";
            int bar = arg.IndexOf('|');
            if (bar > 0)
            {
                file = arg.Substring(0, bar);
                arguments = arg.Substring(bar + 1);
            }
            StartProcess(file, arguments, admin);
            return "Запущено: " + file;
        }

        private static void StartProcess(string file, string args, bool admin)
        {
            var psi = new ProcessStartInfo
            {
                FileName = file,
                Arguments = args ?? "",
                UseShellExecute = true
            };
            if (admin) psi.Verb = "runas";
            Process.Start(psi);
        }

        private static void StartShellOpen(string target)
        {
            var psi = new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = target,
                UseShellExecute = true
            };
            if (target.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                target.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                target.StartsWith("ms-", StringComparison.OrdinalIgnoreCase) ||
                target.StartsWith("windowsdefender:", StringComparison.OrdinalIgnoreCase) ||
                target.EndsWith(".msc", StringComparison.OrdinalIgnoreCase) ||
                target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                psi.FileName = target;
                psi.Arguments = "";
            }
            Process.Start(psi);
        }

        private static string OpenSpecialFolder(string name)
        {
            Environment.SpecialFolder sf;
            if (Enum.TryParse(name, true, out sf))
            {
                string path = Environment.GetFolderPath(sf);
                if (!string.IsNullOrEmpty(path) && Directory.Exists(path))
                {
                    Process.Start("explorer.exe", "\"" + path + "\"");
                    return "Открыта папка: " + path;
                }
            }
            return "Папка недоступна";
        }

        private string ExecuteBuiltInToken(string token)
        {
            switch (token)
            {
                case "restart_explorer":
                    Task.Run(() =>
                    {
                        try
                        {
                            foreach (var p in Process.GetProcessesByName("explorer"))
                            {
                                try { p.Kill(); p.WaitForExit(2000); } catch { }
                            }
                            Thread.Sleep(250);
                            if (Process.GetProcessesByName("explorer").Length == 0)
                            {
                                Process.Start("explorer.exe");
                            }
                        }
                        catch { try { Process.Start("explorer.exe"); } catch { } }
                    });
                    return "Проводник Windows (explorer.exe) перезапущен";

                case "close_explorer_windows":
                    RunHiddenPowerShell("(New-Object -ComObject Shell.Application).Windows() | ForEach-Object { try { $_.Quit() } catch {} }");
                    return "Все открытые окна папок Проводника закрыты";

                case "toggle_file_extensions":
                    {
                        int cur = GetRegDword(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "HideFileExt", 1);
                        int next = cur == 0 ? 1 : 0;
                        SetRegDword(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "HideFileExt", next);
                        Win32Native.SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
                        return next == 0 ? "Расширения файлов теперь ПОКАЗАНЫ" : "Расширения файлов СКРЫТЫ";
                    }

                case "toggle_hidden_files":
                    {
                        int cur = GetRegDword(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Hidden", 2);
                        int next = cur == 1 ? 2 : 1;
                        SetRegDword(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Hidden", next);
                        Win32Native.SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
                        return next == 1 ? "Скрытые файлы и папки ПОКАЗАНЫ" : "Скрытые файлы и папки СКРЫТЫ";
                    }

                case "toggle_super_hidden":
                    {
                        int cur = GetRegDword(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowSuperHidden", 0);
                        int next = cur == 1 ? 0 : 1;
                        SetRegDword(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowSuperHidden", next);
                        Win32Native.SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
                        return next == 1 ? "Защищённые системные файлы ПОКАЗАНЫ" : "Защищённые системные файлы СКРЫТЫ";
                    }

                case "toggle_desktop_icons":
                    {
                        int cur = GetRegDword(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "HideIcons", 0);
                        int next = cur == 1 ? 0 : 1;
                        SetRegDword(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "HideIcons", next);
                        ExecuteBuiltInToken("restart_explorer");
                        return next == 0 ? "Значки Рабочего стола включены" : "Значки Рабочего стола скрыты";
                    }

                case "toggle_clock_seconds":
                    {
                        int cur = GetRegDword(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowSecondsInSystemClock", 0);
                        int next = cur == 1 ? 0 : 1;
                        SetRegDword(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowSecondsInSystemClock", next);
                        return next == 1 ? "Секунды в часах Windows 11 включены" : "Секунды в часах выключены";
                    }

                case "toggle_taskbar_alignment":
                    {
                        int cur = GetRegDword(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarAl", 1);
                        int next = cur == 1 ? 0 : 1;
                        SetRegDword(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarAl", next);
                        return next == 1 ? "Панель задач выровнена ПО ЦЕНТРУ" : "Панель задач выровнена СЛЕВА";
                    }

                case "toggle_explorer_compact":
                    {
                        int cur = GetRegDword(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "UseCompactMode", 0);
                        int next = cur == 1 ? 0 : 1;
                        SetRegDword(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "UseCompactMode", next);
                        Win32Native.SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
                        return next == 1 ? "Компактный режим Проводника включён" : "Стандартный режим Проводника включён";
                    }

                case "toggle_classic_context_menu":
                    {
                        string keyPath = @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32";
                        using (var k = Registry.CurrentUser.OpenSubKey(keyPath))
                        {
                            if (k != null)
                            {
                                Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}", false);
                                ExecuteBuiltInToken("restart_explorer");
                                return "Возвращено современное меню Windows 11";
                            }
                        }
                        using (var created = Registry.CurrentUser.CreateSubKey(keyPath))
                        {
                            if (created != null) created.SetValue("", "");
                        }
                        ExecuteBuiltInToken("restart_explorer");
                        return "Включено полное классическое контекстное меню";
                    }

                case "toggle_taskbar_widgets":
                    {
                        int cur = GetRegDword(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarDa", 1);
                        int next = cur == 1 ? 0 : 1;
                        SetRegDword(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarDa", next);
                        return next == 1 ? "Кнопка «Виджеты» показана" : "Кнопка «Виджеты» скрыта";
                    }

                case "toggle_taskbar_taskview":
                    {
                        int cur = GetRegDword(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowTaskViewButton", 1);
                        int next = cur == 1 ? 0 : 1;
                        SetRegDword(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowTaskViewButton", next);
                        return next == 1 ? "Кнопка «Представление задач» показана" : "Кнопка «Представление задач» скрыта";
                    }

                case "toggle_taskbar_autohide":
                    {
                        using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\StuckRects3", true))
                        {
                            if (k != null)
                            {
                                byte[] settings = k.GetValue("Settings") as byte[];
                                if (settings != null && settings.Length > 8)
                                {
                                    bool autoHide = (settings[8] & 0x01) != 0;
                                    settings[8] = autoHide ? (byte)0x02 : (byte)0x03;
                                    k.SetValue("Settings", settings);
                                    ExecuteBuiltInToken("restart_explorer");
                                    return autoHide ? "Автоскрытие панели задач выключено" : "Автоскрытие панели задач включено";
                                }
                            }
                        }
                        StartShellOpen("ms-settings:taskbar");
                        return "Открыты параметры панели задач";
                    }

                case "empty_recycle_silent":
                    Win32Native.SHEmptyRecycleBin(IntPtr.Zero, null, 0x00000001 | 0x00000002 | 0x00000004);
                    return "Корзина очищена";

                case "empty_recycle_confirm":
                    Win32Native.SHEmptyRecycleBin(IntPtr.Zero, null, 0);
                    return "Запущена очистка Корзины";

                case "refresh_shell":
                    Win32Native.SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
                    return "Оболочка и иконки обновлены";

                case "clear_recent_files":
                    {
                        string recent = Environment.GetFolderPath(Environment.SpecialFolder.Recent);
                        int deleted = DeleteFilesSafe(recent, "*.*");
                        return "Очищена история недавних элементов: " + deleted + " шт.";
                    }

                case "open_run_dialog":
                    RunHiddenPowerShell("(New-Object -ComObject Shell.Application).FileRun()");
                    return "Открыто окно «Выполнить»";

                case "copy_system_specs":
                    {
                        string specs = string.Format("ПК: {0} | ОС: {1} ({2}-бит) | ЦП ядер: {3} | Пользователь: {4}",
                            Environment.MachineName, Environment.OSVersion, Environment.Is64BitOperatingSystem ? "64" : "32",
                            Environment.ProcessorCount, Environment.UserName);
                        Clipboard.SetText(specs);
                        return "Конфигурация скопирована: " + specs;
                    }

                case "clear_thumbcache":
                    {
                        string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Windows\Explorer");
                        int cnt = DeleteFilesSafe(dir, "thumbcache_*.db");
                        return "Удалено кэш-файлов эскизов: " + cnt;
                    }

                case "restart_audio_service":
                    StartProcess("powershell.exe", "-Command \"Restart-Service Audiosrv -Force\"", true);
                    return "Перезапуск службы Windows Audio запущен";

                case "show_current_wifi_password":
                    StartProcess("powershell.exe", "-NoExit -Command \"$ssid = (netsh wlan show interfaces | Select-String '^\\s*SSID\\s*:\\s*(.+)$').Matches.Groups[1].Value.Trim(); if($ssid){ netsh wlan show profile name=\\\"$ssid\\\" key=clear } else { Write-Host 'Wi-Fi не подключён' }\"", false);
                    return "Открыта информация о текущем профиле Wi-Fi";

                case "edit_hosts_admin":
                    StartProcess("notepad.exe", @"C:\Windows\System32\drivers\etc\hosts", true);
                    return "Открыт hosts от имени Администратора";

                case "nslookup_clipboard":
                    {
                        string host = CleanHostFromClipboard();
                        StartProcess("cmd.exe", "/k nslookup " + host, false);
                        return "DNS-проверка для " + host;
                    }

                case "find_port_owner":
                    {
                        string raw = GetClipboardTextSafe().Trim();
                        int port;
                        if (!int.TryParse(raw, out port)) port = 8080;
                        StartProcess("cmd.exe", "/k netstat -ano | findstr :" + port, false);
                        return "Поиск процесса на порту :" + port;
                    }

                case "open_locallow":
                    {
                        string p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @"AppData\LocalLow");
                        if (Directory.Exists(p)) Process.Start("explorer.exe", "\"" + p + "\"");
                        return "Открыта папка AppData\\LocalLow";
                    }

                case "open_temp":
                    Process.Start("explorer.exe", "\"" + Path.GetTempPath() + "\"");
                    return "Открыта папка %TEMP%";

                case "clean_user_temp":
                    return CleanUserTempDirectory();

                case "open_app_data_dir":
                    Process.Start("explorer.exe", "\"" + _settings.DataFolder + "\"");
                    return "Открыта папка данных KeyBind Studio";

                case "create_desktop_note":
                    {
                        string desk = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                        string file = Path.Combine(desk, "Заметка_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + ".txt");
                        File.WriteAllText(file, "Заметка от " + DateTime.Now.ToString("dd.MM.yyyy HH:mm") + Environment.NewLine + Environment.NewLine, Encoding.UTF8);
                        Process.Start("notepad.exe", "\"" + file + "\"");
                        return "Создана заметка на Рабочем столе";
                    }

                case "create_dated_desktop_folder":
                    {
                        string desk = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                        string folder = Path.Combine(desk, DateTime.Now.ToString("yyyy-MM-dd"));
                        if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);
                        Process.Start("explorer.exe", "\"" + folder + "\"");
                        return "Открыта папка " + Path.GetFileName(folder);
                    }

                case "save_clipboard_to_txt":
                    {
                        string txt = GetClipboardTextSafe();
                        if (string.IsNullOrEmpty(txt)) return "В буфере обмена нет текста";
                        string desk = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                        string file = Path.Combine(desk, "Буфер_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + ".txt");
                        File.WriteAllText(file, txt, Encoding.UTF8);
                        return "Текст сохранён: " + Path.GetFileName(file);
                    }

                case "save_clipboard_to_png":
                    {
                        if (!System.Windows.Forms.Clipboard.ContainsImage()) return "В буфере обмена нет изображения";
                        using (var img = System.Windows.Forms.Clipboard.GetImage())
                        {
                            if (img == null) return "Не удалось прочитать изображение";
                            string desk = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                            string file = Path.Combine(desk, "Снимок_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + ".png");
                            img.Save(file, ImageFormat.Png);
                            return "Изображение сохранено: " + Path.GetFileName(file);
                        }
                    }

                case "show_drives_free_space":
                    {
                        var parts = new List<string>();
                        foreach (var d in DriveInfo.GetDrives())
                        {
                            if (!d.IsReady) continue;
                            double freeGb = d.AvailableFreeSpace / (1024.0 * 1024 * 1024);
                            double totalGb = d.TotalSize / (1024.0 * 1024 * 1024);
                            parts.Add(string.Format("{0} свободно {1:0.0} из {2:0.0} ГБ", d.Name, freeGb, totalGb));
                        }
                        return string.Join("  |  ", parts.ToArray());
                    }

                case "open_terminal":
                    try { StartProcess("wt.exe", "", false); }
                    catch { StartProcess("powershell.exe", "", false); }
                    return "Открыт Терминал";

                case "open_terminal_admin":
                    try { StartProcess("wt.exe", "", true); }
                    catch { StartProcess("powershell.exe", "", true); }
                    return "Открыт Терминал (Администратор)";

                case "powershell_at_desktop":
                    {
                        string desk = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                        StartProcess("powershell.exe", "-NoExit -Command \"Set-Location -LiteralPath '" + desk + "'\"", false);
                        return "Открыт PowerShell на Рабочем столе";
                    }

                case "notepad_with_clipboard":
                    {
                        string txt = GetClipboardTextSafe();
                        string tmp = Path.Combine(Path.GetTempPath(), "Черновик_" + DateTime.Now.ToString("HHmmss") + ".txt");
                        File.WriteAllText(tmp, txt ?? "", Encoding.UTF8);
                        Process.Start("notepad.exe", "\"" + tmp + "\"");
                        return "Открыт черновик в Блокноте";
                    }

                case "open_emoji_panel":
                    Win32Native.SendKeyChord(new byte[] { 0x5B }, 0xBE); // Win + .
                    return "Открыта панель эмодзи";

                case "open_voice_typing":
                    Win32Native.SendKeyChord(new byte[] { 0x5B }, (byte)'H'); // Win + H
                    return "Запущен голосовой ввод";

                case "defender_quick_scan":
                    {
                        string mp = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Windows Defender\MpCmdRun.exe");
                        if (File.Exists(mp)) StartProcess(mp, "-Scan -ScanType 1", false);
                        else StartShellOpen("windowsdefender:");
                        return "Запущено быстрое сканирование Защитником Windows";
                    }

                case "magnifier_in":
                    Win32Native.SendKeyChord(new byte[] { 0x5B }, 0xBB);
                    return "Экранная лупа: Увеличение";

                case "magnifier_out":
                    Win32Native.SendKeyChord(new byte[] { 0x5B }, 0xBD);
                    return "Экранная лупа: Уменьшение";

                case "magnifier_close":
                    Win32Native.SendKeyChord(new byte[] { 0x5B }, 0x1B);
                    return "Экранная лупа закрыта";

                case "battery_report":
                    {
                        string outHtml = Path.Combine(Path.GetTempPath(), "battery_report.html");
                        var psi = new ProcessStartInfo("powercfg.exe", "/batteryreport /output \"" + outHtml + "\"")
                        {
                            CreateNoWindow = true,
                            UseShellExecute = false
                        };
                        var p = Process.Start(psi);
                        if (p != null) p.WaitForExit(4000);
                        if (File.Exists(outHtml)) StartShellOpen(outHtml);
                        return "Отчёт о батарее сформирован";
                    }

                case "show_top_ram":
                    {
                        var top = Process.GetProcesses()
                            .OrderByDescending(pr => { try { return pr.WorkingSet64; } catch { return 0L; } })
                            .Take(6)
                            .Select(pr => string.Format("{0}: {1} МБ", pr.ProcessName, pr.WorkingSet64 / (1024 * 1024)))
                            .ToArray();
                        return "ТОП ОЗУ: " + string.Join(", ", top);
                    }

                case "show_uptime_and_ram":
                    {
                        TimeSpan up = TimeSpan.FromMilliseconds(Environment.TickCount & Int32.MaxValue);
                        return string.Format("Система работает: {0} дн. {1} ч. {2} мин. | Процессов: {3}",
                            up.Days, up.Hours, up.Minutes, Process.GetProcesses().Length);
                    }

                case "optimize_ram":
                    {
                        int trimmed = 0;
                        foreach (var pr in Process.GetProcesses())
                        {
                            try
                            {
                                if (Win32Native.EmptyWorkingSet(pr.Handle)) trimmed++;
                            }
                            catch { }
                        }
                        GC.Collect();
                        return "Оптимизированы рабочие наборы ОЗУ для " + trimmed + " процессов";
                    }

                case "kill_not_responding":
                    StartProcess("taskkill.exe", "/F /FI \"STATUS eq NOT RESPONDING\"", false);
                    return "Завершены зависшие процессы (Not Responding)";

                case "restart_search_host":
                    foreach (var p in Process.GetProcessesByName("SearchHost")) { try { p.Kill(); } catch { } }
                    return "Служба окна Поиска Windows перезапущена";

                case "restart_widgets":
                    foreach (var p in Process.GetProcessesByName("Widgets")) { try { p.Kill(); } catch { } }
                    return "Процесс Виджетов Windows 11 перезапущен";

                case "open_vscode":
                    try { StartProcess("code", "", false); return "Запущен VS Code"; }
                    catch { return "VS Code не найден в PATH"; }

                case "open_vscode_clipboard":
                    try
                    {
                        string path = GetClipboardTextSafe().Trim().Trim('"');
                        StartProcess("code", "\"" + path + "\"", false);
                        return "Открыто в VS Code: " + path;
                    }
                    catch { return "Не удалось запустить VS Code"; }

                case "switch_input_lang":
                    Win32Native.SendKeyChord(new byte[] { 0x5B }, 0x20); // Win + Space
                    return "Переключён язык ввода";
            }
            return "Команда выполнена";
        }
    }
}
