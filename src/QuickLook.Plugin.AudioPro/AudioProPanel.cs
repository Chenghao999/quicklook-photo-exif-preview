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

        public AudioProPanel(string path, UiLanguage language)
        {
            Background = BackgroundBrush;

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
                Foreground = AccentBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
            });
            stack.Children.Add(new TextBlock
            {
                Text = language.Get(LocKeys.AudioTagline),
                FontSize = 15,
                Foreground = TextBrush,
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 10, 0, 0),
            });
            stack.Children.Add(new TextBlock
            {
                Text = language.Get(LocKeys.File) + ": " + Path.GetFileName(path),
                FontSize = 13,
                Foreground = MutedBrush,
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 18, 0, 0),
            });
            stack.Children.Add(new TextBlock
            {
                Text = language.Get(LocKeys.Placeholder),
                FontSize = 13,
                Foreground = MutedBrush,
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
