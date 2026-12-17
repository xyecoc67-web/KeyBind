using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using KeyBindStudio.Actions;
using KeyBindStudio.Engine;
using KeyBindStudio.Models;
using KeyBindStudio.Services;

namespace KeyBindStudio.UI
{
    public partial class MainWindow : Window
    {
        private class ActionListRow
        {
            public ActionItem Action { get; set; }
            public string Title { get; set; }
            public string Description { get; set; }
            public string Category { get; set; }
            public string BoundBadgeText { get; set; }
            public Visibility BoundBadgeVisibility { get; set; }
            public string FavStar { get; set; }
            public Brush FavBrush { get; set; }
        }

        private readonly SettingsService _settings;
        private readonly HotkeyManager _hotkeyManager;
        private readonly ActionExecutor _executor;
        private readonly TrayManager _trayManager;
        private readonly OsdOverlayWindow _osdWindow;

        private readonly List<ActionItem> _builtInActions;
        private List<ActionItem> _allActions;
        private string _selectedCategory;
        private ActionItem _selectedAction;

        private HotkeyModifiers _capturedMods;
        private int _capturedVk;
        private bool _isArmedForCapture;
        private bool _allowRealExit;

        // Элементы навигации и шапки
        private Button _navLibraryBtn;
        private Button _navActiveBtn;
        private Button _navKeyboardBtn;
        private Button _navSettingsBtn;
        private Button _profileBadgeBtn;
        private CheckBox _masterGlobalSwitch;

        // Контейнеры вкладок
        private Grid _libraryView;
        private Grid _activeView;
        private Grid _keyboardView;
        private ScrollViewer _settingsView;

        // Элементы вкладки "Библиотека"
        private TextBox _searchBox;
        private Button _clearSearchBtn;
        private StackPanel _categoryStrip;
        private ListBox _actionsListBox;
        private TextBlock _resultsCountText;

        // Карточка назначения комбинации
        private TextBlock _selTitleText;
        private TextBlock _selCategoryText;
        private TextBlock _selDescText;
        private Border _captureBoxBorder;
        private TextBlock _captureComboText;
        private TextBlock _captureStatusText;
        private Button _bindConfirmBtn;
        private Button _favToggleBtn;
        private CheckBox _instantBindCheck;
        private VirtualKeyboardControl _embeddedKeyboard;

        // Элементы вкладки "Активные"
        private StackPanel _activeBindingsListPanel;
        private TextBlock _activeHeaderSummary;

        // Элементы вкладки "Клавиатура"
        private VirtualKeyboardControl _fullKeyboard;
        private StackPanel _occupiedDetailsPanel;

        public MainWindow(SettingsService settings, HotkeyManager hotkeyManager, ActionExecutor executor, TrayManager trayManager)
        {
            _settings = settings;
            _hotkeyManager = hotkeyManager;
            _executor = executor;
            _trayManager = trayManager;
            _osdWindow = new OsdOverlayWindow();

            _builtInActions = ActionCatalog.BuildAllBuiltInActions();
            _selectedCategory = "Все функции";
            _capturedMods = HotkeyModifiers.Control | HotkeyModifiers.Alt;
            _capturedVk = 0;
            _isArmedForCapture = true;
            _allowRealExit = false;

            RebuildMergedActionsList();

            Title = "KeyBind Studio — Менеджер горячих клавиш Windows 11";
            Width = 1280;
            Height = 840;
            MinWidth = 1040;
            MinHeight = 720;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = Theme.BgWindow;
            Foreground = Theme.TextPrimary;
            FontFamily = Theme.AppFont;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);

            try
            {
                string exePath = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName;
                using (var ico = System.Drawing.Icon.ExtractAssociatedIcon(exePath))
                {
                    if (ico != null)
                    {
                        Icon = Imaging.CreateBitmapSourceFromHIcon(ico.Handle, Int32Rect.Empty,
                            System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
                    }
                }
            }
            catch { }

            BuildCompleteUi();
            WireEvents();

            RefreshCategoryStrip();
            RefreshActionsList();
            if (_allActions.Count > 0)
            {
                SelectAction(_allActions[0]);
            }
            RefreshActiveBindingsTab();
            SwitchTab("library");
        }

        private void RebuildMergedActionsList()
        {
            _allActions = new List<ActionItem>(_builtInActions.Count + _settings.Current.CustomActions.Count);
            // Перезапуск Проводника и самые востребованные функции уже стоят первыми
            _allActions.AddRange(_settings.Current.CustomActions);
            _allActions.AddRange(_builtInActions);
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            Win32Native.ApplyWindows11DarkWindowChrome(hwnd);
            _hotkeyManager.AttachWindow(hwnd);
            _embeddedKeyboard.RefreshAvailabilityColors();
            _fullKeyboard.RefreshAvailabilityColors();
        }

        protected override void OnStateChanged(EventArgs e)
        {
            base.OnStateChanged(e);
            if (WindowState == WindowState.Minimized && _settings.Current.MinimizeToTrayOnMinimize)
            {
                HideToTray();
            }
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            if (!_allowRealExit && _settings.Current.MinimizeToTrayOnClose)
            {
                e.Cancel = true;
                HideToTray();
                return;
            }
            _osdWindow.Close();
            base.OnClosing(e);
        }

        public void HideToTray()
        {
            Hide();
            _trayManager.NotifyMinimizedToTray();
        }

        public void RestoreFromTray()
        {
            if (!IsVisible) Show();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
            Topmost = true;
            Topmost = false;
            Focus();
        }

        public void RequestRealExit()
        {
            _allowRealExit = true;
            _hotkeyManager.Dispose();
            _trayManager.Dispose();
            Close();
            Application.Current.Shutdown();
        }

        private void WireEvents()
        {
            PreviewKeyDown += OnWindowPreviewKeyDown;
            PreviewKeyUp += OnWindowPreviewKeyUp;

            _hotkeyManager.HotkeyTriggered += binding =>
            {
                binding.TriggerCount++;
                binding.LastTriggeredAt = DateTime.Now.ToString("dd.MM.yyyy HH:mm:ss");
                _settings.Save();

                var action = _allActions.FirstOrDefault(a => a.Id == binding.ActionId);
                if (action != null)
                {
                    _executor.Execute(action, binding.GetDisplayCombo());
                }
                if (_activeView.Visibility == Visibility.Visible)
                {
                    RefreshActiveBindingsTab();
                }
            };

            _executor.ShowOsdNotification += (title, sub) =>
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    _osdWindow.ShowToast(title, sub, _settings.Current.OsdDurationMs, _settings.Current.OsdPosition);
                }));
            };

            _executor.AppCommandRequested += HandleInternalAppCommand;

            _trayManager.OpenMainWindowRequested += () => Dispatcher.BeginInvoke(new Action(RestoreFromTray));
            _trayManager.OpenSettingsRequested += () => Dispatcher.BeginInvoke(new Action(() =>
            {
                RestoreFromTray();
                SwitchTab("settings");
            }));
            _trayManager.RestartExplorerRequested += () => Dispatcher.BeginInvoke(new Action(() =>
            {
                var exp = _allActions.FirstOrDefault(a => a.Id == "sys_restart_explorer");
                if (exp != null) _executor.Execute(exp, "Системный трей");
            }));
            _trayManager.SwitchProfileRequested += prof => Dispatcher.BeginInvoke(new Action(() =>
            {
                SetActiveProfile(prof);
            }));
            _trayManager.ExitApplicationRequested += () => Dispatcher.BeginInvoke(new Action(RequestRealExit));
        }

        private void HandleInternalAppCommand(string cmd)
        {
            if (cmd == "toggle_window")
            {
                if (IsVisible && WindowState != WindowState.Minimized) HideToTray();
                else RestoreFromTray();
            }
            else if (cmd.StartsWith("open_tab:"))
            {
                RestoreFromTray();
                SwitchTab(cmd.Substring(9));
            }
            else if (cmd == "next_profile")
            {
                var profs = _settings.Current.Profiles;
                int idx = profs.IndexOf(_settings.Current.ActiveProfile);
                string next = profs[(idx + 1) % profs.Count];
                SetActiveProfile(next);
            }
            else if (cmd.StartsWith("set_profile:"))
            {
                SetActiveProfile(cmd.Substring(12));
            }
            else if (cmd == "show_cheatsheet")
            {
                RestoreFromTray();
                CustomActionDialogs.ShowCheatSheetDialog(this, _settings);
            }
            else if (cmd == "backup_to_desktop")
            {
                string desk = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                string path = System.IO.Path.Combine(desk, "KeyBindStudio_Backup_" + DateTime.Now.ToString("yyyy-MM-dd") + ".json");
                _settings.ExportToFile(path);
            }
        }

        private void SetActiveProfile(string profileName)
        {
            if (string.IsNullOrWhiteSpace(profileName)) return;
            if (!_settings.Current.Profiles.Contains(profileName))
            {
                _settings.Current.Profiles.Add(profileName);
            }
            _settings.Current.ActiveProfile = profileName;
            _settings.Save();
            _hotkeyManager.ReloadAllBindings();
            _profileBadgeBtn.Content = "Профиль: " + profileName;
            RefreshActionsList();
            RefreshActiveBindingsTab();
            _embeddedKeyboard.RefreshAvailabilityColors();
            _fullKeyboard.RefreshAvailabilityColors();
            RefreshSettingsUiValues();
        }

        private void BuildCompleteUi()
        {
            var root = new Grid { Background = Theme.BgWindow };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var header = BuildTopHeaderBar();
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            var contentHost = new Grid { Margin = new Thickness(16, 12, 16, 14) };
            _libraryView = BuildLibraryWorkspaceView();
            _activeView = BuildActiveBindingsView();
            _keyboardView = BuildFullKeyboardView();
            _settingsView = BuildSettingsView();

            contentHost.Children.Add(_libraryView);
            contentHost.Children.Add(_activeView);
            contentHost.Children.Add(_keyboardView);
            contentHost.Children.Add(_settingsView);

            Grid.SetRow(contentHost, 1);
            root.Children.Add(contentHost);

            Content = root;
        }

        private UIElement BuildTopHeaderBar()
        {
            var bar = new Border
            {
                Background = Theme.BgWindow,
                BorderBrush = Theme.BorderSubtle,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(18, 12, 18, 12)
            };

            var dock = new DockPanel { LastChildFill = false };

            // Логотип + название
            var brand = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var logoBox = new Border
            {
                Width = 34,
                Height = 34,
                CornerRadius = new CornerRadius(8),
                Background = Theme.AccentBlue,
                BorderBrush = Theme.AccentBlueBorder,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 12, 0)
            };
            logoBox.Child = new TextBlock
            {
                Text = "KB",
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                FontSize = 13.5,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            brand.Children.Add(logoBox);

            var titleStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 24, 0) };
            titleStack.Children.Add(new TextBlock
            {
                Text = "KeyBind Studio",
                Foreground = Theme.TextPrimary,
                FontWeight = FontWeights.Bold,
                FontSize = 16
            });
            titleStack.Children.Add(new TextBlock
            {
                Text = _builtInActions.Count + "+ функций Windows 11",
                Foreground = Theme.TextMuted,
                FontSize = 11.5
            });
            brand.Children.Add(titleStack);

            DockPanel.SetDock(brand, Dock.Left);
            dock.Children.Add(brand);

            // Кнопки вкладок в стиле фото-референса
            var navPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _navLibraryBtn = Theme.CreatePrimaryButton("Библиотека (" + _allActions.Count + ")", (s, e) => SwitchTab("library"));
            _navActiveBtn = Theme.CreateSecondaryButton("Активные (0)", (s, e) => SwitchTab("active"));
            _navKeyboardBtn = Theme.CreateSecondaryButton("Виртуальная клавиатура", (s, e) => SwitchTab("keyboard"));
            _navSettingsBtn = Theme.CreateSecondaryButton("Настройки", (s, e) => SwitchTab("settings"));

            _navLibraryBtn.Margin = new Thickness(0, 0, 8, 0);
            _navActiveBtn.Margin = new Thickness(0, 0, 8, 0);
            _navKeyboardBtn.Margin = new Thickness(0, 0, 8, 0);

            navPanel.Children.Add(_navLibraryBtn);
            navPanel.Children.Add(_navActiveBtn);
            navPanel.Children.Add(_navKeyboardBtn);
            navPanel.Children.Add(_navSettingsBtn);

            DockPanel.SetDock(navPanel, Dock.Left);
            dock.Children.Add(navPanel);

            // Правый блок: Профиль + Глобальный переключатель
            var rightPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            _profileBadgeBtn = Theme.CreateSecondaryButton("Профиль: " + _settings.Current.ActiveProfile, (s, e) =>
            {
                HandleInternalAppCommand("next_profile");
            });
            _profileBadgeBtn.Padding = new Thickness(14, 7, 14, 7);
            _profileBadgeBtn.FontSize = 12.5;
            _profileBadgeBtn.ToolTip = "Нажмите для быстрого переключения профиля комбинаций";
            _profileBadgeBtn.Margin = new Thickness(0, 0, 14, 0);
            rightPanel.Children.Add(_profileBadgeBtn);

            _masterGlobalSwitch = new CheckBox
            {
                Content = "Комбинации активны",
                IsChecked = _settings.Current.GlobalHotkeysEnabled,
                Style = (Style)Application.Current.Resources["MatteToggleSwitch"],
                VerticalAlignment = VerticalAlignment.Center
            };
            _masterGlobalSwitch.Click += (s, e) =>
            {
                _settings.Current.GlobalHotkeysEnabled = _masterGlobalSwitch.IsChecked == true;
                _settings.Save();
                _hotkeyManager.ReloadAllBindings();
                RefreshSettingsUiValues();
            };
            rightPanel.Children.Add(_masterGlobalSwitch);

            DockPanel.SetDock(rightPanel, Dock.Right);
            dock.Children.Add(rightPanel);

            bar.Child = dock;
            return bar;
        }

        private Grid BuildLibraryWorkspaceView()
        {
            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Поиск + кнопки референса (Добавить | Из запущенных | Список / .EXE)
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Фильтр категорий
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Список + Карточка бинда
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Виртуальная клавиатура (Синий = Свободно, Чёрный = Занято)

            // 1. Строка поиска и 3 кнопки точно по дизайну фото-референса!
            var topBar = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var searchWrap = new Grid { Margin = new Thickness(0, 0, 12, 0) };
            _searchBox = new TextBox
            {
                Style = (Style)Application.Current.Resources["DarkTextBox"],
                Padding = new Thickness(14, 10, 84, 10),
                FontSize = 13.5
            };
            var placeholder = new TextBlock
            {
                Text = "Поиск среди " + _allActions.Count + "+ функций: перезапуск проводника, микрофон, раскладка, пипетка, dns, окно...",
                Foreground = Theme.TextMuted,
                FontSize = 13.5,
                Margin = new Thickness(16, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
            _clearSearchBtn = Theme.CreateSecondaryButton("Сброс", (s, e) =>
            {
                _searchBox.Text = "";
                Keyboard.ClearFocus();
            });
            _clearSearchBtn.Padding = new Thickness(10, 4, 10, 4);
            _clearSearchBtn.FontSize = 12;
            _clearSearchBtn.HorizontalAlignment = HorizontalAlignment.Right;
            _clearSearchBtn.VerticalAlignment = VerticalAlignment.Center;
            _clearSearchBtn.Margin = new Thickness(0, 0, 6, 0);
            _clearSearchBtn.Visibility = Visibility.Collapsed;

            _searchBox.TextChanged += (s, e) =>
            {
                bool hasText = !string.IsNullOrEmpty(_searchBox.Text);
                placeholder.Visibility = hasText ? Visibility.Collapsed : Visibility.Visible;
                _clearSearchBtn.Visibility = hasText ? Visibility.Visible : Visibility.Collapsed;
                RefreshActionsList();
            };

            searchWrap.Children.Add(_searchBox);
            searchWrap.Children.Add(placeholder);
            searchWrap.Children.Add(_clearSearchBtn);
            Grid.SetColumn(searchWrap, 0);
            topBar.Children.Add(searchWrap);

            // Точная группа кнопок с фото-референса: "Добавить" (синяя матовая) | "Из запущенных" (тёмная) | "Список / .EXE" (тёмная)
            var refButtonsPanel = new StackPanel { Orientation = Orientation.Horizontal };
            var btnAddCustom = Theme.CreatePrimaryButton("Добавить", (s, e) =>
            {
                var added = CustomActionDialogs.ShowAddCustomActionDialog(this);
                if (added != null) AddCustomActionAndSelect(added);
            });
            btnAddCustom.Padding = new Thickness(22, 10, 22, 10);
            btnAddCustom.Margin = new Thickness(0, 0, 10, 0);

            var btnFromRunning = Theme.CreateSecondaryButton("Из запущенных", (s, e) =>
            {
                var added = CustomActionDialogs.ShowPickFromRunningDialog(this);
                if (added != null) AddCustomActionAndSelect(added);
            });
            btnFromRunning.Padding = new Thickness(20, 10, 20, 10);
            btnFromRunning.Margin = new Thickness(0, 0, 10, 0);

            var btnExeList = Theme.CreateSecondaryButton("Список / .EXE", (s, e) =>
            {
                var added = CustomActionDialogs.ShowInstalledExePickerDialog(this);
                if (added != null) AddCustomActionAndSelect(added);
            });
            btnExeList.Padding = new Thickness(20, 10, 20, 10);

            refButtonsPanel.Children.Add(btnAddCustom);
            refButtonsPanel.Children.Add(btnFromRunning);
            refButtonsPanel.Children.Add(btnExeList);
            Grid.SetColumn(refButtonsPanel, 1);
            topBar.Children.Add(refButtonsPanel);

            Grid.SetRow(topBar, 0);
            grid.Children.Add(topBar);

            // 2. Полоса категорий (поддерживает прокрутку колесом мыши по горизонтали)
            var catScroll = new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Margin = new Thickness(0, 0, 0, 10)
            };
            catScroll.PreviewMouseWheel += (s, e) =>
            {
                catScroll.ScrollToHorizontalOffset(catScroll.HorizontalOffset - e.Delta * 0.8);
                e.Handled = true;
            };
            _categoryStrip = new StackPanel { Orientation = Orientation.Horizontal };
            catScroll.Content = _categoryStrip;
            Grid.SetRow(catScroll, 1);
            grid.Children.Add(catScroll);

            // 3. Основная рабочая область: Список функций слева + Панель назначения справа
            var splitGrid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            splitGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.45, GridUnitType.Star) });
            splitGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            splitGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });

            var listCard = Theme.CreateCard(new Thickness(10), new Thickness(0));
            var listGrid = new Grid();
            listGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            listGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            _resultsCountText = new TextBlock
            {
                Foreground = Theme.TextSecondary,
                FontSize = 12,
                Margin = new Thickness(4, 0, 4, 8)
            };
            Grid.SetRow(_resultsCountText, 0);
            listGrid.Children.Add(_resultsCountText);

            _actionsListBox = BuildVirtualizedActionsListBox();
            Grid.SetRow(_actionsListBox, 1);
            listGrid.Children.Add(_actionsListBox);
            listCard.Child = listGrid;

            Grid.SetColumn(listCard, 0);
            splitGrid.Children.Add(listCard);

            var bindCard = BuildSelectedActionBindingCard();
            Grid.SetColumn(bindCard, 2);
            splitGrid.Children.Add(bindCard);

            Grid.SetRow(splitGrid, 2);
            grid.Children.Add(splitGrid);

            // 4. Встроенная интерактивная виртуальная клавиатура прямо на главном экране назначения
            _embeddedKeyboard = new VirtualKeyboardControl(_hotkeyManager, _settings, true);
            _embeddedKeyboard.CombinationPicked += (mods, vk) =>
            {
                _capturedMods = mods;
                _capturedVk = vk;
                UpdateCapturePreviewUi();
                if (_settings.Current.InstantBindOnKeyPress)
                {
                    CommitCapturedBinding();
                }
            };
            _embeddedKeyboard.ModifiersChanged += mods =>
            {
                _capturedMods = mods;
                _capturedVk = 0;
                UpdateCapturePreviewUi();
            };
            Grid.SetRow(_embeddedKeyboard, 3);
            grid.Children.Add(_embeddedKeyboard);

            return grid;
        }

        private ListBox BuildVirtualizedActionsListBox()
        {
            const string itemTemplateXaml = @"
<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'>
    <Border Background='#181C24' BorderBrush='#232834' BorderThickness='1' CornerRadius='8' Padding='12,9' Margin='0,0,4,6'>
        <Grid>
            <Grid.ColumnDefinitions>
                <ColumnDefinition Width='*'/>
                <ColumnDefinition Width='Auto'/>
            </Grid.ColumnDefinitions>
            <StackPanel Grid.Column='0'>
                <StackPanel Orientation='Horizontal'>
                    <TextBlock Text='{Binding FavStar}' Foreground='{Binding FavBrush}' FontSize='12.5' Margin='0,0,6,0' VerticalAlignment='Center'/>
                    <TextBlock Text='{Binding Title}' Foreground='#F2F4F8' FontWeight='SemiBold' FontSize='13.5' TextTrimming='CharacterEllipsis'/>
                </StackPanel>
                <TextBlock Text='{Binding Description}' Foreground='#8B94A7' FontSize='12' Margin='0,3,8,0' TextTrimming='CharacterEllipsis'/>
            </StackPanel>
            <StackPanel Grid.Column='1' Orientation='Horizontal' VerticalAlignment='Center'>
                <Border Background='#111317' BorderBrush='#252A35' BorderThickness='1' CornerRadius='6' Padding='8,3' Margin='6,0,0,0'>
                    <TextBlock Text='{Binding Category}' Foreground='#7E879B' FontSize='11'/>
                </Border>
                <Border Visibility='{Binding BoundBadgeVisibility}' Background='#3B5CCC' BorderBrush='#4A6CE0' BorderThickness='1' CornerRadius='6' Padding='9,3' Margin='6,0,0,0'>
                    <TextBlock Text='{Binding BoundBadgeText}' Foreground='#FFFFFF' FontWeight='SemiBold' FontSize='11.5'/>
                </Border>
            </StackPanel>
        </Grid>
    </Border>
</DataTemplate>";

            const string itemContainerXaml = @"
<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
       TargetType='ListBoxItem'>
    <Setter Property='HorizontalContentAlignment' Value='Stretch'/>
    <Setter Property='Padding' Value='0'/>
    <Setter Property='Background' Value='Transparent'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Template'>
        <Setter.Value>
            <ControlTemplate TargetType='ListBoxItem'>
                <Border x:Name='Outer' Background='Transparent' CornerRadius='8'>
                    <ContentPresenter/>
                </Border>
                <ControlTemplate.Triggers>
                    <Trigger Property='IsSelected' Value='True'>
                        <Setter TargetName='Outer' Property='Background' Value='#263B82'/>
                    </Trigger>
                </ControlTemplate.Triggers>
            </ControlTemplate>
        </Setter.Value>
    </Setter>
</Style>";

            var lb = new ListBox
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                ItemTemplate = (DataTemplate)System.Windows.Markup.XamlReader.Parse(itemTemplateXaml),
                ItemContainerStyle = (Style)System.Windows.Markup.XamlReader.Parse(itemContainerXaml)
            };
            ScrollViewer.SetHorizontalScrollBarVisibility(lb, ScrollBarVisibility.Disabled);
            VirtualizingPanel.SetIsVirtualizing(lb, true);
            VirtualizingPanel.SetVirtualizationMode(lb, VirtualizationMode.Recycling);

            lb.SelectionChanged += (s, e) =>
            {
                var row = lb.SelectedItem as ActionListRow;
                if (row != null)
                {
                    SelectAction(row.Action);
                }
            };
            return lb;
        }

        private Border BuildSelectedActionBindingCard()
        {
            var card = Theme.CreateCard(new Thickness(16, 14, 16, 14), new Thickness(0));
            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Заголовок и категория выбранной функции
            var topDock = new DockPanel();
            _selCategoryText = new TextBlock
            {
                Text = "Проводник и Система",
                Foreground = Theme.AccentBlueBorder,
                FontWeight = FontWeights.SemiBold,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(_selCategoryText, Dock.Left);
            topDock.Children.Add(_selCategoryText);

            var topActions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            _favToggleBtn = Theme.CreateSecondaryButton("☆ В избранное", (s, e) => ToggleSelectedFavorite());
            _favToggleBtn.Padding = new Thickness(10, 4, 10, 4);
            _favToggleBtn.FontSize = 11.5;
            topActions.Children.Add(_favToggleBtn);

            var runNowBtn = Theme.CreateSecondaryButton("Выполнить сейчас", (s, e) =>
            {
                if (_selectedAction != null) _executor.Execute(_selectedAction, "Тест из библиотеки");
            });
            runNowBtn.Padding = new Thickness(10, 4, 10, 4);
            runNowBtn.FontSize = 11.5;
            runNowBtn.Margin = new Thickness(6, 0, 0, 0);
            topActions.Children.Add(runNowBtn);

            DockPanel.SetDock(topActions, Dock.Right);
            topDock.Children.Add(topActions);
            Grid.SetRow(topDock, 0);
            grid.Children.Add(topDock);

            // Название и описание
            var descStack = new StackPanel { Margin = new Thickness(0, 8, 0, 10) };
            _selTitleText = new TextBlock
            {
                Text = "Выберите функцию",
                Foreground = Theme.TextPrimary,
                FontWeight = FontWeights.Bold,
                FontSize = 16,
                TextWrapping = TextWrapping.Wrap
            };
            _selDescText = new TextBlock
            {
                Text = "",
                Foreground = Theme.TextSecondary,
                FontSize = 12.5,
                Margin = new Thickness(0, 5, 0, 0),
                TextWrapping = TextWrapping.Wrap
            };
            descStack.Children.Add(_selTitleText);
            descStack.Children.Add(_selDescText);
            Grid.SetRow(descStack, 1);
            grid.Children.Add(descStack);

            // Поле захвата клавиш с клавиатуры
            _captureBoxBorder = new Border
            {
                Background = Theme.BgWindow,
                BorderBrush = Theme.AccentBlueBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(14, 10, 14, 10),
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Stretch
            };
            _captureBoxBorder.MouseLeftButtonDown += (s, e) =>
            {
                _isArmedForCapture = true;
                Keyboard.ClearFocus();
                UpdateCapturePreviewUi();
            };

            var capStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            capStack.Children.Add(new TextBlock
            {
                Text = "ВВОД КОМБИНАЦИИ КЛАВИШ",
                Foreground = Theme.TextMuted,
                FontWeight = FontWeights.SemiBold,
                FontSize = 10.5,
                HorizontalAlignment = HorizontalAlignment.Center
            });

            _captureComboText = new TextBlock
            {
                Text = "Нажмите клавиши на клавиатуре...",
                Foreground = Theme.TextPrimary,
                FontWeight = FontWeights.Bold,
                FontSize = 18,
                Margin = new Thickness(0, 5, 0, 4),
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center
            };
            capStack.Children.Add(_captureComboText);

            _captureStatusText = new TextBlock
            {
                Text = "На виртуальной клавиатуре ниже синим отмечены свободные клавиши, чёрным — занятые",
                Foreground = Theme.TextSecondary,
                FontSize = 11.5,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap
            };
            capStack.Children.Add(_captureStatusText);

            _captureBoxBorder.Child = capStack;
            Grid.SetRow(_captureBoxBorder, 2);
            grid.Children.Add(_captureBoxBorder);

            // Кнопки назначения в Активные
            var bottomPanel = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };

            _instantBindCheck = new CheckBox
            {
                Content = "Мгновенно сохранять в «Активные» сразу при вводе",
                IsChecked = _settings.Current.InstantBindOnKeyPress,
                Style = (Style)Application.Current.Resources["MatteToggleSwitch"],
                FontSize = 12,
                Margin = new Thickness(0, 0, 0, 10)
            };
            _instantBindCheck.Click += (s, e) =>
            {
                _settings.Current.InstantBindOnKeyPress = _instantBindCheck.IsChecked == true;
                _settings.Save();
                RefreshSettingsUiValues();
            };
            bottomPanel.Children.Add(_instantBindCheck);

            var actionButtonsGrid = new Grid();
            actionButtonsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            actionButtonsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _bindConfirmBtn = Theme.CreatePrimaryButton("Назначить комбинацию в Активные", (s, e) => CommitCapturedBinding());
            _bindConfirmBtn.Padding = new Thickness(16, 10, 16, 10);
            _bindConfirmBtn.IsEnabled = false;
            Grid.SetColumn(_bindConfirmBtn, 0);
            actionButtonsGrid.Children.Add(_bindConfirmBtn);

            var clearCapBtn = Theme.CreateSecondaryButton("Очистить", (s, e) =>
            {
                _capturedVk = 0;
                _embeddedKeyboard.SetSelection(_capturedMods, 0);
                UpdateCapturePreviewUi();
            });
            clearCapBtn.Padding = new Thickness(14, 10, 14, 10);
            clearCapBtn.Margin = new Thickness(8, 0, 0, 0);
            Grid.SetColumn(clearCapBtn, 1);
            actionButtonsGrid.Children.Add(clearCapBtn);

            bottomPanel.Children.Add(actionButtonsGrid);
            Grid.SetRow(bottomPanel, 3);
            grid.Children.Add(bottomPanel);

            card.Child = grid;
            return card;
        }

        private Grid BuildActiveBindingsView()
        {
            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var headerCard = Theme.CreateCard(new Thickness(16, 12, 16, 12), new Thickness(0, 0, 0, 12));
            var headerGrid = new Grid();
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var leftInfo = new StackPanel { Margin = new Thickness(0, 0, 16, 0) };
            leftInfo.Children.Add(new TextBlock
            {
                Text = "Активные комбинации клавиш",
                Foreground = Theme.TextPrimary,
                FontWeight = FontWeights.Bold,
                FontSize = 16
            });
            _activeHeaderSummary = new TextBlock
            {
                Text = "Все включённые комбинации работают глобально в Windows 11 постоянно, пока вы их не отключите.",
                Foreground = Theme.TextSecondary,
                FontSize = 12.5,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 3, 0, 0)
            };
            leftInfo.Children.Add(_activeHeaderSummary);
            Grid.SetColumn(leftInfo, 0);
            headerGrid.Children.Add(leftInfo);

            var rightBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
            var addMoreBtn = Theme.CreatePrimaryButton("+ Назначить новую", (s, e) => SwitchTab("library"));
            addMoreBtn.Margin = new Thickness(0, 0, 8, 0);

            var enableAllBtn = Theme.CreateSecondaryButton("Включить все", (s, e) => SetAllProfileBindingsState(true));
            enableAllBtn.Margin = new Thickness(0, 0, 8, 0);

            var disableAllBtn = Theme.CreateSecondaryButton("Отключить все", (s, e) => SetAllProfileBindingsState(false));
            disableAllBtn.Margin = new Thickness(0, 0, 8, 0);

            var cheatBtn = Theme.CreateSecondaryButton("Шпаргалка", (s, e) => CustomActionDialogs.ShowCheatSheetDialog(this, _settings));

            rightBtns.Children.Add(addMoreBtn);
            rightBtns.Children.Add(enableAllBtn);
            rightBtns.Children.Add(disableAllBtn);
            rightBtns.Children.Add(cheatBtn);
            Grid.SetColumn(rightBtns, 1);
            headerGrid.Children.Add(rightBtns);

            headerCard.Child = headerGrid;
            Grid.SetRow(headerCard, 0);
            grid.Children.Add(headerCard);

            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            _activeBindingsListPanel = new StackPanel();
            scroll.Content = _activeBindingsListPanel;
            Grid.SetRow(scroll, 1);
            grid.Children.Add(scroll);

            return grid;
        }

        private Grid BuildFullKeyboardView()
        {
            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var headerCard = Theme.CreateCard(new Thickness(16, 12, 16, 12), new Thickness(0, 0, 0, 12));
            var headerGrid = new Grid();
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var info = new StackPanel { Margin = new Thickness(0, 0, 16, 0) };
            info.Children.Add(new TextBlock
            {
                Text = "Интерактивная карта свободных и занятых клавиш Windows 11",
                Foreground = Theme.TextPrimary,
                FontWeight = FontWeights.Bold,
                FontSize = 15.5
            });
            info.Children.Add(new TextBlock
            {
                Text = "Зажмите модификаторы на физической клавиатуре или выберите пресет справа. Клик по любой синей (свободной) клавише перенесёт её в назначение функции.",
                Foreground = Theme.TextSecondary,
                FontSize = 12.5,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 3, 0, 0)
            });
            Grid.SetColumn(info, 0);
            headerGrid.Children.Add(info);

            var presets = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            presets.Children.Add(MakePresetBtn("Ctrl + Alt", HotkeyModifiers.Control | HotkeyModifiers.Alt));
            presets.Children.Add(MakePresetBtn("Ctrl + Shift", HotkeyModifiers.Control | HotkeyModifiers.Shift));
            presets.Children.Add(MakePresetBtn("Alt + Shift", HotkeyModifiers.Alt | HotkeyModifiers.Shift));
            presets.Children.Add(MakePresetBtn("Ctrl + Win", HotkeyModifiers.Control | HotkeyModifiers.Win));
            Grid.SetColumn(presets, 1);
            headerGrid.Children.Add(presets);

            headerCard.Child = headerGrid;
            Grid.SetRow(headerCard, 0);
            grid.Children.Add(headerCard);

            _fullKeyboard = new VirtualKeyboardControl(_hotkeyManager, _settings, false);
            _fullKeyboard.CombinationPicked += (mods, vk) =>
            {
                _capturedMods = mods;
                _capturedVk = vk;
                _embeddedKeyboard.SetSelection(mods, vk);
                UpdateCapturePreviewUi();
                SwitchTab("library");
            };
            _fullKeyboard.ModifiersChanged += mods => RefreshOccupiedSummaryList(mods);
            Grid.SetRow(_fullKeyboard, 1);
            grid.Children.Add(_fullKeyboard);

            var detailsCard = Theme.CreateCard(new Thickness(16, 12, 16, 12), new Thickness(0, 12, 0, 0));
            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            _occupiedDetailsPanel = new StackPanel();
            scroll.Content = _occupiedDetailsPanel;
            detailsCard.Child = scroll;
            Grid.SetRow(detailsCard, 2);
            grid.Children.Add(detailsCard);

            return grid;
        }

        private Button MakePresetBtn(string label, HotkeyModifiers mods)
        {
            var b = Theme.CreateSecondaryButton(label, (s, e) =>
            {
                _fullKeyboard.SetSelection(mods, 0);
                RefreshOccupiedSummaryList(mods);
            });
            b.Padding = new Thickness(12, 6, 12, 6);
            b.FontSize = 12;
            b.Margin = new Thickness(6, 0, 0, 0);
            return b;
        }

        private void SwitchTab(string tab)
        {
            _libraryView.Visibility = tab == "library" ? Visibility.Visible : Visibility.Collapsed;
            _activeView.Visibility = tab == "active" ? Visibility.Visible : Visibility.Collapsed;
            _keyboardView.Visibility = tab == "keyboard" ? Visibility.Visible : Visibility.Collapsed;
            _settingsView.Visibility = tab == "settings" ? Visibility.Visible : Visibility.Collapsed;

            _navLibraryBtn.Style = (Style)Application.Current.Resources[tab == "library" ? "PrimaryBlueButton" : "SecondaryDarkButton"];
            _navActiveBtn.Style = (Style)Application.Current.Resources[tab == "active" ? "PrimaryBlueButton" : "SecondaryDarkButton"];
            _navKeyboardBtn.Style = (Style)Application.Current.Resources[tab == "keyboard" ? "PrimaryBlueButton" : "SecondaryDarkButton"];
            _navSettingsBtn.Style = (Style)Application.Current.Resources[tab == "settings" ? "PrimaryBlueButton" : "SecondaryDarkButton"];

            if (tab == "active") RefreshActiveBindingsTab();
            if (tab == "keyboard")
            {
                _fullKeyboard.RefreshAvailabilityColors();
                RefreshOccupiedSummaryList(_fullKeyboard.ActiveModifiers);
            }
            if (tab == "library")
            {
                _embeddedKeyboard.RefreshAvailabilityColors();
            }
            if (tab == "settings")
            {
                RefreshSettingsUiValues();
                RefreshLogPanel();
            }
        }

        private void AddCustomActionAndSelect(ActionItem item)
        {
            _settings.Current.CustomActions.Insert(0, item);
            _settings.Save();
            RebuildMergedActionsList();
            _navLibraryBtn.Content = "Библиотека (" + _allActions.Count + ")";
            _selectedCategory = "Свои функции";
            RefreshCategoryStrip();
            RefreshActionsList();
            SelectAction(item);
        }

        private void RefreshCategoryStrip()
        {
            _categoryStrip.Children.Clear();
            foreach (string cat in ActionCatalog.Categories)
            {
                string cCopy = cat;
                bool active = string.Equals(cCopy, _selectedCategory, StringComparison.Ordinal);
                int cnt = CountCategoryItems(cCopy);
                string label = cCopy + " (" + cnt + ")";

                var btn = active
                    ? Theme.CreatePrimaryButton(label)
                    : Theme.CreateSecondaryButton(label);
                btn.Padding = new Thickness(13, 6, 13, 6);
                btn.FontSize = 12.5;
                btn.Margin = new Thickness(0, 0, 7, 2);
                btn.Click += (s, e) =>
                {
                    _selectedCategory = cCopy;
                    RefreshCategoryStrip();
                    RefreshActionsList();
                };
                _categoryStrip.Children.Add(btn);
            }
        }

        private int CountCategoryItems(string cat)
        {
            if (cat == "Все функции") return _allActions.Count;
            if (cat == "Избранное") return _allActions.Count(a => _settings.Current.FavoriteActionIds.Contains(a.Id));
            if (cat == "Свои функции") return _settings.Current.CustomActions.Count;
            return _allActions.Count(a => a.Category == cat);
        }

        private void RefreshActionsList()
        {
            string query = (_searchBox != null ? _searchBox.Text : "").Trim().ToLowerInvariant();
            string[] terms = query.Length > 0 ? query.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries) : new string[0];

            var activeBindingsByAction = new Dictionary<string, string>();
            foreach (var b in _settings.Current.Bindings)
            {
                if (!b.IsEnabled) continue;
                if (!string.Equals(b.ProfileName, _settings.Current.ActiveProfile, StringComparison.OrdinalIgnoreCase)) continue;
                if (!activeBindingsByAction.ContainsKey(b.ActionId))
                {
                    activeBindingsByAction[b.ActionId] = b.GetDisplayCombo();
                }
            }

            var favSet = new HashSet<string>(_settings.Current.FavoriteActionIds);
            var rows = new List<ActionListRow>();

            foreach (var a in _allActions)
            {
                if (_selectedCategory == "Избранное" && !favSet.Contains(a.Id)) continue;
                else if (_selectedCategory == "Свои функции" && !a.IsCustom) continue;
                else if (_selectedCategory != "Все функции" && _selectedCategory != "Избранное" && _selectedCategory != "Свои функции" && a.Category != _selectedCategory)
                    continue;

                if (terms.Length > 0)
                {
                    string hay = (a.Title + " " + a.Description + " " + a.Keywords + " " + a.Category).ToLowerInvariant();
                    bool matchAll = true;
                    for (int i = 0; i < terms.Length; i++)
                    {
                        if (!hay.Contains(terms[i])) { matchAll = false; break; }
                    }
                    if (!matchAll) continue;
                }

                string comboBadge;
                bool hasBound = activeBindingsByAction.TryGetValue(a.Id, out comboBadge);
                bool isFav = favSet.Contains(a.Id);

                rows.Add(new ActionListRow
                {
                    Action = a,
                    Title = a.Title,
                    Description = a.Description,
                    Category = a.Category,
                    BoundBadgeText = hasBound ? comboBadge : "",
                    BoundBadgeVisibility = hasBound ? Visibility.Visible : Visibility.Collapsed,
                    FavStar = isFav ? "★" : "•",
                    FavBrush = isFav ? Theme.AccentBlueBorder : Theme.TextMuted
                });
            }

            _actionsListBox.ItemsSource = rows;
            _resultsCountText.Text = string.Format("Найдено функций: {0} из {1}  |  Выберите функцию и нажмите свободную комбинацию клавиш",
                rows.Count, _allActions.Count);

            UpdateActiveTabButtonCount();
        }

        private void SelectAction(ActionItem action)
        {
            _selectedAction = action;
            if (action == null) return;

            _selCategoryText.Text = action.Category;
            _selTitleText.Text = action.Title;
            _selDescText.Text = action.Description;

            bool isFav = _settings.Current.FavoriteActionIds.Contains(action.Id);
            _favToggleBtn.Content = isFav ? "★ В избранном" : "☆ В избранное";

            UpdateCapturePreviewUi();
        }

        private void ToggleSelectedFavorite()
        {
            if (_selectedAction == null) return;
            if (_settings.Current.FavoriteActionIds.Contains(_selectedAction.Id))
                _settings.Current.FavoriteActionIds.Remove(_selectedAction.Id);
            else
                _settings.Current.FavoriteActionIds.Add(_selectedAction.Id);
            _settings.Save();
            SelectAction(_selectedAction);
            RefreshCategoryStrip();
            RefreshActionsList();
        }

        private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
        {
            // Если пользователь печатает в строке поиска или текстовом поле настроек — не перехватываем
            if (Keyboard.FocusedElement is TextBox) return;
            if (_libraryView.Visibility != Visibility.Visible && _keyboardView.Visibility != Visibility.Visible) return;

            Key realKey = (e.Key == Key.System) ? e.SystemKey : e.Key;
            int vk = KeyInterop.VirtualKeyFromKey(realKey);
            if (vk <= 0) return;

            HotkeyModifiers mods = GetCurrentPhysicalModifiers();

            if (_keyboardView.Visibility == Visibility.Visible)
            {
                e.Handled = true;
                _fullKeyboard.SetLivePhysicalKey(mods, vk);
                RefreshOccupiedSummaryList(_fullKeyboard.ActiveModifiers);
                return;
            }

            if (!_isArmedForCapture || _selectedAction == null) return;

            e.Handled = true;
            _capturedMods = mods;

            if (KeyNames.IsModifierVk(vk))
            {
                _capturedVk = 0;
                _embeddedKeyboard.SetLivePhysicalKey(mods, vk);
                UpdateCapturePreviewUi();
                return;
            }

            _capturedVk = vk;
            _embeddedKeyboard.SetLivePhysicalKey(mods, vk);
            UpdateCapturePreviewUi();

            var avail = _hotkeyManager.CheckKeyAvailability(_capturedMods, _capturedVk);
            if (avail.IsFree && _settings.Current.InstantBindOnKeyPress)
            {
                CommitCapturedBinding();
            }
        }

        private void OnWindowPreviewKeyUp(object sender, KeyEventArgs e)
        {
            if (Keyboard.FocusedElement is TextBox) return;
            _embeddedKeyboard.ClearLivePhysicalKey();
            _fullKeyboard.ClearLivePhysicalKey();

            // Если пользователь отпустил модификатор, не выбрав основную клавишу — обновим карту виртуальной клавиатуры
            if (_capturedVk == 0 && (_libraryView.Visibility == Visibility.Visible || _keyboardView.Visibility == Visibility.Visible))
            {
                HotkeyModifiers mods = GetCurrentPhysicalModifiers();
                if (_libraryView.Visibility == Visibility.Visible)
                {
                    _capturedMods = mods;
                    _embeddedKeyboard.SetSelection(mods, 0);
                    UpdateCapturePreviewUi();
                }
            }
        }

        private static HotkeyModifiers GetCurrentPhysicalModifiers()
        {
            HotkeyModifiers m = HotkeyModifiers.None;
            if ((Keyboard.Modifiers & ModifierKeys.Control) != 0) m |= HotkeyModifiers.Control;
            if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0) m |= HotkeyModifiers.Shift;
            if ((Keyboard.Modifiers & ModifierKeys.Alt) != 0) m |= HotkeyModifiers.Alt;
            if ((Win32Native.GetAsyncKeyState(0x5B) & 0x8000) != 0 ||
                (Win32Native.GetAsyncKeyState(0x5C) & 0x8000) != 0)
            {
                m |= HotkeyModifiers.Win;
            }
            return m;
        }

        private void UpdateCapturePreviewUi()
        {
            if (_capturedVk <= 0)
            {
                string modPreview = KeyNames.FormatCombo(_capturedMods, 0);
                _captureComboText.Text = _capturedMods == HotkeyModifiers.None
                    ? "Нажмите комбинацию на клавиатуре..."
                    : (modPreview + " + [Выберите синюю клавишу]");
                _captureStatusText.Text = "Синие клавиши внизу свободны, чёрные — уже заняты";
                _captureStatusText.Foreground = Theme.TextSecondary;
                _captureBoxBorder.BorderBrush = Theme.AccentBlueBorder;
                _bindConfirmBtn.IsEnabled = false;
                return;
            }

            string comboStr = KeyNames.FormatCombo(_capturedMods, _capturedVk);
            _captureComboText.Text = comboStr;

            var avail = _hotkeyManager.CheckKeyAvailability(_capturedMods, _capturedVk);
            if (avail.IsFree)
            {
                _captureStatusText.Text = "Комбинация свободна! Нажмите кнопку ниже для сохранения в «Активные».";
                _captureStatusText.Foreground = Theme.StatusGreen;
                _captureBoxBorder.BorderBrush = Theme.AccentBlueBorder;
                _bindConfirmBtn.IsEnabled = (_selectedAction != null);
            }
            else
            {
                _captureStatusText.Text = "Недоступно: " + avail.OccupiedReason;
                _captureStatusText.Foreground = Theme.DangerRed;
                _captureBoxBorder.BorderBrush = Theme.DangerRed;
                _bindConfirmBtn.IsEnabled = false;
            }
        }

        private void CommitCapturedBinding()
        {
            if (_selectedAction == null || _capturedVk <= 0) return;

            var avail = _hotkeyManager.CheckKeyAvailability(_capturedMods, _capturedVk);
            if (!avail.IsFree)
            {
                _captureStatusText.Text = "Комбинация занята: " + avail.OccupiedReason;
                _captureStatusText.Foreground = Theme.DangerRed;
                return;
            }

            var binding = new HotkeyBinding
            {
                Id = Guid.NewGuid().ToString("N"),
                ProfileName = _settings.Current.ActiveProfile,
                ActionId = _selectedAction.Id,
                ActionTitleSnapshot = _selectedAction.Title,
                ActionCategorySnapshot = _selectedAction.Category,
                Modifiers = (uint)(_capturedMods & (HotkeyModifiers.Control | HotkeyModifiers.Alt | HotkeyModifiers.Shift | HotkeyModifiers.Win)),
                VirtualKey = _capturedVk,
                IsEnabled = true,
                CreatedAt = DateTime.Now.ToString("dd.MM.yyyy HH:mm"),
                LastTriggeredAt = "Никогда",
                TriggerCount = 0
            };

            _settings.Current.Bindings.Insert(0, binding);
            _settings.Save();
            _hotkeyManager.ReloadAllBindings();

            string combo = binding.GetDisplayCombo();
            _capturedVk = 0;
            _embeddedKeyboard.SetSelection(_capturedMods, 0);
            _fullKeyboard.RefreshAvailabilityColors();

            RefreshActionsList();
            RefreshActiveBindingsTab();

            _captureComboText.Text = "Назначено: " + combo;
            _captureStatusText.Text = "Добавлено в раздел «Активные» и уже работает глобально!";
            _captureStatusText.Foreground = Theme.StatusGreen;
            _bindConfirmBtn.IsEnabled = false;

            if (_settings.Current.ShowOsdOnTrigger)
            {
                _osdWindow.ShowToast("Комбинация активирована: " + combo, _selectedAction.Title, 1800, _settings.Current.OsdPosition);
            }
        }

        private void UpdateActiveTabButtonCount()
        {
            int activeCount = _settings.Current.Bindings.Count(b =>
                b.IsEnabled && string.Equals(b.ProfileName, _settings.Current.ActiveProfile, StringComparison.OrdinalIgnoreCase));
            _navActiveBtn.Content = "Активные (" + activeCount + ")";
        }

        private void SetAllProfileBindingsState(bool enabled)
        {
            foreach (var b in _settings.Current.Bindings)
            {
                if (string.Equals(b.ProfileName, _settings.Current.ActiveProfile, StringComparison.OrdinalIgnoreCase))
                {
                    b.IsEnabled = enabled;
                }
            }
            _settings.Save();
            _hotkeyManager.ReloadAllBindings();
            RefreshActiveBindingsTab();
            RefreshActionsList();
            _embeddedKeyboard.RefreshAvailabilityColors();
        }

        private void RefreshActiveBindingsTab()
        {
            UpdateActiveTabButtonCount();
            _activeBindingsListPanel.Children.Clear();

            var profileBindings = _settings.Current.Bindings
                .Where(b => string.Equals(b.ProfileName, _settings.Current.ActiveProfile, StringComparison.OrdinalIgnoreCase))
                .ToList();

            int enabledCnt = profileBindings.Count(b => b.IsEnabled);
            _activeHeaderSummary.Text = string.Format(
                "Профиль «{0}»: включено {1} из {2} назначенных комбинаций. Пока комбинация включена, она работает всегда (включая работу из трея).",
                _settings.Current.ActiveProfile, enabledCnt, profileBindings.Count);

            if (profileBindings.Count == 0)
            {
                var emptyCard = Theme.CreateCard(new Thickness(24), new Thickness(0, 8, 0, 0));
                var st = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
                st.Children.Add(new TextBlock
                {
                    Text = "У вас пока нет назначенных комбинаций в профиле «" + _settings.Current.ActiveProfile + "»",
                    Foreground = Theme.TextPrimary,
                    FontWeight = FontWeights.SemiBold,
                    FontSize = 15,
                    HorizontalAlignment = HorizontalAlignment.Center
                });
                st.Children.Add(new TextBlock
                {
                    Text = "Перейдите в раздел «Библиотека», выберите любую из 639+ функций и нажмите свободную (синюю) комбинацию клавиш.",
                    Foreground = Theme.TextSecondary,
                    FontSize = 13,
                    Margin = new Thickness(0, 6, 0, 14),
                    HorizontalAlignment = HorizontalAlignment.Center
                });
                var goLibBtn = Theme.CreatePrimaryButton("Перейти в библиотеку функций", (s, e) => SwitchTab("library"));
                goLibBtn.HorizontalAlignment = HorizontalAlignment.Center;
                st.Children.Add(goLibBtn);
                emptyCard.Child = st;
                _activeBindingsListPanel.Children.Add(emptyCard);
                return;
            }

            foreach (var b in profileBindings)
            {
                var binding = b;
                var rowCard = Theme.CreateCard(new Thickness(16, 12, 16, 12), new Thickness(0, 0, 0, 8));
                var grid = new Grid();
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                // Бейдж комбинации клавиш
                var comboBadge = new Border
                {
                    Background = binding.IsEnabled ? Theme.AccentBlue : Theme.BgSecondary,
                    BorderBrush = binding.IsEnabled ? Theme.AccentBlueBorder : Theme.BorderControl,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(14, 8, 14, 8),
                    MinWidth = 148,
                    Margin = new Thickness(0, 0, 16, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                comboBadge.Child = new TextBlock
                {
                    Text = binding.GetDisplayCombo(),
                    Foreground = binding.IsEnabled ? Brushes.White : Theme.TextMuted,
                    FontWeight = FontWeights.Bold,
                    FontSize = 13.5,
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                Grid.SetColumn(comboBadge, 0);
                grid.Children.Add(comboBadge);

                // Описание и статистика
                var infoStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                infoStack.Children.Add(new TextBlock
                {
                    Text = binding.ActionTitleSnapshot,
                    Foreground = binding.IsEnabled ? Theme.TextPrimary : Theme.TextMuted,
                    FontWeight = FontWeights.SemiBold,
                    FontSize = 14
                });
                infoStack.Children.Add(new TextBlock
                {
                    Text = string.Format("{0}  •  Срабатываний: {1}  •  Последний запуск: {2}",
                        binding.ActionCategorySnapshot, binding.TriggerCount, binding.LastTriggeredAt),
                    Foreground = Theme.TextSecondary,
                    FontSize = 12,
                    Margin = new Thickness(0, 3, 0, 0)
                });
                Grid.SetColumn(infoStack, 1);
                grid.Children.Add(infoStack);

                // Управление: Переключатель Активна/Отключена, Тест, Удалить
                var ctrlPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

                var toggle = new CheckBox
                {
                    Content = binding.IsEnabled ? "Активна" : "Отключена",
                    IsChecked = binding.IsEnabled,
                    Style = (Style)Application.Current.Resources["MatteToggleSwitch"],
                    Margin = new Thickness(0, 0, 14, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                toggle.Click += (s, e) =>
                {
                    binding.IsEnabled = toggle.IsChecked == true;
                    _settings.Save();
                    _hotkeyManager.ReloadAllBindings();
                    RefreshActiveBindingsTab();
                    RefreshActionsList();
                    _embeddedKeyboard.RefreshAvailabilityColors();
                };
                ctrlPanel.Children.Add(toggle);

                var testBtn = Theme.CreateSecondaryButton("Тест", (s, e) =>
                {
                    var act = _allActions.FirstOrDefault(a => a.Id == binding.ActionId);
                    if (act != null) _executor.Execute(act, binding.GetDisplayCombo());
                });
                testBtn.Padding = new Thickness(12, 7, 12, 7);
                testBtn.FontSize = 12.5;
                testBtn.Margin = new Thickness(0, 0, 8, 0);
                ctrlPanel.Children.Add(testBtn);

                var delBtn = Theme.CreateDangerButton("Удалить", (s, e) =>
                {
                    _settings.Current.Bindings.Remove(binding);
                    _settings.Save();
                    _hotkeyManager.ReloadAllBindings();
                    RefreshActiveBindingsTab();
                    RefreshActionsList();
                    _embeddedKeyboard.RefreshAvailabilityColors();
                });
                delBtn.Padding = new Thickness(12, 7, 12, 7);
                delBtn.FontSize = 12.5;
                ctrlPanel.Children.Add(delBtn);

                Grid.SetColumn(ctrlPanel, 2);
                grid.Children.Add(ctrlPanel);

                rowCard.Child = grid;
                _activeBindingsListPanel.Children.Add(rowCard);
            }
        }

        private void RefreshOccupiedSummaryList(HotkeyModifiers mods)
        {
            if (_occupiedDetailsPanel == null) return;
            _occupiedDetailsPanel.Children.Clear();

            string modLabel = mods == HotkeyModifiers.None ? "Одиночные клавиши (без модификаторов)" : KeyNames.FormatCombo(mods, 0);
            _occupiedDetailsPanel.Children.Add(new TextBlock
            {
                Text = "Детализация занятых (чёрных) клавиш для режима: " + modLabel,
                Foreground = Theme.TextPrimary,
                FontWeight = FontWeights.SemiBold,
                FontSize = 13.5,
                Margin = new Thickness(0, 0, 0, 8)
            });

            int shown = 0;
            int[] checkVks = new int[]
            {
                0x70,0x71,0x72,0x73,0x74,0x75,0x76,0x77,0x78,0x79,0x7A,0x7B,
                'A','B','C','D','E','F','G','H','I','J','K','L','M','N','O','P','Q','R','S','T','U','V','W','X','Y','Z',
                '0','1','2','3','4','5','6','7','8','9', 0x20, 0x09, 0x1B, 0x2C, 0x2D, 0x2E
            };

            foreach (int vk in checkVks)
            {
                var av = _hotkeyManager.CheckKeyAvailability(mods, vk);
                if (!av.IsFree && av.State != KeyAvailabilityState.ProtectedStandard)
                {
                    shown++;
                    var line = new TextBlock
                    {
                        Text = "•  " + KeyNames.FormatCombo(mods, vk) + "  —  " + av.OccupiedReason,
                        Foreground = av.State == KeyAvailabilityState.OccupiedByApp ? Theme.AccentBlueBorder : Theme.TextSecondary,
                        FontSize = 12.5,
                        Margin = new Thickness(0, 2, 0, 2)
                    };
                    _occupiedDetailsPanel.Children.Add(line);
                }
            }

            if (shown == 0)
            {
                _occupiedDetailsPanel.Children.Add(new TextBlock
                {
                    Text = "С выбранными модификаторами нет системных конфликтов — все синие клавиши полностью свободны для назначения!",
                    Foreground = Theme.StatusGreen,
                    FontSize = 12.5
                });
            }
        }

        public void ExportDiagnosticScreenshots(string dir)
        {
            if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
            UpdateLayout();
            SaveVisualPng((FrameworkElement)Content, System.IO.Path.Combine(dir, "tab1_library.png"));

            // Добавим демо-бинд в память только для скриншота вкладки Активные
            var demo = new HotkeyBinding
            {
                ProfileName = _settings.Current.ActiveProfile,
                ActionId = "sys_restart_explorer",
                ActionTitleSnapshot = "Перезапуск Проводника Windows",
                ActionCategorySnapshot = "Проводник и Система",
                Modifiers = (uint)(HotkeyModifiers.Control | HotkeyModifiers.Alt),
                VirtualKey = 'E',
                IsEnabled = true,
                TriggerCount = 3,
                LastTriggeredAt = DateTime.Now.ToString("dd.MM.yyyy HH:mm:ss")
            };
            _settings.Current.Bindings.Add(demo);
            _hotkeyManager.ReloadAllBindings();
            RefreshActionsList();

            SwitchTab("active");
            UpdateLayout();
            SaveVisualPng((FrameworkElement)Content, System.IO.Path.Combine(dir, "tab2_active.png"));

            SwitchTab("keyboard");
            UpdateLayout();
            SaveVisualPng((FrameworkElement)Content, System.IO.Path.Combine(dir, "tab3_keyboard.png"));

            SwitchTab("settings");
            UpdateLayout();
            SaveVisualPng((FrameworkElement)Content, System.IO.Path.Combine(dir, "tab4_settings.png"));
        }

        private static void SaveVisualPng(FrameworkElement el, string path)
        {
            int w = Math.Max(800, (int)Math.Round(el.ActualWidth));
            int h = Math.Max(600, (int)Math.Round(el.ActualHeight));
            var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(el);
            var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
            enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
            using (var fs = System.IO.File.Create(path))
            {
                enc.Save(fs);
            }
        }
    }
}
