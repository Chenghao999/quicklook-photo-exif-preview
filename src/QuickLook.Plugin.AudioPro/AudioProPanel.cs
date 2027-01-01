using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MediaPreview.Core;

namespace QuickLook.Plugin.AudioPro
{
    /// <summary>
    /// Placeholder viewer panel for Audio Pro (UI built in C# so the project cross-compiles without
    /// XAML). Playback and the metadata panel replace this content later.
    /// </summary>
    public sealed class AudioProPanel : Grid
    {
        private static readonly Brush BackgroundBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x0B, 0x0B, 0x0D)));
        private static readonly Brush AccentBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x8E, 0xD7, 0xAC)));
        private static readonly Brush TextBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xD8, 0xD4, 0xCC)));
        private static readonly Brush MutedBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x8A, 0x87, 0x80)));
        private static readonly Brush LightBackgroundBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xFA, 0xF9, 0xF6)));
        private static readonly Brush LightAccentBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x2E, 0x7D, 0x5B)));
        private static readonly Brush LightTextBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x26, 0x24, 0x1F)));
        private static readonly Brush LightMutedBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x6E, 0x6A, 0x63)));

        public AudioProPanel(string path, UiLanguage language)
        {
            // Follow QuickLook's app theme (same detection as Photo Pro); default to dark.
            bool dark = UiTheme.IsDark();
            Brush background = dark ? BackgroundBrush : LightBackgroundBrush;
            Brush accent = dark ? AccentBrush : LightAccentBrush;
            Brush text = dark ? TextBrush : LightTextBrush;
            Brush muted = dark ? MutedBrush : LightMutedBrush;
            Background = background;

            var stack = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(24),
            };

            stack.Children.Add(new TextBlock
            {
                Text = "Audio Pro",
                FontSize = 30,
                FontWeight = FontWeights.SemiBold,
                Foreground = accent,
                HorizontalAlignment = HorizontalAlignment.Center,
            });
            stack.Children.Add(new TextBlock
            {
                Text = language.Get(LocKeys.AudioTagline),
                FontSize = 15,
                Foreground = text,
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 10, 0, 0),
            });
            stack.Children.Add(new TextBlock
            {
                Text = language.Get(LocKeys.File) + ": " + Path.GetFileName(path),
                FontSize = 13,
                Foreground = muted,
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 18, 0, 0),
            });
            stack.Children.Add(new TextBlock
            {
                Text = language.Get(LocKeys.Placeholder),
                FontSize = 13,
                Foreground = muted,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 6, 0, 0),
            });

            Children.Add(stack);
        }

        private static Brush Freeze(Brush brush)
        {
            brush.Freeze();
            return brush;
        }
    }
}
