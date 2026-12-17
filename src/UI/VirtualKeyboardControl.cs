using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using KeyBindStudio.Engine;
using KeyBindStudio.Models;
using KeyBindStudio.Services;

namespace KeyBindStudio.UI
{
    public class VirtualKeyboardControl : Border
    {
        private class KeyDef
        {
            public int Vk;
            public string Label;
            public double WidthUnits;
            public bool IsSpacer;

            public KeyDef(int vk, string label, double widthUnits = 1.0)
            {
                Vk = vk;
                Label = label;
                WidthUnits = widthUnits;
                IsSpacer = false;
            }

            public static KeyDef Spacer(double units)
            {
                return new KeyDef(0, "", units) { IsSpacer = true };
            }
        }

        private class KeyVisual
        {
            public int Vk;
            public Border Container;
            public TextBlock MainText;
            public TextBlock SubText;
            public KeyAvailabilityInfo LastAvailability;
        }

        private readonly HotkeyManager _hotkeyManager;
        private readonly SettingsService _settings;
        private readonly Dictionary<int, List<KeyVisual>> _visualsByVk;
        private readonly TextBlock _inspectorText;
        private readonly TextBlock _statsText;
        private readonly Grid _keyboardHost;

        private Button _modCtrlBtn;
        private Button _modShiftBtn;
        private Button _modAltBtn;
        private Button _modWinBtn;
        private Button _modClearBtn;

        private HotkeyModifiers _activeModifiers;
        private int _selectedVk;
        private int _livePressedVk;
        private readonly bool _compactHeight;

        public event Action<HotkeyModifiers, int> CombinationPicked;
        public event Action<HotkeyModifiers> ModifiersChanged;

        public HotkeyModifiers ActiveModifiers
        {
            get { return _activeModifiers; }
        }

        public int SelectedVk
        {
            get { return _selectedVk; }
        }

        public VirtualKeyboardControl(HotkeyManager hotkeyManager, SettingsService settings, bool compactHeight)
        {
            _hotkeyManager = hotkeyManager;
            _settings = settings;
            _compactHeight = compactHeight;
            _visualsByVk = new Dictionary<int, List<KeyVisual>>();
            _activeModifiers = HotkeyModifiers.Control | HotkeyModifiers.Alt;
            _selectedVk = 0;
            _livePressedVk = 0;

            Background = Theme.BgPanel;
            BorderBrush = Theme.BorderSubtle;
            BorderThickness = new Thickness(1);
            CornerRadius = new CornerRadius(10);
            Padding = new Thickness(12, 10, 12, 10);
            SnapsToDevicePixels = true;
            UseLayoutRounding = true;

            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Верхняя панель: модификаторы + легенда цветов (Синий = Свободно, Чёрный = Занято)
            var topBar = BuildTopLegendAndModifiersBar(out _statsText);
            Grid.SetRow(topBar, 0);
            root.Children.Add(topBar);

            // Сама виртуальная клавиатура
            _keyboardHost = new Grid { Margin = new Thickness(0, 8, 0, 8) };
            Grid.SetRow(_keyboardHost, 1);
            root.Children.Add(_keyboardHost);

            // Нижняя строка-инспектор клавиши под курсором
            var bottomBar = new Border
            {
                Background = Theme.BgWindow,
                BorderBrush = Theme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(10, 6, 10, 6)
            };
            _inspectorText = new TextBlock
            {
                Text = "Наведите курсор на любую клавишу или нажмите комбинацию на физической клавиатуре. Синие клавиши свободны, чёрные — заняты.",
                Foreground = Theme.TextSecondary,
                FontFamily = Theme.AppFont,
                FontSize = 12,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            bottomBar.Child = _inspectorText;
            Grid.SetRow(bottomBar, 2);
            root.Children.Add(bottomBar);

            Child = root;

            RebuildKeyboardLayout();
            RefreshAvailabilityColors();
        }

        private UIElement BuildTopLegendAndModifiersBar(out TextBlock statsOut)
        {
            var dock = new DockPanel { LastChildFill = false };

            // Блок переключателей модификаторов слева
            var modPanel = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
            modPanel.Children.Add(new TextBlock
            {
                Text = "Модификаторы:",
                Foreground = Theme.TextSecondary,
                FontFamily = Theme.AppFont,
                FontSize = 12.5,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            });

            _modCtrlBtn = CreateModPill("Ctrl", HotkeyModifiers.Control);
            _modShiftBtn = CreateModPill("Shift", HotkeyModifiers.Shift);
            _modAltBtn = CreateModPill("Alt", HotkeyModifiers.Alt);
            _modWinBtn = CreateModPill("Win", HotkeyModifiers.Win);
            _modClearBtn = Theme.CreateSecondaryButton("Одиночные", (s, e) => SetSelection(HotkeyModifiers.None, 0));
            _modClearBtn.Padding = new Thickness(10, 4, 10, 4);
            _modClearBtn.FontSize = 12;
            _modClearBtn.Margin = new Thickness(4, 0, 0, 0);

            modPanel.Children.Add(_modCtrlBtn);
            modPanel.Children.Add(_modShiftBtn);
            modPanel.Children.Add(_modAltBtn);
            modPanel.Children.Add(_modWinBtn);
            modPanel.Children.Add(_modClearBtn);

            DockPanel.SetDock(modPanel, Dock.Left);
            dock.Children.Add(modPanel);

            // Легенда цветов справа (Синий = Свободно, Чёрный = Занято)
            var legendPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };

            legendPanel.Children.Add(CreateLegendSwatch(Theme.AccentBlue, Theme.AccentBlueBorder, "Свободна"));
            legendPanel.Children.Add(CreateLegendSwatch(Theme.OccupiedBlack, Theme.OccupiedBorder, "Занята"));

            statsOut = new TextBlock
            {
                Foreground = Theme.TextMuted,
                FontFamily = Theme.AppFont,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 0, 0)
            };
            legendPanel.Children.Add(statsOut);

            DockPanel.SetDock(legendPanel, Dock.Right);
            dock.Children.Add(legendPanel);

            return dock;
        }

        private Button CreateModPill(string text, HotkeyModifiers flag)
        {
            var btn = Theme.CreateSecondaryButton(text, (s, e) =>
            {
                if ((_activeModifiers & flag) != 0)
                    _activeModifiers &= ~flag;
                else
                    _activeModifiers |= flag;
                _selectedVk = 0;
                RefreshAvailabilityColors();
                if (ModifiersChanged != null) ModifiersChanged(_activeModifiers);
            });
            btn.Padding = new Thickness(11, 4, 11, 4);
            btn.FontSize = 12;
            btn.Margin = new Thickness(0, 0, 5, 0);
            return btn;
        }

        private static UIElement CreateLegendSwatch(Brush fill, Brush border, string label)
        {
            var sp = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 0, 0, 0)
            };
            sp.Children.Add(new Border
            {
                Width = 14,
                Height = 14,
                CornerRadius = new CornerRadius(4),
                Background = fill,
                BorderBrush = border,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 6, 0)
            });
            sp.Children.Add(new TextBlock
            {
                Text = label,
                Foreground = Theme.TextSecondary,
                FontFamily = Theme.AppFont,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center
            });
            return sp;
        }

        public void SetSelection(HotkeyModifiers mods, int vk)
        {
            _activeModifiers = mods & (HotkeyModifiers.Control | HotkeyModifiers.Alt | HotkeyModifiers.Shift | HotkeyModifiers.Win);
            _selectedVk = KeyNames.IsModifierVk(vk) ? 0 : vk;
            RefreshAvailabilityColors();
        }

        public void SetLivePhysicalKey(HotkeyModifiers mods, int vk)
        {
            _activeModifiers = mods & (HotkeyModifiers.Control | HotkeyModifiers.Alt | HotkeyModifiers.Shift | HotkeyModifiers.Win);
            _livePressedVk = vk;
            if (!KeyNames.IsModifierVk(vk) && vk > 0)
            {
                _selectedVk = vk;
            }
            RefreshAvailabilityColors();
        }

        public void ClearLivePhysicalKey()
        {
            _livePressedVk = 0;
            RefreshAvailabilityColors();
        }

        public void RebuildKeyboardLayout()
        {
            _keyboardHost.Children.Clear();
            _keyboardHost.RowDefinitions.Clear();
            _visualsByVk.Clear();

            bool showNumpad = _settings.Current.ShowNumpadOnVirtualKeyboard;
            var rows = BuildRows(showNumpad);

            double rowHeight = _compactHeight ? 32 : 42;

            for (int r = 0; r < rows.Count; r++)
            {
                _keyboardHost.RowDefinitions.Add(new RowDefinition
                {
                    Height = new GridLength(r == 0 ? (rowHeight * 0.88) : rowHeight)
                });

                var rowDefs = rows[r];
                var rowGrid = new Grid { Margin = new Thickness(0, r == 1 ? 5 : 2, 0, 2) };

                for (int c = 0; c < rowDefs.Count; c++)
                {
                    var kd = rowDefs[c];
                    rowGrid.ColumnDefinitions.Add(new ColumnDefinition
                    {
                        Width = new GridLength(kd.WidthUnits, GridUnitType.Star)
                    });

                    if (kd.IsSpacer) continue;

                    var kv = CreateKeyCapElement(kd);
                    Grid.SetColumn(kv.Container, c);
                    rowGrid.Children.Add(kv.Container);

                    List<KeyVisual> bucket;
                    if (!_visualsByVk.TryGetValue(kd.Vk, out bucket))
                    {
                        bucket = new List<KeyVisual>();
                        _visualsByVk[kd.Vk] = bucket;
                    }
                    bucket.Add(kv);
                }

                Grid.SetRow(rowGrid, r);
                _keyboardHost.Children.Add(rowGrid);
            }
        }

        private KeyVisual CreateKeyCapElement(KeyDef kd)
        {
            var mainLabel = new TextBlock
            {
                Text = kd.Label,
                FontFamily = Theme.AppFont,
                FontWeight = FontWeights.SemiBold,
                FontSize = _compactHeight ? 10.5 : 12,
                Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            string ru = _settings.Current.ShowCyrillicSublabels ? KeyNames.GetRuSublabel(kd.Vk) : "";
            var subLabel = new TextBlock
            {
                Text = ru,
                FontFamily = Theme.AppFont,
                FontSize = _compactHeight ? 8.5 : 9.5,
                Foreground = new SolidColorBrush(Color.FromArgb(190, 225, 232, 255)),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 3, 1),
                Visibility = string.IsNullOrEmpty(ru) ? Visibility.Collapsed : Visibility.Visible
            };

            var cellGrid = new Grid();
            cellGrid.Children.Add(mainLabel);
            cellGrid.Children.Add(subLabel);

            var bd = new Border
            {
                Margin = new Thickness(1.6, 0, 1.6, 0),
                CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(1),
                Background = Theme.AccentBlue,
                BorderBrush = Theme.AccentBlueBorder,
                Cursor = Cursors.Hand,
                Child = cellGrid
            };

            var kv = new KeyVisual
            {
                Vk = kd.Vk,
                Container = bd,
                MainText = mainLabel,
                SubText = subLabel
            };

            bd.MouseEnter += (s, e) =>
            {
                if (kv.LastAvailability != null)
                {
                    string combo = KeyNames.IsModifierVk(kv.Vk)
                        ? kd.Label
                        : KeyNames.FormatCombo(_activeModifiers, kv.Vk);
                    _inspectorText.Text = combo + " — " + kv.LastAvailability.OccupiedReason;
                    _inspectorText.Foreground = kv.LastAvailability.IsFree ? Theme.TextPrimary : Theme.TextSecondary;
                }
            };

            bd.MouseLeftButtonDown += (s, e) =>
            {
                e.Handled = true;
                if (KeyNames.IsModifierVk(kv.Vk))
                {
                    ToggleModifierByVk(kv.Vk);
                    return;
                }

                var avail = _hotkeyManager.CheckKeyAvailability(_activeModifiers, kv.Vk);
                if (avail.IsFree)
                {
                    _selectedVk = kv.Vk;
                    RefreshAvailabilityColors();
                    if (CombinationPicked != null)
                    {
                        CombinationPicked(_activeModifiers, kv.Vk);
                    }
                }
                else
                {
                    _inspectorText.Text = KeyNames.FormatCombo(_activeModifiers, kv.Vk) + " нельзя выбрать: " + avail.OccupiedReason;
                }
            };

            return kv;
        }

        private void ToggleModifierByVk(int vk)
        {
            HotkeyModifiers flag = HotkeyModifiers.None;
            if (vk == 0x11 || vk == 0xA2 || vk == 0xA3) flag = HotkeyModifiers.Control;
            else if (vk == 0x10 || vk == 0xA0 || vk == 0xA1) flag = HotkeyModifiers.Shift;
            else if (vk == 0x12 || vk == 0xA4 || vk == 0xA5) flag = HotkeyModifiers.Alt;
            else if (vk == 0x5B || vk == 0x5C) flag = HotkeyModifiers.Win;

            if (flag != HotkeyModifiers.None)
            {
                if ((_activeModifiers & flag) != 0) _activeModifiers &= ~flag;
                else _activeModifiers |= flag;
                _selectedVk = 0;
                RefreshAvailabilityColors();
                if (ModifiersChanged != null) ModifiersChanged(_activeModifiers);
            }
        }

        public void RefreshAvailabilityColors()
        {
            UpdateModPillVisual(_modCtrlBtn, (_activeModifiers & HotkeyModifiers.Control) != 0);
            UpdateModPillVisual(_modShiftBtn, (_activeModifiers & HotkeyModifiers.Shift) != 0);
            UpdateModPillVisual(_modAltBtn, (_activeModifiers & HotkeyModifiers.Alt) != 0);
            UpdateModPillVisual(_modWinBtn, (_activeModifiers & HotkeyModifiers.Win) != 0);
            UpdateModPillVisual(_modClearBtn, _activeModifiers == HotkeyModifiers.None);

            int freeCount = 0;
            int busyCount = 0;
            string showRu = _settings.Current.ShowCyrillicSublabels ? "on" : "off";

            foreach (var pair in _visualsByVk)
            {
                int vk = pair.Key;
                var avail = _hotkeyManager.CheckKeyAvailability(_activeModifiers, vk);
                bool isMod = KeyNames.IsModifierVk(vk);

                if (!isMod)
                {
                    if (avail.IsFree) freeCount++;
                    else busyCount++;
                }

                bool isHeldMod = IsModifierVkActive(vk, _activeModifiers);
                bool isSelectedTarget = (!isMod && vk == _selectedVk && _selectedVk > 0);
                bool isLivePhysical = (_settings.Current.HighlightPhysicalKeysLive && vk == _livePressedVk && _livePressedVk > 0);

                foreach (var kv in pair.Value)
                {
                    kv.LastAvailability = avail;
                    string ru = showRu == "on" ? KeyNames.GetRuSublabel(vk) : "";
                    kv.SubText.Text = ru;
                    kv.SubText.Visibility = string.IsNullOrEmpty(ru) ? Visibility.Collapsed : Visibility.Visible;

                    if (isMod)
                    {
                        if (isHeldMod)
                        {
                            kv.Container.Background = Theme.AccentBlueMuted;
                            kv.Container.BorderBrush = Brushes.White;
                            kv.Container.BorderThickness = new Thickness(1.5);
                            kv.MainText.Foreground = Brushes.White;
                        }
                        else
                        {
                            kv.Container.Background = Theme.BgSecondary;
                            kv.Container.BorderBrush = Theme.BorderControl;
                            kv.Container.BorderThickness = new Thickness(1);
                            kv.MainText.Foreground = Theme.TextSecondary;
                        }
                    }
                    else if (avail.IsFree)
                    {
                        // СИНИМ отмечены клавиши, которые СВОБОДНЫ (#3B5CCC без бликов и свечения)
                        kv.Container.Background = isSelectedTarget ? Theme.AccentBlueHover : Theme.AccentBlue;
                        kv.Container.BorderBrush = (isSelectedTarget || isLivePhysical) ? Brushes.White : Theme.AccentBlueBorder;
                        kv.Container.BorderThickness = (isSelectedTarget || isLivePhysical) ? new Thickness(2) : new Thickness(1);
                        kv.MainText.Foreground = Brushes.White;
                        kv.SubText.Foreground = new SolidColorBrush(Color.FromArgb(200, 232, 238, 255));
                    }
                    else
                    {
                        // ЧЁРНЫМ отмечены клавиши, которые ЗАНЯТЫ (#08090C)
                        kv.Container.Background = Theme.OccupiedBlack;
                        kv.Container.BorderBrush = avail.State == KeyAvailabilityState.OccupiedByApp
                            ? new SolidColorBrush(Color.FromRgb(0x28, 0x33, 0x4E))
                            : Theme.OccupiedBorder;
                        kv.Container.BorderThickness = new Thickness(1);
                        kv.MainText.Foreground = Theme.OccupiedText;
                        kv.SubText.Foreground = new SolidColorBrush(Color.FromArgb(110, 95, 105, 125));
                    }

                    kv.Container.ToolTip = (isMod ? kv.MainText.Text : KeyNames.FormatCombo(_activeModifiers, vk)) + "\n" + avail.OccupiedReason;
                }
            }

            _statsText.Text = string.Format("({0} свободно / {1} занято)", freeCount, busyCount);
        }

        private static void UpdateModPillVisual(Button btn, bool active)
        {
            if (btn == null) return;
            btn.Style = (Style)Application.Current.Resources[active ? "PrimaryBlueButton" : "SecondaryDarkButton"];
        }

        private static bool IsModifierVkActive(int vk, HotkeyModifiers mods)
        {
            if ((vk == 0x11 || vk == 0xA2 || vk == 0xA3) && (mods & HotkeyModifiers.Control) != 0) return true;
            if ((vk == 0x10 || vk == 0xA0 || vk == 0xA1) && (mods & HotkeyModifiers.Shift) != 0) return true;
            if ((vk == 0x12 || vk == 0xA4 || vk == 0xA5) && (mods & HotkeyModifiers.Alt) != 0) return true;
            if ((vk == 0x5B || vk == 0x5C) && (mods & HotkeyModifiers.Win) != 0) return true;
            return false;
        }

        private static List<List<KeyDef>> BuildRows(bool includeNumpad)
        {
            var rows = new List<List<KeyDef>>();

            // Ряд 0: Esc, F1..F12, PrtSc, Scroll, Pause
            var r0 = new List<KeyDef>
            {
                new KeyDef(0x1B, "Esc", 1.15),
                KeyDef.Spacer(0.85),
                new KeyDef(0x70, "F1"), new KeyDef(0x71, "F2"), new KeyDef(0x72, "F3"), new KeyDef(0x73, "F4"),
                KeyDef.Spacer(0.5),
                new KeyDef(0x74, "F5"), new KeyDef(0x75, "F6"), new KeyDef(0x76, "F7"), new KeyDef(0x77, "F8"),
                KeyDef.Spacer(0.5),
                new KeyDef(0x78, "F9"), new KeyDef(0x79, "F10"), new KeyDef(0x7A, "F11"), new KeyDef(0x7B, "F12"),
                KeyDef.Spacer(0.35),
                new KeyDef(0x2C, "PrtSc"), new KeyDef(0x91, "ScrLk"), new KeyDef(0x13, "Pause")
            };
            if (includeNumpad) r0.Add(KeyDef.Spacer(4.35));
            rows.Add(r0);

            // Ряд 1: Цифровой ряд + Ins/Home/PgUp + Numpad
            var r1 = new List<KeyDef>
            {
                new KeyDef(0xC0, "`"), new KeyDef('1', "1"), new KeyDef('2', "2"), new KeyDef('3', "3"),
                new KeyDef('4', "4"), new KeyDef('5', "5"), new KeyDef('6', "6"), new KeyDef('7', "7"),
                new KeyDef('8', "8"), new KeyDef('9', "9"), new KeyDef('0', "0"),
                new KeyDef(0xBD, "-"), new KeyDef(0xBB, "="), new KeyDef(0x08, "Bksp", 2.0),
                KeyDef.Spacer(0.35),
                new KeyDef(0x2D, "Ins"), new KeyDef(0x24, "Home"), new KeyDef(0x21, "PgUp")
            };
            if (includeNumpad)
            {
                r1.Add(KeyDef.Spacer(0.35));
                r1.Add(new KeyDef(0x90, "Num"));
                r1.Add(new KeyDef(0x6F, "N/"));
                r1.Add(new KeyDef(0x6A, "N*"));
                r1.Add(new KeyDef(0x6D, "N-"));
            }
            rows.Add(r1);

            // Ряд 2: Tab + QWERTY + Del/End/PgDn + Numpad 7/8/9/+
            var r2 = new List<KeyDef>
            {
                new KeyDef(0x09, "Tab", 1.5),
                new KeyDef('Q', "Q"), new KeyDef('W', "W"), new KeyDef('E', "E"), new KeyDef('R', "R"),
                new KeyDef('T', "T"), new KeyDef('Y', "Y"), new KeyDef('U', "U"), new KeyDef('I', "I"),
                new KeyDef('O', "O"), new KeyDef('P', "P"), new KeyDef(0xDB, "["), new KeyDef(0xDD, "]"),
                new KeyDef(0xDC, "\\", 1.5),
                KeyDef.Spacer(0.35),
                new KeyDef(0x2E, "Del"), new KeyDef(0x23, "End"), new KeyDef(0x22, "PgDn")
            };
            if (includeNumpad)
            {
                r2.Add(KeyDef.Spacer(0.35));
                r2.Add(new KeyDef(0x67, "N7"));
                r2.Add(new KeyDef(0x68, "N8"));
                r2.Add(new KeyDef(0x69, "N9"));
                r2.Add(new KeyDef(0x6B, "N+"));
            }
            rows.Add(r2);

            // Ряд 3: Caps + ASDF + Enter + Numpad 4/5/6
            var r3 = new List<KeyDef>
            {
                new KeyDef(0x14, "Caps", 1.75),
                new KeyDef('A', "A"), new KeyDef('S', "S"), new KeyDef('D', "D"), new KeyDef('F', "F"),
                new KeyDef('G', "G"), new KeyDef('H', "H"), new KeyDef('J', "J"), new KeyDef('K', "K"),
                new KeyDef('L', "L"), new KeyDef(0xBA, ";"), new KeyDef(0xDE, "'"),
                new KeyDef(0x0D, "Enter", 2.25),
                KeyDef.Spacer(3.35)
            };
            if (includeNumpad)
            {
                r3.Add(KeyDef.Spacer(0.35));
                r3.Add(new KeyDef(0x64, "N4"));
                r3.Add(new KeyDef(0x65, "N5"));
                r3.Add(new KeyDef(0x66, "N6"));
                r3.Add(new KeyDef(0xAD, "Mute"));
            }
            rows.Add(r3);

            // Ряд 4: Shift + ZXCV + Up + Numpad 1/2/3
            var r4 = new List<KeyDef>
            {
                new KeyDef(0xA0, "Shift", 2.25),
                new KeyDef('Z', "Z"), new KeyDef('X', "X"), new KeyDef('C', "C"), new KeyDef('V', "V"),
                new KeyDef('B', "B"), new KeyDef('N', "N"), new KeyDef('M', "M"),
                new KeyDef(0xBC, ","), new KeyDef(0xBE, "."), new KeyDef(0xBF, "/"),
                new KeyDef(0xA1, "Shift", 2.75),
                KeyDef.Spacer(1.35),
                new KeyDef(0x26, "↑"),
                KeyDef.Spacer(1.0)
            };
            if (includeNumpad)
            {
                r4.Add(KeyDef.Spacer(0.35));
                r4.Add(new KeyDef(0x61, "N1"));
                r4.Add(new KeyDef(0x62, "N2"));
                r4.Add(new KeyDef(0x63, "N3"));
                r4.Add(new KeyDef(0xB3, "Play"));
            }
            rows.Add(r4);

            // Ряд 5: Ctrl Win Alt Space Alt Apps Ctrl + Left/Down/Right + Numpad 0/.
            var r5 = new List<KeyDef>
            {
                new KeyDef(0xA2, "Ctrl", 1.3),
                new KeyDef(0x5B, "Win", 1.25),
                new KeyDef(0xA4, "Alt", 1.25),
                new KeyDef(0x20, "Space", 6.2),
                new KeyDef(0xA5, "Alt", 1.25),
                new KeyDef(0x5D, "Menu", 1.25),
                new KeyDef(0xA3, "Ctrl", 2.5),
                KeyDef.Spacer(0.35),
                new KeyDef(0x25, "←"),
                new KeyDef(0x28, "↓"),
                new KeyDef(0x27, "→")
            };
            if (includeNumpad)
            {
                r5.Add(KeyDef.Spacer(0.35));
                r5.Add(new KeyDef(0x60, "N0", 2.0));
                r5.Add(new KeyDef(0x6E, "N."));
                r5.Add(new KeyDef(0xB0, "Next"));
            }
            rows.Add(r5);

            return rows;
        }
    }
}
