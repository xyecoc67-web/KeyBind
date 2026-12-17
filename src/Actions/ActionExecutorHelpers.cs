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
        private string ExecuteWindowToken(string token)
        {
            if (token == "minimize_all")
            {
                RunHiddenPowerShell("(New-Object -ComObject Shell.Application).MinimizeAll()");
                return "Все окна свёрнуты";
            }
            if (token == "restore_all")
            {
                RunHiddenPowerShell("(New-Object -ComObject Shell.Application).UndoMinimizeAll()");
                return "Свёрнутые окна восстановлены";
            }
            if (token == "vdesktop_new")
            {
                Win32Native.SendKeyChord(new byte[] { 0x11, 0x5B }, (byte)'D');
                return "Создан новый виртуальный рабочий стол";
            }
            if (token == "vdesktop_close")
            {
                Win32Native.SendKeyChord(new byte[] { 0x11, 0x5B }, 0x73);
                return "Закрыт виртуальный рабочий стол";
            }
            if (token == "vdesktop_next")
            {
                Win32Native.SendKeyChord(new byte[] { 0x11, 0x5B }, 0x27);
                return "Следующий виртуальный стол";
            }
            if (token == "vdesktop_prev")
            {
                Win32Native.SendKeyChord(new byte[] { 0x11, 0x5B }, 0x25);
                return "Предыдущий виртуальный стол";
            }
            if (token == "task_view")
            {
                Win32Native.SendKeyChord(new byte[] { 0x5B }, 0x09);
                return "Открыто Представление задач";
            }
            if (token == "snap_layouts")
            {
                Win32Native.SendKeyChord(new byte[] { 0x5B }, (byte)'Z');
                return "Открыты макеты прикрепления Windows 11";
            }
            if (token == "reset_all_modified")
            {
                foreach (IntPtr h in _modifiedWindows.ToArray())
                {
                    try
                    {
                        int ex = Win32Native.GetWindowLong(h, Win32Native.GWL_EXSTYLE);
                        ex &= ~Win32Native.WS_EX_TRANSPARENT;
                        Win32Native.SetWindowLong(h, Win32Native.GWL_EXSTYLE, ex | Win32Native.WS_EX_LAYERED);
                        Win32Native.SetLayeredWindowAttributes(h, 0, 255, Win32Native.LWA_ALPHA);
                        Win32Native.SetWindowPos(h, Win32Native.HWND_NOTOPMOST, 0, 0, 0, 0, Win32Native.SWP_NOMOVE | Win32Native.SWP_NOSIZE);
                    }
                    catch { }
                }
                _modifiedWindows.Clear();
                return "Сброшены эффекты всех модифицированных окон";
            }

            IntPtr fg = Win32Native.GetForegroundWindow();
            if (fg == IntPtr.Zero || fg == Win32Native.GetDesktopWindow() || fg == Win32Native.GetShellWindow())
            {
                return "Нет активного окна приложения";
            }

            if (token == "topmost_toggle" || token == "topmost_on" || token == "topmost_off")
            {
                int ex = Win32Native.GetWindowLong(fg, Win32Native.GWL_EXSTYLE);
                bool isTop = (ex & Win32Native.WS_EX_TOPMOST) != 0;
                bool targetTop = token == "topmost_on" ? true : (token == "topmost_off" ? false : !isTop);
                Win32Native.SetWindowPos(fg, targetTop ? Win32Native.HWND_TOPMOST : Win32Native.HWND_NOTOPMOST,
                    0, 0, 0, 0, Win32Native.SWP_NOMOVE | Win32Native.SWP_NOSIZE | Win32Native.SWP_SHOWWINDOW);
                _modifiedWindows.Add(fg);
                return targetTop ? "Окно закреплено ПОВЕРХ ВСЕХ" : "Закрепление «Поверх всех» снято";
            }

            if (token == "close")
            {
                Win32Native.PostMessage(fg, Win32Native.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                return "Отправлен запрос закрытия окна";
            }

            if (token == "kill_process")
            {
                uint pid;
                Win32Native.GetWindowThreadProcessId(fg, out pid);
                if (pid > 0 && pid != Process.GetCurrentProcess().Id)
                {
                    var pr = Process.GetProcessById((int)pid);
                    string name = pr.ProcessName;
                    if (!string.Equals(name, "explorer", StringComparison.OrdinalIgnoreCase))
                    {
                        pr.Kill();
                        return "Завершён процесс: " + name;
                    }
                }
                return "Процесс защищён";
            }

            if (token == "restart_app")
            {
                uint pid;
                Win32Native.GetWindowThreadProcessId(fg, out pid);
                if (pid > 0 && pid != Process.GetCurrentProcess().Id)
                {
                    var pr = Process.GetProcessById((int)pid);
                    string exe = pr.MainModule.FileName;
                    pr.Kill();
                    pr.WaitForExit(2000);
                    StartProcess(exe, "", false);
                    return "Перезапущено: " + Path.GetFileName(exe);
                }
                return "Не удалось перезапустить";
            }

            if (token == "minimize")
            {
                Win32Native.ShowWindow(fg, Win32Native.SW_SHOWMINIMIZED);
                return "Окно свёрнуто";
            }

            if (token == "maximize_toggle")
            {
                bool max = Win32Native.IsZoomed(fg);
                Win32Native.ShowWindow(fg, max ? Win32Native.SW_RESTORE : Win32Native.SW_SHOWMAXIMIZED);
                return max ? "Окно восстановлено" : "Окно развёрнуто на весь экран";
            }

            if (token == "minimize_others")
            {
                Win32Native.SendKeyChord(new byte[] { 0x5B }, 0x24); // Win + Home
                return "Остальные окна свёрнуты";
            }

            var screen = System.Windows.Forms.Screen.FromHandle(fg);
            var wa = screen.WorkingArea;

            if (token == "center")
            {
                Win32Native.ShowWindow(fg, Win32Native.SW_RESTORE);
                Win32Native.RECT r;
                Win32Native.GetWindowRect(fg, out r);
                int w = r.Right - r.Left;
                int h = r.Bottom - r.Top;
                int x = wa.Left + (wa.Width - w) / 2;
                int y = wa.Top + (wa.Height - h) / 2;
                Win32Native.MoveWindow(fg, x, y, w, h, true);
                return "Окно отцентрировано";
            }

            if (token.StartsWith("resize_center:"))
            {
                string[] wh = token.Substring("resize_center:".Length).Split(',');
                int w = Math.Min(wa.Width, int.Parse(wh[0]));
                int h = Math.Min(wa.Height, int.Parse(wh[1]));
                Win32Native.ShowWindow(fg, Win32Native.SW_RESTORE);
                int x = wa.Left + (wa.Width - w) / 2;
                int y = wa.Top + (wa.Height - h) / 2;
                Win32Native.MoveWindow(fg, x, y, w, h, true);
                return string.Format("Размер окна: {0}×{1}", w, h);
            }

            if (token.StartsWith("snap:"))
            {
                string[] parts = token.Substring(5).Split(',');
                double rx = double.Parse(parts[0], CultureInfo.InvariantCulture);
                double ry = double.Parse(parts[1], CultureInfo.InvariantCulture);
                double rw = double.Parse(parts[2], CultureInfo.InvariantCulture);
                double rh = double.Parse(parts[3], CultureInfo.InvariantCulture);
                Win32Native.ShowWindow(fg, Win32Native.SW_RESTORE);
                int x = wa.Left + (int)Math.Round(wa.Width * rx);
                int y = wa.Top + (int)Math.Round(wa.Height * ry);
                int w = (int)Math.Round(wa.Width * rw);
                int h = (int)Math.Round(wa.Height * rh);
                Win32Native.MoveWindow(fg, x, y, w, h, true);
                return "Окно прикреплено к зоне экрана";
            }

            if (token == "next_monitor")
            {
                var all = System.Windows.Forms.Screen.AllScreens;
                if (all.Length < 2) return "Подключён только один монитор";
                int idx = Array.IndexOf(all, screen);
                var nextScreen = all[(idx + 1) % all.Length].WorkingArea;
                Win32Native.ShowWindow(fg, Win32Native.SW_RESTORE);
                Win32Native.RECT r;
                Win32Native.GetWindowRect(fg, out r);
                int w = Math.Min(nextScreen.Width, r.Right - r.Left);
                int h = Math.Min(nextScreen.Height, r.Bottom - r.Top);
                int x = nextScreen.Left + (nextScreen.Width - w) / 2;
                int y = nextScreen.Top + (nextScreen.Height - h) / 2;
                Win32Native.MoveWindow(fg, x, y, w, h, true);
                return "Окно перенесено на следующий монитор";
            }

            if (token.StartsWith("nudge:"))
            {
                string[] d = token.Substring(6).Split(',');
                int dx = int.Parse(d[0]), dy = int.Parse(d[1]), dw = int.Parse(d[2]), dh = int.Parse(d[3]);
                Win32Native.ShowWindow(fg, Win32Native.SW_RESTORE);
                Win32Native.RECT r;
                Win32Native.GetWindowRect(fg, out r);
                int nw = Math.Max(220, (r.Right - r.Left) + dw);
                int nh = Math.Max(140, (r.Bottom - r.Top) + dh);
                Win32Native.MoveWindow(fg, r.Left + dx, r.Top + dy, nw, nh, true);
                return "Положение / размер окна изменены";
            }

            if (token.StartsWith("opacity:"))
            {
                int pct = int.Parse(token.Substring(8));
                SetWindowOpacityPercent(fg, pct);
                return "Непрозрачность окна: " + pct + "%";
            }

            if (token.StartsWith("opacity_delta:"))
            {
                int delta = int.Parse(token.Substring(14));
                int curPct = GetWindowOpacityPercent(fg);
                int next = Math.Max(15, Math.Min(100, curPct + delta));
                SetWindowOpacityPercent(fg, next);
                return "Непрозрачность окна: " + next + "%";
            }

            if (token == "toggle_borderless")
            {
                int style = Win32Native.GetWindowLong(fg, Win32Native.GWL_STYLE);
                if (!_savedStyles.ContainsKey(fg))
                {
                    _savedStyles[fg] = style;
                    int borderless = (int)((uint)style & ~(Win32Native.WS_CAPTION | Win32Native.WS_THICKFRAME));
                    Win32Native.SetWindowLong(fg, Win32Native.GWL_STYLE, borderless);
                    Win32Native.SetWindowPos(fg, IntPtr.Zero, 0, 0, 0, 0,
                        Win32Native.SWP_NOMOVE | Win32Native.SWP_NOSIZE | Win32Native.SWP_NOZORDER | Win32Native.SWP_FRAMECHANGED);
                    return "Безрамочный режим включён";
                }
                else
                {
                    Win32Native.SetWindowLong(fg, Win32Native.GWL_STYLE, _savedStyles[fg]);
                    _savedStyles.Remove(fg);
                    Win32Native.SetWindowPos(fg, IntPtr.Zero, 0, 0, 0, 0,
                        Win32Native.SWP_NOMOVE | Win32Native.SWP_NOSIZE | Win32Native.SWP_NOZORDER | Win32Native.SWP_FRAMECHANGED);
                    return "Рамка окна восстановлена";
                }
            }

            if (token == "toggle_clickthrough")
            {
                // Если уже есть прозрачные для кликов окна — сначала сбрасываем их
                bool restoredAny = false;
                foreach (IntPtr h in _modifiedWindows.ToArray())
                {
                    int exStyle = Win32Native.GetWindowLong(h, Win32Native.GWL_EXSTYLE);
                    if ((exStyle & Win32Native.WS_EX_TRANSPARENT) != 0)
                    {
                        Win32Native.SetWindowLong(h, Win32Native.GWL_EXSTYLE, exStyle & ~Win32Native.WS_EX_TRANSPARENT);
                        Win32Native.SetLayeredWindowAttributes(h, 0, 255, Win32Native.LWA_ALPHA);
                        restoredAny = true;
                    }
                }
                if (restoredAny) return "Режим «Сквозь клики» отключён";

                int ex = Win32Native.GetWindowLong(fg, Win32Native.GWL_EXSTYLE);
                Win32Native.SetWindowLong(fg, Win32Native.GWL_EXSTYLE, ex | Win32Native.WS_EX_LAYERED | Win32Native.WS_EX_TRANSPARENT);
                Win32Native.SetLayeredWindowAttributes(fg, 0, 185, Win32Native.LWA_ALPHA);
                Win32Native.SetWindowPos(fg, Win32Native.HWND_TOPMOST, 0, 0, 0, 0, Win32Native.SWP_NOMOVE | Win32Native.SWP_NOSIZE);
                _modifiedWindows.Add(fg);
                return "Окно пропускает клики мыши (нажмите снова для сброса)";
            }

            if (token == "copy_exe_info" || token == "open_exe_folder")
            {
                uint pid;
                Win32Native.GetWindowThreadProcessId(fg, out pid);
                var sb = new StringBuilder(512);
                Win32Native.GetWindowText(fg, sb, 512);
                var pr = Process.GetProcessById((int)pid);
                string exe = pr.MainModule.FileName;
                if (token == "copy_exe_info")
                {
                    string info = string.Format("Заголовок: {0} | PID: {1} | Путь: {2}", sb, pid, exe);
                    Clipboard.SetText(info);
                    return "Скопировано: " + exe;
                }
                else
                {
                    Process.Start("explorer.exe", "/select,\"" + exe + "\"");
                    return "Открыта папка: " + Path.GetFileName(exe);
                }
            }

            return "Операция с окном выполнена";
        }

        private void SetWindowOpacityPercent(IntPtr hwnd, int pct)
        {
            byte alpha = (byte)Math.Max(30, Math.Min(255, (int)Math.Round(pct * 2.55)));
            int ex = Win32Native.GetWindowLong(hwnd, Win32Native.GWL_EXSTYLE);
            Win32Native.SetWindowLong(hwnd, Win32Native.GWL_EXSTYLE, ex | Win32Native.WS_EX_LAYERED);
            Win32Native.SetLayeredWindowAttributes(hwnd, 0, alpha, Win32Native.LWA_ALPHA);
            _modifiedWindows.Add(hwnd);
        }

        private static int GetWindowOpacityPercent(IntPtr hwnd)
        {
            uint key;
            byte alpha;
            uint flags;
            if (Win32Native.GetLayeredWindowAttributes(hwnd, out key, out alpha, out flags) && alpha > 0)
            {
                return (int)Math.Round(alpha / 2.55);
            }
            return 100;
        }

        private static string ExecuteAudioToken(string token)
        {
            if (token == "mute_toggle")
            {
                bool muted;
                if (CoreAudioHelper.ToggleSystemMute(out muted))
                    return muted ? "Звук системы ВЫКЛЮЧЕН (Mute)" : "Звук системы ВКЛЮЧЁН";
                Win32Native.SendKeyChord(null, 0xAD);
                return "Переключён звук системы";
            }
            if (token.StartsWith("vol_delta:"))
            {
                int d = int.Parse(token.Substring(10));
                int next = CoreAudioHelper.ChangeMasterVolume(d);
                if (next >= 0) return "Громкость системы: " + next + "%";
                Win32Native.SendKeyChord(null, d > 0 ? (byte)0xAF : (byte)0xAE);
                return "Громкость изменена";
            }
            if (token.StartsWith("vol_set:"))
            {
                int p = int.Parse(token.Substring(8));
                CoreAudioHelper.SetMasterVolumePercent(p);
                return "Установлена громкость: " + p + "%";
            }
            if (token == "mic_toggle" || token == "mic_on" || token == "mic_off")
            {
                bool? target = token == "mic_on" ? (bool?)true : (token == "mic_off" ? (bool?)false : null);
                bool mutedNow;
                if (CoreAudioHelper.SetMicMute(target, out mutedNow))
                    return mutedNow ? "Микрофон ОТКЛЮЧЁН (Вас не слышно)" : "Микрофон ВКЛЮЧЁН (Запись активна)";
                return "Устройство микрофона не обнаружено";
            }
            if (token == "show_status")
            {
                int vol = CoreAudioHelper.GetMasterVolumePercent();
                bool micMuted;
                bool hasMic = CoreAudioHelper.GetMicMute(out micMuted);
                return string.Format("Громкость: {0}%  |  Микрофон: {1}",
                    vol >= 0 ? vol.ToString() : "?",
                    hasMic ? (micMuted ? "Выключен (Mute)" : "Включён") : "Н/Д");
            }
            if (token.StartsWith("beep:"))
            {
                int hz = int.Parse(token.Substring(5));
                Task.Run(() => { try { Console.Beep(hz, 180); } catch { } });
                return "Звуковой сигнал " + hz + " Гц";
            }
            return "Аудио-команда выполнена";
        }

        private static string ExecuteMediaToken(string token)
        {
            switch (token)
            {
                case "play_pause": Win32Native.SendKeyChord(null, 0xB3); return "Медиа: Воспроизведение / Пауза";
                case "next": Win32Native.SendKeyChord(null, 0xB0); return "Медиа: Следующий трек";
                case "prev": Win32Native.SendKeyChord(null, 0xB1); return "Медиа: Предыдущий трек";
                case "stop": Win32Native.SendKeyChord(null, 0xB2); return "Медиа: Остановлено";
                default: return "Медиа";
            }
        }

        private string ExecutePowerToken(string token, string title)
        {
            if (_settings.Current.ConfirmBeforePowerActions &&
                (token == "shutdown:0" || token == "reboot" || token == "hibernate" || token == "logoff" || token == "reboot_uefi"))
            {
                var res = MessageBox.Show("Выполнить действие «" + title + "» прямо сейчас?",
                    "KeyBind Studio — Подтверждение питания", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (res != MessageBoxResult.Yes) return "Отменено пользователем";
            }

            if (token == "monitor_off")
            {
                Task.Run(() =>
                {
                    Thread.Sleep(350);
                    Win32Native.PostMessage(new IntPtr(0xFFFF), Win32Native.WM_SYSCOMMAND,
                        new IntPtr(Win32Native.SC_MONITORPOWER), new IntPtr(2));
                });
                return "Монитор выключается...";
            }
            if (token == "lock")
            {
                Win32Native.LockWorkStation();
                return "Компьютер заблокирован";
            }
            if (token == "lock_and_monitor_off")
            {
                Win32Native.LockWorkStation();
                Task.Run(() =>
                {
                    Thread.Sleep(700);
                    Win32Native.PostMessage(new IntPtr(0xFFFF), Win32Native.WM_SYSCOMMAND,
                        new IntPtr(Win32Native.SC_MONITORPOWER), new IntPtr(2));
                });
                return "Компьютер заблокирован, экран погашен";
            }
            if (token == "sleep")
            {
                Win32Native.SetSuspendState(false, false, false);
                return "Переход в режим сна";
            }
            if (token == "hibernate")
            {
                Win32Native.SetSuspendState(true, false, false);
                return "Переход в гибернацию";
            }
            if (token == "shutdown:0")
            {
                StartProcess("shutdown.exe", "/s /t 0", false);
                return "Завершение работы ПК";
            }
            if (token.StartsWith("shutdown_timer:"))
            {
                int sec = int.Parse(token.Substring(15));
                StartProcess("shutdown.exe", "/s /t " + sec, false);
                return "Запланировано выключение через " + (sec / 60) + " мин.";
            }
            if (token == "shutdown_abort")
            {
                StartProcess("shutdown.exe", "/a", false);
                return "Запланированное выключение ПК отменено";
            }
            if (token == "reboot")
            {
                StartProcess("shutdown.exe", "/r /t 0", false);
                return "Перезагрузка ПК";
            }
            if (token == "reboot_uefi")
            {
                StartProcess("shutdown.exe", "/r /fw /t 0", true);
                return "Перезагрузка в BIOS / UEFI";
            }
            if (token == "reboot_recovery")
            {
                StartProcess("shutdown.exe", "/r /o /t 0", false);
                return "Перезагрузка в среду восстановления";
            }
            if (token == "logoff")
            {
                Win32Native.ExitWindowsEx(0, 0);
                return "Выход из учётной записи";
            }
            if (token == "screensaver")
            {
                Win32Native.PostMessage(Win32Native.GetForegroundWindow(), Win32Native.WM_SYSCOMMAND,
                    new IntPtr(Win32Native.SC_SCREENSAVE), IntPtr.Zero);
                return "Запущена экранная заставка";
            }
            if (token == "awake_toggle" || token == "awake_on" || token == "awake_off")
            {
                bool target = token == "awake_on" ? true : (token == "awake_off" ? false : !_isAwakeActive);
                _isAwakeActive = target;
                if (_isAwakeActive)
                {
                    Win32Native.SetThreadExecutionState(Win32Native.ES_CONTINUOUS | Win32Native.ES_SYSTEM_REQUIRED | Win32Native.ES_DISPLAY_REQUIRED);
                    return "Режим «Не спать» АКТИВЕН (ПК и экран не уснут)";
                }
                else
                {
                    Win32Native.SetThreadExecutionState(Win32Native.ES_CONTINUOUS);
                    return "Режим «Не спать» ВЫКЛЮЧЕН (Стандартный сон)";
                }
            }
            if (token.StartsWith("plan:"))
            {
                string guid = token.Substring(5);
                StartProcess("powercfg.exe", "/setactive " + guid, false);
                return "Схема электропитания переключена";
            }
            if (token == "plan_ultimate")
            {
                RunHiddenPowerShell("powercfg -duplicatescheme e9a42b02-d5df-448d-aa00-03f14749eb61 | Out-Null; powercfg /setactive e9a42b02-d5df-448d-aa00-03f14749eb61");
                return "Запрошена схема «Максимальная производительность»";
            }
            return "Команда питания выполнена";
        }

        private string ExecuteDisplayToken(string token)
        {
            if (token.StartsWith("brightness:") || token.StartsWith("brightness_delta:"))
            {
                try
                {
                    var scope = new ManagementScope("root\\WMI");
                    using (var searcher = new ManagementObjectSearcher(scope, new SelectQuery("WmiMonitorBrightnessMethods")))
                    {
                        int target = 80;
                        if (token.StartsWith("brightness:"))
                        {
                            target = int.Parse(token.Substring(11));
                        }
                        else
                        {
                            int delta = int.Parse(token.Substring(17));
                            int cur = 50;
                            using (var bs = new ManagementObjectSearcher(scope, new SelectQuery("WmiMonitorBrightness")))
                            {
                                foreach (ManagementObject mo in bs.Get())
                                {
                                    cur = Convert.ToInt32(mo["CurrentBrightness"]);
                                    break;
                                }
                            }
                            target = Math.Max(5, Math.Min(100, cur + delta));
                        }
                        bool any = false;
                        foreach (ManagementObject m in searcher.Get())
                        {
                            m.InvokeMethod("WmiSetBrightness", new object[] { UInt32.MaxValue, (byte)target });
                            any = true;
                        }
                        return any ? ("Яркость экрана: " + target + "%") : "Внешний монитор не поддерживает WMI-яркость";
                    }
                }
                catch
                {
                    return "Управление WMI-яркостью доступно только на ноутбуках и совместимых дисплеях";
                }
            }

            if (token == "theme_toggle" || token == "theme_dark" || token == "theme_light")
            {
                string key = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
                int cur = GetRegDword(key, "AppsUseLightTheme", 0);
                int light = token == "theme_dark" ? 0 : (token == "theme_light" ? 1 : (cur == 0 ? 1 : 0));
                SetRegDword(key, "AppsUseLightTheme", light);
                SetRegDword(key, "SystemUsesLightTheme", light);
                return light == 0 ? "Включена ТЁМНАЯ тема Windows 11" : "Включена СВЕТЛАЯ тема Windows 11";
            }

            if (token == "transparency_toggle")
            {
                string key = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
                int cur = GetRegDword(key, "EnableTransparency", 1);
                int next = cur == 1 ? 0 : 1;
                SetRegDword(key, "EnableTransparency", next);
                return next == 1 ? "Эффекты прозрачности Windows 11 включены" : "Эффекты прозрачности отключены";
            }

            if (token == "screenshot_full" || token == "screenshot_window")
            {
                Rectangle rect;
                if (token == "screenshot_window")
                {
                    IntPtr fg = Win32Native.GetForegroundWindow();
                    Win32Native.RECT r;
                    if (fg != IntPtr.Zero && Win32Native.GetWindowRect(fg, out r) && (r.Right - r.Left) > 20)
                        rect = new Rectangle(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
                    else
                        rect = System.Windows.Forms.SystemInformation.VirtualScreen;
                }
                else
                {
                    rect = System.Windows.Forms.SystemInformation.VirtualScreen;
                }

                using (var bmp = new Bitmap(rect.Width, rect.Height, PixelFormat.Format32bppArgb))
                {
                    using (var g = Graphics.FromImage(bmp))
                    {
                        g.CopyFromScreen(rect.Left, rect.Top, 0, 0, rect.Size, CopyPixelOperation.SourceCopy);
                    }
                    System.Windows.Forms.Clipboard.SetImage(bmp);
                    string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Screenshots");
                    if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                    string file = Path.Combine(dir, "Снимок_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + ".png");
                    bmp.Save(file, ImageFormat.Png);
                    return "Скриншот в буфере и сохранён: " + Path.GetFileName(file);
                }
            }

            return "Экранная команда выполнена";
        }

        private string ExecuteClipboardToken(string token)
        {
            if (token == "clear") { Clipboard.Clear(); return "Буфер обмена очищен"; }
            if (token == "open_history") { Win32Native.SendKeyChord(new byte[] { 0x5B }, (byte)'V'); return "Открыта история буфера"; }
            if (token == "gen_uuid:lower") { string u = Guid.NewGuid().ToString(); Clipboard.SetText(u); return "UUID в буфере: " + u; }
            if (token == "gen_uuid:upper") { string u = Guid.NewGuid().ToString().ToUpperInvariant(); Clipboard.SetText(u); return "GUID в буфере: " + u; }
            if (token.StartsWith("gen_pass:"))
            {
                int len = int.Parse(token.Substring(9));
                string pw = GenerateSecurePassword(len, false);
                Clipboard.SetText(pw);
                return "Сгенерирован пароль (" + len + " симв.) в буфер";
            }
            if (token.StartsWith("gen_pin:"))
            {
                int len = int.Parse(token.Substring(8));
                string pin = GenerateSecurePassword(len, true);
                Clipboard.SetText(pin);
                return "PIN-код скопирован: " + pin;
            }
            if (token.StartsWith("now:"))
            {
                string val = DateTime.Now.ToString(token.Substring(4));
                Clipboard.SetText(val);
                return "Скопировано: " + val;
            }
            if (token == "unix_time")
            {
                long ts = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds;
                Clipboard.SetText(ts.ToString());
                return "Unix Timestamp: " + ts;
            }

            if (token == "smart_switch_selection")
            {
                Win32Native.SendKeyChord(new byte[] { 0x11 }, (byte)'C');
                Thread.Sleep(90);
                string sel = GetClipboardTextSafe();
                if (string.IsNullOrEmpty(sel)) return "Нет выделенного текста";
                string converted = AutoConvertRuEnLayout(sel);
                Clipboard.SetText(converted);
                Thread.Sleep(40);
                Win32Native.SendKeyChord(new byte[] { 0x11 }, (byte)'V');
                return "Раскладка исправлена: " + TruncatePreview(converted);
            }

            string text = GetClipboardTextSafe();
            if (string.IsNullOrEmpty(text)) return "В буфере обмена нет текста";

            if (token == "paste_plain")
            {
                Clipboard.SetText(text);
                Thread.Sleep(40);
                Win32Native.SendKeyChord(new byte[] { 0x11 }, (byte)'V');
                return "Вставлен чистый текст без форматирования";
            }
            if (token == "type_text")
            {
                Task.Run(() =>
                {
                    Thread.Sleep(250);
                    System.Windows.Forms.SendKeys.SendWait(EscapeSendKeysLiteral(text));
                });
                return "Посимвольный ввод текста...";
            }
            if (token == "open_path_or_url")
            {
                string target = text.Trim().Trim('"');
                StartShellOpen(target);
                return "Открыто из буфера: " + TruncatePreview(target);
            }
            if (token == "stats")
            {
                int chars = text.Length;
                int noSpace = text.Count(c => !char.IsWhiteSpace(c));
                int words = Regex.Matches(text, @"\S+").Count;
                int lines = text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None).Length;
                return string.Format("Символов: {0} (без пробелов: {1}) | Слов: {2} | Строк: {3}", chars, noSpace, words, lines);
            }

            string result = TransformClipboardString(token, text);
            Clipboard.SetText(result);
            return "Буфер обновлён: " + TruncatePreview(result);
        }

        private static string TransformClipboardString(string token, string text)
        {
            string[] lines = text.Replace("\r\n", "\n").Split('\n');
            switch (token)
            {
                case "layout_en_ru": return ConvertLayout(text, true);
                case "layout_ru_en": return ConvertLayout(text, false);
                case "translit_ru_lat": return TransliterateRuToLat(text);
                case "translit_lat_ru": return TransliterateLatToRu(text);
                case "upper": return text.ToUpper();
                case "lower": return text.ToLower();
                case "title_case": return CultureInfo.CurrentCulture.TextInfo.ToTitleCase(text.ToLower());
                case "sentence_case":
                    return Regex.Replace(text.ToLower(), @"(^\s*\p{L}|[.!?]\s+\p{L})", m => m.Value.ToUpper());
                case "invert_case":
                    return new string(text.Select(c => char.IsUpper(c) ? char.ToLower(c) : (char.IsLower(c) ? char.ToUpper(c) : c)).ToArray());
                case "collapse_spaces": return Regex.Replace(text.Trim(), @"[ \t]+", " ");
                case "single_line": return Regex.Replace(text, @"\s+", " ").Trim();
                case "remove_empty_lines": return string.Join(Environment.NewLine, lines.Where(l => !string.IsNullOrWhiteSpace(l)));
                case "dedup_lines": return string.Join(Environment.NewLine, lines.Distinct());
                case "sort_asc": return string.Join(Environment.NewLine, lines.OrderBy(l => l));
                case "sort_desc": return string.Join(Environment.NewLine, lines.OrderByDescending(l => l));
                case "sort_length": return string.Join(Environment.NewLine, lines.OrderBy(l => l.Length));
                case "number_lines": return string.Join(Environment.NewLine, lines.Select((l, i) => (i + 1) + ". " + l));
                case "bullet_lines": return string.Join(Environment.NewLine, lines.Select(l => "• " + l));
                case "md_checklist": return string.Join(Environment.NewLine, lines.Select(l => "- [ ] " + l));
                case "reverse_chars": { char[] arr = text.ToCharArray(); Array.Reverse(arr); return new string(arr); }
                case "reverse_lines": return string.Join(Environment.NewLine, lines.Reverse());
                case "trim_lines": return string.Join(Environment.NewLine, lines.Select(l => l.Trim()));
                case "snake_case": return ToDelimitedWords(text, "_", false);
                case "screaming_snake": return ToDelimitedWords(text, "_", true);
                case "kebab_case": return ToDelimitedWords(text, "-", false);
                case "pascal_case": return ToCamelOrPascal(text, true);
                case "camel_case": return ToCamelOrPascal(text, false);
                case "json_pretty": return SettingsService.PrettyFormatJson(Regex.Replace(text.Trim(), @"\s+(?=([^""]*""[^""]*"")*[^""]*$)", ""));
                case "json_minify": return Regex.Replace(text.Trim(), @"\s+(?=([^""]*""[^""]*"")*[^""]*$)", "");
                case "base64_enc": return Convert.ToBase64String(Encoding.UTF8.GetBytes(text));
                case "base64_dec": return Encoding.UTF8.GetString(Convert.FromBase64String(text.Trim()));
                case "url_enc": return Uri.EscapeDataString(text);
                case "url_dec": return Uri.UnescapeDataString(text);
                case "html_enc": return WebUtility.HtmlEncode(text);
                case "html_dec": return WebUtility.HtmlDecode(text);
                case "slash_forward": return text.Replace('\\', '/');
                case "slash_back": return text.Replace('/', '\\');
                case "slash_double": return text.Replace("\\", "\\\\");
                case "wrap_codeblock": return "```" + Environment.NewLine + text + Environment.NewLine + "```";
                case "extract_urls": return ExtractMatches(text, @"https?://[^\s""'<>]+");
                case "extract_emails": return ExtractMatches(text, @"[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}");
                case "extract_ips": return ExtractMatches(text, @"\b(?:\d{1,3}\.){3}\d{1,3}\b");
                case "digits_only": return new string(text.Where(char.IsDigit).ToArray());
                case "hash_sha256":
                    using (var sha = SHA256.Create())
                        return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-", "").ToLowerInvariant();
                case "hash_md5":
                    using (var md5 = MD5.Create())
                        return BitConverter.ToString(md5.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-", "").ToLowerInvariant();
                case "eval_math":
                    {
                        var dt = new DataTable();
                        object val = dt.Compute(text.Replace(',', '.'), "");
                        return Convert.ToString(val, CultureInfo.InvariantCulture);
                    }
            }
            if (token.StartsWith("wrap:"))
            {
                string[] lr = token.Substring(5).Split(',');
                string left = lr[0].Trim();
                string right = lr.Length > 1 ? lr[1].Trim() : left;
                return left + text + right;
            }
            return text;
        }

        private static string ExecuteNetworkToken(string token)
        {
            if (token == "flush_dns")
            {
                var psi = new ProcessStartInfo("ipconfig.exe", "/flushdns") { CreateNoWindow = true, UseShellExecute = false };
                var p = Process.Start(psi);
                if (p != null) p.WaitForExit(3000);
                return "DNS-кэш Windows успешно очищен";
            }
            if (token == "copy_local_ip")
            {
                string ip = NetworkInterface.GetAllNetworkInterfaces()
                    .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                    .SelectMany(n => n.GetIPProperties().UnicastAddresses)
                    .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork)
                    .Select(a => a.Address.ToString())
                    .FirstOrDefault() ?? "127.0.0.1";
                Clipboard.SetText(ip);
                return "Локальный IPv4 скопирован: " + ip;
            }
            if (token == "copy_public_ip")
            {
                using (var wc = new WebClient())
                {
                    string ip = wc.DownloadString("https://api.ipify.org").Trim();
                    Clipboard.SetText(ip);
                    return "Внешний IP скопирован: " + ip;
                }
            }
            if (token == "copy_mac")
            {
                var nic = NetworkInterface.GetAllNetworkInterfaces()
                    .FirstOrDefault(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback);
                string mac = nic != null ? string.Join(":", nic.GetPhysicalAddress().GetAddressBytes().Select(b => b.ToString("X2"))) : "Н/Д";
                Clipboard.SetText(mac);
                return "MAC-адрес скопирован: " + mac;
            }
            if (token == "copy_gateway" || token == "open_gateway")
            {
                string gw = NetworkInterface.GetAllNetworkInterfaces()
                    .Where(n => n.OperationalStatus == OperationalStatus.Up)
                    .SelectMany(n => n.GetIPProperties().GatewayAddresses)
                    .Where(g => g.Address.AddressFamily == AddressFamily.InterNetwork)
                    .Select(g => g.Address.ToString())
                    .FirstOrDefault() ?? "192.168.1.1";
                if (token == "copy_gateway") { Clipboard.SetText(gw); return "Шлюз роутера: " + gw; }
                StartShellOpen("http://" + gw);
                return "Открыта панель роутера http://" + gw;
            }
            if (token == "copy_hostname")
            {
                string hn = Dns.GetHostName();
                Clipboard.SetText(hn);
                return "Имя ПК скопировано: " + hn;
            }
            if (token.StartsWith("ping:") || token == "ping_clipboard")
            {
                string host = token == "ping_clipboard" ? CleanHostFromClipboard() : token.Substring(5);
                using (var ping = new Ping())
                {
                    var reply = ping.Send(host, 2000);
                    if (reply != null && reply.Status == IPStatus.Success)
                        return string.Format("Пинг до {0}: {1} мс (Онлайн)", host, reply.RoundtripTime);
                    return "Хост " + host + " не отвечает";
                }
            }
            return "Сетевая команда выполнена";
        }

        private static string ExecuteColorToken(string token)
        {
            Win32Native.POINT pt;
            Win32Native.GetCursorPos(out pt);
            if (token == "pick_coords")
            {
                string pos = pt.X + ", " + pt.Y;
                Clipboard.SetText(pos);
                return "Координаты курсора: " + pos;
            }
            using (var bmp = new Bitmap(1, 1, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.CopyFromScreen(pt.X, pt.Y, 0, 0, new System.Drawing.Size(1, 1));
                }
                Color c = bmp.GetPixel(0, 0);
                string res = token == "pick_hex"
                    ? string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B)
                    : string.Format("rgb({0}, {1}, {2})", c.R, c.G, c.B);
                Clipboard.SetText(res);
                return "Цвет под курсором скопирован: " + res;
            }
        }

        private static string ExecuteMouseToken(string token)
        {
            if (token == "center")
            {
                var b = System.Windows.Forms.Screen.PrimaryScreen.Bounds;
                Win32Native.SetCursorPos(b.Left + b.Width / 2, b.Top + b.Height / 2);
                return "Курсор в центре экрана";
            }
            if (token == "hide_corner")
            {
                var b = System.Windows.Forms.Screen.PrimaryScreen.Bounds;
                Win32Native.SetCursorPos(b.Right - 2, b.Bottom - 2);
                return "Курсор спрятан в угол экрана";
            }
            if (token == "left_click")
            {
                Win32Native.mouse_event(Win32Native.MOUSEEVENTF_LEFTDOWN | Win32Native.MOUSEEVENTF_LEFTUP, 0, 0, 0, UIntPtr.Zero);
                return "Левый клик мыши";
            }
            if (token == "double_click")
            {
                Win32Native.mouse_event(Win32Native.MOUSEEVENTF_LEFTDOWN | Win32Native.MOUSEEVENTF_LEFTUP, 0, 0, 0, UIntPtr.Zero);
                Thread.Sleep(35);
                Win32Native.mouse_event(Win32Native.MOUSEEVENTF_LEFTDOWN | Win32Native.MOUSEEVENTF_LEFTUP, 0, 0, 0, UIntPtr.Zero);
                return "Двойной клик мыши";
            }
            if (token == "right_click")
            {
                Win32Native.mouse_event(Win32Native.MOUSEEVENTF_RIGHTDOWN | Win32Native.MOUSEEVENTF_RIGHTUP, 0, 0, 0, UIntPtr.Zero);
                return "Правый клик мыши";
            }
            if (token.StartsWith("wheel:"))
            {
                int delta = int.Parse(token.Substring(6));
                Win32Native.mouse_event(Win32Native.MOUSEEVENTF_WHEEL, 0, 0, delta, UIntPtr.Zero);
                return delta > 0 ? "Прокрутка вверх" : "Прокрутка вниз";
            }
            return "Готово";
        }

        private string ExecuteTimerToken(string token)
        {
            if (token == "cancel_all")
            {
                int cnt = _activeTimers.Count;
                foreach (var t in _activeTimers) t.Stop();
                _activeTimers.Clear();
                return "Остановлено активных таймеров: " + cnt;
            }
            if (token.StartsWith("start:"))
            {
                int mins = int.Parse(token.Substring(6));
                var timer = new DispatcherTimer(DispatcherPriority.Normal, _dispatcher);
                timer.Interval = TimeSpan.FromMinutes(mins);
                timer.Tick += (s, e) =>
                {
                    timer.Stop();
                    _activeTimers.Remove(timer);
                    Task.Run(() =>
                    {
                        try { Console.Beep(784, 160); Console.Beep(988, 220); } catch { }
                    });
                    if (ShowOsdNotification != null)
                    {
                        ShowOsdNotification("Таймер завершён!", "Прошло запланированное время: " + mins + " мин.");
                    }
                };
                _activeTimers.Add(timer);
                timer.Start();
                return "Запущен таймер на " + mins + " мин.";
            }
            return "Таймер";
        }

        private static string ExecuteWebSearch(string baseUrl)
        {
            string q = GetClipboardTextSafe().Trim();
            if (string.IsNullOrEmpty(q))
            {
                Uri u = new Uri(baseUrl);
                StartShellOpen(u.Scheme + "://" + u.Host);
                return "Буфер пуст — открыт сайт " + u.Host;
            }
            StartShellOpen(baseUrl + Uri.EscapeDataString(q));
            return "Поиск в браузере: " + TruncatePreview(q);
        }

        private static string ExecuteSendChord(string spec)
        {
            string[] parts = spec.Split('|');
            var mods = new List<byte>();
            foreach (string m in parts[0].Split(','))
            {
                string u = m.Trim().ToUpperInvariant();
                if (u == "CTRL") mods.Add(0x11);
                else if (u == "SHIFT") mods.Add(0x10);
                else if (u == "ALT") mods.Add(0x12);
                else if (u == "WIN") mods.Add(0x5B);
            }
            byte key = 0;
            if (parts.Length > 1)
            {
                string k = parts[1].Trim().ToUpperInvariant();
                if (k.Length == 1) key = (byte)k[0];
                else if (k == "ESC") key = 0x1B;
                else if (k == "F5") key = 0x74;
            }
            Task.Run(() =>
            {
                Thread.Sleep(80);
                Win32Native.SendKeyChord(mods.ToArray(), key);
            });
            return "Отправлена комбинация: " + spec.Replace("|", "+");
        }

        private string ExecuteSnippet(string which)
        {
            string val = "";
            if (which == "email") val = _settings.Current.UserEmailSnippet;
            else if (which == "phone") val = _settings.Current.UserPhoneSnippet;
            else if (which == "1") val = _settings.Current.CustomSnippet1;
            else if (which == "2") val = _settings.Current.CustomSnippet2;
            else if (which == "3") val = _settings.Current.CustomSnippet3;
            if (string.IsNullOrEmpty(val)) return "Шаблон пуст — заполните его в разделе «Настройки»";
            PasteSnippetText(val);
            return "Вставлен шаблон: " + TruncatePreview(val);
        }

        private static void PasteSnippetText(string text)
        {
            Clipboard.SetText(text);
            Task.Run(() =>
            {
                Thread.Sleep(70);
                Win32Native.SendKeyChord(new byte[] { 0x11 }, (byte)'V');
            });
        }

        private static void SendKeysMacroString(string macro)
        {
            Task.Run(() =>
            {
                Thread.Sleep(100);
                try { System.Windows.Forms.SendKeys.SendWait(macro); } catch { }
            });
        }

        // --- Вспомогательные функции ---

        private static int GetRegDword(string subKey, string valueName, int defaultVal)
        {
            using (var k = Registry.CurrentUser.OpenSubKey(subKey, false))
            {
                if (k == null) return defaultVal;
                object v = k.GetValue(valueName);
                return v != null ? Convert.ToInt32(v) : defaultVal;
            }
        }

        private static void SetRegDword(string subKey, string valueName, int val)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(subKey))
            {
                if (k != null) k.SetValue(valueName, val, RegistryValueKind.DWord);
            }
        }

        private static void RunHiddenPowerShell(string script)
        {
            Task.Run(() =>
            {
                try
                {
                    var psi = new ProcessStartInfo("powershell.exe", "-NoProfile -WindowStyle Hidden -Command \"" + script + "\"")
                    {
                        CreateNoWindow = true,
                        UseShellExecute = false
                    };
                    Process.Start(psi);
                }
                catch { }
            });
        }

        private static int DeleteFilesSafe(string dir, string pattern)
        {
            if (!Directory.Exists(dir)) return 0;
            int cnt = 0;
            foreach (string f in Directory.GetFiles(dir, pattern))
            {
                try { File.Delete(f); cnt++; } catch { }
            }
            return cnt;
        }

        private static string CleanUserTempDirectory()
        {
            string temp = Path.GetTempPath();
            long bytesFreed = 0;
            int deleted = 0;
            foreach (string f in Directory.GetFiles(temp))
            {
                try
                {
                    long len = new FileInfo(f).Length;
                    File.Delete(f);
                    bytesFreed += len;
                    deleted++;
                }
                catch { }
            }
            return string.Format("Очищено файлов в %TEMP%: {0} ({1:0.0} МБ)", deleted, bytesFreed / (1024.0 * 1024.0));
        }

        private static string GetClipboardTextSafe()
        {
            try { return Clipboard.ContainsText() ? Clipboard.GetText() : ""; }
            catch { return ""; }
        }

        private static string CleanHostFromClipboard()
        {
            string raw = GetClipboardTextSafe().Trim();
            if (string.IsNullOrEmpty(raw)) return "8.8.8.8";
            Uri u;
            if (Uri.TryCreate(raw, UriKind.Absolute, out u) && !string.IsNullOrEmpty(u.Host)) return u.Host;
            return Regex.Replace(raw, @"[^a-zA-Z0-9.\-]", "");
        }

        private static string TruncatePreview(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            string oneLine = s.Replace("\r", " ").Replace("\n", " ").Trim();
            return oneLine.Length > 48 ? oneLine.Substring(0, 48) + "..." : oneLine;
        }

        private static string EscapeSendKeysLiteral(string s)
        {
            var sb = new StringBuilder(s.Length + 16);
            foreach (char c in s)
            {
                if ("+^%~(){}[]".IndexOf(c) >= 0) sb.Append('{').Append(c).Append('}');
                else if (c == '\r') continue;
                else if (c == '\n') sb.Append("{ENTER}");
                else sb.Append(c);
            }
            return sb.ToString();
        }

        private const string LayoutEn = "`qwertyuiop[]asdfghjkl;'zxcvbnm,./~QWERTYUIOP{}ASDFGHJKL:\"ZXCVBNM<>?@#$^&";
        private const string LayoutRu = "ёйцукенгшщзхъфывапролджэячсмитьбю.ЁЙЦУКЕНГШЩЗХЪФЫВАПРОЛДЖЭЯЧСМИТЬБЮ,\"№;:?";

        private static string ConvertLayout(string input, bool enToRu)
        {
            string src = enToRu ? LayoutEn : LayoutRu;
            string dst = enToRu ? LayoutRu : LayoutEn;
            var sb = new StringBuilder(input.Length);
            foreach (char ch in input)
            {
                int idx = src.IndexOf(ch);
                sb.Append(idx >= 0 ? dst[idx] : ch);
            }
            return sb.ToString();
        }

        private static string AutoConvertRuEnLayout(string input)
        {
            int ruCount = input.Count(c => (c >= 'а' && c <= 'я') || (c >= 'А' && c <= 'Я') || c == 'ё' || c == 'Ё');
            int enCount = input.Count(c => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z'));
            return enCount >= ruCount ? ConvertLayout(input, true) : ConvertLayout(input, false);
        }

        private static string TransliterateRuToLat(string s)
        {
            var map = new Dictionary<char, string>
            {
                {'а',"a"},{'б',"b"},{'в',"v"},{'г',"g"},{'д',"d"},{'е',"e"},{'ё',"yo"},{'ж',"zh"},{'з',"z"},
                {'и',"i"},{'й',"y"},{'к',"k"},{'л',"l"},{'м',"m"},{'н',"n"},{'о',"o"},{'п',"p"},{'р',"r"},
                {'с',"s"},{'т',"t"},{'у',"u"},{'ф',"f"},{'х',"kh"},{'ц',"ts"},{'ч',"ch"},{'ш',"sh"},{'щ',"shch"},
                {'ъ',""},{'ы',"y"},{'ь',""},{'э',"e"},{'ю',"yu"},{'я',"ya"}
            };
            var sb = new StringBuilder();
            foreach (char c in s)
            {
                char low = char.ToLowerInvariant(c);
                string rep;
                if (map.TryGetValue(low, out rep))
                {
                    if (char.IsUpper(c) && rep.Length > 0)
                        sb.Append(char.ToUpperInvariant(rep[0]) + rep.Substring(1));
                    else sb.Append(rep);
                }
                else sb.Append(c);
            }
            return sb.ToString();
        }

        private static string TransliterateLatToRu(string s)
        {
            string r = s.Replace("shch", "щ").Replace("yo", "ё").Replace("zh", "ж").Replace("kh", "х")
                        .Replace("ts", "ц").Replace("ch", "ч").Replace("sh", "ш").Replace("yu", "ю").Replace("ya", "я");
            const string lat = "abvgdezijklmnoprstufy";
            const string cyr = "абвгдезийклмнопрстуфы";
            var sb = new StringBuilder();
            foreach (char c in r)
            {
                int idx = lat.IndexOf(char.ToLowerInvariant(c));
                if (idx >= 0) sb.Append(char.IsUpper(c) ? char.ToUpperInvariant(cyr[idx]) : cyr[idx]);
                else sb.Append(c);
            }
            return sb.ToString();
        }

        private static string[] SplitWords(string text)
        {
            string spaced = Regex.Replace(text, @"([a-zа-я])([A-ZА-Я])", "$1 $2");
            return Regex.Split(spaced, @"[^a-zA-Zа-яА-Я0-9]+").Where(w => w.Length > 0).ToArray();
        }

        private static string ToDelimitedWords(string text, string sep, bool upper)
        {
            var words = SplitWords(text).Select(w => upper ? w.ToUpperInvariant() : w.ToLowerInvariant());
            return string.Join(sep, words);
        }

        private static string ToCamelOrPascal(string text, bool pascal)
        {
            var words = SplitWords(text);
            if (words.Length == 0) return "";
            var sb = new StringBuilder();
            for (int i = 0; i < words.Length; i++)
            {
                string w = words[i].ToLowerInvariant();
                if (i == 0 && !pascal) sb.Append(w);
                else sb.Append(char.ToUpperInvariant(w[0]) + w.Substring(1));
            }
            return sb.ToString();
        }

        private static string ExtractMatches(string text, string pattern)
        {
            var list = new List<string>();
            foreach (Match m in Regex.Matches(text, pattern))
            {
                if (!list.Contains(m.Value)) list.Add(m.Value);
            }
            return list.Count > 0 ? string.Join(Environment.NewLine, list) : "Совпадений не найдено";
        }

        private static string GenerateSecurePassword(int length, bool digitsOnly)
        {
            const string digits = "0123456789";
            const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789!@#$%&*-_";
            string alphabet = digitsOnly ? digits : chars;
            byte[] buf = new byte[length];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(buf);
            var sb = new StringBuilder(length);
            for (int i = 0; i < length; i++) sb.Append(alphabet[buf[i] % alphabet.Length]);
            return sb.ToString();
        }
    }
}
