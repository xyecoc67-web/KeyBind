using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using KeyBindStudio.Engine;

namespace KeyBindStudio.UI
{
    public class OsdOverlayWindow : Window
    {
        private readonly TextBlock _titleBlock;
        private readonly TextBlock _subBlock;
        private readonly DispatcherTimer _hideTimer;

        public OsdOverlayWindow()
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            Topmost = true;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight;
            ShowActivated = false;
            Focusable = false;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;

            var outer = new Border
            {
                Background = Theme.BgWindow,
                BorderBrush = Theme.AccentBlueBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(16, 12, 18, 12),
                MinWidth = 280,
                MaxWidth = 460
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var badge = new Border
            {
                Width = 8,
                CornerRadius = new CornerRadius(4),
                Background = Theme.AccentBlue,
                Margin = new Thickness(0, 2, 12, 2)
            };
            Grid.SetColumn(badge, 0);
            grid.Children.Add(badge);

            var stack = new StackPanel();
            _titleBlock = new TextBlock
            {
                Foreground = Theme.TextPrimary,
                FontFamily = Theme.AppFont,
                FontWeight = FontWeights.SemiBold,
                FontSize = 13.5,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            _subBlock = new TextBlock
            {
                Foreground = Theme.TextSecondary,
                FontFamily = Theme.AppFont,
                FontSize = 12,
                Margin = new Thickness(0, 3, 0, 0),
                TextWrapping = TextWrapping.Wrap
            };
            stack.Children.Add(_titleBlock);
            stack.Children.Add(_subBlock);
            Grid.SetColumn(stack, 1);
            grid.Children.Add(stack);

            outer.Child = grid;
            Content = outer;

            _hideTimer = new DispatcherTimer();
            _hideTimer.Tick += (s, e) =>
            {
                _hideTimer.Stop();
                Hide();
            };
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            int ex = Win32Native.GetWindowLong(hwnd, Win32Native.GWL_EXSTYLE);
            Win32Native.SetWindowLong(hwnd, Win32Native.GWL_EXSTYLE,
                ex | Win32Native.WS_EX_TOOLWINDOW | Win32Native.WS_EX_NOACTIVATE | Win32Native.WS_EX_TRANSPARENT);
        }

        public void ShowToast(string title, string subtitle, int durationMs, string position)
        {
            _titleBlock.Text = title ?? "";
            _subBlock.Text = subtitle ?? "";

            if (!IsVisible) Show();
            UpdateLayout();

            var wa = SystemParameters.WorkArea;
            double w = ActualWidth > 0 ? ActualWidth : 320;
            double h = ActualHeight > 0 ? ActualHeight : 68;
            const double margin = 20;

            if (position == "TopRight")
            {
                Left = wa.Right - w - margin;
                Top = wa.Top + margin;
            }
            else if (position == "TopCenter")
            {
                Left = wa.Left + (wa.Width - w) / 2;
                Top = wa.Top + margin;
            }
            else if (position == "BottomCenter")
            {
                Left = wa.Left + (wa.Width - w) / 2;
                Top = wa.Bottom - h - margin;
            }
            else
            {
                Left = wa.Right - w - margin;
                Top = wa.Bottom - h - margin;
            }

            _hideTimer.Stop();
            _hideTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(700, durationMs));
            _hideTimer.Start();
        }
    }
}
