using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;
using KeyBindStudio.Engine;
using KeyBindStudio.Models;
using KeyBindStudio.Services;

namespace KeyBindStudio.UI
{
    public static class CustomActionDialogs
    {
        private static Window CreateBaseDialog(Window owner, string title, double width, double height)
        {
            var win = new Window
            {
                Owner = owner,
                Title = title,
                Width = width,
                Height = height,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Background = Theme.BgWindow,
                Foreground = Theme.TextPrimary,
                FontFamily = Theme.AppFont,
                ResizeMode = ResizeMode.NoResize,
                UseLayoutRounding = true,
                SnapsToDevicePixels = true
            };
            win.SourceInitialized += (s, e) =>
            {
                IntPtr hwnd = new WindowInteropHelper(win).Handle;
                Win32Native.ApplyWindows11DarkWindowChrome(hwnd);
            };
            return win;
        }

        // Диалог кнопки "Добавить" — создание произвольной пользовательской функции
        public static ActionItem ShowAddCustomActionDialog(Window owner)
        {
            ActionItem created = null;
            var win = CreateBaseDialog(owner, "Добавить свою функцию", 540, 490);

            var root = new Grid { Margin = new Thickness(20) };
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var form = new StackPanel();
            form.Children.Add(MakeLabel("Название функции"));
            var titleBox = new TextBox { Style = (Style)Application.Current.Resources["DarkTextBox"], Text = "" };
            form.Children.Add(titleBox);

            form.Children.Add(MakeLabel("Тип действия", 12));
            var typePanel = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
            ActionKind selectedKind = ActionKind.LaunchProcess;
            var kindButtons = new List<Button>();

            var kinds = new Tuple<string, ActionKind>[]
            {
                Tuple.Create("Программа .EXE", ActionKind.LaunchProcess),
                Tuple.Create("Папка / Сайт URL", ActionKind.OpenTarget),
                Tuple.Create("PowerShell", ActionKind.RunPowerShell),
                Tuple.Create("Команда CMD", ActionKind.RunCmd),
                Tuple.Create("Вставить текст", ActionKind.PasteText),
                Tuple.Create("Макрос клавиш", ActionKind.SendKeysMacro)
            };

            TextBlock targetLabel = MakeLabel("Путь к .EXE файлу", 12);
            Button browseBtn = null;

            Action refreshKindButtons = () =>
            {
                for (int i = 0; i < kinds.Length; i++)
                {
                    bool active = kinds[i].Item2 == selectedKind;
                    kindButtons[i].Style = (Style)Application.Current.Resources[active ? "PrimaryBlueButton" : "SecondaryDarkButton"];
                    kindButtons[i].Padding = new Thickness(12, 6, 12, 6);
                    kindButtons[i].FontSize = 12.5;
                }
                if (browseBtn != null)
                {
                    browseBtn.Visibility = (selectedKind == ActionKind.LaunchProcess || selectedKind == ActionKind.OpenTarget)
                        ? Visibility.Visible : Visibility.Collapsed;
                }
                switch (selectedKind)
                {
                    case ActionKind.LaunchProcess: targetLabel.Text = "Путь к исполняемому файлу (.exe, .bat)"; break;
                    case ActionKind.OpenTarget: targetLabel.Text = "Путь к папке, документу или https:// ссылка"; break;
                    case ActionKind.RunPowerShell: targetLabel.Text = "Скрипт или команда PowerShell"; break;
                    case ActionKind.RunCmd: targetLabel.Text = "Команда CMD"; break;
                    case ActionKind.PasteText: targetLabel.Text = "Текст для быстрой вставки"; break;
                    case ActionKind.SendKeysMacro: targetLabel.Text = "Последовательность клавиш SendKeys (напр. ^s или {F5})"; break;
                }
            };

            for (int i = 0; i < kinds.Length; i++)
            {
                var item = kinds[i];
                var b = Theme.CreateSecondaryButton(item.Item1, (s, e) =>
                {
                    selectedKind = item.Item2;
                    refreshKindButtons();
                });
                b.Margin = new Thickness(0, 0, 6, 6);
                kindButtons.Add(b);
                typePanel.Children.Add(b);
            }
            form.Children.Add(typePanel);

            form.Children.Add(targetLabel);
            var pathGrid = new Grid();
            pathGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            pathGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var payloadBox = new TextBox { Style = (Style)Application.Current.Resources["DarkTextBox"] };
            Grid.SetColumn(payloadBox, 0);
            pathGrid.Children.Add(payloadBox);

            browseBtn = Theme.CreateSecondaryButton("Обзор...", (s, e) =>
            {
                var dlg = new OpenFileDialog
                {
                    Filter = "Программы и скрипты (*.exe;*.bat;*.cmd;*.ps1;*.lnk)|*.exe;*.bat;*.cmd;*.ps1;*.lnk|Все файлы (*.*)|*.*"
                };
                if (dlg.ShowDialog(win) == true)
                {
                    payloadBox.Text = dlg.FileName;
                    if (string.IsNullOrWhiteSpace(titleBox.Text))
                    {
                        titleBox.Text = "Запустить " + Path.GetFileNameWithoutExtension(dlg.FileName);
                    }
                }
            });
            browseBtn.Margin = new Thickness(8, 0, 0, 0);
            Grid.SetColumn(browseBtn, 1);
            pathGrid.Children.Add(browseBtn);
            form.Children.Add(pathGrid);

            form.Children.Add(MakeLabel("Аргументы запуска / Краткое описание (необязательно)", 12));
            var argsBox = new TextBox { Style = (Style)Application.Current.Resources["DarkTextBox"] };
            form.Children.Add(argsBox);

            var adminCheck = new CheckBox
            {
                Content = "Запускать с правами Администратора (UAC)",
                Style = (Style)Application.Current.Resources["MatteToggleSwitch"],
                Margin = new Thickness(0, 14, 0, 0)
            };
            form.Children.Add(adminCheck);

            refreshKindButtons();
            Grid.SetRow(form, 0);
            root.Children.Add(form);

            var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var cancelBtn = Theme.CreateSecondaryButton("Отмена", (s, e) => win.Close());
            cancelBtn.Margin = new Thickness(0, 0, 10, 0);
            var saveBtn = Theme.CreatePrimaryButton("Добавить в библиотеку", (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(payloadBox.Text))
                {
                    MessageBox.Show(win, "Укажите путь, команду или текст для выполнения.", "Проверка", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                string t = string.IsNullOrWhiteSpace(titleBox.Text)
                    ? ("Своя функция: " + Path.GetFileName(payloadBox.Text.Trim()))
                    : titleBox.Text.Trim();
                created = new ActionItem
                {
                    Id = "custom_" + Guid.NewGuid().ToString("N"),
                    Title = t,
                    Description = string.IsNullOrWhiteSpace(argsBox.Text) ? payloadBox.Text.Trim() : (payloadBox.Text.Trim() + " " + argsBox.Text.Trim()),
                    Category = "Свои функции",
                    Keywords = "своя функция пользовательская custom " + t.ToLowerInvariant(),
                    Kind = selectedKind,
                    Payload = payloadBox.Text.Trim(),
                    Arguments = argsBox.Text.Trim(),
                    RunAsAdmin = adminCheck.IsChecked == true,
                    IsCustom = true
                };
                win.DialogResult = true;
                win.Close();
            });
            footer.Children.Add(cancelBtn);
            footer.Children.Add(saveBtn);
            Grid.SetRow(footer, 1);
            root.Children.Add(footer);

            win.Content = root;
            win.ShowDialog();
            return created;
        }

        // Диалог кнопки "Из запущенных" — выбор любого активного процесса ПК
        public static ActionItem ShowPickFromRunningDialog(Window owner)
        {
            ActionItem picked = null;
            var win = CreateBaseDialog(owner, "Добавить функцию из запущенных программ", 620, 520);

            var root = new Grid { Margin = new Thickness(18) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var searchBox = new TextBox
            {
                Style = (Style)Application.Current.Resources["DarkTextBox"],
                Margin = new Thickness(0, 0, 0, 10)
            };
            Grid.SetRow(searchBox, 0);
            root.Children.Add(searchBox);

            var listBox = new ListBox
            {
                Background = Theme.BgPanel,
                BorderBrush = Theme.BorderControl,
                BorderThickness = new Thickness(1),
                Foreground = Theme.TextPrimary
            };
            Grid.SetRow(listBox, 1);
            root.Children.Add(listBox);

            var entries = new List<Tuple<string, string, string>>();
            var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var pr in Process.GetProcesses().OrderBy(p => p.ProcessName))
            {
                try
                {
                    if (pr.Id <= 4) continue;
                    string exe = pr.MainModule.FileName;
                    if (string.IsNullOrEmpty(exe) || !seenPaths.Add(exe)) continue;
                    string wTitle = pr.MainWindowTitle;
                    string label = string.IsNullOrWhiteSpace(wTitle)
                        ? pr.ProcessName + ".exe"
                        : (pr.ProcessName + " — " + wTitle);
                    entries.Add(Tuple.Create(label, exe, pr.ProcessName));
                }
                catch { }
            }

            Action<string> applyFilter = q =>
            {
                listBox.Items.Clear();
                string low = (q ?? "").Trim().ToLowerInvariant();
                foreach (var item in entries)
                {
                    if (low.Length > 0 &&
                        !item.Item1.ToLowerInvariant().Contains(low) &&
                        !item.Item2.ToLowerInvariant().Contains(low))
                        continue;

                    var sp = new StackPanel { Margin = new Thickness(4, 5, 4, 5) };
                    sp.Children.Add(new TextBlock
                    {
                        Text = item.Item1,
                        Foreground = Theme.TextPrimary,
                        FontWeight = FontWeights.SemiBold,
                        FontSize = 13
                    });
                    sp.Children.Add(new TextBlock
                    {
                        Text = item.Item2,
                        Foreground = Theme.TextMuted,
                        FontSize = 11.5
                    });
                    listBox.Items.Add(new ListBoxItem { Content = sp, Tag = item });
                }
            };

            searchBox.TextChanged += (s, e) => applyFilter(searchBox.Text);
            applyFilter("");

            var footer = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 12, 0, 0)
            };

            var cancelBtn = Theme.CreateSecondaryButton("Отмена", (s, e) => win.Close());
            cancelBtn.Margin = new Thickness(0, 0, 10, 0);

            var addLaunchBtn = Theme.CreatePrimaryButton("Добавить запуск .EXE", (s, e) =>
            {
                var sel = listBox.SelectedItem as ListBoxItem;
                if (sel == null) return;
                var info = (Tuple<string, string, string>)sel.Tag;
                picked = new ActionItem
                {
                    Id = "custom_" + Guid.NewGuid().ToString("N"),
                    Title = "Запустить " + info.Item3,
                    Description = "Запуск программы: " + info.Item2,
                    Category = "Свои функции",
                    Keywords = "запустить программа custom " + info.Item3.ToLowerInvariant(),
                    Kind = ActionKind.LaunchProcess,
                    Payload = info.Item2,
                    IsCustom = true
                };
                win.DialogResult = true;
                win.Close();
            });

            footer.Children.Add(cancelBtn);
            footer.Children.Add(addLaunchBtn);
            Grid.SetRow(footer, 2);
            root.Children.Add(footer);

            win.Content = root;
            win.ShowDialog();
            return picked;
        }

        // Диалог кнопки "Список / .EXE" — список программ меню Пуск + прямой выбор .EXE с диска
        public static ActionItem ShowInstalledExePickerDialog(Window owner)
        {
            ActionItem picked = null;
            var win = CreateBaseDialog(owner, "Список программ и выбор .EXE", 620, 520);

            var root = new Grid { Margin = new Thickness(18) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var topGrid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var searchBox = new TextBox { Style = (Style)Application.Current.Resources["DarkTextBox"] };
            Grid.SetColumn(searchBox, 0);
            topGrid.Children.Add(searchBox);

            var browseDiskBtn = Theme.CreatePrimaryButton("Выбрать .EXE на диске...", (s, e) =>
            {
                var dlg = new OpenFileDialog
                {
                    Filter = "Исполняемые файлы (*.exe;*.bat;*.cmd;*.lnk)|*.exe;*.bat;*.cmd;*.lnk|Все файлы (*.*)|*.*"
                };
                if (dlg.ShowDialog(win) == true)
                {
                    string name = Path.GetFileNameWithoutExtension(dlg.FileName);
                    picked = new ActionItem
                    {
                        Id = "custom_" + Guid.NewGuid().ToString("N"),
                        Title = "Запустить " + name,
                        Description = dlg.FileName,
                        Category = "Свои функции",
                        Keywords = "exe программа " + name.ToLowerInvariant(),
                        Kind = ActionKind.LaunchProcess,
                        Payload = dlg.FileName,
                        IsCustom = true
                    };
                    win.DialogResult = true;
                    win.Close();
                }
            });
            browseDiskBtn.Margin = new Thickness(10, 0, 0, 0);
            Grid.SetColumn(browseDiskBtn, 1);
            topGrid.Children.Add(browseDiskBtn);

            Grid.SetRow(topGrid, 0);
            root.Children.Add(topGrid);

            var listBox = new ListBox
            {
                Background = Theme.BgPanel,
                BorderBrush = Theme.BorderControl,
                BorderThickness = new Thickness(1),
                Foreground = Theme.TextPrimary
            };
            Grid.SetRow(listBox, 1);
            root.Children.Add(listBox);

            var shortcuts = new List<Tuple<string, string>>();
            string[] startDirs = new string[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),
                Environment.GetFolderPath(Environment.SpecialFolder.Programs)
            };
            var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string dir in startDirs)
            {
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) continue;
                try
                {
                    foreach (string lnk in Directory.GetFiles(dir, "*.lnk", SearchOption.AllDirectories))
                    {
                        string title = Path.GetFileNameWithoutExtension(lnk);
                        if (title.ToLowerInvariant().Contains("uninstall") || title.ToLowerInvariant().Contains("удалить")) continue;
                        if (seenNames.Add(title))
                        {
                            shortcuts.Add(Tuple.Create(title, lnk));
                        }
                    }
                }
                catch { }
            }
            shortcuts = shortcuts.OrderBy(t => t.Item1).ToList();

            Action<string> filterList = q =>
            {
                listBox.Items.Clear();
                string low = (q ?? "").Trim().ToLowerInvariant();
                foreach (var sc in shortcuts)
                {
                    if (low.Length > 0 && !sc.Item1.ToLowerInvariant().Contains(low)) continue;
                    var sp = new StackPanel { Margin = new Thickness(4, 5, 4, 5) };
                    sp.Children.Add(new TextBlock { Text = sc.Item1, Foreground = Theme.TextPrimary, FontWeight = FontWeights.SemiBold, FontSize = 13 });
                    sp.Children.Add(new TextBlock { Text = sc.Item2, Foreground = Theme.TextMuted, FontSize = 11 });
                    listBox.Items.Add(new ListBoxItem { Content = sp, Tag = sc });
                }
            };

            searchBox.TextChanged += (s, e) => filterList(searchBox.Text);
            filterList("");

            var footer = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 12, 0, 0)
            };
            var cancelBtn = Theme.CreateSecondaryButton("Закрыть", (s, e) => win.Close());
            cancelBtn.Margin = new Thickness(0, 0, 10, 0);
            var selectBtn = Theme.CreatePrimaryButton("Добавить выбранную программу", (s, e) =>
            {
                var sel = listBox.SelectedItem as ListBoxItem;
                if (sel == null) return;
                var sc = (Tuple<string, string>)sel.Tag;
                picked = new ActionItem
                {
                    Id = "custom_" + Guid.NewGuid().ToString("N"),
                    Title = "Запустить " + sc.Item1,
                    Description = "Ярлык программы: " + sc.Item2,
                    Category = "Свои функции",
                    Keywords = "программа пуск exe " + sc.Item1.ToLowerInvariant(),
                    Kind = ActionKind.OpenTarget,
                    Payload = sc.Item2,
                    IsCustom = true
                };
                win.DialogResult = true;
                win.Close();
            });
            footer.Children.Add(cancelBtn);
            footer.Children.Add(selectBtn);
            Grid.SetRow(footer, 2);
            root.Children.Add(footer);

            win.Content = root;
            win.ShowDialog();
            return picked;
        }

        public static void ShowCheatSheetDialog(Window owner, SettingsService settings)
        {
            var win = CreateBaseDialog(owner, "Шпаргалка активных комбинаций — " + settings.Current.ActiveProfile, 580, 480);
            var root = new Grid { Margin = new Thickness(18) };
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            var stack = new StackPanel();

            var active = settings.Current.Bindings
                .Where(b => b.IsEnabled && string.Equals(b.ProfileName, settings.Current.ActiveProfile, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (active.Count == 0)
            {
                stack.Children.Add(new TextBlock
                {
                    Text = "В текущем профиле пока нет включённых комбинаций.",
                    Foreground = Theme.TextSecondary,
                    FontSize = 13.5,
                    Margin = new Thickness(4, 12, 4, 12)
                });
            }
            else
            {
                foreach (var b in active)
                {
                    var row = Theme.CreateCard(new Thickness(12, 9, 12, 9), new Thickness(0, 0, 0, 6));
                    var dp = new DockPanel();
                    var badge = new Border
                    {
                        Background = Theme.AccentBlue,
                        BorderBrush = Theme.AccentBlueBorder,
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(6),
                        Padding = new Thickness(10, 4, 10, 4),
                        Margin = new Thickness(0, 0, 12, 0)
                    };
                    badge.Child = new TextBlock
                    {
                        Text = b.GetDisplayCombo(),
                        Foreground = Brushes.White,
                        FontWeight = FontWeights.SemiBold,
                        FontSize = 12.5
                    };
                    DockPanel.SetDock(badge, Dock.Left);
                    dp.Children.Add(badge);

                    dp.Children.Add(new TextBlock
                    {
                        Text = b.ActionTitleSnapshot,
                        Foreground = Theme.TextPrimary,
                        FontSize = 13.5,
                        VerticalAlignment = VerticalAlignment.Center
                    });
                    row.Child = dp;
                    stack.Children.Add(row);
                }
            }

            scroll.Content = stack;
            Grid.SetRow(scroll, 0);
            root.Children.Add(scroll);

            var closeBtn = Theme.CreatePrimaryButton("Готово", (s, e) => win.Close());
            closeBtn.HorizontalAlignment = HorizontalAlignment.Right;
            closeBtn.Margin = new Thickness(0, 12, 0, 0);
            Grid.SetRow(closeBtn, 1);
            root.Children.Add(closeBtn);

            win.Content = root;
            win.ShowDialog();
        }

        private static TextBlock MakeLabel(string text, double topMargin = 0)
        {
            return new TextBlock
            {
                Text = text,
                Foreground = Theme.TextSecondary,
                FontSize = 12.5,
                Margin = new Thickness(0, topMargin, 0, 5)
            };
        }
    }
}
