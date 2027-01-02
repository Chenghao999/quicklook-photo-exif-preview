using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using PhotoPro.Core;
using QuickLook.Common.Plugin;

namespace QuickLook.Plugin.PhotoPro
{
    /// <summary>
    /// The viewer content: photo on the left (fit to window) and a scrollable EXIF panel on the right.
    /// Built in code (no XAML) so the plugin can be compiled on any OS with the .NET SDK.
    /// </summary>
    public sealed class PhotoPreviewPanel : UserControl, IDisposable
    {
        private const double PanelWidth = 348;
        private const double ChipValueFontSize = 19; // chip values and the camera / lens lines
        private const int MaxDecodeEdge = 3840;
        private const double ImageMarginX = 22;
        private const double ImageMarginY = 20;
        private const double MinZoom = 0.05;
        private const double MaxZoom = 8.0;
        private const double ZoomStep = 1.25;
        private const double HistogramWidth = 220;
        private const double HistogramHeight = 110;

        // Palette — follows QuickLook's app theme (Auto / Light / Dark, see AppThemeHelper).
        private readonly SolidColorBrush BackgroundBrush;
        private readonly SolidColorBrush PanelBrush;
        private readonly SolidColorBrush DividerBrush;
        private readonly SolidColorBrush RowLineBrush;
        private readonly SolidColorBrush PrimaryBrush;
        private readonly SolidColorBrush SecondaryBrush;
        private readonly SolidColorBrush MutedBrush;
        private readonly SolidColorBrush ChipBrush;
        private readonly SolidColorBrush SubtleBrush;
        private readonly SolidColorBrush BadgeBrush;
        private readonly SolidColorBrush StarBrush;
        private readonly SolidColorBrush ErrorBrush;

        // YaHei / SimSun for Simplified Chinese, JhengHei for Traditional Chinese, Segoe UI elsewhere.
        private static readonly FontFamily UiFont = new FontFamily("Microsoft YaHei UI, Microsoft JhengHei UI, Segoe UI, Microsoft YaHei, Microsoft JhengHei, SimSun");

        private readonly ContextObject _context;
        private readonly UiLanguage _language;
        private readonly Grid _imageHost;
        private readonly Canvas _imageCanvas;
        private readonly Image _image;
        private readonly Border _zoomBadge;
        private readonly TextBlock _zoomBadgeText;
        private readonly Border _rotationBadge;
        private readonly TextBlock _rotationBadgeText;
        private readonly TextBlock _loadingText;
        private readonly StackPanel _errorPanel;
        private readonly TextBlock _errorTitle;
        private readonly TextBlock _errorDetail;
        private readonly Border _sourceBadge;
        private readonly TextBlock _sourceBadgeText;
        private readonly Border _ratingOverlay;
        private readonly TextBlock _ratingOverlayText;
        private readonly Border _histogramBorder;
        private readonly HistogramView _histogramView;
        private readonly TextBlock _histogramLabel;
        private readonly TextBlock _histogramModeLabel;
        private readonly TextBlock _rotationLabel;
        private HistogramData _histogramData;
        private int _rotationQuarter;
        private bool _showHistogram;
        private bool _histogramColorMode = true;
        private readonly List<TextBlock> _panelStars = new List<TextBlock>();
        private TextBlock _panelRatingNumeric;
        private TextBlock _panelRatingHint;
        private PreviewResult _currentResult;
        private string _ratingError;
        private readonly Border _panelBorder;
        private readonly StackPanel _panelContent;
        private readonly ColumnDefinition _panelColumn;
        private readonly TextBlock _toggleLabel;
        private readonly TextBlock _pinLabel;
        private bool _panelVisible = true;
        private bool _disposed;
        private Window _hookedWindow;

        // Zoom / pan state. Fit-to-window is the default; "1" switches to 100% (1 bitmap pixel = 1 DIP),
        // Ctrl + mouse wheel / Ctrl + +/- zoom around the view centre or the pointer, drag pans.
        private bool _fitToWindow = true;
        private double _zoomScale = 1.0;
        private double _offsetX;
        private double _offsetY;
        private double _renderWidth;
        private double _renderHeight;
        private bool _recenter;
        private bool _dragging;
        private Point _dragStart;
        private double _dragStartOffsetX;
        private double _dragStartOffsetY;

        public PhotoPreviewPanel(ContextObject context, UiLanguage language = null)
        {
            language = language ?? UiLanguage.Chinese;
            _context = context;
            _language = language;
            Focusable = true;
            SnapsToDevicePixels = true;

            bool darkTheme = true;
            try
            {
                // Follow QuickLook's app theme (Auto / Light / Dark), falling back to the Windows theme.
                darkTheme = UiTheme.IsDark();
            }
            catch
            {
                darkTheme = true;
            }
            if (darkTheme)
            {
                BackgroundBrush = Brush(0xFF, 0x12, 0x13, 0x16);
                PanelBrush = Brush(0xFF, 0x1B, 0x1C, 0x20);
                DividerBrush = Brush(0x24, 0xFF, 0xFF, 0xFF);
                RowLineBrush = Brush(0x0F, 0xFF, 0xFF, 0xFF);
                PrimaryBrush = Brush(0xF2, 0xFF, 0xFF, 0xFF);
                SecondaryBrush = Brush(0xC8, 0xFF, 0xFF, 0xFF);
                MutedBrush = Brush(0x8A, 0xFF, 0xFF, 0xFF);
                ChipBrush = Brush(0x14, 0xFF, 0xFF, 0xFF);
                SubtleBrush = Brush(0x0E, 0xFF, 0xFF, 0xFF);
                BadgeBrush = Brush(0xB8, 0x10, 0x11, 0x14);
                StarBrush = Brush(0xFF, 0xF5, 0xC4, 0x51);
                ErrorBrush = Brush(0xFF, 0xF0, 0x8A, 0x8A);
            }
            else
            {
                // Light / white theme: photo-viewer layout with a bright panel and dark text.
                BackgroundBrush = Brush(0xFF, 0xF3, 0xF4, 0xF6);
                PanelBrush = Brush(0xFF, 0xFF, 0xFF, 0xFF);
                DividerBrush = Brush(0x24, 0x00, 0x00, 0x00);
                RowLineBrush = Brush(0x12, 0x00, 0x00, 0x00);
                PrimaryBrush = Brush(0xE6, 0x12, 0x13, 0x16);
                SecondaryBrush = Brush(0xC8, 0x2A, 0x2D, 0x33);
                MutedBrush = Brush(0x99, 0x5A, 0x60, 0x6A);
                ChipBrush = Brush(0x0F, 0x00, 0x00, 0x00);
                SubtleBrush = Brush(0x0A, 0x00, 0x00, 0x00);
                BadgeBrush = Brush(0xE0, 0xFF, 0xFF, 0xFF);
                StarBrush = Brush(0xFF, 0xE0, 0x9A, 0x00);
                ErrorBrush = Brush(0xFF, 0xC6, 0x28, 0x28);
            }

            var root = new Grid { Background = BackgroundBrush, ClipToBounds = true };
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _panelColumn = new ColumnDefinition { Width = new GridLength(PanelWidth) };
            root.ColumnDefinitions.Add(_panelColumn);
            Content = root;

            // ---- image area ---------------------------------------------------------------
            _imageHost = new Grid { ClipToBounds = true, Background = Brushes.Transparent };
            Grid.SetColumn(_imageHost, 0);
            root.Children.Add(_imageHost);

            // The image sits in a Canvas so zoom (explicit size) and pan (Canvas.Left/Top) can be
            // controlled precisely; fit-to-window computes the same size the old Stretch=Uniform did.
            _imageCanvas = new Canvas
            {
                ClipToBounds = true,
                Background = Brushes.Transparent,
                Visibility = Visibility.Collapsed,
            };
            _image = new Image
            {
                Stretch = Stretch.Fill,
                Visibility = Visibility.Collapsed,
                SnapsToDevicePixels = true,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new RotateTransform(0),
            };
            RenderOptions.SetBitmapScalingMode(_image, BitmapScalingMode.HighQuality);
            _imageCanvas.Children.Add(_image);
            _imageHost.Children.Add(_imageCanvas);
            _imageHost.SizeChanged += (sender, args) => LayoutImage();
            _imageHost.MouseWheel += OnImageHostMouseWheel;
            _imageHost.MouseLeftButtonDown += OnImageHostMouseLeftButtonDown;
            _imageHost.MouseMove += OnImageHostMouseMove;
            _imageHost.MouseLeftButtonUp += OnImageHostMouseLeftButtonUp;

            _loadingText = Text(_language.Get(LocKeys.T0115), 15, SecondaryBrush);
            _loadingText.HorizontalAlignment = HorizontalAlignment.Center;
            _loadingText.VerticalAlignment = VerticalAlignment.Center;
            _imageHost.Children.Add(_loadingText);

            _errorTitle = Text(_language.Get(LocKeys.T0116), 17, PrimaryBrush, FontWeights.SemiBold, wrap: true);
            _errorTitle.HorizontalAlignment = HorizontalAlignment.Center;
            _errorTitle.TextAlignment = TextAlignment.Center;
            _errorDetail = Text(string.Empty, 12.5, SecondaryBrush, wrap: true);
            _errorDetail.Margin = new Thickness(0, 10, 0, 0);
            _errorDetail.TextAlignment = TextAlignment.Center;
            _errorPanel = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                MaxWidth = 560,
                Margin = new Thickness(24, 0, 24, 0),
                Visibility = Visibility.Collapsed,
            };
            _errorPanel.Children.Add(_errorTitle);
            _errorPanel.Children.Add(_errorDetail);
            _imageHost.Children.Add(_errorPanel);

            _sourceBadgeText = Text(string.Empty, 11.5, SecondaryBrush);
            _sourceBadge = new Border
            {
                Background = BadgeBrush,
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 5, 10, 5),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(16, 0, 0, 14),
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
                Child = _sourceBadgeText,
            };
            _imageHost.Children.Add(_sourceBadge);

            _zoomBadgeText = Text(string.Empty, 11.5, SecondaryBrush);
            _zoomBadge = new Border
            {
                Background = BadgeBrush,
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 5, 10, 5),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 16, 14),
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
                Child = _zoomBadgeText,
            };
            _imageHost.Children.Add(_zoomBadge);

            _rotationBadgeText = Text(string.Empty, 11.5, SecondaryBrush);
            _rotationBadge = new Border
            {
                Background = BadgeBrush,
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 5, 10, 5),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 16, 50),
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
                Child = _rotationBadgeText,
            };
            _imageHost.Children.Add(_rotationBadge);

            // Star rating overlay shown in the top-left corner of the photo (only when rated).
            _ratingOverlayText = Text(string.Empty, 17, StarBrush, FontWeights.SemiBold);
            _ratingOverlay = new Border
            {
                Background = BadgeBrush,
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 4, 10, 4),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(16, 14, 0, 0),
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
                Child = _ratingOverlayText,
            };
            _imageHost.Children.Add(_ratingOverlay);

            // RGB / luminance histogram in the EXIF panel, placed below the camera & lens lines.
            // Hidden by default; shown/hidden with the H key or the top-right button, and the header
            // offers a Color / White (luminance-only) switch.
            _histogramView = new HistogramView(darkTheme)
            {
                Height = HistogramHeight,
                HorizontalAlignment = HorizontalAlignment.Stretch,
            };
            var histogramHeader = new Grid { Margin = new Thickness(0, 0, 0, 4) };
            histogramHeader.Children.Add(Text(_language.Get(LocKeys.T0117), 10.5, MutedBrush));
            _histogramModeLabel = Text(string.Empty, 10.5, PrimaryBrush);
            var histogramModeButton = new Border
            {
                Background = BadgeBrush,
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(7, 2, 7, 2),
                HorizontalAlignment = HorizontalAlignment.Right,
                Cursor = Cursors.Hand,
                ToolTip = _language.Get(LocKeys.T0118),
                Child = _histogramModeLabel,
            };
            histogramModeButton.MouseLeftButtonUp += (sender, args) =>
            {
                SetHistogramColorMode(!_histogramColorMode);
                args.Handled = true;
            };
            histogramHeader.Children.Add(histogramModeButton);
            var histogramStack = new StackPanel();
            histogramStack.Children.Add(histogramHeader);
            histogramStack.Children.Add(_histogramView);
            _histogramBorder = new Border
            {
                Background = SubtleBrush,
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 7, 10, 8),
                Margin = new Thickness(0, 12, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Visibility = Visibility.Collapsed,
                Child = histogramStack,
            };

            // The I-key state is remembered between previews and QuickLook sessions.
            _panelVisible = PluginSettings.ShowInfoPanel;
            _showHistogram = PluginSettings.ShowHistogram;
            _histogramColorMode = PluginSettings.HistogramColor;
            _histogramView.ColorMode = _histogramColorMode;
            UpdateHistogramModeLabels();
            _toggleLabel = Text(_language.Get(LocKeys.T0119), 11.5, SecondaryBrush);
            var toggle = new Border
            {
                Background = BadgeBrush,
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 5, 10, 5),
                Margin = new Thickness(6, 0, 0, 0),
                Cursor = Cursors.Hand,
                Child = _toggleLabel,
            };
            toggle.MouseLeftButtonUp += (sender, args) =>
            {
                TogglePanel();
                args.Handled = true;
            };

            _rotationLabel = Text(_language.Get(LocKeys.T0120), 11.5, SecondaryBrush);
            var rotateButton = new Border
            {
                Background = BadgeBrush,
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 5, 10, 5),
                Margin = new Thickness(6, 0, 0, 0),
                Cursor = Cursors.Hand,
                Child = _rotationLabel,
            };
            rotateButton.MouseLeftButtonUp += (sender, args) =>
            {
                RotateBy(1);
                args.Handled = true;
            };

            _histogramLabel = Text(_language.Get(LocKeys.T0121), 11.5, SecondaryBrush);
            var histogramButton = new Border
            {
                Background = BadgeBrush,
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 5, 10, 5),
                Margin = new Thickness(6, 0, 0, 0),
                Cursor = Cursors.Hand,
                Child = _histogramLabel,
            };
            histogramButton.MouseLeftButtonUp += (sender, args) =>
            {
                ToggleHistogram();
                args.Handled = true;
            };

            // "Pin on top": toggles the QuickLook viewer window's Topmost flag and stores it in the
            // host's own Topmost setting, so QuickLook keeps the window on top after a restart too.
            _pinLabel = Text(_language.Get(LocKeys.T0122), 11.5, SecondaryBrush);
            var pinButton = new Border
            {
                Background = BadgeBrush,
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 5, 10, 5),
                Cursor = Cursors.Hand,
                Child = _pinLabel,
            };
            pinButton.MouseLeftButtonUp += (sender, args) =>
            {
                ToggleTopmost();
                args.Handled = true;
            };

            var topRightBar = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 12, 12, 0),
            };
            topRightBar.Children.Add(rotateButton);
            topRightBar.Children.Add(histogramButton);
            topRightBar.Children.Add(pinButton);
            topRightBar.Children.Add(toggle);
            _imageHost.Children.Add(topRightBar);

            _imageHost.MouseLeftButtonDown += (sender, args) => { Focus(); };

            // ---- EXIF panel ---------------------------------------------------------------
            _panelContent = new StackPanel { Margin = new Thickness(18, 16, 16, 22) };
            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Focusable = false,
                Content = _panelContent,
            };
            _panelBorder = new Border
            {
                Background = PanelBrush,
                BorderBrush = DividerBrush,
                BorderThickness = new Thickness(1, 0, 0, 0),
                Child = scroll,
            };
            Grid.SetColumn(_panelBorder, 1);
            root.Children.Add(_panelBorder);
            ApplyPanelVisibility();

            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            if (_hookedWindow != null)
            {
                _hookedWindow.PreviewKeyDown -= OnWindowPreviewKeyDown;
                _hookedWindow = null;
            }
        }

        private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (!_disposed)
                HandleKeyDown(e);
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            // Take keyboard focus so the "I" shortcut works; do it after QuickLook has shown the window.
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!_disposed)
                {
                    Focus();
                    Keyboard.Focus(this);
                    var window = Window.GetWindow(this);
                    if (window != null)
                    {
                        UpdatePinLabel(window.Topmost);
                        if (_hookedWindow != window)
                        {
                            if (_hookedWindow != null)
                                _hookedWindow.PreviewKeyDown -= OnWindowPreviewKeyDown;
                            _hookedWindow = window;
                            // Listen on the window as well so shortcuts still work when focus is on
                            // the QuickLook chrome instead of the image area.
                            _hookedWindow.PreviewKeyDown += OnWindowPreviewKeyDown;
                        }
                    }
                }
            }), DispatcherPriority.Input);
        }

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            base.OnPreviewKeyDown(e);
            HandleKeyDown(e);
        }

        private void HandleKeyDown(KeyEventArgs e)
        {
            if (e.Handled)
                return;
            var modifiers = Keyboard.Modifiers;

            if (e.Key == Key.I && modifiers == ModifierKeys.None)
            {
                TogglePanel();
                e.Handled = true;
                return;
            }

            if (e.Key == Key.H && modifiers == ModifierKeys.None)
            {
                ToggleHistogram();
                e.Handled = true;
                return;
            }

            // R / Shift+R: rotate the preview 90° clockwise / counter-clockwise (view-only, never
            // written to the file); Ctrl+R resets back to the EXIF orientation.
            if (e.Key == Key.R && modifiers == ModifierKeys.None)
            {
                RotateBy(1);
                e.Handled = true;
                return;
            }
            if (e.Key == Key.R && modifiers == ModifierKeys.Shift)
            {
                RotateBy(-1);
                e.Handled = true;
                return;
            }
            if (e.Key == Key.R && modifiers == ModifierKeys.Control)
            {
                ResetRotation();
                e.Handled = true;
                return;
            }

            // "1": toggle 100% (1 bitmap pixel = 1 DIP); pressing it again returns to fit-to-window.
            if ((e.Key == Key.D1 || e.Key == Key.NumPad1) && modifiers == ModifierKeys.None)
            {
                ToggleActualSize();
                e.Handled = true;
                return;
            }

            if ((modifiers & ModifierKeys.Control) != 0)
            {
                if (modifiers == ModifierKeys.Control)
                {
                    int digit = RatingDigit(e.Key);
                    if (digit >= 0)
                    {
                        SetRating(digit);
                        e.Handled = true;
                        return;
                    }
                }
                if (e.Key == Key.OemPlus || e.Key == Key.Add)
                {
                    ZoomBy(ZoomStep, null);
                    e.Handled = true;
                    return;
                }
                if (e.Key == Key.OemMinus || e.Key == Key.Subtract)
                {
                    ZoomBy(1.0 / ZoomStep, null);
                    e.Handled = true;
                    return;
                }
            }
        }

        private static int RatingDigit(Key key)
        {
            switch (key)
            {
                case Key.D0:
                case Key.NumPad0:
                    return 0;
                case Key.D1:
                case Key.NumPad1:
                    return 1;
                case Key.D2:
                case Key.NumPad2:
                    return 2;
                case Key.D3:
                case Key.NumPad3:
                    return 3;
                case Key.D4:
                case Key.NumPad4:
                    return 4;
                case Key.D5:
                case Key.NumPad5:
                    return 5;
                default:
                    return -1;
            }
        }

        /// <summary>
        /// Saves a star rating (0-5; 0 clears) to the photo's XMP sidecar, refreshes the panel,
        /// the corner overlay and both preview caches so the new value survives flipping away
        /// and back as well as a QuickLook restart.
        /// </summary>
        private void SetRating(int rating)
        {
            var result = _currentResult;
            if (result == null || result.IsProject || result.Metadata == null || string.IsNullOrEmpty(result.FilePath))
                return;

            int value = Math.Max(0, Math.Min(5, rating));
            try
            {
                XmpRatingWriter.SetRating(result.FilePath, value);
                _ratingError = null;
            }
            catch (Exception ex)
            {
                _ratingError = ex.Message;
                UpdateRatingVisuals();
                return;
            }

            result.Metadata.Rating = value;
            try
            {
                PreviewCache.Shared.Put(result.FilePath, result.Language, result);
            }
            catch
            {
                // Cache refresh is best-effort.
            }
            try
            {
                var disk = PreviewDiskCache.Shared;
                if (disk != null)
                    disk.Save(result.FilePath, result.Language, result);
            }
            catch
            {
                // Cache refresh is best-effort.
            }
            UpdateRatingVisuals();
        }

        private void UpdateRatingVisuals()
        {
            int rating = CurrentRating;
            for (int i = 0; i < _panelStars.Count; i++)
            {
                bool filled = i < rating;
                _panelStars[i].Text = filled ? "★" : "☆";
                _panelStars[i].Foreground = filled ? StarBrush : MutedBrush;
            }
            if (_panelRatingNumeric != null)
            {
                _panelRatingNumeric.Text = rating > 0
                    ? rating + "/5"
                    : _language.Get(LocKeys.T0123);
            }
            if (_panelRatingHint != null)
            {
                if (!string.IsNullOrEmpty(_ratingError))
                {
                    _panelRatingHint.Text = _language.Get(LocKeys.T0124) + _ratingError;
                    _panelRatingHint.Foreground = ErrorBrush;
                }
                else
                {
                    _panelRatingHint.Text = _language.Get(LocKeys.T0125);
                    _panelRatingHint.Foreground = MutedBrush;
                }
            }
            UpdateRatingOverlay(rating);
        }

        private int CurrentRating
        {
            get
            {
                if (_currentResult == null || _currentResult.Metadata == null || !_currentResult.Metadata.Rating.HasValue)
                    return 0;
                return Math.Max(0, Math.Min(5, _currentResult.Metadata.Rating.Value));
            }
        }

        private void UpdateRatingOverlay(int rating)
        {
            if (_ratingOverlay == null)
                return;
            bool show = rating > 0 && _image.Source != null && _image.Visibility == Visibility.Visible;
            _ratingOverlay.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            _ratingOverlayText.Text = rating > 0
                ? new string('★', rating) + new string('☆', 5 - rating)
                : string.Empty;
        }

        private void ToggleTopmost()
        {
            var window = Window.GetWindow(this);
            if (window == null)
                return;
            bool topmost = !window.Topmost;
            window.Topmost = topmost;
            try
            {
                QuickLook.Common.Helpers.SettingHelper.Set("Topmost", topmost);
            }
            catch
            {
                // Read-only profile: still applies for this session.
            }
            UpdatePinLabel(topmost);
            Focus();
        }

        private void UpdatePinLabel(bool pinned)
        {
            if (_pinLabel == null)
                return;
            _pinLabel.Text = pinned
                ? _language.Get(LocKeys.T0126)
                : _language.Get(LocKeys.T0122);
            _pinLabel.Foreground = pinned ? PrimaryBrush : SecondaryBrush;
        }

        private void TogglePanel()
        {
            _panelVisible = !_panelVisible;
            ApplyPanelVisibility();
            PluginSettings.SetShowInfoPanel(_panelVisible);
        }

        private void ToggleHistogram()
        {
            _showHistogram = !_showHistogram;
            PluginSettings.SetShowHistogram(_showHistogram);
            if (_showHistogram && _histogramData == null && _image.Source is BitmapSource source)
            {
                // Fallback when the background histogram pass failed or was skipped: compute it
                // on demand from the already-decoded bitmap.
                _histogramData = ComputeHistogram(source);
            }
            ApplyHistogramVisibility();
            Focus();
        }

        private void SetHistogramColorMode(bool color)
        {
            _histogramColorMode = color;
            PluginSettings.SetHistogramColor(color);
            if (_histogramView != null)
                _histogramView.ColorMode = color;
            UpdateHistogramModeLabels();
            Focus();
        }

        private void UpdateHistogramModeLabels()
        {
            if (_histogramModeLabel != null)
            {
                _histogramModeLabel.Text = _histogramColorMode
                    ? _language.Get(LocKeys.T0127)
                    : _language.Get(LocKeys.T0128);
            }
        }

        private void ApplyHistogramVisibility()
        {
            if (_histogramBorder == null)
                return;
            if (_histogramView != null)
            {
                _histogramView.Data = _histogramData;
                _histogramView.ColorMode = _histogramColorMode;
            }
            bool visible = _showHistogram && _histogramData != null;
            _histogramBorder.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            UpdateHistogramModeLabels();
            if (_histogramLabel != null)
                _histogramLabel.Foreground = _showHistogram ? PrimaryBrush : SecondaryBrush;
        }

        /// <summary>
        /// Samples a frozen preview bitmap into a 256-bin RGB / luminance histogram. Safe to call
        /// on the background thread (the preview bitmap is already frozen). Large bitmaps are
        /// downscaled first so only a few megabytes are copied.
        /// </summary>
        internal static HistogramData ComputeHistogram(BitmapSource bitmap)
        {
            if (bitmap == null)
                return null;
            try
            {
                BitmapSource source = bitmap;
                if (source.Format != PixelFormats.Bgra32)
                {
                    var converted = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
                    converted.Freeze();
                    source = converted;
                }
                int maxEdge = Math.Max(source.PixelWidth, source.PixelHeight);
                if (maxEdge > 1024)
                {
                    double scale = 1024.0 / maxEdge;
                    var transformed = new TransformedBitmap(source, new ScaleTransform(scale, scale));
                    transformed.Freeze();
                    source = transformed;
                }
                int width = source.PixelWidth;
                int height = source.PixelHeight;
                if (width <= 0 || height <= 0)
                    return null;
                int stride = width * 4;
                var pixels = new byte[stride * height];
                source.CopyPixels(pixels, stride, 0);
                return HistogramData.FromBgra(pixels, width, height, stride);
            }
            catch
            {
                // Fall through to the full-size conversion below.
            }
            try
            {
                BitmapSource source = bitmap.Format == PixelFormats.Bgra32
                    ? bitmap
                    : new FormatConvertedBitmap(bitmap, PixelFormats.Bgra32, null, 0);
                if (source.Format != PixelFormats.Bgra32)
                    return null;
                if (!ReferenceEquals(source, bitmap) && source.CanFreeze)
                    source.Freeze();
                int width = source.PixelWidth;
                int height = source.PixelHeight;
                if (width <= 0 || height <= 0)
                    return null;
                int stride = width * 4;
                var pixels = new byte[stride * height];
                source.CopyPixels(pixels, stride, 0);
                return HistogramData.FromBgra(pixels, width, height, stride);
            }
            catch
            {
                return null;
            }
        }

        private void ApplyPanelVisibility()
        {
            _panelColumn.Width = _panelVisible ? new GridLength(PanelWidth) : new GridLength(0);
            _panelBorder.Visibility = _panelVisible ? Visibility.Visible : Visibility.Collapsed;
            _toggleLabel.Text = _panelVisible
                ? _language.Get(LocKeys.T0119)
                : _language.Get(LocKeys.T0129);
        }

        // ------------------------------------------------------------------------------------
        // zoom & pan
        // ------------------------------------------------------------------------------------

        private void ToggleActualSize()
        {
            if (_image.Source == null)
                return;

            if (_fitToWindow || Math.Abs(_zoomScale - 1.0) > 0.0001)
            {
                _fitToWindow = false;
                _zoomScale = 1.0;
                _recenter = true;
            }
            else
            {
                _fitToWindow = true;
            }
            LayoutImage();
        }

        private void RotateBy(int delta)
        {
            if (_image.Source == null)
                return;
            _rotationQuarter = ((_rotationQuarter + delta) % 4 + 4) % 4;
            ApplyRotation();
            _recenter = true;
            LayoutImage();
            Focus();
        }

        private void ResetRotation()
        {
            if (_rotationQuarter == 0)
                return;
            _rotationQuarter = 0;
            ApplyRotation();
            _recenter = true;
            LayoutImage();
            Focus();
        }

        private void ApplyRotation()
        {
            var rotate = _image.RenderTransform as RotateTransform;
            if (rotate == null)
            {
                rotate = new RotateTransform(0);
                _image.RenderTransformOrigin = new Point(0.5, 0.5);
                _image.RenderTransform = rotate;
            }
            rotate.Angle = _rotationQuarter * 90;
            UpdateRotationBadge();
        }

        private void UpdateRotationBadge()
        {
            if (_rotationBadge == null)
                return;
            bool show = _rotationQuarter != 0 && _image.Source != null && _image.Visibility == Visibility.Visible;
            if (!show)
            {
                _rotationBadge.Visibility = Visibility.Collapsed;
                return;
            }
            int degrees = _rotationQuarter * 90;
            _rotationBadgeText.Text = string.Format(_language.Get(LocKeys.T0249), degrees);
            _rotationBadge.Visibility = Visibility.Visible;
        }

        private void ZoomBy(double factor, Point? anchor)
        {
            if (_image.Source == null)
                return;

            double hostWidth = _imageHost.ActualWidth;
            double hostHeight = _imageHost.ActualHeight;
            if (hostWidth <= 1 || hostHeight <= 1)
                return;

            double bitmapWidth = BitmapWidth;
            double bitmapHeight = BitmapHeight;
            if (bitmapWidth <= 0 || bitmapHeight <= 0)
                return;

            bool swap = (_rotationQuarter % 2) == 1;
            double logicalWidth = swap ? bitmapHeight : bitmapWidth;
            double logicalHeight = swap ? bitmapWidth : bitmapHeight;
            double fitScale = FitScale(hostWidth, hostHeight, logicalWidth, logicalHeight);
            double current = _fitToWindow ? fitScale : _zoomScale;
            if (current <= 0)
                current = fitScale;
            double minScale = Math.Max(MinZoom, Math.Min(fitScale, 1.0));
            double next = Math.Max(minScale, Math.Min(MaxZoom, current * factor));
            if (Math.Abs(next - current) < 0.0001)
                return;

            if (anchor.HasValue)
            {
                // Keep the point under the mouse pointer fixed.
                double imageX = (anchor.Value.X - _offsetX) / current;
                double imageY = (anchor.Value.Y - _offsetY) / current;
                _offsetX = anchor.Value.X - imageX * next;
                _offsetY = anchor.Value.Y - imageY * next;
            }
            else
            {
                // Keep the view centre fixed.
                double centerX = hostWidth / 2.0;
                double centerY = hostHeight / 2.0;
                double imageX = (centerX - _offsetX) / current;
                double imageY = (centerY - _offsetY) / current;
                _offsetX = centerX - imageX * next;
                _offsetY = centerY - imageY * next;
            }

            _fitToWindow = false;
            _zoomScale = next;
            _recenter = false;
            LayoutImage();
        }

        private void PanBy(double dx, double dy)
        {
            if (_fitToWindow || _image.Source == null)
                return;
            _offsetX += dx;
            _offsetY += dy;
            LayoutImage();
        }

        private double BitmapWidth
        {
            get
            {
                var source = _image.Source as BitmapSource;
                return source != null ? source.PixelWidth : (_image.Source != null ? _image.Source.Width : 0);
            }
        }

        private double BitmapHeight
        {
            get
            {
                var source = _image.Source as BitmapSource;
                return source != null ? source.PixelHeight : (_image.Source != null ? _image.Source.Height : 0);
            }
        }

        private static double FitScale(double hostWidth, double hostHeight, double bitmapWidth, double bitmapHeight)
        {
            double availableWidth = Math.Max(1, hostWidth - ImageMarginX * 2);
            double availableHeight = Math.Max(1, hostHeight - ImageMarginY * 2);
            return Math.Min(availableWidth / bitmapWidth, availableHeight / bitmapHeight);
        }

        /// <summary>Recomputes the rendered image size and position for the current zoom / pan state.</summary>
        private void LayoutImage()
        {
            if (_image == null || _image.Source == null)
                return;

            double hostWidth = _imageHost.ActualWidth;
            double hostHeight = _imageHost.ActualHeight;
            if (hostWidth <= 1 || hostHeight <= 1)
                return;

            double bitmapWidth = BitmapWidth;
            double bitmapHeight = BitmapHeight;
            if (bitmapWidth <= 0 || bitmapHeight <= 0)
                return;

            bool swap = (_rotationQuarter % 2) == 1;
            double logicalWidth = swap ? bitmapHeight : bitmapWidth;
            double logicalHeight = swap ? bitmapWidth : bitmapHeight;
            double scale = _fitToWindow
                ? FitScale(hostWidth, hostHeight, logicalWidth, logicalHeight)
                : _zoomScale;
            _renderWidth = logicalWidth * scale;
            _renderHeight = logicalHeight * scale;

            if (_fitToWindow || _recenter)
            {
                _offsetX = (hostWidth - _renderWidth) / 2.0;
                _offsetY = (hostHeight - _renderHeight) / 2.0;
                _recenter = false;
            }

            if (_fitToWindow)
            {
                _offsetX = (hostWidth - _renderWidth) / 2.0;
                _offsetY = (hostHeight - _renderHeight) / 2.0;
            }
            else
            {
                // Clamp: centre when smaller than the viewport, otherwise keep it covering the viewport.
                _offsetX = _renderWidth <= hostWidth
                    ? (hostWidth - _renderWidth) / 2.0
                    : Math.Min(0, Math.Max(hostWidth - _renderWidth, _offsetX));
                _offsetY = _renderHeight <= hostHeight
                    ? (hostHeight - _renderHeight) / 2.0
                    : Math.Min(0, Math.Max(hostHeight - _renderHeight, _offsetY));
            }

            // The Image keeps its unrotated size and rotates around its centre; offset it inside the
            // (possibly swapped) rotated bounding box so _offsetX/_offsetY still describe the
            // visible bounding box for zoom/pan calculations.
            double rawWidth = bitmapWidth * scale;
            double rawHeight = bitmapHeight * scale;
            _image.Width = rawWidth;
            _image.Height = rawHeight;
            Canvas.SetLeft(_image, _offsetX + (_renderWidth - rawWidth) / 2.0);
            Canvas.SetTop(_image, _offsetY + (_renderHeight - rawHeight) / 2.0);
            UpdateZoomBadge();
        }

        private void UpdateZoomBadge()
        {
            if (_zoomBadge == null)
                return;
            if (_fitToWindow || _image.Source == null)
            {
                _zoomBadge.Visibility = Visibility.Collapsed;
                return;
            }
            _zoomBadgeText.Text = Math.Round(_zoomScale * 100) + "%";
            _zoomBadge.Visibility = Visibility.Visible;
        }

        private void OnImageHostMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if ((Keyboard.Modifiers & ModifierKeys.Control) != 0)
            {
                ZoomBy(e.Delta > 0 ? ZoomStep : 1.0 / ZoomStep, e.GetPosition(_imageHost));
                e.Handled = true;
            }
            else if (!_fitToWindow)
            {
                // When zoomed in: wheel scrolls vertically, Shift + wheel horizontally.
                double delta = -e.Delta * 0.6;
                if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0)
                    PanBy(delta, 0);
                else
                    PanBy(0, delta);
                e.Handled = true;
            }
        }

        private void OnImageHostMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            Focus();
            if (_image.Source == null || _fitToWindow)
                return;
            if (_renderWidth <= _imageHost.ActualWidth + 0.5 && _renderHeight <= _imageHost.ActualHeight + 0.5)
                return; // fully visible: nothing to pan

            _dragging = true;
            _dragStart = e.GetPosition(_imageHost);
            _dragStartOffsetX = _offsetX;
            _dragStartOffsetY = _offsetY;
            _imageHost.CaptureMouse();
            _imageHost.Cursor = Cursors.SizeAll;
            e.Handled = true;
        }

        private void OnImageHostMouseMove(object sender, MouseEventArgs e)
        {
            if (!_dragging)
                return;
            var position = e.GetPosition(_imageHost);
            _offsetX = _dragStartOffsetX + (position.X - _dragStart.X);
            _offsetY = _dragStartOffsetY + (position.Y - _dragStart.Y);
            LayoutImage();
        }

        private void OnImageHostMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (!_dragging)
                return;
            _dragging = false;
            _imageHost.ReleaseMouseCapture();
            _imageHost.Cursor = Cursors.Arrow;
            e.Handled = true;
        }

        // ------------------------------------------------------------------------------------
        // showing results
        // ------------------------------------------------------------------------------------

        /// <summary>
        /// Decodes the preview into a frozen WPF bitmap. Safe to call on a background thread:
        /// everything created here is frozen before it is handed to the UI thread.
        /// </summary>
        internal static BitmapSource RenderBitmap(PreviewResult result)
        {
            int orientation = result.ApplyOrientation ? result.Orientation : 1;
            byte[] sourceIcc = result.SourceIccProfile;
            if (result.JpegBytes != null)
                return LoadJpeg(result.JpegBytes, result.PixelWidth, result.PixelHeight, orientation, sourceIcc);

            if (result.RgbPixels != null && result.PixelWidth > 0 && result.PixelHeight > 0)
                return FromRgb(result.RgbPixels, result.PixelWidth, result.PixelHeight, orientation);

            if (result.IsOriginalFile)
            {
                int width = result.Metadata != null ? result.Metadata.Width : 0;
                int height = result.Metadata != null ? result.Metadata.Height : 0;
                return LoadOriginal(result.FilePath, orientation, width, height, sourceIcc);
            }

            return null;
        }

        /// <summary>
        /// Called on the UI thread once the background task has produced the result and (if
        /// possible) the frozen bitmap. Only property assignments happen here, so large decodes
        /// never block the window.
        /// </summary>
        public void ShowResult(PreviewResult result, BitmapSource bitmap, string decodeError, HistogramData histogram = null)
        {
            if (_disposed || result == null)
                return;

            _loadingText.Visibility = Visibility.Collapsed;
            _currentResult = result;
            _ratingError = null;
            _histogramData = histogram;
            UpdateBadge(result);
            BuildPanel(result);

            if (!result.HasPreview)
            {
                if (result.IsProject)
                {
                    // Project files without a picture (Lightroom catalog, vector-only Illustrator
                    // file): show a short document note; the details live in the panel.
                    ShowError(
                        result.InfoTitle ?? _language.Get(LocKeys.T0130),
                        result.InfoDetail ?? _language.Get(LocKeys.T0131));
                }
                else
                {
                    ShowError(
                        _language.Get(LocKeys.T0130),
                        result.ErrorMessage ?? _language.Get(LocKeys.T0131));
                }
                return;
            }

            if (decodeError != null)
            {
                ShowError(_language.Get(LocKeys.T0132), decodeError);
                return;
            }

            if (bitmap == null)
            {
                ShowError(_language.Get(LocKeys.T0132),
                    _language.Get(LocKeys.T0133));
                return;
            }

            _image.Source = bitmap;
            _image.Visibility = Visibility.Visible;
            _imageCanvas.Visibility = Visibility.Visible;
            _errorPanel.Visibility = Visibility.Collapsed;
            _rotationQuarter = 0;
            ApplyRotation();
            UpdateRatingOverlay(CurrentRating);
            ApplyHistogramVisibility();

            // Every new photo starts fit-to-window, centred.
            _fitToWindow = true;
            _zoomScale = 1.0;
            _recenter = true;
            _dragging = false;
            _imageHost.Cursor = Cursors.Arrow;
            LayoutImage();
        }

        public void ShowUnexpectedError(Exception ex)
        {
            if (_disposed)
                return;
            _loadingText.Visibility = Visibility.Collapsed;
            ShowError(_language.Get(LocKeys.T0134), ex.Message);
        }

        private void ShowError(string title, string detail)
        {
            _image.Visibility = Visibility.Collapsed;
            _imageCanvas.Visibility = Visibility.Collapsed;
            if (_zoomBadge != null)
                _zoomBadge.Visibility = Visibility.Collapsed;
            if (_ratingOverlay != null)
                _ratingOverlay.Visibility = Visibility.Collapsed;
            if (_histogramBorder != null)
                _histogramBorder.Visibility = Visibility.Collapsed;
            if (_rotationBadge != null)
                _rotationBadge.Visibility = Visibility.Collapsed;
            _errorTitle.Text = title;
            _errorDetail.Text = detail ?? string.Empty;
            _errorPanel.Visibility = Visibility.Visible;
        }

        private void UpdateBadge(PreviewResult result)
        {
            if (!result.HasPreview)
            {
                _sourceBadge.Visibility = Visibility.Collapsed;
                return;
            }

            var parts = new List<string>();
            if (!string.IsNullOrEmpty(result.SourceLabel))
                parts.Add(result.SourceLabel);
            if (!string.IsNullOrEmpty(result.SourceDetail))
                parts.Add(result.SourceDetail);
            var meta = result.Metadata;
            if (meta != null && !string.IsNullOrEmpty(meta.RawInfo))
                parts.Add(meta.RawInfo);
            if (result.ElapsedMs > 0)
                parts.Add(result.ElapsedMs + " ms");

            _sourceBadgeText.Text = string.Join("  ·  ", parts);
            _sourceBadge.Visibility = Visibility.Visible;
        }

        internal static string DescribeDecodeError(PreviewResult result, Exception ex, UiLanguage language)
        {
            if (result.Kind == PhotoKind.Heif || result.Kind == PhotoKind.Avif)
            {
                bool heif = result.Kind == PhotoKind.Heif;
                var message = heif
                    ? language.Get(LocKeys.T0135)
                    : language.Get(LocKeys.T0136);
                if (!string.IsNullOrEmpty(result.Warning))
                    message += "\n" + result.Warning;
                message += "\n" + ex.Message;
                return message;
            }

            if (result.Kind == PhotoKind.Raw)
            {
                var rawMessage = language.Get(LocKeys.T0137);
                if (!string.IsNullOrEmpty(result.Warning))
                    rawMessage += "\n" + result.Warning;
                rawMessage += "\n" + ex.Message;
                return rawMessage;
            }

            return ex.Message;
        }

        // ------------------------------------------------------------------------------------
        // bitmap helpers
        // ------------------------------------------------------------------------------------

        private static BitmapSource LoadJpeg(byte[] data, int width, int height, int orientation, byte[] sourceIcc)
        {
            var image = new BitmapImage();
            using (var stream = new MemoryStream(data, false))
            {
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                // Do NOT set BitmapCreateOptions.PreservePixelFormat here: WPF throws
                // InvalidOperationException when it is combined with DecodePixelWidth/Height, which
                // is exactly what happens for the 7008x4672 JpgFromRaw of an A7 V ARW.
                if (width > MaxDecodeEdge)
                {
                    if (width >= height)
                        image.DecodePixelWidth = MaxDecodeEdge;
                    else
                        image.DecodePixelHeight = MaxDecodeEdge;
                }
                image.StreamSource = stream;
                image.EndInit();
            }
            image.Freeze();
            return ApplyOrientation(ApplyColorProfile(image, sourceIcc), orientation);
        }

        private static BitmapSource FromRgb(byte[] rgb, int width, int height, int orientation)
        {
            int stride = width * 3;
            if (rgb.Length < (long)stride * height)
                throw new InvalidOperationException("RGB pixel buffer is too small.");

            var source = BitmapSource.Create(width, height, 96, 96, PixelFormats.Rgb24, null, rgb, stride);
            source.Freeze();
            return ApplyOrientation(source, orientation);
        }

        private static BitmapSource LoadOriginal(string path, int orientation, int width, int height, byte[] sourceIcc)
        {
            // Very large originals (e.g. 33 MP JPEG / TIFF) are decoded straight to the preview
            // size through WIC when the dimensions are known; orientation rotation is applied after.
            try
            {
                var image = new BitmapImage();
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    image.BeginInit();
                    image.CacheOption = BitmapCacheOption.OnLoad;
                    if (width > 0 && height > 0 && Math.Max(width, height) > MaxDecodeEdge)
                    {
                        if (width >= height)
                            image.DecodePixelWidth = MaxDecodeEdge;
                        else
                            image.DecodePixelHeight = MaxDecodeEdge;
                    }
                    image.StreamSource = stream;
                    image.EndInit();
                }
                image.Freeze();
                return ApplyOrientation(ApplyColorProfile(image, sourceIcc), orientation);
            }
            catch (Exception) when (width > 0 && height > 0 && Math.Max(width, height) > MaxDecodeEdge)
            {
                // Some WIC decoders do not support DecodePixel sizing; retry at full size.
            }

            BitmapDecoder decoder;
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            }

            if (decoder == null || decoder.Frames.Count == 0)
                return null;

            var frame = decoder.Frames[0];
            if (frame.CanFreeze)
                frame.Freeze();
            return ApplyOrientation(ApplyColorProfile(frame, sourceIcc), orientation);
        }

        private static readonly object IccFileGate = new object();

        /// <summary>
        /// Converts a decoded bitmap from a wide-gamut ICC profile (Display P3, Adobe RGB) to sRGB
        /// before display. WPF's BitmapImage ignores embedded ICC profiles, which would otherwise
        /// make iPhone P3 photos and Adobe RGB camera JPEGs look washed out / oversaturated.
        /// Returns the source unchanged when there is no profile or WIC cannot apply it.
        /// </summary>
        private static BitmapSource ApplyColorProfile(BitmapSource source, byte[] iccBytes)
        {
            if (source == null || iccBytes == null || iccBytes.Length < 132)
                return source;
            try
            {
                string iccPath = EnsureIccFile(iccBytes);
                if (iccPath == null)
                    return source;
                var sourceContext = new ColorContext(new Uri(iccPath));
                ColorContext destinationContext;
                try
                {
                    string system = Environment.GetFolderPath(Environment.SpecialFolder.System);
                    destinationContext = new ColorContext(
                        new Uri(Path.Combine(system, @"spool\drivers\color\sRGB Color Space Profile.icm")));
                }
                catch
                {
                    destinationContext = new ColorContext(PixelFormats.Bgr32);
                }
                var converted = new ColorConvertedBitmap(source, sourceContext, destinationContext, PixelFormats.Bgra32);
                converted.Freeze();
                return converted;
            }
            catch
            {
                // If WIC cannot apply the profile, show the unconverted bitmap rather than failing.
                return source;
            }
        }

        private static string EnsureIccFile(byte[] iccBytes)
        {
            lock (IccFileGate)
            {
                try
                {
                    string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                    string dir = Path.Combine(root, "pooi.moe", "QuickLook", "PhotoProCache", "icc");
                    Directory.CreateDirectory(dir);
                    string name;
                    using (var sha = SHA256.Create())
                    {
                        byte[] hash = sha.ComputeHash(iccBytes);
                        name = BitConverter.ToString(hash).Replace("-", string.Empty).ToLowerInvariant() + ".icc";
                    }
                    string path = Path.Combine(dir, name);
                    if (!File.Exists(path) || new FileInfo(path).Length != iccBytes.Length)
                    {
                        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                        File.WriteAllBytes(temp, iccBytes);
                        if (File.Exists(path))
                            File.Delete(path);
                        File.Move(temp, path);
                    }
                    return path;
                }
                catch
                {
                    return null;
                }
            }
        }

        /// <summary>
        /// Applies the EXIF orientation (1-8); returns the source unchanged for 1 or unknown values.
        /// </summary>
        internal static BitmapSource ApplyOrientation(BitmapSource source, int orientation)
        {
            if (orientation <= 1 || orientation > 8)
                return source;

            Transform transform;
            switch (orientation)
            {
                case 2: // mirror horizontal
                    transform = new ScaleTransform(-1, 1);
                    break;
                case 3: // rotate 180
                    transform = new RotateTransform(180);
                    break;
                case 4: // mirror vertical
                    transform = new ScaleTransform(1, -1);
                    break;
                case 5: // mirror horizontal + rotate 270 CW (transpose)
                    transform = new TransformGroup
                    {
                        Children = { new ScaleTransform(-1, 1), new RotateTransform(270) },
                    };
                    break;
                case 6: // rotate 90 CW
                    transform = new RotateTransform(90);
                    break;
                case 7: // mirror horizontal + rotate 90 CW (transverse)
                    transform = new TransformGroup
                    {
                        Children = { new ScaleTransform(-1, 1), new RotateTransform(90) },
                    };
                    break;
                case 8: // rotate 270 CW
                    transform = new RotateTransform(270);
                    break;
                default:
                    return source;
            }

            var transformed = new TransformedBitmap(source, transform);
            transformed.Freeze();
            return transformed;
        }

        // ------------------------------------------------------------------------------------
        // EXIF panel
        // ------------------------------------------------------------------------------------

        private void BuildPanel(PreviewResult result)
        {
            _panelContent.Children.Clear();
            var meta = result.Metadata;
            if (meta == null)
                return;

            // Header
            var title = Text(meta.FileName ?? Path.GetFileName(result.FilePath), 15.5, PrimaryBrush, FontWeights.SemiBold, wrap: true);
            _panelContent.Children.Add(title);

            var subtitleParts = new List<string>();
            if (!string.IsNullOrEmpty(meta.FormatLabel))
                subtitleParts.Add(meta.FormatLabel);
            if (!string.IsNullOrEmpty(meta.FileSizeDisplay))
                subtitleParts.Add(meta.FileSizeDisplay);
            if (subtitleParts.Count > 0)
            {
                var subtitle = Text(string.Join("  ·  ", subtitleParts), 11.5, MutedBrush, wrap: true);
                subtitle.Margin = new Thickness(0, 4, 0, 0);
                _panelContent.Children.Add(subtitle);
            }

            // Star rating (xmp:Rating): reads a .xmp sidecar or the file's embedded XMP and can be
            // edited here — click a star or press Ctrl+0-5; the value is saved to the sidecar.
            // Project files (PSD/PSB/AI/LRCAT/KRA/SKETCH) are read-only documents: no rating row.
            bool isProject = result.IsProject || PhotoFormats.IsProjectKind(result.Kind);
            _panelStars.Clear();
            _panelRatingNumeric = null;
            _panelRatingHint = null;
            if (!isProject)
            {
            var ratingRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
            ratingRow.Children.Add(Text(_language.Get(LocKeys.T0138), 11, MutedBrush));
            for (int i = 1; i <= 5; i++)
            {
                int starValue = i;
                var star = Text("☆", 15, MutedBrush, FontWeights.SemiBold);
                star.Margin = new Thickness(i == 1 ? 8 : 1, 0, 0, 0);
                star.Cursor = Cursors.Hand;
                star.MouseLeftButtonUp += (sender, args) =>
                {
                    SetRating(CurrentRating == starValue ? 0 : starValue);
                    args.Handled = true;
                };
                _panelStars.Add(star);
                ratingRow.Children.Add(star);
            }
            _panelRatingNumeric = Text(string.Empty, 11, MutedBrush);
            _panelRatingNumeric.Margin = new Thickness(6, 0, 0, 0);
            ratingRow.Children.Add(_panelRatingNumeric);
            _panelContent.Children.Add(ratingRow);

            _panelRatingHint = Text(string.Empty, 10.5, MutedBrush, wrap: true);
            _panelRatingHint.Margin = new Thickness(0, 2, 0, 0);
            _panelContent.Children.Add(_panelRatingHint);
            UpdateRatingVisuals();
            }

            // Key shooting parameters as chips
            if (meta.HasShootingData)
            {
                // Fixed 2 x 2 layout: row 1 = 35 mm equivalent focal length + aperture, row 2 = shutter + ISO.
                // Exposure compensation is not shown in the chips (it stays in the Shooting section);
                // missing values keep their cell as "—" so the positions never shift.
                var chips = new Grid { Margin = new Thickness(0, 12, 0, 2) };
                chips.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                chips.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                chips.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                chips.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

                string focal = !string.IsNullOrEmpty(meta.Focal35) ? meta.Focal35 : meta.Focal;
                string focalCaption = !string.IsNullOrEmpty(meta.Focal35)
                    ? _language.Get(LocKeys.T0139)
                    : _language.Get(LocKeys.T0019);
                AddChipCell(chips, focal, focalCaption, 0, 0);
                AddChipCell(chips, meta.Aperture, _language.Get(LocKeys.T0012), 0, 1);
                AddChipCell(chips, meta.Shutter, _language.Get(LocKeys.T0140), 1, 0);
                AddChipCell(chips, meta.Iso, "ISO", 1, 1);
                _panelContent.Children.Add(chips);
            }

            // Camera & lens
            // Compact address line directly above the camera / lens lines (e.g. "中国 河南省 洛阳市 洛龙区").
            if (meta.HasPlace)
            {
                var placeParts = new List<string>();
                foreach (var part in new[] { meta.Country, meta.Region, meta.City, meta.Suburb })
                {
                    if (!string.IsNullOrWhiteSpace(part))
                        placeParts.Add(part.Trim());
                }
                if (placeParts.Count > 0)
                {
                    var compactPlace = Text(string.Join(" ", placeParts), 12, SecondaryBrush, FontWeights.Medium, wrap: true);
                    compactPlace.Margin = new Thickness(0, 8, 0, 0);
                    _panelContent.Children.Add(compactPlace);
                }
            }

            if (!string.IsNullOrEmpty(meta.CameraDisplay) || !string.IsNullOrEmpty(meta.LensDisplay))
            {
                var gear = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
                // Camera and lens use the same size as the chip values; the camera model is bold.
                if (!string.IsNullOrEmpty(meta.CameraDisplay))
                    gear.Children.Add(Text(meta.CameraDisplay, ChipValueFontSize, PrimaryBrush, FontWeights.Bold, wrap: true));
                if (!string.IsNullOrEmpty(meta.LensDisplay))
                {
                    var lens = Text(meta.LensDisplay, ChipValueFontSize, SecondaryBrush, wrap: true);
                    lens.Margin = new Thickness(0, 2, 0, 0);
                    gear.Children.Add(lens);
                }
                _panelContent.Children.Add(gear);
            }
            else if (!meta.HasShootingData && !isProject)
            {
                var hint = Text(_language.Get(LocKeys.T0141), 12, MutedBrush, wrap: true);
                hint.Margin = new Thickness(0, 14, 0, 0);
                _panelContent.Children.Add(hint);
            }

            if (!string.IsNullOrEmpty(meta.Error))
            {
                var error = Text(_language.Get(LocKeys.T0142) + meta.Error, 11.5, MutedBrush, wrap: true);
                error.Margin = new Thickness(0, 10, 0, 0);
                _panelContent.Children.Add(error);
            }

            // Histogram sits in the EXIF panel, right below the camera & lens lines.
            if (_histogramBorder != null)
            {
                if (_histogramBorder.Parent is Panel oldParent && !ReferenceEquals(oldParent, _panelContent))
                    oldParent.Children.Remove(_histogramBorder);
                _panelContent.Children.Add(_histogramBorder);
                ApplyHistogramVisibility();
            }

            // Curated sections
            foreach (var section in meta.Sections)
                AddSection(section);

            // Preview source footnote
            var sourceStack = new StackPanel();
            sourceStack.Children.Add(Text(_language.Get(LocKeys.T0143), 10.5, MutedBrush));
            if (!string.IsNullOrEmpty(result.SourceLabel))
            {
                var label = Text(result.SourceLabel, 12, SecondaryBrush);
                label.Margin = new Thickness(0, 2, 0, 0);
                sourceStack.Children.Add(label);
            }
            if (!string.IsNullOrEmpty(result.SourceDetail))
                sourceStack.Children.Add(Text(result.SourceDetail, 11.5, MutedBrush, wrap: true));
            if (!string.IsNullOrEmpty(meta.RawInfo))
                sourceStack.Children.Add(Text(meta.RawInfo, 11.5, MutedBrush, wrap: true));

            _panelContent.Children.Add(new Border
            {
                Background = SubtleBrush,
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(0, 14, 0, 0),
                Child = sourceStack,
            });

            // All tags (collapsible, built once)
            if (meta.AllSections != null && meta.AllSections.Count > 0)
            {
                string collapsedLabel = string.Format(_language.Get(LocKeys.T0250), meta.AllTagCount);
                string expandedLabel = string.Format(_language.Get(LocKeys.T0251), meta.AllTagCount);
                var toggleLabel = Text(collapsedLabel, 12, SecondaryBrush, FontWeights.Medium);
                var allStack = new StackPanel { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 4, 0, 0) };
                bool allBuilt = false;

                void BuildAllTags()
                {
                    if (allBuilt)
                        return;
                    allBuilt = true;
                    foreach (var section in meta.AllSections)
                    {
                        var header = Text(section.Title, 10.5, MutedBrush, FontWeights.SemiBold, wrap: true);
                        header.Margin = new Thickness(0, 10, 0, 2);
                        allStack.Children.Add(header);
                        foreach (var item in section.Items)
                            allStack.Children.Add(BuildRow(item.Label, item.Value, 11, 118));
                    }
                }

                var toggle = new Border
                {
                    Background = Brushes.Transparent,
                    Padding = new Thickness(0, 4, 0, 4),
                    Margin = new Thickness(0, 10, 0, 0),
                    Cursor = Cursors.Hand,
                    Child = toggleLabel,
                };
                toggle.MouseLeftButtonUp += (sender, args) =>
                {
                    bool show = allStack.Visibility != Visibility.Visible;
                    if (show)
                        BuildAllTags(); // build the tag rows only when the section is first expanded
                    allStack.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
                    toggleLabel.Text = show ? expandedLabel : collapsedLabel;
                    args.Handled = true;
                };

                _panelContent.Children.Add(toggle);
                _panelContent.Children.Add(allStack);
            }
        }

        private void AddChipCell(Grid grid, string value, string caption, int row, int column)
        {
            var stack = new StackPanel();
            stack.Children.Add(Text(string.IsNullOrEmpty(value) ? "—" : value, ChipValueFontSize, PrimaryBrush, FontWeights.SemiBold));
            var captionText = Text(caption, 10, MutedBrush);
            captionText.Margin = new Thickness(0, 1, 0, 0);
            stack.Children.Add(captionText);

            var cell = new Border
            {
                Background = ChipBrush,
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 6, 10, 6),
                Margin = new Thickness(0, 0, column == 0 ? 6 : 0, 6),
                Child = stack,
            };
            Grid.SetRow(cell, row);
            Grid.SetColumn(cell, column);
            grid.Children.Add(cell);
        }

        private void AddSection(InfoSection section)
        {
            if (section == null || section.Items.Count == 0)
                return;

            var header = Text(section.Title, 11, MutedBrush, FontWeights.SemiBold, wrap: true);
            header.Margin = new Thickness(0, 16, 0, 4);
            _panelContent.Children.Add(header);

            foreach (var item in section.Items)
                _panelContent.Children.Add(BuildRow(item.Label, item.Value, 12, 86));
        }

        private Border BuildRow(string label, string value, double fontSize, double labelWidth)
        {
            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(labelWidth) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var labelText = Text(label, fontSize - 0.5, MutedBrush, wrap: true);
            labelText.Margin = new Thickness(0, 5, 8, 5);
            labelText.VerticalAlignment = VerticalAlignment.Top;

            var valueText = Text(value, fontSize, PrimaryBrush, wrap: true);
            valueText.Margin = new Thickness(0, 5, 0, 5);
            valueText.VerticalAlignment = VerticalAlignment.Top;
            Grid.SetColumn(valueText, 1);

            row.Children.Add(labelText);
            row.Children.Add(valueText);

            return new Border
            {
                BorderBrush = RowLineBrush,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Child = row,
            };
        }

        // ------------------------------------------------------------------------------------
        // small helpers
        // ------------------------------------------------------------------------------------

        private static SolidColorBrush Brush(byte a, byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            brush.Freeze();
            return brush;
        }

        private static TextBlock Text(string text, double fontSize, Brush foreground, FontWeight? weight = null, bool wrap = false)
        {
            return new TextBlock
            {
                Text = text ?? string.Empty,
                FontSize = fontSize,
                Foreground = foreground,
                FontFamily = UiFont,
                FontWeight = weight ?? FontWeights.Normal,
                TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
                VerticalAlignment = VerticalAlignment.Center,
            };
        }

        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;
            _currentResult = null;
            if (_hookedWindow != null)
            {
                _hookedWindow.PreviewKeyDown -= OnWindowPreviewKeyDown;
                _hookedWindow = null;
            }
            _histogramData = null;
            if (_histogramView != null)
                _histogramView.Data = null;

            try
            {
                _image.Source = null;
            }
            catch
            {
                // ignored
            }

            try
            {
                _panelContent.Children.Clear();
            }
            catch
            {
                // ignored
            }
        }
    }
}
