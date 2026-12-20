using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;
using PhotoExifPreview.Core;
using QuickLook.Common.Plugin;

namespace QuickLook.Plugin.PhotoExifPreview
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
        private CancellationTokenSource _cancellation;

        public int Priority
        {
            get { return 20; }
        }

        public void Init()
        {
            // Nothing to prepare: native libraries are loaded lazily on first use.
        }

        public bool CanHandle(string path)
        {
            return PhotoFormats.CanHandle(path);
        }

        public void Prepare(string path, ContextObject context)
        {
            // Cheap dimension probe (embedded JPEG header / WIC header) gives the aspect ratio for
            // a window that fits the photo instead of a fixed 800x600 box. Full EXIF stays in View.
            Size preferred = PreviewSizing.ProbePreferredSize(path, PanelWidth);
            context.SetPreferredSizeFit(preferred, 0.82);

            context.TitlebarOverlap = false;
            context.TitlebarBlurVisibility = false;
            context.TitlebarColourVisibility = false;
            context.CanResize = true;
            context.FullWindowDragging = false;
        }

        public void View(string path, ContextObject context)
        {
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
                string decodeError = null;

                try
                {
                    // Everything heavy (EXIF, RAW/HEVC decoding with worker threads, WIC bitmap
                    // decoding) happens on this background thread; only the finished, frozen bitmap
                    // is handed to the UI thread. The cancellation token lets a fast Space-through
                    // of many photos drop stale work early instead of competing for CPU.
                    result = PreviewPipeline.Build(path, language, cancellation.Token);
                    if (cancellation.IsCancellationRequested)
                        return;

                    if (result.HasPreview)
                    {
                        try
                        {
                            bitmap = PhotoPreviewPanel.RenderBitmap(result);
                        }
                        catch (Exception ex)
                        {
                            decodeError = PhotoPreviewPanel.DescribeDecodeError(result, ex, language);
                        }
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
                            panel.ShowResult(result, bitmap, decodeError);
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

            _panel = null;
            _cancellation = null;
        }
    }
}
