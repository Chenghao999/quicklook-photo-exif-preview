using System.IO;
using System.Windows;
using MediaPreview.Core;
using QuickLook.Common.Plugin;

namespace QuickLook.Plugin.VideoPro
{
    /// <summary>
    /// QuickLook viewer plugin: Video Pro — video metadata preview and playback.
    ///
    /// Priority 20 is above the built-in VideoViewer (Priority = -3) so this plugin wins for the
    /// video formats it claims. Playback runs on LibVLC (FFmpeg-grade format coverage), with a
    /// MediaInfo metadata panel shown by default, frame histogram, playback speed, external /
    /// embedded subtitle selection and audio-track selection.
    /// </summary>
    public sealed class Plugin : IViewer
    {
        private VideoProPanel _panel;

        public int Priority
        {
            get { return 20; }
        }

        public void Init()
        {
            TranslationLoader.ConfigPath = UiText.ConfigPath;
        }

        public bool CanHandle(string path)
        {
            return MediaFormats.CanHandle(path, MediaKind.Video);
        }

        public void Prepare(string path, ContextObject context)
        {
            context.Title = Path.GetFileName(path);
            context.SetPreferredSizeFit(new Size(1280, 760), 0.85);
            context.TitlebarOverlap = false;
            context.TitlebarBlurVisibility = false;
            context.TitlebarColourVisibility = false;
            context.CanResize = true;
            context.FullWindowDragging = false;
        }

        public void View(string path, ContextObject context)
        {
            _panel = new VideoProPanel(path, UiText.DetectLanguage());
            context.ViewerContent = _panel;
            context.Title = Path.GetFileName(path);
        }

        public void Cleanup()
        {
            if (_panel != null)
            {
                try { _panel.Dispose(); } catch { }
            }
            _panel = null;
        }
    }
}
