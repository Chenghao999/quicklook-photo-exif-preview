using System.IO;
using System.Windows;
using MediaPreview.Core;
using QuickLook.Common.Plugin;

namespace QuickLook.Plugin.AudioPro
{
    /// <summary>
    /// QuickLook viewer plugin: Audio Pro — audio metadata, tags and playback preview.
    ///
    /// Priority 20 is above the built-in VideoViewer (Priority = -3, it also plays audio files) so
    /// this plugin wins for the audio formats it claims. Playback runs on LibVLC; tags, cover art
    /// and technical data come from TagLibSharp + MediaInfo; external LRC lyrics are matched by
    /// file name and the active line is highlighted.
    /// </summary>
    public sealed class Plugin : IViewer
    {
        private AudioProPanel _panel;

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
            return MediaFormats.CanHandle(path, MediaKind.Audio);
        }

        public void Prepare(string path, ContextObject context)
        {
            context.Title = Path.GetFileName(path);
            context.SetPreferredSizeFit(new Size(1100, 680), 0.84);
            context.TitlebarOverlap = false;
            context.TitlebarBlurVisibility = false;
            context.TitlebarColourVisibility = false;
            context.CanResize = true;
            context.FullWindowDragging = false;
        }

        public void View(string path, ContextObject context)
        {
            _panel = new AudioProPanel(path, UiText.DetectLanguage());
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
