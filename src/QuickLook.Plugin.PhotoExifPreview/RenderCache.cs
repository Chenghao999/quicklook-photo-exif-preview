using System;
using System.Collections.Generic;
using System.Windows.Media.Imaging;
using PhotoExifPreview.Core;

namespace QuickLook.Plugin.PhotoExifPreview
{
    /// <summary>
    /// Process-wide LRU of decoded, frozen preview bitmaps (recent photos), so flipping back to a
    /// photo whose <see cref="PreviewResult"/> is still cached skips JPEG / WIC decoding as well.
    /// Weighted by decoded size (4 bytes per pixel). No practical limit (bigger photos go with bigger
    /// machines); 4 GB / 512 entries is only a safety cap against runaway growth.
    /// </summary>
    internal static class RenderCache
    {
        private const int MaxEntries = 512;
        private const long MaxBytes = 4L * 1024 * 1024 * 1024; // 4 GB safety cap

        private sealed class Entry
        {
            public string Key;
            public BitmapSource Bitmap;
            public long Weight;
        }

        private static readonly object Sync = new object();
        private static readonly Dictionary<string, LinkedListNode<Entry>> Map =
            new Dictionary<string, LinkedListNode<Entry>>(StringComparer.Ordinal);
        private static readonly LinkedList<Entry> Lru = new LinkedList<Entry>();
        private static long _bytes;

        public static BitmapSource GetOrRender(string path, PreviewResult result)
        {
            string key = PreviewCache.MakeFileKey(path);
            if (key != null)
            {
                lock (Sync)
                {
                    LinkedListNode<Entry> node;
                    if (Map.TryGetValue(key, out node))
                    {
                        if (node != Lru.First)
                        {
                            Lru.Remove(node);
                            Lru.AddFirst(node);
                        }
                        return node.Value.Bitmap;
                    }
                }
            }

            BitmapSource bitmap = PhotoPreviewPanel.RenderBitmap(result);
            if (bitmap != null && key != null)
                Put(key, bitmap);
            return bitmap;
        }

        private static void Put(string key, BitmapSource bitmap)
        {
            long weight = (long)bitmap.PixelWidth * bitmap.PixelHeight * 4;
            if (weight <= 0 || weight > MaxBytes)
                return;

            lock (Sync)
            {
                LinkedListNode<Entry> existing;
                if (Map.TryGetValue(key, out existing))
                {
                    _bytes -= existing.Value.Weight;
                    Lru.Remove(existing);
                    Map.Remove(key);
                }

                var node = new LinkedListNode<Entry>(new Entry { Key = key, Bitmap = bitmap, Weight = weight });
                Lru.AddFirst(node);
                Map[key] = node;
                _bytes += weight;

                while (Lru.Last != null && (Lru.Count > MaxEntries || _bytes > MaxBytes))
                {
                    var last = Lru.Last;
                    Lru.RemoveLast();
                    Map.Remove(last.Value.Key);
                    _bytes -= last.Value.Weight;
                }
            }
        }

        public static void Clear()
        {
            lock (Sync)
            {
                Map.Clear();
                Lru.Clear();
                _bytes = 0;
            }
        }
    }
}
