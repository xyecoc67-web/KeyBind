using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;

namespace KeyBindStudio.UI
{
    public static class Theme
    {
        // Точные цвета, измеренные попиксельно с фото-референса (без бликов, без градиентов и без свечения)
        public static readonly Color BgWindowColor = Color.FromRgb(0x11, 0x13, 0x17);       // #111317
        public static readonly Color BgPanelColor = Color.FromRgb(0x15, 0x18, 0x1E);        // #15181E
        public static readonly Color BgInputColor = Color.FromRgb(0x17, 0x1A, 0x21);        // #171A21
        public static readonly Color BgSecondaryColor = Color.FromRgb(0x1D, 0x21, 0x29);    // #1D2129 (кнопки "Из запущенных", "Список / .EXE")
        public static readonly Color BgSecondaryHoverColor = Color.FromRgb(0x25, 0x2A, 0x34); // #252A34
        public static readonly Color BgSecondaryPressColor = Color.FromRgb(0x17, 0x1A, 0x20); // #171A20

        public static readonly Color AccentBlueColor = Color.FromRgb(0x3B, 0x5C, 0xCC);     // #3B5CCC (кнопка "Добавить" и свободные клавиши)
        public static readonly Color AccentBlueBorderColor = Color.FromRgb(0x4A, 0x6C, 0xE0); // #4A6CE0
        public static readonly Color AccentBlueHoverColor = Color.FromRgb(0x45, 0x67, 0xDB); // #4567DB
        public static readonly Color AccentBluePressColor = Color.FromRgb(0x31, 0x4E, 0xB3); // #314EB3

        public static readonly Color OccupiedBlackColor = Color.FromRgb(0x08, 0x09, 0x0C);  // #08090C (занятые клавиши — чёрный)
        public static readonly Color OccupiedBorderColor = Color.FromRgb(0x18, 0x1B, 0x22); // #181B22
        public static readonly Color OccupiedTextColor = Color.FromRgb(0x50, 0x58, 0x68);   // #505868

        public static readonly Color BorderSubtleColor = Color.FromRgb(0x1F, 0x24, 0x2E);   // #1F242E
        public static readonly Color BorderControlColor = Color.FromRgb(0x25, 0x2A, 0x35);  // #252A35

        public static readonly SolidColorBrush BgWindow = Freeze(new SolidColorBrush(BgWindowColor));
        public static readonly SolidColorBrush BgPanel = Freeze(new SolidColorBrush(BgPanelColor));
        public static readonly SolidColorBrush BgInput = Freeze(new SolidColorBrush(BgInputColor));
        public static readonly SolidColorBrush BgSecondary = Freeze(new SolidColorBrush(BgSecondaryColor));
        public static readonly SolidColorBrush BgSecondaryHover = Freeze(new SolidColorBrush(BgSecondaryHoverColor));

        public static readonly SolidColorBrush AccentBlue = Freeze(new SolidColorBrush(AccentBlueColor));
        public static readonly SolidColorBrush AccentBlueBorder = Freeze(new SolidColorBrush(AccentBlueBorderColor));
        public static readonly SolidColorBrush AccentBlueHover = Freeze(new SolidColorBrush(AccentBlueHoverColor));
        public static readonly SolidColorBrush AccentBlueMuted = Freeze(new SolidColorBrush(Color.FromRgb(0x22, 0x34, 0x70)));

        public static readonly SolidColorBrush OccupiedBlack = Freeze(new SolidColorBrush(OccupiedBlackColor));
        public static readonly SolidColorBrush OccupiedBorder = Freeze(new SolidColorBrush(OccupiedBorderColor));
        public static readonly SolidColorBrush OccupiedText = Freeze(new SolidColorBrush(OccupiedTextColor));

        public static readonly SolidColorBrush BorderSubtle = Freeze(new SolidColorBrush(BorderSubtleColor));
        public static readonly SolidColorBrush BorderControl = Freeze(new SolidColorBrush(BorderControlColor));

        public static readonly SolidColorBrush TextPrimary = Freeze(new SolidColorBrush(Color.FromRgb(0xF2, 0xF4, 0xF8)));
        public static readonly SolidColorBrush TextSecondary = Freeze(new SolidColorBrush(Color.FromRgb(0x9A, 0xA3, 0xB5)));
        public static readonly SolidColorBrush TextMuted = Freeze(new SolidColorBrush(Color.FromRgb(0x68, 0x71, 0x82)));
        public static readonly SolidColorBrush StatusGreen = Freeze(new SolidColorBrush(Color.FromRgb(0x2E, 0x9E, 0x6B)));
        public static readonly SolidColorBrush DangerRed = Freeze(new SolidColorBrush(Color.FromRgb(0xA6, 0x3A, 0x46)));

        public static readonly FontFamily AppFont = new FontFamily("Segoe UI");

        private static SolidColorBrush Freeze(SolidColorBrush b)
        {
            b.Freeze();
            return b;
        }

        public static ResourceDictionary BuildGlobalResources()
        {
            const string xaml = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                    xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>

    <!-- Тёмный минималистичный ScrollBar без системных серых рамок -->
    <Style x:Key='DarkScrollBarThumb' TargetType='{x:Type Thumb}'>
        <Setter Property='SnapsToDevicePixels' Value='True'/>
        <Setter Property='OverridesDefaultStyle' Value='True'/>
        <Setter Property='IsTabStop' Value='False'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='{x:Type Thumb}'>
                    <Border x:Name='ThumbBd' Background='#272C38' CornerRadius='3' Margin='2,1,2,1'/>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsMouseOver' Value='True'>
                            <Setter TargetName='ThumbBd' Property='Background' Value='#384052'/>
                        </Trigger>
                        <Trigger Property='IsDragging' Value='True'>
                            <Setter TargetName='ThumbBd' Property='Background' Value='#3B5CCC'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style TargetType='{x:Type ScrollBar}'>
        <Setter Property='SnapsToDevicePixels' Value='True'/>
        <Setter Property='OverridesDefaultStyle' Value='True'/>
        <Setter Property='Width' Value='10'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='{x:Type ScrollBar}'>
                    <Grid Background='Transparent'>
                        <Track Name='PART_Track' IsDirectionReversed='True'>
                            <Track.Thumb>
                                <Thumb Style='{StaticResource DarkScrollBarThumb}'/>
                            </Track.Thumb>
                        </Track>
                    </Grid>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
        <Style.Triggers>
            <Trigger Property='Orientation' Value='Horizontal'>
                <Setter Property='Width' Value='Auto'/>
                <Setter Property='Height' Value='10'/>
                <Setter Property='Template'>
                    <Setter.Value>
                        <ControlTemplate TargetType='{x:Type ScrollBar}'>
                            <Grid Background='Transparent'>
                                <Track Name='PART_Track' IsDirectionReversed='False'>
                                    <Track.Thumb>
                                        <Thumb Style='{StaticResource DarkScrollBarThumb}'/>
                                    </Track.Thumb>
                                </Track>
                            </Grid>
                        </ControlTemplate>
                    </Setter.Value>
                </Setter>
            </Trigger>
        </Style.Triggers>
    </Style>

    <!-- Матовая синяя акцентная кнопка как 'Добавить' на референсе (CornerRadius=8, #3B5CCC, 1px #4A6CE0, без свечения) -->
    <Style x:Key='PrimaryBlueButton' TargetType='{x:Type Button}'>
        <Setter Property='Background' Value='#3B5CCC'/>
        <Setter Property='BorderBrush' Value='#4A6CE0'/>
        <Setter Property='Foreground' Value='#FFFFFF'/>
        <Setter Property='BorderThickness' Value='1'/>
        <Setter Property='FontFamily' Value='Segoe UI'/>
        <Setter Property='FontWeight' Value='SemiBold'/>
        <Setter Property='FontSize' Value='13.5'/>
        <Setter Property='Padding' Value='18,9'/>
        <Setter Property='Cursor' Value='Hand'/>
        <Setter Property='SnapsToDevicePixels' Value='True'/>
        <Setter Property='UseLayoutRounding' Value='True'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='{x:Type Button}'>
                    <Border x:Name='Bd'
                            Background='{TemplateBinding Background}'
                            BorderBrush='{TemplateBinding BorderBrush}'
                            BorderThickness='{TemplateBinding BorderThickness}'
                            CornerRadius='8'
                            Padding='{TemplateBinding Padding}'>
                        <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsMouseOver' Value='True'>
                            <Setter TargetName='Bd' Property='Background' Value='#4567DB'/>
                            <Setter TargetName='Bd' Property='BorderBrush' Value='#5879EE'/>
                        </Trigger>
                        <Trigger Property='IsPressed' Value='True'>
                            <Setter TargetName='Bd' Property='Background' Value='#314EB3'/>
                            <Setter TargetName='Bd' Property='BorderBrush' Value='#3E5EC9'/>
                        </Trigger>
                        <Trigger Property='IsEnabled' Value='False'>
                            <Setter TargetName='Bd' Property='Background' Value='#1C2440'/>
                            <Setter TargetName='Bd' Property='BorderBrush' Value='#253054'/>
                            <Setter Property='Foreground' Value='#6A7594'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <!-- Матовая тёмная кнопка как 'Из запущенных' и 'Список / .EXE' на референсе (CornerRadius=8, #1D2129, 1px #252A35) -->
    <Style x:Key='SecondaryDarkButton' TargetType='{x:Type Button}'>
        <Setter Property='Background' Value='#1D2129'/>
        <Setter Property='BorderBrush' Value='#252A35'/>
        <Setter Property='Foreground' Value='#EAECEF'/>
        <Setter Property='BorderThickness' Value='1'/>
        <Setter Property='FontFamily' Value='Segoe UI'/>
        <Setter Property='FontWeight' Value='SemiBold'/>
        <Setter Property='FontSize' Value='13.5'/>
        <Setter Property='Padding' Value='16,9'/>
        <Setter Property='Cursor' Value='Hand'/>
        <Setter Property='SnapsToDevicePixels' Value='True'/>
        <Setter Property='UseLayoutRounding' Value='True'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='{x:Type Button}'>
                    <Border x:Name='Bd'
                            Background='{TemplateBinding Background}'
                            BorderBrush='{TemplateBinding BorderBrush}'
                            BorderThickness='{TemplateBinding BorderThickness}'
                            CornerRadius='8'
                            Padding='{TemplateBinding Padding}'>
                        <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsMouseOver' Value='True'>
                            <Setter TargetName='Bd' Property='Background' Value='#252A34'/>
                            <Setter TargetName='Bd' Property='BorderBrush' Value='#323947'/>
                        </Trigger>
                        <Trigger Property='IsPressed' Value='True'>
                            <Setter TargetName='Bd' Property='Background' Value='#161920'/>
                            <Setter TargetName='Bd' Property='BorderBrush' Value='#222731'/>
                        </Trigger>
                        <Trigger Property='IsEnabled' Value='False'>
                            <Setter TargetName='Bd' Property='Background' Value='#15181E'/>
                            <Setter TargetName='Bd' Property='BorderBrush' Value='#1D2129'/>
                            <Setter Property='Foreground' Value='#525968'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <!-- Кнопка удаления / опасного действия (матовая, без свечения) -->
    <Style x:Key='DangerDarkButton' TargetType='{x:Type Button}' BasedOn='{StaticResource SecondaryDarkButton}'>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='{x:Type Button}'>
                    <Border x:Name='Bd'
                            Background='{TemplateBinding Background}'
                            BorderBrush='{TemplateBinding BorderBrush}'
                            BorderThickness='1'
                            CornerRadius='8'
                            Padding='{TemplateBinding Padding}'>
                        <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsMouseOver' Value='True'>
                            <Setter TargetName='Bd' Property='Background' Value='#8E2B36'/>
                            <Setter TargetName='Bd' Property='BorderBrush' Value='#AD3845'/>
                            <Setter Property='Foreground' Value='#FFFFFF'/>
                        </Trigger>
                        <Trigger Property='IsPressed' Value='True'>
                            <Setter TargetName='Bd' Property='Background' Value='#70212A'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <!-- Матовый переключатель ToggleSwitch (CheckBox) -->
    <Style x:Key='MatteToggleSwitch' TargetType='{x:Type CheckBox}'>
        <Setter Property='Cursor' Value='Hand'/>
        <Setter Property='Foreground' Value='#EAECEF'/>
        <Setter Property='FontFamily' Value='Segoe UI'/>
        <Setter Property='FontSize' Value='13.5'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='{x:Type CheckBox}'>
                    <StackPanel Orientation='Horizontal' VerticalAlignment='Center'>
                        <Border x:Name='Track' Width='42' Height='22' CornerRadius='11'
                                Background='#1D2129' BorderBrush='#2A303D' BorderThickness='1'>
                            <Border x:Name='Knob' Width='16' Height='16' CornerRadius='8'
                                    Background='#8891A4' HorizontalAlignment='Left' Margin='2,0,0,0'/>
                        </Border>
                        <ContentPresenter Margin='10,0,0,0' VerticalAlignment='Center' RecognizesAccessKey='True'/>
                    </StackPanel>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsChecked' Value='True'>
                            <Setter TargetName='Track' Property='Background' Value='#3B5CCC'/>
                            <Setter TargetName='Track' Property='BorderBrush' Value='#4A6CE0'/>
                            <Setter TargetName='Knob' Property='Background' Value='#FFFFFF'/>
                            <Setter TargetName='Knob' Property='HorizontalAlignment' Value='Right'/>
                            <Setter TargetName='Knob' Property='Margin' Value='0,0,2,0'/>
                        </Trigger>
                        <Trigger Property='IsMouseOver' Value='True'>
                            <Setter TargetName='Track' Property='BorderBrush' Value='#4A6CE0'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <!-- Тёмное текстовое поле ввода (CornerRadius=8, чёткая 1px рамка без неонового свечения) -->
    <Style x:Key='DarkTextBox' TargetType='{x:Type TextBox}'>
        <Setter Property='Background' Value='#171A21'/>
        <Setter Property='Foreground' Value='#F2F4F8'/>
        <Setter Property='CaretBrush' Value='#4A6CE0'/>
        <Setter Property='SelectionBrush' Value='#3B5CCC'/>
        <Setter Property='BorderBrush' Value='#252A35'/>
        <Setter Property='BorderThickness' Value='1'/>
        <Setter Property='FontFamily' Value='Segoe UI'/>
        <Setter Property='FontSize' Value='13.5'/>
        <Setter Property='Padding' Value='12,8'/>
        <Setter Property='SnapsToDevicePixels' Value='True'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='{x:Type TextBox}'>
                    <Border x:Name='Bd' Background='{TemplateBinding Background}'
                            BorderBrush='{TemplateBinding BorderBrush}'
                            BorderThickness='{TemplateBinding BorderThickness}'
                            CornerRadius='8'>
                        <ScrollViewer x:Name='PART_ContentHost' Margin='2,0'/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsKeyboardFocused' Value='True'>
                            <Setter TargetName='Bd' Property='BorderBrush' Value='#4A6CE0'/>
                            <Setter TargetName='Bd' Property='Background' Value='#1A1E27'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <!-- Тёмный ToolTip -->
    <Style TargetType='{x:Type ToolTip}'>
        <Setter Property='Background' Value='#171A21'/>
        <Setter Property='Foreground' Value='#F2F4F8'/>
        <Setter Property='BorderBrush' Value='#2E3545'/>
        <Setter Property='BorderThickness' Value='1'/>
        <Setter Property='Padding' Value='10,6'/>
        <Setter Property='FontFamily' Value='Segoe UI'/>
        <Setter Property='FontSize' Value='12.5'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='{x:Type ToolTip}'>
                    <Border Background='{TemplateBinding Background}'
                            BorderBrush='{TemplateBinding BorderBrush}'
                            BorderThickness='1'
                            CornerRadius='6'
                            Padding='{TemplateBinding Padding}'>
                        <ContentPresenter/>
                    </Border>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>
</ResourceDictionary>";
            return (ResourceDictionary)XamlReader.Parse(xaml);
        }

        public static Button CreatePrimaryButton(string text, RoutedEventHandler onClick = null)
        {
            var btn = new Button
            {
                Content = text,
                Style = (Style)Application.Current.Resources["PrimaryBlueButton"]
            };
            if (onClick != null) btn.Click += onClick;
            return btn;
        }

        public static Button CreateSecondaryButton(string text, RoutedEventHandler onClick = null)
        {
            var btn = new Button
            {
                Content = text,
                Style = (Style)Application.Current.Resources["SecondaryDarkButton"]
            };
            if (onClick != null) btn.Click += onClick;
            return btn;
        }

        public static Button CreateDangerButton(string text, RoutedEventHandler onClick = null)
        {
            var btn = new Button
            {
                Content = text,
                Style = (Style)Application.Current.Resources["DangerDarkButton"]
            };
            if (onClick != null) btn.Click += onClick;
            return btn;
        }

        public static Border CreateCard(Thickness padding, Thickness margin)
        {
            return new Border
            {
                Background = BgPanel,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = padding,
                Margin = margin,
                SnapsToDevicePixels = true,
                UseLayoutRounding = true
            };
        }

        public static Path CreateIcon(string pathData, Brush brush, double size = 15)
        {
            return new Path
            {
                Data = Geometry.Parse(pathData),
                Fill = brush,
                Stretch = Stretch.Uniform,
                Width = size,
                Height = size,
                VerticalAlignment = VerticalAlignment.Center
            };
        }
    }
}
