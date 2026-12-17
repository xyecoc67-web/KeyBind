using System;
using System.Collections.Generic;

namespace KeyBindStudio.Models
{
    [Flags]
    public enum HotkeyModifiers : uint
    {
        None = 0x0000,
        Alt = 0x0001,
        Control = 0x0002,
        Shift = 0x0004,
        Win = 0x0008,
        NoRepeat = 0x4000
    }

    public enum ActionKind
    {
        BuiltIn,
        LaunchProcess,
        OpenTarget,
        RunPowerShell,
        RunCmd,
        PasteText,
        SendKeysMacro
    }

    public class ActionItem
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public string Category { get; set; }
        public string Keywords { get; set; }
        public ActionKind Kind { get; set; }
        public string Payload { get; set; }
        public string Arguments { get; set; }
        public bool RunAsAdmin { get; set; }
        public bool IsCustom { get; set; }

        public ActionItem()
        {
            Id = "";
            Title = "";
            Description = "";
            Category = "Проводник и Система";
            Keywords = "";
            Kind = ActionKind.BuiltIn;
            Payload = "";
            Arguments = "";
            RunAsAdmin = false;
            IsCustom = false;
        }
    }

    public class HotkeyBinding
    {
        public string Id { get; set; }
        public string ProfileName { get; set; }
        public string ActionId { get; set; }
        public string ActionTitleSnapshot { get; set; }
        public string ActionCategorySnapshot { get; set; }
        public uint Modifiers { get; set; }
        public int VirtualKey { get; set; }
        public bool IsEnabled { get; set; }
        public string CreatedAt { get; set; }
        public string LastTriggeredAt { get; set; }
        public int TriggerCount { get; set; }

        public HotkeyBinding()
        {
            Id = Guid.NewGuid().ToString("N");
            ProfileName = "Основной";
            ActionId = "";
            ActionTitleSnapshot = "";
            ActionCategorySnapshot = "";
            Modifiers = 0;
            VirtualKey = 0;
            IsEnabled = true;
            CreatedAt = DateTime.Now.ToString("dd.MM.yyyy HH:mm");
            LastTriggeredAt = "Никогда";
            TriggerCount = 0;
        }

        public string GetDisplayCombo()
        {
            return KeyNames.FormatCombo((HotkeyModifiers)Modifiers, VirtualKey);
        }
    }

    public class ExecutionLogEntry
    {
        public string Timestamp { get; set; }
        public string Combo { get; set; }
        public string ActionTitle { get; set; }
        public string ResultMessage { get; set; }
        public bool Success { get; set; }

        public ExecutionLogEntry()
        {
            Timestamp = DateTime.Now.ToString("HH:mm:ss");
            Combo = "";
            ActionTitle = "";
            ResultMessage = "";
            Success = true;
        }
    }

    public class AppSettings
    {
        // Автозапуск и системный трей (включены по умолчанию согласно ТЗ)
        public bool RunOnWindowsStartup { get; set; }
        public bool StartMinimizedToTray { get; set; }
        public bool MinimizeToTrayOnClose { get; set; }
        public bool MinimizeToTrayOnMinimize { get; set; }
        public bool ShowTrayBalloonOnFirstHide { get; set; }

        // Движок горячих клавиш
        public bool GlobalHotkeysEnabled { get; set; }
        public bool PauseInFullscreenApps { get; set; }
        public bool ProbeSystemHotkeys { get; set; }
        public bool ProtectStandardShortcuts { get; set; }
        public bool AllowSingleAlphanumericKeys { get; set; }
        public bool InstantBindOnKeyPress { get; set; }
        public int TriggerCooldownMs { get; set; }

        // Оповещения и обратная связь
        public bool ShowOsdOnTrigger { get; set; }
        public int OsdDurationMs { get; set; }
        public string OsdPosition { get; set; }
        public bool PlaySoundOnTrigger { get; set; }
        public int SoundToneHz { get; set; }

        // Виртуальная клавиатура и интерфейс
        public bool ShowCyrillicSublabels { get; set; }
        public bool HighlightPhysicalKeysLive { get; set; }
        public bool ShowNumpadOnVirtualKeyboard { get; set; }
        public bool ConfirmBeforePowerActions { get; set; }

        // Профили и сниппеты пользователя
        public string ActiveProfile { get; set; }
        public List<string> Profiles { get; set; }
        public string UserEmailSnippet { get; set; }
        public string UserPhoneSnippet { get; set; }
        public string CustomSnippet1 { get; set; }
        public string CustomSnippet2 { get; set; }
        public string CustomSnippet3 { get; set; }

        // Данные пользователя
        public List<HotkeyBinding> Bindings { get; set; }
        public List<ActionItem> CustomActions { get; set; }
        public List<string> FavoriteActionIds { get; set; }

        public AppSettings()
        {
            RunOnWindowsStartup = true;
            StartMinimizedToTray = false;
            MinimizeToTrayOnClose = true;
            MinimizeToTrayOnMinimize = false;
            ShowTrayBalloonOnFirstHide = true;

            GlobalHotkeysEnabled = true;
            PauseInFullscreenApps = false;
            ProbeSystemHotkeys = true;
            ProtectStandardShortcuts = true;
            AllowSingleAlphanumericKeys = false;
            InstantBindOnKeyPress = true;
            TriggerCooldownMs = 180;

            ShowOsdOnTrigger = true;
            OsdDurationMs = 1700;
            OsdPosition = "BottomRight";
            PlaySoundOnTrigger = false;
            SoundToneHz = 660;

            ShowCyrillicSublabels = true;
            HighlightPhysicalKeysLive = true;
            ShowNumpadOnVirtualKeyboard = true;
            ConfirmBeforePowerActions = true;

            ActiveProfile = "Основной";
            Profiles = new List<string> { "Основной", "Работа", "Игры" };
            UserEmailSnippet = "user@example.com";
            UserPhoneSnippet = "+7 (900) 000-00-00";
            CustomSnippet1 = "С уважением,";
            CustomSnippet2 = "";
            CustomSnippet3 = "";

            Bindings = new List<HotkeyBinding>();
            CustomActions = new List<ActionItem>();
            FavoriteActionIds = new List<string>();
        }
    }

    public static class KeyNames
    {
        private static readonly Dictionary<int, string> Names = BuildNames();
        private static readonly Dictionary<int, string> RuSublabels = BuildRuSublabels();

        private static Dictionary<int, string> BuildNames()
        {
            var d = new Dictionary<int, string>();
            d[0x08] = "Backspace";
            d[0x09] = "Tab";
            d[0x0C] = "Clear";
            d[0x0D] = "Enter";
            d[0x13] = "Pause";
            d[0x14] = "CapsLock";
            d[0x1B] = "Esc";
            d[0x20] = "Space";
            d[0x21] = "PgUp";
            d[0x22] = "PgDn";
            d[0x23] = "End";
            d[0x24] = "Home";
            d[0x25] = "Left";
            d[0x26] = "Up";
            d[0x27] = "Right";
            d[0x28] = "Down";
            d[0x2C] = "PrtSc";
            d[0x2D] = "Insert";
            d[0x2E] = "Delete";
            d[0x5D] = "Apps";

            for (int c = '0'; c <= '9'; c++) d[c] = ((char)c).ToString();
            for (int c = 'A'; c <= 'Z'; c++) d[c] = ((char)c).ToString();

            for (int i = 0; i <= 9; i++) d[0x60 + i] = "Num" + i;
            d[0x6A] = "Num*";
            d[0x6B] = "Num+";
            d[0x6D] = "Num-";
            d[0x6E] = "Num.";
            d[0x6F] = "Num/";
            d[0x90] = "NumLock";
            d[0x91] = "ScrollLock";

            for (int f = 1; f <= 24; f++) d[0x70 + f - 1] = "F" + f;

            d[0xBA] = ";";
            d[0xBB] = "=";
            d[0xBC] = ",";
            d[0xBD] = "-";
            d[0xBE] = ".";
            d[0xBF] = "/";
            d[0xC0] = "`";
            d[0xDB] = "[";
            d[0xDC] = "\\";
            d[0xDD] = "]";
            d[0xDE] = "'";

            d[0xAD] = "VolMute";
            d[0xAE] = "VolDown";
            d[0xAF] = "VolUp";
            d[0xB0] = "MediaNext";
            d[0xB1] = "MediaPrev";
            d[0xB2] = "MediaStop";
            d[0xB3] = "MediaPlay";
            return d;
        }

        private static Dictionary<int, string> BuildRuSublabels()
        {
            var r = new Dictionary<int, string>();
            r['Q'] = "Й"; r['W'] = "Ц"; r['E'] = "У"; r['R'] = "К"; r['T'] = "Е";
            r['Y'] = "Н"; r['U'] = "Г"; r['I'] = "Ш"; r['O'] = "Щ"; r['P'] = "З";
            r[0xDB] = "Х"; r[0xDD] = "Ъ";
            r['A'] = "Ф"; r['S'] = "Ы"; r['D'] = "В"; r['F'] = "А"; r['G'] = "П";
            r['H'] = "Р"; r['J'] = "О"; r['K'] = "Л"; r['L'] = "Д";
            r[0xBA] = "Ж"; r[0xDE] = "Э";
            r['Z'] = "Я"; r['X'] = "Ч"; r['C'] = "С"; r['V'] = "М"; r['B'] = "И";
            r['N'] = "Т"; r['M'] = "Ь"; r[0xBC] = "Б"; r[0xBE] = "Ю"; r[0xBF] = ".";
            r[0xC0] = "Ё";
            return r;
        }

        public static bool IsModifierVk(int vk)
        {
            return vk == 0x10 || vk == 0x11 || vk == 0x12 ||
                   vk == 0xA0 || vk == 0xA1 || vk == 0xA2 || vk == 0xA3 ||
                   vk == 0xA4 || vk == 0xA5 || vk == 0x5B || vk == 0x5C;
        }

        public static bool IsAlphanumericOrTypingVk(int vk)
        {
            if (vk >= '0' && vk <= '9') return true;
            if (vk >= 'A' && vk <= 'Z') return true;
            if (vk == 0x20 || vk == 0x08 || vk == 0x09 || vk == 0x0D || vk == 0x1B || vk == 0x14) return true;
            if (vk >= 0xBA && vk <= 0xC0) return true;
            if (vk >= 0xDB && vk <= 0xDE) return true;
            if (vk >= 0x25 && vk <= 0x28) return true;
            return false;
        }

        public static string GetKeyName(int vk)
        {
            string name;
            if (Names.TryGetValue(vk, out name)) return name;
            return "VK_" + vk.ToString("X2");
        }

        public static string GetRuSublabel(int vk)
        {
            string ru;
            if (RuSublabels.TryGetValue(vk, out ru)) return ru;
            return "";
        }

        public static string FormatCombo(HotkeyModifiers mods, int vk)
        {
            var parts = new List<string>();
            if ((mods & HotkeyModifiers.Control) != 0) parts.Add("Ctrl");
            if ((mods & HotkeyModifiers.Shift) != 0) parts.Add("Shift");
            if ((mods & HotkeyModifiers.Alt) != 0) parts.Add("Alt");
            if ((mods & HotkeyModifiers.Win) != 0) parts.Add("Win");
            if (vk > 0 && !IsModifierVk(vk))
            {
                parts.Add(GetKeyName(vk));
            }
            return parts.Count > 0 ? string.Join(" + ", parts.ToArray()) : "Не задано";
        }
    }
}
