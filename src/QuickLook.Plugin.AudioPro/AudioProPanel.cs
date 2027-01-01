using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using LibVLCSharp.Shared;
using LibVLCSharp.Shared.Structures;
using MediaPreview.Core;

namespace QuickLook.Plugin.AudioPro
{
    /// <summary>
    /// Audio Pro viewer: LibVLC playback, tags and technical data (TagLibSharp + MediaInfo), cover
    /// art, embedded / external LRC lyrics with active-line highlighting, multiple audio tracks,
    /// playback speed, and a metadata panel shown by default (H toggles, remembered).
    /// </summary>
    public sealed class AudioProPanel : Grid, IDisposable
    {
        private readonly string _path;
        private readonly UiLanguage _language;
        private readonly IList<LyricsFile> _lyricsFiles;

        private LibVLC _libvlc;
        private LibVLCSharp.Shared.MediaPlayer _player;
        private Media _media;

        private Border _infoPanel;
        private StackPanel _infoStack;
        private Image _coverImage;
        private TextBlock _titleLabel;
        private TextBlock _artistLabel;
        private TextBlock _lyricsCurrent;
        private TextBlock _lyricsNext;
        private TextBlock _timeLabel;
        private TextBlock _placeholder;
        private Button _playButton;
        private Slider _position;
        private Slider _volume;
        private ComboBox _speedBox;
        private ComboBox _audioBox;

        private long _lengthMs;
        private bool _syncingPosition;
        private bool _syncingAudio;
        private bool _panelVisible;
        private bool _tracksLoaded;
        private bool _disposed;
        private IList<LyricsLine> _lyricsLines = new List<LyricsLine>();

        private static readonly Brush DarkBackground = Freeze(Color.FromRgb(0x0B, 0x0B, 0x0D));
        private static readonly Brush DarkPanel = Freeze(Color.FromRgb(0x15, 0x15, 0x19));
        private static readonly Brush DarkText = Freeze(Color.FromRgb(0xD8, 0xD4, 0xCC));
        private static readonly Brush DarkMuted = Freeze(Color.FromRgb(0x8A, 0x87, 0x80));
        private static readonly Brush LightBackground = Freeze(Color.FromRgb(0xFA, 0xF9, 0xF6));
        private static readonly Brush LightPanel = Freeze(Color.FromRgb(0xEF, 0xEC, 0xE4));
        private static readonly Brush LightText = Freeze(Color.FromRgb(0x26, 0x24, 0x1F));
        private static readonly Brush LightMuted = Freeze(Color.FromRgb(0x6E, 0x6A, 0x63));
        private static readonly Brush Accent = Freeze(Color.FromRgb(0x8E, 0xD7, 0xAC));

        private Brush _textBrush;
        private Brush _mutedBrush;

        public AudioProPanel(string path, UiLanguage language)
        {
            _path = path;
            _language = language ?? UiLanguage.English;
            _panelVisible = PluginSettings.ShowInfoPanel;
            _lyricsFiles = LyricsSidecar.Discover(path) ?? new List<LyricsFile>();

            bool dark = UiTheme.IsDark();
            _textBrush = dark ? DarkText : LightText;
            _mutedBrush = dark ? DarkMuted : LightMuted;
            Background = dark ? DarkBackground : LightBackground;

            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var stage = new Grid();
            SetColumn(stage, 0);
            SetRow(stage, 0);
            Children.Add(stage);

            var center = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(24),
            };
            _coverImage = new Image
            {
                MaxWidth = 320,
                MaxHeight = 320,
                Stretch = Stretch.Uniform,
                Visibility = Visibility.Collapsed,
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            center.Children.Add(_coverImage);
            _placeholder = new TextBlock
            {
                Text = _language.Get(LocKeys.Loading),
                Foreground = _mutedBrush,
                FontSize = 15,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 12, 0, 0),
            };
            center.Children.Add(_placeholder);
            _titleLabel = new TextBlock
            {
                Text = Path.GetFileName(path),
                FontSize = 20,
                FontWeight = FontWeights.SemiBold,
                Foreground = _textBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 14, 0, 0),
            };
            center.Children.Add(_titleLabel);
            _artistLabel = new TextBlock
            {
                Text = "",
                FontSize = 14,
                Foreground = _mutedBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 4, 0, 0),
            };
            center.Children.Add(_artistLabel);
            _lyricsCurrent = new TextBlock
            {
                FontSize = 17,
                Foreground = Accent,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 18, 0, 0),
                MaxWidth = 560,
            };
            center.Children.Add(_lyricsCurrent);
            _lyricsNext = new TextBlock
            {
                FontSize = 13,
                Foreground = _mutedBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 4, 0, 0),
                MaxWidth = 560,
            };
            center.Children.Add(_lyricsNext);
            stage.Children.Add(center);

            _controls = BuildControls(dark ? DarkPanel : LightPanel);
            SetColumn(_controls, 0);
            SetRow(_controls, 1);
            Children.Add(_controls);

            _infoPanel = BuildInfoPanel(dark ? DarkPanel : LightPanel);
            _infoPanel.Visibility = _panelVisible ? Visibility.Visible : Visibility.Collapsed;
            SetColumn(_infoPanel, 1);
            SetRow(_infoPanel, 0);
            SetRowSpan(_infoPanel, 2);
            Children.Add(_infoPanel);

            Loaded += OnLoaded;
            Unloaded += OnUnloaded;

            ShowPlaceholderInfo();
            Task.Run(() =>
            {
                AudioInfo info = AudioInfo.Read(path);
                IList<LyricsLine> lrc = LoadLyrics(info);
                Dispatcher.BeginInvoke((Action)(() =>
                {
                    if (_disposed) return;
                    ApplyInfo(info, lrc);
                }));
            });

            InitializePlayer();
        }

        private Grid _controls;

        private Grid BuildControls(Brush background)
        {
            var grid = new Grid { Background = background, Margin = new Thickness(8, 6, 8, 6) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _playButton = SmallButton(_language.Get(LocKeys.Play));
            _playButton.Click += (s, e) => TogglePause();
            SetColumn(_playButton, 0);
            grid.Children.Add(_playButton);

            _timeLabel = new TextBlock
            {
                Text = "0:00 / 0:00",
                Foreground = _mutedBrush,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 8, 0),
                FontSize = 12,
            };
            SetColumn(_timeLabel, 1);
            grid.Children.Add(_timeLabel);

            _position = new Slider { Minimum = 0, Maximum = 1000, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 10, 0) };
            _position.ValueChanged += (s, e) =>
            {
                if (_syncingPosition || _player == null || _lengthMs <= 0) return;
                _player.Time = (long)(_position.Value / 1000.0 * _lengthMs);
            };
            SetColumn(_position, 2);
            grid.Children.Add(_position);

            _speedBox = new ComboBox { Width = 76, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            foreach (string speed in new[] { "0.5×", "0.75×", "1×", "1.25×", "1.5×", "2×", "3×", "4×" })
                _speedBox.Items.Add(speed);
            _speedBox.SelectedIndex = 2;
            _speedBox.SelectionChanged += (s, e) => ApplySpeed();
            SetColumn(_speedBox, 3);
            grid.Children.Add(_speedBox);

            _audioBox = new ComboBox { MinWidth = 100, MaxWidth = 200, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            _audioBox.SelectionChanged += (s, e) => ApplyAudioTrack();
            SetColumn(_audioBox, 4);
            grid.Children.Add(_audioBox);

            _volume = new Slider { Minimum = 0, Maximum = 100, Value = 80, Width = 84, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
            _volume.ValueChanged += (s, e) =>
            {
                if (_player != null)
                    _player.Volume = (int)_volume.Value;
            };
            SetColumn(_volume, 5);
            grid.Children.Add(_volume);

            var infoButton = SmallButton("ℹ");
            infoButton.ToolTip = _language.Get(LocKeys.VideoInfo);
            infoButton.Click += (s, e) => ToggleInfoPanel();
            SetColumn(infoButton, 6);
            grid.Children.Add(infoButton);
            return grid;
        }

        private Border BuildInfoPanel(Brush background)
        {
            var panel = new Border
            {
                Width = 340,
                Background = background,
                Padding = new Thickness(14, 12, 12, 12),
                BorderBrush = new SolidColorBrush(Color.FromArgb(0x22, 0x80, 0x80, 0x80)),
                BorderThickness = new Thickness(1, 0, 0, 0),
            };
            var dock = new DockPanel();
            var header = new StackPanel();
            header.Children.Add(new TextBlock
            {
                Text = "Audio Pro",
                FontSize = 18,
                FontWeight = FontWeights.SemiBold,
                Foreground = Accent,
                Margin = new Thickness(0, 0, 0, 6),
            });
            header.Children.Add(new TextBlock
            {
                Text = Path.GetFileName(_path),
                FontSize = 12.5,
                Foreground = _textBrush,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 8),
            });
            DockPanel.SetDock(header, Dock.Top);
            dock.Children.Add(header);

            _infoStack = new StackPanel();
            var scroll = new ScrollViewer
            {
                Content = _infoStack,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            };
            dock.Children.Add(scroll);
            panel.Child = dock;
            return panel;
        }

        private void ShowPlaceholderInfo()
        {
            _infoStack.Children.Clear();
            AddInfoLine(_language.Get(LocKeys.File), Path.GetFileName(_path));
            AddInfoLine(_language.Get(LocKeys.Loading), string.Empty);
        }

        private IList<LyricsLine> LoadLyrics(AudioInfo info)
        {
            LyricsFile preferred = LyricsSidecar.Preferred(_lyricsFiles, _language);
            if (preferred != null)
            {
                IList<LyricsLine> parsed = LyricsSidecar.ParseFile(preferred.Path);
                if (parsed.Count > 0)
                    return parsed;
            }
            if (!string.IsNullOrEmpty(info.LyricsText))
                return LyricsSidecar.Parse(info.LyricsText);
            return new List<LyricsLine>();
        }

        private void ApplyInfo(AudioInfo info, IList<LyricsLine> lyrics)
        {
            _lyricsLines = lyrics ?? new List<LyricsLine>();
            string title = string.IsNullOrEmpty(info.Title) ? Path.GetFileNameWithoutExtension(_path) : info.Title;
            _titleLabel.Text = title;
            _artistLabel.Text = string.IsNullOrEmpty(info.Artist) ? Path.GetFileName(_path) : info.Artist;

            _infoStack.Children.Clear();
            AddInfoLine(_language.Get(LocKeys.File), Path.GetFileName(_path));
            foreach (KeyValuePair<string, string> line in info.Lines("Tags", "Technical"))
                AddInfoLine(line.Key, line.Value);
            if (!string.IsNullOrEmpty(info.LyricsText) && _lyricsLines.Count == 0)
                AddInfoLine("Lyrics", info.LyricsText);
            else if (_lyricsLines.Count > 0)
            {
                AddInfoLine("Lyrics", "");
                var text = new TextBlock { FontSize = 12.5, Foreground = _textBrush, TextWrapping = TextWrapping.Wrap };
                foreach (LyricsLine line in _lyricsLines)
                    text.Text += line.Text + "\n";
                _infoStack.Children.Add(text);
            }

            if (info.CoverBytes != null && info.CoverBytes.Length > 0)
            {
                try
                {
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.StreamSource = new MemoryStream(info.CoverBytes);
                    bitmap.EndInit();
                    bitmap.Freeze();
                    _coverImage.Source = bitmap;
                    _coverImage.Visibility = Visibility.Visible;
                }
                catch (Exception)
                {
                }
            }
            _placeholder.Visibility = Visibility.Collapsed;
        }

        private void AddInfoLine(string key, string value)
        {
            _infoStack.Children.Add(new TextBlock
            {
                Text = key,
                FontSize = 11,
                Foreground = _mutedBrush,
                Margin = new Thickness(0, 6, 0, 0),
            });
            _infoStack.Children.Add(new TextBlock
            {
                Text = string.IsNullOrEmpty(value) ? "—" : value,
                FontSize = 12.5,
                Foreground = _textBrush,
                TextWrapping = TextWrapping.Wrap,
            });
        }

        private void InitializePlayer()
        {
            try
            {
                string baseDir = Path.GetDirectoryName(typeof(AudioProPanel).Assembly.Location) ?? ".";
                string arch = Environment.GetEnvironmentVariable("PROCESSOR_ARCHITECTURE") ?? string.Empty;
                string archW6432 = Environment.GetEnvironmentVariable("PROCESSOR_ARCHITEW6432") ?? string.Empty;
                bool arm64 = arch.IndexOf("ARM64", StringComparison.OrdinalIgnoreCase) >= 0
                             || archW6432.IndexOf("ARM64", StringComparison.OrdinalIgnoreCase) >= 0;
                string rid = arm64 ? "win-arm64" : (Environment.Is64BitProcess ? "win-x64" : "win-x86");
                Core.Initialize(Path.Combine(baseDir, "libvlc", rid));

                _libvlc = new LibVLC("--no-video", "--no-video-title-show");
                _player = new LibVLCSharp.Shared.MediaPlayer(_libvlc);
                _player.TimeChanged += (s, e) => Dispatcher.BeginInvoke((Action)(() => OnTimeChanged(e.Time)));
                _player.LengthChanged += (s, e) => Dispatcher.BeginInvoke((Action)(() => { _lengthMs = e.Length; UpdateTimeLabel(); }));
                _player.Playing += (s, e) => Dispatcher.BeginInvoke((Action)(() => { OnPlayingState(true); RefreshTracks(); }));
                _player.Paused += (s, e) => Dispatcher.BeginInvoke((Action)(() => OnPlayingState(false)));
                _player.Stopped += (s, e) => Dispatcher.BeginInvoke((Action)(() => OnPlayingState(false)));
                _player.EncounteredError += (s, e) => Dispatcher.BeginInvoke((Action)(() => ShowError(_language.Get(LocKeys.Error))));

                _media = new Media(_libvlc, _path, FromType.FromPath);
                _player.Play(_media);
                _player.Volume = (int)_volume.Value;
                ApplySpeed();
            }
            catch (Exception)
            {
                ShowError(_language.Get(LocKeys.Error));
            }
        }

        private void ShowError(string message)
        {
            _placeholder.Text = message;
            _placeholder.Visibility = Visibility.Visible;
        }

        private void OnPlayingState(bool playing)
        {
            _playButton.Content = playing ? _language.Get(LocKeys.Pause) : _language.Get(LocKeys.Play);
        }

        private void TogglePause()
        {
            if (_player == null) return;
            _player.SetPause(_player.IsPlaying);
        }

        private void ApplySpeed()
        {
            if (_speedBox == null || _player == null) return;
            string text = (_speedBox.SelectedItem as string ?? "1×").Replace("×", string.Empty);
            double rate;
            if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out rate) || rate <= 0)
                rate = 1.0;
            try { _player.SetRate((float)rate); } catch (Exception) { }
        }

        private void OnTimeChanged(long time)
        {
            if (_lengthMs > 0)
            {
                _syncingPosition = true;
                _position.Value = Math.Max(0, Math.Min(1000, time * 1000.0 / _lengthMs));
                _syncingPosition = false;
            }
            UpdateTimeLabel(time);
            UpdateLyrics(time);
        }

        private void UpdateLyrics(long timeMs)
        {
            if (_lyricsLines == null || _lyricsLines.Count == 0)
                return;
            int active = LyricsSidecar.ActiveLine(_lyricsLines, TimeSpan.FromMilliseconds(Math.Max(0, timeMs)));
            _lyricsCurrent.Text = active >= 0 ? _lyricsLines[active].Text : string.Empty;
            _lyricsNext.Text = active + 1 < _lyricsLines.Count ? _lyricsLines[active + 1].Text : string.Empty;
        }

        private void UpdateTimeLabel(long time = -1)
        {
            if (time < 0 && _player != null)
            {
                try { time = Math.Max(0, _player.Time); } catch (Exception) { time = 0; }
            }
            if (time < 0) time = 0;
            _timeLabel.Text = FormatTime(time) + " / " + FormatTime(Math.Max(0, _lengthMs));
        }

        private static string FormatTime(long ms)
        {
            var span = TimeSpan.FromMilliseconds(Math.Max(0, ms));
            return span.TotalHours >= 1
                ? string.Format("{0}:{1:00}:{2:00}", (int)span.TotalHours, span.Minutes, span.Seconds)
                : string.Format("{0}:{1:00}", span.Minutes, span.Seconds);
        }

        private void RefreshTracks()
        {
            if (_player == null || _tracksLoaded) return;
            try
            {
                TrackDescription[] audio = _player.AudioTrackDescription ?? new TrackDescription[0];
                if (audio.Length == 0) return;
                _tracksLoaded = true;
                _syncingAudio = true;
                _audioBox.Items.Clear();
                foreach (TrackDescription track in audio)
                {
                    if (track.Id <= 0) continue;
                    string name = string.IsNullOrEmpty(track.Name) ? _language.Get(LocKeys.AudioTrack) + " " + track.Id : track.Name;
                    _audioBox.Items.Add(new ComboItem(name, track.Id));
                }
                int current = _player.AudioTrack;
                for (int i = 0; i < _audioBox.Items.Count; i++)
                    if (((ComboItem)_audioBox.Items[i]).Id == current)
                        _audioBox.SelectedIndex = i;
                _syncingAudio = false;
            }
            catch (Exception)
            {
            }
        }

        private void ApplyAudioTrack()
        {
            if (_player == null || _syncingAudio) return;
            var item = _audioBox.SelectedItem as ComboItem;
            if (item == null) return;
            try { _player.SetAudioTrack(item.Id); } catch (Exception) { }
        }

        private void ToggleInfoPanel()
        {
            _panelVisible = !_panelVisible;
            _infoPanel.Visibility = _panelVisible ? Visibility.Visible : Visibility.Collapsed;
            PluginSettings.SetShowInfoPanel(_panelVisible);
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            Window window = Window.GetWindow(this);
            if (window != null)
                window.PreviewKeyDown += OnWindowKeyDown;
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            Window window = Window.GetWindow(this);
            if (window != null)
                window.PreviewKeyDown -= OnWindowKeyDown;
        }

        private void OnWindowKeyDown(object sender, KeyEventArgs e)
        {
            if (_player == null) return;
            switch (e.Key)
            {
                case Key.H:
                    ToggleInfoPanel();
                    e.Handled = true;
                    break;
                case Key.Space:
                    TogglePause();
                    e.Handled = true;
                    break;
                case Key.Left:
                    try { _player.Time = Math.Max(0, _player.Time - 5000); } catch (Exception) { }
                    e.Handled = true;
                    break;
                case Key.Right:
                    try { _player.Time = Math.Min(Math.Max(0, _lengthMs), _player.Time + 5000); } catch (Exception) { }
                    e.Handled = true;
                    break;
                case Key.Up:
                    _volume.Value = Math.Min(100, _volume.Value + 5);
                    e.Handled = true;
                    break;
                case Key.Down:
                    _volume.Value = Math.Max(0, _volume.Value - 5);
                    e.Handled = true;
                    break;
                case Key.OemPlus:
                case Key.Add:
                    ChangeSpeedIndex(1);
                    e.Handled = true;
                    break;
                case Key.OemMinus:
                case Key.Subtract:
                    ChangeSpeedIndex(-1);
                    e.Handled = true;
                    break;
            }
        }

        private void ChangeSpeedIndex(int delta)
        {
            int index = Math.Max(0, Math.Min(_speedBox.Items.Count - 1, _speedBox.SelectedIndex + delta));
            _speedBox.SelectedIndex = index;
        }

        private static Button SmallButton(string text)
        {
            return new Button
            {
                Content = text,
                MinWidth = 34,
                Padding = new Thickness(8, 3, 8, 3),
                Margin = new Thickness(0, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Focusable = false,
            };
        }

        private static Brush Freeze(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try { if (_player != null) { _player.Stop(); } } catch (Exception) { }
            try { if (_media != null) _media.Dispose(); } catch (Exception) { }
            try { if (_player != null) _player.Dispose(); } catch (Exception) { }
            try { if (_libvlc != null) _libvlc.Dispose(); } catch (Exception) { }
        }

        private sealed class ComboItem
        {
            private readonly string _text;
            public readonly int Id;

            public ComboItem(string text, int id)
            {
                _text = text;
                Id = id;
            }

            public override string ToString()
            {
                return _text;
            }
        }
    }
}
