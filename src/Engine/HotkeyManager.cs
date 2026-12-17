using System;
using System.Collections.Generic;
using System.Windows.Interop;
using KeyBindStudio.Models;
using KeyBindStudio.Services;

namespace KeyBindStudio.Engine
{
    public enum KeyAvailabilityState
    {
        Free,
        OccupiedByApp,
        OccupiedBySystem,
        ProtectedStandard,
        ModifierKey
    }

    public class KeyAvailabilityInfo
    {
        public KeyAvailabilityState State { get; set; }
        public string OccupiedReason { get; set; }
        public HotkeyBinding MatchingBinding { get; set; }

        public bool IsFree
        {
            get { return State == KeyAvailabilityState.Free; }
        }
    }

    public class HotkeyManager : IDisposable
    {
        private const int ProbeHotkeyId = 0x7FFF;
        private readonly SettingsService _settings;
        private IntPtr _hwnd;
        private HwndSource _hwndSource;
        private readonly Dictionary<int, HotkeyBinding> _registeredById;
        private readonly Dictionary<string, DateTime> _lastTriggeredMap;
        private int _nextId;

        public event Action<HotkeyBinding> HotkeyTriggered;
        public event Action RegistrationStateChanged;

        public bool IsTemporarilySuspended { get; set; }

        public HotkeyManager(SettingsService settings)
        {
            _settings = settings;
            _registeredById = new Dictionary<int, HotkeyBinding>();
            _lastTriggeredMap = new Dictionary<string, DateTime>();
            _nextId = 100;
            IsTemporarilySuspended = false;
        }

        public void AttachWindow(IntPtr hwnd)
        {
            _hwnd = hwnd;
            _hwndSource = HwndSource.FromHwnd(hwnd);
            if (_hwndSource != null)
            {
                _hwndSource.AddHook(WndProc);
            }
            ReloadAllBindings();
        }

        public void ReloadAllBindings()
        {
            UnregisterAll();
            if (_hwnd == IntPtr.Zero) return;

            if (!_settings.Current.GlobalHotkeysEnabled)
            {
                if (RegistrationStateChanged != null) RegistrationStateChanged();
                return;
            }

            string activeProfile = _settings.Current.ActiveProfile;
            foreach (var binding in _settings.Current.Bindings)
            {
                if (!binding.IsEnabled) continue;
                if (!string.IsNullOrEmpty(binding.ProfileName) &&
                    !string.Equals(binding.ProfileName, activeProfile, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                if (binding.VirtualKey <= 0) continue;

                int id = _nextId++;
                if (_nextId > 0x7000) _nextId = 100;

                uint flags = binding.Modifiers | (uint)HotkeyModifiers.NoRepeat;
                bool ok = Win32Native.RegisterHotKey(_hwnd, id, flags, (uint)binding.VirtualKey);
                if (ok)
                {
                    _registeredById[id] = binding;
                }
            }

            if (RegistrationStateChanged != null) RegistrationStateChanged();
        }

        public void UnregisterAll()
        {
            if (_hwnd != IntPtr.Zero)
            {
                foreach (int id in _registeredById.Keys)
                {
                    Win32Native.UnregisterHotKey(_hwnd, id);
                }
            }
            _registeredById.Clear();
        }

        public int ActiveRegisteredCount
        {
            get { return _registeredById.Count; }
        }

        public KeyAvailabilityInfo CheckKeyAvailability(HotkeyModifiers mods, int vk)
        {
            var info = new KeyAvailabilityInfo();

            if (KeyNames.IsModifierVk(vk))
            {
                info.State = KeyAvailabilityState.ModifierKey;
                info.OccupiedReason = "Клавиша-модификатор (зажмите или переключите для создания комбинации)";
                return info;
            }

            uint cleanMods = (uint)(mods & (HotkeyModifiers.Control | HotkeyModifiers.Alt | HotkeyModifiers.Shift | HotkeyModifiers.Win));

            // 1. Проверяем, не назначена ли уже эта комбинация в активном профиле KeyBind Studio
            string activeProfile = _settings.Current.ActiveProfile;
            foreach (var b in _settings.Current.Bindings)
            {
                if (!b.IsEnabled) continue;
                if (!string.IsNullOrEmpty(b.ProfileName) &&
                    !string.Equals(b.ProfileName, activeProfile, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                if (b.Modifiers == cleanMods && b.VirtualKey == vk)
                {
                    info.State = KeyAvailabilityState.OccupiedByApp;
                    info.MatchingBinding = b;
                    info.OccupiedReason = "Занято в KeyBind Studio: " + b.ActionTitleSnapshot;
                    return info;
                }
            }

            // 2. Защита одиночных буквенно-цифровых клавиш без модификаторов (чтобы не блокировать обычный набор текста)
            if (cleanMods == 0 && !_settings.Current.AllowSingleAlphanumericKeys && KeyNames.IsAlphanumericOrTypingVk(vk))
            {
                info.State = KeyAvailabilityState.ProtectedStandard;
                info.OccupiedReason = "Занято для набора текста (добавьте Ctrl / Alt / Shift / Win или разрешите одиночные клавиши в Настройках)";
                return info;
            }

            // 3. Также Shift + буква/цифра/символ без Ctrl/Alt/Win — это заглавные буквы и знаки препинания
            if (cleanMods == (uint)HotkeyModifiers.Shift && !_settings.Current.AllowSingleAlphanumericKeys && KeyNames.IsAlphanumericOrTypingVk(vk))
            {
                info.State = KeyAvailabilityState.ProtectedStandard;
                info.OccupiedReason = "Занято для ввода заглавных букв и символов (добавьте Ctrl, Alt или Win)";
                return info;
            }

            // 4. Защита критических системных и стандартных комбинаций редактирования
            string sysReason;
            if (IsReservedOrProtectedShortcut((HotkeyModifiers)cleanMods, vk, _settings.Current.ProtectStandardShortcuts, out sysReason))
            {
                info.State = KeyAvailabilityState.OccupiedBySystem;
                info.OccupiedReason = sysReason;
                return info;
            }

            // 5. Реальная живая проверка через ядро Windows 11 (RegisterHotKey + UnregisterHotKey)
            if (_settings.Current.ProbeSystemHotkeys && _hwnd != IntPtr.Zero)
            {
                uint probeFlags = cleanMods | (uint)HotkeyModifiers.NoRepeat;
                bool canRegister = Win32Native.RegisterHotKey(_hwnd, ProbeHotkeyId, probeFlags, (uint)vk);
                if (canRegister)
                {
                    Win32Native.UnregisterHotKey(_hwnd, ProbeHotkeyId);
                }
                else
                {
                    info.State = KeyAvailabilityState.OccupiedBySystem;
                    info.OccupiedReason = "Занято системой Windows 11 или другим запущенным приложением";
                    return info;
                }
            }

            info.State = KeyAvailabilityState.Free;
            info.OccupiedReason = "Свободно — можно назначить";
            return info;
        }

        private static bool IsReservedOrProtectedShortcut(HotkeyModifiers mods, int vk, bool protectEditing, out string reason)
        {
            reason = "";
            // Жёстко зарезервированные комбинации ядра Windows
            if (mods == (HotkeyModifiers.Control | HotkeyModifiers.Alt) && vk == 0x2E) // Ctrl+Alt+Del
            {
                reason = "Зарезервировано системой Windows (Экран безопасности)";
                return true;
            }
            if (mods == HotkeyModifiers.Win && vk == 'L')
            {
                reason = "Зарезервировано системой Windows (Блокировка экрана)";
                return true;
            }
            if (mods == HotkeyModifiers.Alt && vk == 0x09) // Alt+Tab
            {
                reason = "Зарезервировано системой Windows (Переключение окон)";
                return true;
            }
            if (mods == (HotkeyModifiers.Control | HotkeyModifiers.Shift) && vk == 0x1B) // Ctrl+Shift+Esc
            {
                reason = "Зарезервировано системой Windows (Диспетчер задач)";
                return true;
            }

            if (protectEditing)
            {
                if (mods == HotkeyModifiers.Control)
                {
                    if (vk == 'C') { reason = "Защищено: стандартное копирование (Ctrl + C)"; return true; }
                    if (vk == 'V') { reason = "Защищено: стандартная вставка (Ctrl + V)"; return true; }
                    if (vk == 'X') { reason = "Защищено: стандартное вырезание (Ctrl + X)"; return true; }
                    if (vk == 'Z') { reason = "Защищено: отмена действия (Ctrl + Z)"; return true; }
                    if (vk == 'A') { reason = "Защищено: выделить всё (Ctrl + A)"; return true; }
                    if (vk == 'S') { reason = "Защищено: сохранение (Ctrl + S)"; return true; }
                }
                if (mods == HotkeyModifiers.Alt && vk == 0x73) // Alt+F4
                {
                    reason = "Защищено: закрытие активного окна (Alt + F4)";
                    return true;
                }
            }
            return false;
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == Win32Native.WM_HOTKEY && !IsTemporarilySuspended)
            {
                int id = wParam.ToInt32();
                HotkeyBinding binding;
                if (_registeredById.TryGetValue(id, out binding))
                {
                    handled = true;

                    // Авто-пауза в полноэкранных играх/приложениях (кроме самой команды паузы/показа окна)
                    if (_settings.Current.PauseInFullscreenApps &&
                        binding.ActionId != "app_toggle_global_hotkeys" &&
                        binding.ActionId != "app_toggle_window" &&
                        Win32Native.IsForegroundFullscreen())
                    {
                        return IntPtr.Zero;
                    }

                    // Защита от дребезга / повторного срабатывания (cooldown)
                    int cooldown = Math.Max(0, _settings.Current.TriggerCooldownMs);
                    if (cooldown > 0)
                    {
                        DateTime prev;
                        if (_lastTriggeredMap.TryGetValue(binding.Id, out prev))
                        {
                            if ((DateTime.UtcNow - prev).TotalMilliseconds < cooldown)
                            {
                                return IntPtr.Zero;
                            }
                        }
                        _lastTriggeredMap[binding.Id] = DateTime.UtcNow;
                    }

                    if (HotkeyTriggered != null)
                    {
                        HotkeyTriggered(binding);
                    }
                }
            }
            return IntPtr.Zero;
        }

        public void Dispose()
        {
            UnregisterAll();
            if (_hwndSource != null)
            {
                _hwndSource.RemoveHook(WndProc);
                _hwndSource = null;
            }
        }
    }
}
