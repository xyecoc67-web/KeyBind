using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using KeyBindStudio.Engine;
using KeyBindStudio.Services;

namespace KeyBindStudio.UI
{
    public class TrayManager : IDisposable
    {
        private readonly NotifyIcon _notifyIcon;
        private readonly SettingsService _settings;
        private readonly HotkeyManager _hotkeyManager;
        private readonly ToolStripMenuItem _statusItem;
        private readonly ToolStripMenuItem _toggleGlobalItem;
        private readonly ToolStripMenuItem _profilesMenu;
        private bool _shownFirstHideHint;

        public event Action OpenMainWindowRequested;
        public event Action OpenSettingsRequested;
        public event Action RestartExplorerRequested;
        public event Action ExitApplicationRequested;
        public event Action<string> SwitchProfileRequested;

        public TrayManager(SettingsService settings, HotkeyManager hotkeyManager)
        {
            _settings = settings;
            _hotkeyManager = hotkeyManager;
            _shownFirstHideHint = false;

            Icon appIcon = null;
            try
            {
                string exePath = Process.GetCurrentProcess().MainModule.FileName;
                appIcon = Icon.ExtractAssociatedIcon(exePath);
            }
            catch
            {
            }
            if (appIcon == null) appIcon = SystemIcons.Application;

            var menu = new ContextMenuStrip();
            menu.Renderer = new ToolStripProfessionalRenderer(new DarkTrayColorTable());
            menu.BackColor = Color.FromArgb(21, 24, 30);
            menu.ForeColor = Color.FromArgb(238, 240, 245);
            menu.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
            menu.ShowImageMargin = false;

            var openItem = new ToolStripMenuItem("Открыть KeyBind Studio");
            openItem.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            openItem.Click += (s, e) => { if (OpenMainWindowRequested != null) OpenMainWindowRequested(); };
            menu.Items.Add(openItem);

            _statusItem = new ToolStripMenuItem("Активно комбинаций: 0");
            _statusItem.Enabled = false;
            menu.Items.Add(_statusItem);

            menu.Items.Add(new ToolStripSeparator());

            _toggleGlobalItem = new ToolStripMenuItem("Горячие клавиши включены");
            _toggleGlobalItem.Click += (s, e) =>
            {
                _settings.Current.GlobalHotkeysEnabled = !_settings.Current.GlobalHotkeysEnabled;
                _settings.Save();
                _hotkeyManager.ReloadAllBindings();
                RefreshTrayState();
            };
            menu.Items.Add(_toggleGlobalItem);

            _profilesMenu = new ToolStripMenuItem("Активный профиль");
            menu.Items.Add(_profilesMenu);

            var explorerItem = new ToolStripMenuItem("Перезапустить Проводник Windows");
            explorerItem.Click += (s, e) => { if (RestartExplorerRequested != null) RestartExplorerRequested(); };
            menu.Items.Add(explorerItem);

            var settingsItem = new ToolStripMenuItem("Настройки программы");
            settingsItem.Click += (s, e) => { if (OpenSettingsRequested != null) OpenSettingsRequested(); };
            menu.Items.Add(settingsItem);

            menu.Items.Add(new ToolStripSeparator());

            var exitItem = new ToolStripMenuItem("Выход (Отключить комбинации)");
            exitItem.ForeColor = Color.FromArgb(235, 115, 125);
            exitItem.Click += (s, e) => { if (ExitApplicationRequested != null) ExitApplicationRequested(); };
            menu.Items.Add(exitItem);

            _notifyIcon = new NotifyIcon
            {
                Icon = appIcon,
                Text = "KeyBind Studio — Активные горячие клавиши",
                ContextMenuStrip = menu,
                Visible = true
            };

            _notifyIcon.DoubleClick += (s, e) => { if (OpenMainWindowRequested != null) OpenMainWindowRequested(); };
            _notifyIcon.MouseClick += (s, e) =>
            {
                if (e.Button == MouseButtons.Left && OpenMainWindowRequested != null)
                {
                    OpenMainWindowRequested();
                }
            };

            _hotkeyManager.RegistrationStateChanged += RefreshTrayState;
            _settings.SettingsChanged += RefreshTrayState;
            RefreshTrayState();
        }

        public void RefreshTrayState()
        {
            int count = _hotkeyManager.ActiveRegisteredCount;
            bool enabled = _settings.Current.GlobalHotkeysEnabled;
            _statusItem.Text = enabled
                ? ("Активно комбинаций: " + count + " (" + _settings.Current.ActiveProfile + ")")
                : "Горячие клавиши на паузе";
            _toggleGlobalItem.Text = enabled ? "✓ Горячие клавиши активны (Нажмите для паузы)" : "Включить горячие клавиши";
            _notifyIcon.Text = enabled
                ? ("KeyBind Studio — Активно: " + count + " комб.")
                : "KeyBind Studio — На паузе";

            _profilesMenu.DropDownItems.Clear();
            foreach (string prof in _settings.Current.Profiles)
            {
                string pCopy = prof;
                bool active = string.Equals(pCopy, _settings.Current.ActiveProfile, StringComparison.OrdinalIgnoreCase);
                var item = new ToolStripMenuItem((active ? "● " : "   ") + pCopy);
                item.BackColor = Color.FromArgb(21, 24, 30);
                item.ForeColor = Color.FromArgb(238, 240, 245);
                item.Click += (s, e) =>
                {
                    if (SwitchProfileRequested != null) SwitchProfileRequested(pCopy);
                };
                _profilesMenu.DropDownItems.Add(item);
            }
        }

        public void NotifyMinimizedToTray()
        {
            if (!_settings.Current.ShowTrayBalloonOnFirstHide || _shownFirstHideHint) return;
            _shownFirstHideHint = true;
            try
            {
                _notifyIcon.ShowBalloonTip(
                    2200,
                    "KeyBind Studio работает в фоне",
                    "Все активные комбинации клавиш продолжают работать. Нажмите на значок в трее, чтобы открыть окно.",
                    ToolTipIcon.None);
            }
            catch
            {
            }
        }

        public void Dispose()
        {
            if (_notifyIcon != null)
            {
                _notifyIcon.Visible = false;
                _notifyIcon.Dispose();
            }
        }

        private class DarkTrayColorTable : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground { get { return Color.FromArgb(21, 24, 30); } }
            public override Color MenuBorder { get { return Color.FromArgb(37, 42, 53); } }
            public override Color MenuItemBorder { get { return Color.FromArgb(74, 108, 224); } }
            public override Color MenuItemSelected { get { return Color.FromArgb(59, 92, 204); } }
            public override Color MenuItemSelectedGradientBegin { get { return Color.FromArgb(59, 92, 204); } }
            public override Color MenuItemSelectedGradientEnd { get { return Color.FromArgb(59, 92, 204); } }
            public override Color MenuItemPressedGradientBegin { get { return Color.FromArgb(49, 78, 179); } }
            public override Color MenuItemPressedGradientEnd { get { return Color.FromArgb(49, 78, 179); } }
            public override Color SeparatorDark { get { return Color.FromArgb(35, 40, 50); } }
            public override Color SeparatorLight { get { return Color.FromArgb(35, 40, 50); } }
            public override Color ImageMarginGradientBegin { get { return Color.FromArgb(21, 24, 30); } }
            public override Color ImageMarginGradientMiddle { get { return Color.FromArgb(21, 24, 30); } }
            public override Color ImageMarginGradientEnd { get { return Color.FromArgb(21, 24, 30); } }
        }
    }
}
