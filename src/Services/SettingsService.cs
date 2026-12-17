using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using System.Web.Script.Serialization;
using Microsoft.Win32;
using KeyBindStudio.Models;

namespace KeyBindStudio.Services
{
    public class SettingsService
    {
        private const string StartupRegistryKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string StartupValueName = "KeyBindStudio";

        public string DataFolder { get; private set; }
        public string SettingsFilePath { get; private set; }
        public AppSettings Current { get; private set; }
        public List<ExecutionLogEntry> ExecutionLog { get; private set; }

        public event Action SettingsChanged;
        public event Action LogUpdated;

        public SettingsService()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            DataFolder = Path.Combine(appData, "KeyBindStudio");
            if (!Directory.Exists(DataFolder))
            {
                Directory.CreateDirectory(DataFolder);
            }
            SettingsFilePath = Path.Combine(DataFolder, "settings.json");
            ExecutionLog = new List<ExecutionLogEntry>();
            Load();
        }

        public void Load()
        {
            bool isFirstLoad = !File.Exists(SettingsFilePath);
            if (!isFirstLoad)
            {
                try
                {
                    string json = File.ReadAllText(SettingsFilePath, Encoding.UTF8);
                    var serializer = new JavaScriptSerializer();
                    serializer.MaxJsonLength = int.MaxValue;
                    var loaded = serializer.Deserialize<AppSettings>(json);
                    if (loaded != null)
                    {
                        Current = loaded;
                        EnsureNonNullCollections();
                    }
                }
                catch
                {
                    Current = new AppSettings();
                }
            }

            if (Current == null)
            {
                Current = new AppSettings();
            }

            // По умолчанию автозапуск при старте Windows включён — синхронизируем с реестром
            SyncWindowsStartup(Current.RunOnWindowsStartup);
            if (isFirstLoad)
            {
                Save();
            }
        }

        private void EnsureNonNullCollections()
        {
            if (Current.Bindings == null) Current.Bindings = new List<HotkeyBinding>();
            if (Current.CustomActions == null) Current.CustomActions = new List<ActionItem>();
            if (Current.FavoriteActionIds == null) Current.FavoriteActionIds = new List<string>();
            if (Current.Profiles == null || Current.Profiles.Count == 0)
            {
                Current.Profiles = new List<string> { "Основной", "Работа", "Игры" };
            }
            if (string.IsNullOrEmpty(Current.ActiveProfile))
            {
                Current.ActiveProfile = "Основной";
            }
        }

        public void Save()
        {
            try
            {
                if (!Directory.Exists(DataFolder))
                {
                    Directory.CreateDirectory(DataFolder);
                }
                var serializer = new JavaScriptSerializer();
                serializer.MaxJsonLength = int.MaxValue;
                string raw = serializer.Serialize(Current);
                string formatted = PrettyFormatJson(raw);
                File.WriteAllText(SettingsFilePath, formatted, Encoding.UTF8);
                SyncWindowsStartup(Current.RunOnWindowsStartup);
                if (SettingsChanged != null) SettingsChanged();
            }
            catch
            {
            }
        }

        public void ExportToFile(string path)
        {
            var serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = int.MaxValue;
            string raw = serializer.Serialize(Current);
            File.WriteAllText(path, PrettyFormatJson(raw), Encoding.UTF8);
        }

        public bool ImportFromFile(string path, out string error)
        {
            error = "";
            try
            {
                string json = File.ReadAllText(path, Encoding.UTF8);
                var serializer = new JavaScriptSerializer();
                serializer.MaxJsonLength = int.MaxValue;
                var loaded = serializer.Deserialize<AppSettings>(json);
                if (loaded == null)
                {
                    error = "Файл настроек пуст или имеет неверный формат.";
                    return false;
                }
                Current = loaded;
                EnsureNonNullCollections();
                Save();
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public void SyncWindowsStartup(bool enable)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(StartupRegistryKey, true))
                {
                    if (key == null) return;
                    if (enable)
                    {
                        string exePath = Process.GetCurrentProcess().MainModule.FileName;
                        string arg = Current.StartMinimizedToTray ? " --minimized" : " --autostart";
                        key.SetValue(StartupValueName, "\"" + exePath + "\"" + arg);
                    }
                    else
                    {
                        if (key.GetValue(StartupValueName) != null)
                        {
                            key.DeleteValue(StartupValueName, false);
                        }
                    }
                }
            }
            catch
            {
            }
        }

        public void AddLog(string combo, string actionTitle, string resultMsg, bool success)
        {
            var entry = new ExecutionLogEntry
            {
                Timestamp = DateTime.Now.ToString("HH:mm:ss"),
                Combo = combo,
                ActionTitle = actionTitle,
                ResultMessage = resultMsg,
                Success = success
            };
            ExecutionLog.Insert(0, entry);
            if (ExecutionLog.Count > 200)
            {
                ExecutionLog.RemoveAt(ExecutionLog.Count - 1);
            }
            if (LogUpdated != null) LogUpdated();
        }

        public static string PrettyFormatJson(string json)
        {
            if (string.IsNullOrEmpty(json)) return "";
            var sb = new StringBuilder();
            int indent = 0;
            bool inQuotes = false;
            bool escape = false;

            for (int i = 0; i < json.Length; i++)
            {
                char ch = json[i];
                if (escape)
                {
                    sb.Append(ch);
                    escape = false;
                    continue;
                }
                if (ch == '\\')
                {
                    sb.Append(ch);
                    if (inQuotes) escape = true;
                    continue;
                }
                if (ch == '"')
                {
                    inQuotes = !inQuotes;
                    sb.Append(ch);
                    continue;
                }
                if (!inQuotes)
                {
                    if (ch == '{' || ch == '[')
                    {
                        sb.Append(ch);
                        sb.AppendLine();
                        indent++;
                        sb.Append(new string(' ', indent * 2));
                    }
                    else if (ch == '}' || ch == ']')
                    {
                        sb.AppendLine();
                        indent = Math.Max(0, indent - 1);
                        sb.Append(new string(' ', indent * 2));
                        sb.Append(ch);
                    }
                    else if (ch == ',')
                    {
                        sb.Append(ch);
                        sb.AppendLine();
                        sb.Append(new string(' ', indent * 2));
                    }
                    else if (ch == ':')
                    {
                        sb.Append(": ");
                    }
                    else
                    {
                        sb.Append(ch);
                    }
                }
                else
                {
                    sb.Append(ch);
                }
            }
            return sb.ToString();
        }
    }
}
