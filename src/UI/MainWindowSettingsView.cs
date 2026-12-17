using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using KeyBindStudio.Models;

namespace KeyBindStudio.UI
{
    public partial class MainWindow
    {
        private CheckBox _setRunOnStartup;
        private CheckBox _setStartMinimized;
        private CheckBox _setMinOnClose;
        private CheckBox _setMinOnMin;
        private CheckBox _setTrayBalloon;

        private CheckBox _setGlobalEnabled;
        private CheckBox _setFullscreenPause;
        private CheckBox _setSystemProbe;
        private CheckBox _setProtectStd;
        private CheckBox _setAllowSingle;
        private CheckBox _setInstantBind;
        private CheckBox _setConfirmPower;

        private CheckBox _setShowRuLabels;
        private CheckBox _setShowNumpad;
        private CheckBox _setLiveKeyHighlight;
        private CheckBox _setShowOsd;
        private CheckBox _setPlaySound;

        private TextBox _snipEmailBox;
        private TextBox _snipPhoneBox;
        private TextBox _snip1Box;
        private TextBox _snip2Box;
        private TextBox _snip3Box;
        private TextBox _newProfileBox;

        private StackPanel _profilesButtonsWrap;
        private StackPanel _cooldownButtonsWrap;
        private StackPanel _osdPosButtonsWrap;
        private StackPanel _osdDurButtonsWrap;
        private StackPanel _logListPanel;

        private bool _suppressSettingsCallbacks;

        private ScrollViewer BuildSettingsView()
        {
            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            var mainStack = new StackPanel { Margin = new Thickness(0, 0, 6, 16) };

            var twoCols = new Grid();
            twoCols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            twoCols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            twoCols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var leftCol = new StackPanel();
            var rightCol = new StackPanel();

            // --- КАРТОЧКА 1: Автозапуск Windows 11 и Системный трей ---
            var cardStartup = CreateSettingsSectionCard("Автозапуск Windows 11 и Системный трей",
                "По умолчанию программа запускается при входе в систему и сворачивается в трей при закрытии окна, чтобы горячие клавиши работали всегда.");
            var spStartup = (StackPanel)cardStartup.Child;

            _setRunOnStartup = AddSettingToggle(spStartup, "Запускать автоматически при загрузке Windows 11", () =>
            {
                _settings.Current.RunOnWindowsStartup = _setRunOnStartup.IsChecked == true;
                _settings.Save();
            });
            _setStartMinimized = AddSettingToggle(spStartup, "Запускать при старте системы сразу свёрнутой в трей", () =>
            {
                _settings.Current.StartMinimizedToTray = _setStartMinimized.IsChecked == true;
                _settings.Save();
            });
            _setMinOnClose = AddSettingToggle(spStartup, "Сворачивать в системный трей при нажатии на крестик (✕)", () =>
            {
                _settings.Current.MinimizeToTrayOnClose = _setMinOnClose.IsChecked == true;
                _settings.Save();
            });
            _setMinOnMin = AddSettingToggle(spStartup, "Прятать иконку с панели задач в трей при обычном сворачивании", () =>
            {
                _settings.Current.MinimizeToTrayOnMinimize = _setMinOnMin.IsChecked == true;
                _settings.Save();
            });
            _setTrayBalloon = AddSettingToggle(spStartup, "Показывать подсказку в трее при первом сворачивании", () =>
            {
                _settings.Current.ShowTrayBalloonOnFirstHide = _setTrayBalloon.IsChecked == true;
                _settings.Save();
            });
            leftCol.Children.Add(cardStartup);

            // --- КАРТОЧКА 2: Движок горячих клавиш и Защита от конфликтов ---
            var cardEngine = CreateSettingsSectionCard("Движок комбинаций и Контроль занятости клавиш",
                "Тонкая настройка перехвата, игрового режима и проверки свободных комбинаций через ядро Windows 11.");
            var spEngine = (StackPanel)cardEngine.Child;

            _setGlobalEnabled = AddSettingToggle(spEngine, "Глобальный перехват активных комбинаций включён", () =>
            {
                _settings.Current.GlobalHotkeysEnabled = _setGlobalEnabled.IsChecked == true;
                _masterGlobalSwitch.IsChecked = _settings.Current.GlobalHotkeysEnabled;
                _settings.Save();
                _hotkeyManager.ReloadAllBindings();
            });
            _setFullscreenPause = AddSettingToggle(spEngine, "Игровой режим: не срабатывать поверх полноэкранных игр и кино", () =>
            {
                _settings.Current.PauseInFullscreenApps = _setFullscreenPause.IsChecked == true;
                _settings.Save();
            });
            _setSystemProbe = AddSettingToggle(spEngine, "Проверять реальную занятость комбинаций системой и другими программами (Win32 Probe)", () =>
            {
                _settings.Current.ProbeSystemHotkeys = _setSystemProbe.IsChecked == true;
                _settings.Save();
                _embeddedKeyboard.RefreshAvailabilityColors();
                _fullKeyboard.RefreshAvailabilityColors();
            });
            _setProtectStd = AddSettingToggle(spEngine, "Защищать базовые комбинации редактирования (Ctrl+C/V/X/Z/A/S, Alt+F4)", () =>
            {
                _settings.Current.ProtectStandardShortcuts = _setProtectStd.IsChecked == true;
                _settings.Save();
                _embeddedKeyboard.RefreshAvailabilityColors();
                _fullKeyboard.RefreshAvailabilityColors();
            });
            _setAllowSingle = AddSettingToggle(spEngine, "Разрешить назначение одиночных букв и цифр без модификаторов", () =>
            {
                _settings.Current.AllowSingleAlphanumericKeys = _setAllowSingle.IsChecked == true;
                _settings.Save();
                _embeddedKeyboard.RefreshAvailabilityColors();
                _fullKeyboard.RefreshAvailabilityColors();
            });
            _setInstantBind = AddSettingToggle(spEngine, "Мгновенно назначать комбинацию в «Активные» одним нажатием", () =>
            {
                _settings.Current.InstantBindOnKeyPress = _setInstantBind.IsChecked == true;
                _instantBindCheck.IsChecked = _settings.Current.InstantBindOnKeyPress;
                _settings.Save();
            });
            _setConfirmPower = AddSettingToggle(spEngine, "Запрашивать подтверждение перед выключением / перезагрузкой ПК", () =>
            {
                _settings.Current.ConfirmBeforePowerActions = _setConfirmPower.IsChecked == true;
                _settings.Save();
            });

            spEngine.Children.Add(new TextBlock
            {
                Text = "Анти-дребезг (защита от двойного нажатия):",
                Foreground = Theme.TextSecondary,
                FontSize = 12.5,
                Margin = new Thickness(0, 10, 0, 6)
            });
            _cooldownButtonsWrap = new StackPanel { Orientation = Orientation.Horizontal };
            spEngine.Children.Add(_cooldownButtonsWrap);

            leftCol.Children.Add(cardEngine);

            // --- КАРТОЧКА 3: Виртуальная клавиатура и Экранные уведомления (OSD) ---
            var cardUi = CreateSettingsSectionCard("Виртуальная клавиатура и Уведомления (OSD)",
                "Настройка отображения раскладки, звука и всплывающего индикатора выполнения функций.");
            var spUi = (StackPanel)cardUi.Child;

            _setShowRuLabels = AddSettingToggle(spUi, "Показывать русские буквы (ЙЦУКЕН) на клавишах виртуальной клавиатуры", () =>
            {
                _settings.Current.ShowCyrillicSublabels = _setShowRuLabels.IsChecked == true;
                _settings.Save();
                _embeddedKeyboard.RefreshAvailabilityColors();
                _fullKeyboard.RefreshAvailabilityColors();
            });
            _setShowNumpad = AddSettingToggle(spUi, "Отображать цифровой блок Numpad на виртуальной клавиатуре", () =>
            {
                _settings.Current.ShowNumpadOnVirtualKeyboard = _setShowNumpad.IsChecked == true;
                _settings.Save();
                _embeddedKeyboard.RebuildKeyboardLayout();
                _embeddedKeyboard.RefreshAvailabilityColors();
                _fullKeyboard.RebuildKeyboardLayout();
                _fullKeyboard.RefreshAvailabilityColors();
            });
            _setLiveKeyHighlight = AddSettingToggle(spUi, "Подсвечивать белым контуром физически нажимаемые клавиши", () =>
            {
                _settings.Current.HighlightPhysicalKeysLive = _setLiveKeyHighlight.IsChecked == true;
                _settings.Save();
            });
            _setShowOsd = AddSettingToggle(spUi, "Показывать компактное OSD-уведомление при срабатывании комбинации", () =>
            {
                _settings.Current.ShowOsdOnTrigger = _setShowOsd.IsChecked == true;
                _settings.Save();
            });
            _setPlaySound = AddSettingToggle(spUi, "Воспроизводить короткий звуковой отклик при выполнении действия", () =>
            {
                _settings.Current.PlaySoundOnTrigger = _setPlaySound.IsChecked == true;
                _settings.Save();
            });

            spUi.Children.Add(new TextBlock
            {
                Text = "Позиция всплывающего OSD-уведомления на экране:",
                Foreground = Theme.TextSecondary,
                FontSize = 12.5,
                Margin = new Thickness(0, 10, 0, 6)
            });
            _osdPosButtonsWrap = new StackPanel { Orientation = Orientation.Horizontal };
            spUi.Children.Add(_osdPosButtonsWrap);

            spUi.Children.Add(new TextBlock
            {
                Text = "Длительность показа OSD:",
                Foreground = Theme.TextSecondary,
                FontSize = 12.5,
                Margin = new Thickness(0, 10, 0, 6)
            });
            _osdDurButtonsWrap = new StackPanel { Orientation = Orientation.Horizontal };
            spUi.Children.Add(_osdDurButtonsWrap);

            rightCol.Children.Add(cardUi);

            // --- КАРТОЧКА 4: Профили, Шаблоны текста и Импорт / Экспорт ---
            var cardProfiles = CreateSettingsSectionCard("Профили, Шаблоны автозаполнения и Бэкап",
                "Переключайте наборы биндов для работы и игр, настройте быстрые фразы и резервное копирование.");
            var spProf = (StackPanel)cardProfiles.Child;

            spProf.Children.Add(new TextBlock
            {
                Text = "Активный профиль комбинаций:",
                Foreground = Theme.TextSecondary,
                FontSize = 12.5,
                Margin = new Thickness(0, 2, 0, 6)
            });
            _profilesButtonsWrap = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            spProf.Children.Add(_profilesButtonsWrap);

            var addProfGrid = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            addProfGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            addProfGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _newProfileBox = new TextBox { Style = (Style)Application.Current.Resources["DarkTextBox"] };
            Grid.SetColumn(_newProfileBox, 0);
            addProfGrid.Children.Add(_newProfileBox);

            var createProfBtn = Theme.CreateSecondaryButton("Создать профиль", (s, e) =>
            {
                string name = (_newProfileBox.Text ?? "").Trim();
                if (name.Length > 0)
                {
                    _newProfileBox.Text = "";
                    SetActiveProfile(name);
                }
            });
            createProfBtn.Margin = new Thickness(8, 0, 0, 0);
            Grid.SetColumn(createProfBtn, 1);
            addProfGrid.Children.Add(createProfBtn);
            spProf.Children.Add(addProfGrid);

            _snipEmailBox = AddSnippetField(spProf, "Шаблон вашего Email:", v => { _settings.Current.UserEmailSnippet = v; _settings.Save(); });
            _snipPhoneBox = AddSnippetField(spProf, "Шаблон Телефона:", v => { _settings.Current.UserPhoneSnippet = v; _settings.Save(); });
            _snip1Box = AddSnippetField(spProf, "Быстрый текстовый шаблон №1:", v => { _settings.Current.CustomSnippet1 = v; _settings.Save(); });
            _snip2Box = AddSnippetField(spProf, "Быстрый текстовый шаблон №2:", v => { _settings.Current.CustomSnippet2 = v; _settings.Save(); });
            _snip3Box = AddSnippetField(spProf, "Быстрый текстовый шаблон №3:", v => { _settings.Current.CustomSnippet3 = v; _settings.Save(); });

            var backupRow = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
            var expBtn = Theme.CreatePrimaryButton("Экспорт настроек (.json)", (s, e) =>
            {
                var dlg = new SaveFileDialog
                {
                    Filter = "Файл конфигурации JSON (*.json)|*.json",
                    FileName = "KeyBindStudio_Settings.json"
                };
                if (dlg.ShowDialog(this) == true)
                {
                    _settings.ExportToFile(dlg.FileName);
                    _osdWindow.ShowToast("Экспорт выполнен", dlg.FileName, 1800, _settings.Current.OsdPosition);
                }
            });
            expBtn.Margin = new Thickness(0, 0, 8, 8);

            var impBtn = Theme.CreateSecondaryButton("Импорт настроек", (s, e) =>
            {
                var dlg = new OpenFileDialog { Filter = "Файл конфигурации JSON (*.json)|*.json" };
                if (dlg.ShowDialog(this) == true)
                {
                    string err;
                    if (_settings.ImportFromFile(dlg.FileName, out err))
                    {
                        RebuildMergedActionsList();
                        _hotkeyManager.ReloadAllBindings();
                        RefreshCategoryStrip();
                        RefreshActionsList();
                        RefreshActiveBindingsTab();
                        RefreshSettingsUiValues();
                        _osdWindow.ShowToast("Настройки импортированы", "Все комбинации загружены", 1800, _settings.Current.OsdPosition);
                    }
                    else
                    {
                        MessageBox.Show(this, "Ошибка чтения файла: " + err, "Импорт", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                }
            });
            impBtn.Margin = new Thickness(0, 0, 8, 8);

            var openCfgFolderBtn = Theme.CreateSecondaryButton("Папка конфига", (s, e) =>
            {
                System.Diagnostics.Process.Start("explorer.exe", "\"" + _settings.DataFolder + "\"");
            });
            openCfgFolderBtn.Margin = new Thickness(0, 0, 8, 8);

            var resetDefaultsBtn = Theme.CreateDangerButton("Сбросить параметры", (s, e) =>
            {
                var keepBindings = _settings.Current.Bindings;
                var keepCustom = _settings.Current.CustomActions;
                var fresh = new AppSettings { Bindings = keepBindings, CustomActions = keepCustom };
                _settings.Current.RunOnWindowsStartup = fresh.RunOnWindowsStartup;
                _settings.Current.MinimizeToTrayOnClose = fresh.MinimizeToTrayOnClose;
                _settings.Current.GlobalHotkeysEnabled = true;
                _settings.Current.ProbeSystemHotkeys = true;
                _settings.Current.ProtectStandardShortcuts = true;
                _settings.Current.ShowOsdOnTrigger = true;
                _settings.Save();
                _hotkeyManager.ReloadAllBindings();
                RefreshSettingsUiValues();
            });
            resetDefaultsBtn.Margin = new Thickness(0, 0, 0, 8);

            backupRow.Children.Add(expBtn);
            backupRow.Children.Add(impBtn);
            backupRow.Children.Add(openCfgFolderBtn);
            backupRow.Children.Add(resetDefaultsBtn);
            spProf.Children.Add(backupRow);

            rightCol.Children.Add(cardProfiles);

            Grid.SetColumn(leftCol, 0);
            Grid.SetColumn(rightCol, 2);
            twoCols.Children.Add(leftCol);
            twoCols.Children.Add(rightCol);
            mainStack.Children.Add(twoCols);

            // --- КАРТОЧКА 5: Журнал последних срабатываний ---
            var logCard = CreateSettingsSectionCard("Журнал выполненных комбинаций и действий",
                "История срабатываний за текущий сеанс с точным временем и результатом.");
            var spLog = (StackPanel)logCard.Child;
            var clearLogBtn = Theme.CreateSecondaryButton("Очистить журнал", (s, e) =>
            {
                _settings.ExecutionLog.Clear();
                RefreshLogPanel();
            });
            clearLogBtn.HorizontalAlignment = HorizontalAlignment.Left;
            clearLogBtn.Padding = new Thickness(12, 5, 12, 5);
            clearLogBtn.FontSize = 12;
            clearLogBtn.Margin = new Thickness(0, 0, 0, 8);
            spLog.Children.Add(clearLogBtn);

            _logListPanel = new StackPanel();
            spLog.Children.Add(_logListPanel);
            mainStack.Children.Add(logCard);

            _settings.LogUpdated += () => Dispatcher.BeginInvoke(new Action(RefreshLogPanel));

            scroll.Content = mainStack;
            RefreshSettingsUiValues();
            return scroll;
        }

        private static Border CreateSettingsSectionCard(string title, string subtitle)
        {
            var card = Theme.CreateCard(new Thickness(18, 15, 18, 15), new Thickness(0, 0, 0, 14));
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text = title,
                Foreground = Theme.TextPrimary,
                FontWeight = FontWeights.Bold,
                FontSize = 15
            });
            sp.Children.Add(new TextBlock
            {
                Text = subtitle,
                Foreground = Theme.TextSecondary,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 3, 0, 12)
            });
            card.Child = sp;
            return card;
        }

        private CheckBox AddSettingToggle(StackPanel host, string text, Action onChanged)
        {
            var cb = new CheckBox
            {
                Content = text,
                Style = (Style)Application.Current.Resources["MatteToggleSwitch"],
                Margin = new Thickness(0, 5, 0, 5)
            };
            cb.Click += (s, e) =>
            {
                if (_suppressSettingsCallbacks) return;
                onChanged();
            };
            host.Children.Add(cb);
            return cb;
        }

        private TextBox AddSnippetField(StackPanel host, string label, Action<string> onSave)
        {
            host.Children.Add(new TextBlock
            {
                Text = label,
                Foreground = Theme.TextSecondary,
                FontSize = 12,
                Margin = new Thickness(0, 6, 0, 3)
            });
            var tb = new TextBox { Style = (Style)Application.Current.Resources["DarkTextBox"], FontSize = 12.5, Padding = new Thickness(10, 6, 10, 6) };
            tb.LostFocus += (s, e) =>
            {
                if (!_suppressSettingsCallbacks) onSave(tb.Text);
            };
            host.Children.Add(tb);
            return tb;
        }

        private void RefreshSettingsUiValues()
        {
            if (_setRunOnStartup == null) return;
            _suppressSettingsCallbacks = true;
            var c = _settings.Current;

            _setRunOnStartup.IsChecked = c.RunOnWindowsStartup;
            _setStartMinimized.IsChecked = c.StartMinimizedToTray;
            _setMinOnClose.IsChecked = c.MinimizeToTrayOnClose;
            _setMinOnMin.IsChecked = c.MinimizeToTrayOnMinimize;
            _setTrayBalloon.IsChecked = c.ShowTrayBalloonOnFirstHide;

            _setGlobalEnabled.IsChecked = c.GlobalHotkeysEnabled;
            _masterGlobalSwitch.IsChecked = c.GlobalHotkeysEnabled;
            _setFullscreenPause.IsChecked = c.PauseInFullscreenApps;
            _setSystemProbe.IsChecked = c.ProbeSystemHotkeys;
            _setProtectStd.IsChecked = c.ProtectStandardShortcuts;
            _setAllowSingle.IsChecked = c.AllowSingleAlphanumericKeys;
            _setInstantBind.IsChecked = c.InstantBindOnKeyPress;
            _instantBindCheck.IsChecked = c.InstantBindOnKeyPress;
            _setConfirmPower.IsChecked = c.ConfirmBeforePowerActions;

            _setShowRuLabels.IsChecked = c.ShowCyrillicSublabels;
            _setShowNumpad.IsChecked = c.ShowNumpadOnVirtualKeyboard;
            _setLiveKeyHighlight.IsChecked = c.HighlightPhysicalKeysLive;
            _setShowOsd.IsChecked = c.ShowOsdOnTrigger;
            _setPlaySound.IsChecked = c.PlaySoundOnTrigger;

            _snipEmailBox.Text = c.UserEmailSnippet ?? "";
            _snipPhoneBox.Text = c.UserPhoneSnippet ?? "";
            _snip1Box.Text = c.CustomSnippet1 ?? "";
            _snip2Box.Text = c.CustomSnippet2 ?? "";
            _snip3Box.Text = c.CustomSnippet3 ?? "";

            // Кнопки анти-дребезга
            _cooldownButtonsWrap.Children.Clear();
            int[] cds = new int[] { 0, 100, 180, 350, 600 };
            foreach (int ms in cds)
            {
                int val = ms;
                var b = val == c.TriggerCooldownMs
                    ? Theme.CreatePrimaryButton(val + " мс")
                    : Theme.CreateSecondaryButton(val + " мс");
                b.Padding = new Thickness(11, 5, 11, 5);
                b.FontSize = 12;
                b.Margin = new Thickness(0, 0, 6, 0);
                b.Click += (s, e) => { _settings.Current.TriggerCooldownMs = val; _settings.Save(); RefreshSettingsUiValues(); };
                _cooldownButtonsWrap.Children.Add(b);
            }

            // Позиция OSD
            _osdPosButtonsWrap.Children.Clear();
            var posList = new Tuple<string, string>[]
            {
                Tuple.Create("Справа внизу", "BottomRight"),
                Tuple.Create("Справа вверху", "TopRight"),
                Tuple.Create("По центру сверху", "TopCenter"),
                Tuple.Create("По центру снизу", "BottomCenter")
            };
            foreach (var p in posList)
            {
                var item = p;
                var b = item.Item2 == c.OsdPosition
                    ? Theme.CreatePrimaryButton(item.Item1)
                    : Theme.CreateSecondaryButton(item.Item1);
                b.Padding = new Thickness(10, 5, 10, 5);
                b.FontSize = 12;
                b.Margin = new Thickness(0, 0, 6, 0);
                b.Click += (s, e) =>
                {
                    _settings.Current.OsdPosition = item.Item2;
                    _settings.Save();
                    RefreshSettingsUiValues();
                    _osdWindow.ShowToast("Позиция OSD обновлена", item.Item1, _settings.Current.OsdDurationMs, item.Item2);
                };
                _osdPosButtonsWrap.Children.Add(b);
            }

            // Длительность OSD
            _osdDurButtonsWrap.Children.Clear();
            int[] durs = new int[] { 1000, 1700, 2500, 4000 };
            foreach (int d in durs)
            {
                int val = d;
                string label = (val / 1000.0).ToString("0.0") + " сек";
                var b = val == c.OsdDurationMs
                    ? Theme.CreatePrimaryButton(label)
                    : Theme.CreateSecondaryButton(label);
                b.Padding = new Thickness(11, 5, 11, 5);
                b.FontSize = 12;
                b.Margin = new Thickness(0, 0, 6, 0);
                b.Click += (s, e) => { _settings.Current.OsdDurationMs = val; _settings.Save(); RefreshSettingsUiValues(); };
                _osdDurButtonsWrap.Children.Add(b);
            }

            // Профили
            _profilesButtonsWrap.Children.Clear();
            foreach (string prof in c.Profiles)
            {
                string pName = prof;
                bool active = string.Equals(pName, c.ActiveProfile, StringComparison.OrdinalIgnoreCase);
                var b = active ? Theme.CreatePrimaryButton(pName) : Theme.CreateSecondaryButton(pName);
                b.Padding = new Thickness(13, 6, 13, 6);
                b.FontSize = 12.5;
                b.Margin = new Thickness(0, 0, 7, 0);
                b.Click += (s, e) => SetActiveProfile(pName);
                _profilesButtonsWrap.Children.Add(b);
            }

            _suppressSettingsCallbacks = false;
        }

        private void RefreshLogPanel()
        {
            if (_logListPanel == null) return;
            _logListPanel.Children.Clear();
            if (_settings.ExecutionLog.Count == 0)
            {
                _logListPanel.Children.Add(new TextBlock
                {
                    Text = "Пока нет записей о срабатывании в текущем сеансе.",
                    Foreground = Theme.TextMuted,
                    FontSize = 12.5
                });
                return;
            }

            foreach (var entry in _settings.ExecutionLog.Take(25))
            {
                var line = new TextBlock
                {
                    Text = string.Format("[{0}]  {1}  →  {2}  ({3})", entry.Timestamp, entry.Combo, entry.ActionTitle, entry.ResultMessage),
                    Foreground = entry.Success ? Theme.TextSecondary : Theme.DangerRed,
                    FontSize = 12,
                    Margin = new Thickness(0, 2, 0, 2),
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                _logListPanel.Children.Add(line);
            }
        }
    }
}
