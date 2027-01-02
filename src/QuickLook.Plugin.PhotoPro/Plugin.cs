using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;
using PhotoPro.Core;
using QuickLook.Common.Plugin;

namespace QuickLook.Plugin.PhotoPro
{
    /// <summary>
    /// QuickLook viewer plugin: shows photos (JPEG/PNG/TIFF/HEIF/... and camera RAW, Sony ARW first)
    /// together with a complete EXIF panel.
    ///
    /// Priority is higher than the built-in ImageViewer (Priority = 0) so this plugin wins for the
    /// photo formats it claims, and lower than PluginInstaller (int.MaxValue).
    /// </summary>
    public sealed class Plugin : IViewer
    {
        private const double PanelWidth = 348;

        private PhotoPreviewPanel _panel;
        private SpherePanel _spherePanel;
        private SphereMedia _sphereMedia;
        private CancellationTokenSource _cancellation;

        // Higher than our former 20 and SphereViewer (10): this plugin now also handles 360° panoramas
        // (equirectangular JPEG, Insta360 .insp/.insv/.lrv) itself, so no second plugin is needed.
        // 31 also beats a still-installed legacy QuickLook.Plugin.PhotoExifPreview (priority 30), so the
        // renamed plugin takes over immediately even before the old folder is removed.
        public int Priority
        {
            get { return 31; }
        }

        public void Init()
        {
            // Core's static language defaults (e.g. UiLanguage.English) read the same file the plugin uses.
            TranslationLoader.ConfigPath = UiText.ConfigPath;
            // Compatibility: carry over settings from the legacy QuickLook.Plugin.PhotoExifPreview domain.
            PluginSettings.MigrateLegacySettings();
        }

        public bool CanHandle(string path)
        {
            if (string.IsNullOrEmpty(path) || Directory.Exists(path))
                return false;
            if (MediaDetector.Detect(path) != null)
                return true;
            return PhotoFormats.CanHandle(path);
        }

        public void Prepare(string path, ContextObject context)
        {
            _sphereMedia = MediaDetector.Detect(path);
            if (_sphereMedia != null)
            {
                context.Title = _sphereMedia.IsProxy
                    ? Path.GetFileName(path) + " (preview: " + Path.GetFileName(_sphereMedia.SourcePath) + ")"
                    : Path.GetFileName(path);
                try { context.Theme = UiTheme.IsDark() ? Themes.Dark : Themes.Light; } catch { }
                var area = SystemParameters.WorkArea;
                context.PreferredSize = new Size(Math.Min(1280, area.Width * 0.8), Math.Min(800, area.Height * 0.8));
                return;
            }

            // Cheap dimension probe (embedded JPEG header / WIC header) gives the aspect ratio for
            // a window that fits the photo instead of a fixed 800x600 box. Full EXIF stays in View.
            // When the EXIF panel was hidden with I, its width is not part of the preferred window size.
            double panelWidth = PluginSettings.ShowInfoPanel ? PanelWidth : 0;
            Size preferred = PreviewSizing.ProbePreferredSize(path, panelWidth);
            context.SetPreferredSizeFit(preferred, 0.82);

            context.TitlebarOverlap = false;
            context.TitlebarBlurVisibility = false;
            context.TitlebarColourVisibility = false;
            context.CanResize = true;
            context.FullWindowDragging = false;
        }

        public void View(string path, ContextObject context)
        {
            if (_sphereMedia != null)
            {
                var sphere = new SpherePanel();
                _spherePanel = sphere;
                sphere.Finished += _ => context.IsBusy = false;
                context.ViewerContent = sphere;
                context.IsBusy = true;
                sphere.Load(_sphereMedia);
                return;
            }

            _cancellation = new CancellationTokenSource();
            var cancellation = _cancellation;

            var language = UiText.DetectLanguage();
            var panel = new PhotoPreviewPanel(context, language);
            _panel = panel;

            context.ViewerContent = panel;
            context.Title = Path.GetFileName(path);

            Task.Run(() =>
            {
                PreviewResult result = null;
                BitmapSource bitmap = null;
                HistogramData histogram = null;
                string decodeError = null;

                try
                {
                    // Everything heavy (EXIF, RAW/HEVC decoding with worker threads, WIC bitmap
                    // decoding) happens on this background thread; only the finished, frozen bitmap
                    // is handed to the UI thread. The cancellation token lets a fast Space-through
                    // of many photos drop stale work early instead of competing for CPU.
                    bool fromCache;
                    result = PreviewPipeline.BuildCached(path, language, cancellation.Token, out fromCache);
                    if (result == null)
                        return;
                    if (fromCache)
                        result.ElapsedMs = 0; // cache hit: the badge shows no timing
                    if (cancellation.IsCancellationRequested)
                        return;

                    if (result.HasPreview)
                    {
                        try
                        {
                            bitmap = RenderCache.GetOrRender(path, result);
                        }
                        catch (Exception ex)
                        {
                            decodeError = PhotoPreviewPanel.DescribeDecodeError(result, ex, language);
                        }

                        if (decodeError == null && bitmap != null && !cancellation.IsCancellationRequested && !result.IsProject)
                        {
                            try
                            {
                                histogram = PhotoPreviewPanel.ComputeHistogram(bitmap);
                            }
                            catch
                            {
                                // Histogram is an optional overlay; never block the preview on it.
                            }
                        }
                    }

                    // Warm the cache for the previous / next file of this folder once the current photo
                    // is ready; the task is cancelled as soon as the user moves to another photo.
                    if (decodeError == null && result.HasPreview && !cancellation.IsCancellationRequested)
                    {
                        Task.Run(() => PreviewPrefetcher.PrefetchNeighbours(path, language, cancellation.Token));
                    }
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (Exception ex)
                {
                    result = PreviewResult.Failure(path, ex.Message);
                }

                if (cancellation.IsCancellationRequested || result == null)
                    return;

                try
                {
                    panel.Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (cancellation.IsCancellationRequested)
                            return;
                        try
                        {
                            panel.ShowResult(result, bitmap, decodeError, histogram);
                        }
                        catch (Exception ex)
                        {
                            panel.ShowUnexpectedError(ex);
                        }
                        finally
                        {
                            context.IsBusy = false;
                        }
                    }));
                }
                catch
                {
                    // The viewer window was closed while the preview was being prepared.
                }
            });
        }

        public void Cleanup()
        {
            try
            {
                _cancellation?.Cancel();
            }
            catch
            {
                // ignored
            }

            try
            {
                _panel?.Dispose();
            }
            catch
            {
                // ignored
            }

            try
            {
                _spherePanel?.Dispose();
            }
            catch
            {
                // ignored
            }
            _spherePanel = null;
            _sphereMedia = null;

            _panel = null;
            _cancellation = null;
        }
    }
}
