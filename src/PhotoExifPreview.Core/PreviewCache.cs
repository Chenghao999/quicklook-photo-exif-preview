using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace PhotoExifPreview.Core
{
    /// <summary>
    /// Process-wide LRU cache of recent preview results (EXIF metadata + embedded JPEG bytes or RGB
    /// pixels), keyed by full path + file length + last-write time + UI language, so flipping back to
    /// a recently viewed photo skips EXIF parsing, RAW container parsing and decoding.
    ///
    /// QuickLook creates a new plugin instance for every preview, so the cache is a static instance
    /// (<see cref="Shared"/>). Entries are evicted least-recently-used first when the entry count or
    /// the byte budget is exceeded.
    /// </summary>
    public sealed class PreviewCache
    {
        // No practical size limit: bigger cameras go with bigger machines. These are only safety
        // caps so a runaway situation cannot grow the cache without bound.
        public const int DefaultMaxEntries = 10000;
        public const long DefaultMaxBytes = 2L * 1024 * 1024 * 1024; // 2 GB safety cap

        /// <summary>Shared cache used by <see cref="PreviewPipeline.BuildCached"/> and the plugin.</summary>
        public static PreviewCache Shared { get; } = new PreviewCache(DefaultMaxEntries, DefaultMaxBytes);

        private sealed class Entry
        {
            public string Key;
            public PreviewResult Result;
            public long Bytes;
        }

        private readonly int _maxEntries;
        private readonly long _maxBytes;
        private readonly object _sync = new object();
        private readonly Dictionary<string, LinkedListNode<Entry>> _map =
            new Dictionary<string, LinkedListNode<Entry>>(StringComparer.Ordinal);
        private readonly LinkedList<Entry> _lru = new LinkedList<Entry>();
        private long _bytes;

        public PreviewCache(int maxEntries = DefaultMaxEntries, long maxBytes = DefaultMaxBytes)
        {
            _maxEntries = Math.Max(1, maxEntries);
            _maxBytes = Math.Max(1, maxBytes);
        }

        public int Count
        {
            get { lock (_sync) return _map.Count; }
        }

        public long Bytes
        {
            get { lock (_sync) return _bytes; }
        }

        /// <summary>
        /// Cache key for a photo: absolute path + file length + last-write time (ticks) + language.
        /// Returns null when the file does not exist.
        /// </summary>
        public static string MakeKey(string path, UiLanguage language)
        {
            string fileKey = MakeFileKey(path);
            return fileKey == null ? null : fileKey + "|" + ((int)language).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// File identity key (absolute path + length + last-write time) without the language, also
        /// used by the plugin's decoded-bitmap cache. Returns null when the file does not exist.
        /// </summary>
        public static string MakeFileKey(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path))
                    return null;
                var info = new FileInfo(path);
                if (!info.Exists)
                    return null;
                return info.FullName.ToLowerInvariant() + "|" +
                       info.Length.ToString(CultureInfo.InvariantCulture) + "|" +
                       info.LastWriteTimeUtc.Ticks.ToString(CultureInfo.InvariantCulture);
            }
            catch
            {
                return null;
            }
        }

        public bool TryGet(string path, UiLanguage language, out PreviewResult result)
        {
            result = null;
            string key = MakeKey(path, language);
            if (key == null)
                return false;

            lock (_sync)
            {
                LinkedListNode<Entry> node;
                if (!_map.TryGetValue(key, out node))
                    return false;
                if (node != _lru.First)
                {
                    _lru.Remove(node);
                    _lru.AddFirst(node);
                }
                result = node.Value.Result;
                return true;
            }
        }

        /// <summary>Adds or refreshes an entry; entries larger than the whole byte budget are not cached.</summary>
        public void Put(string path, UiLanguage language, PreviewResult result)
        {
            if (result == null)
                return;
            string key = MakeKey(path, language);
            if (key == null)
                return;

            long bytes = EstimateBytes(result);
            if (bytes > _maxBytes)
                return;

            lock (_sync)
            {
                LinkedListNode<Entry> existing;
                if (_map.TryGetValue(key, out existing))
                {
                    _bytes -= existing.Value.Bytes;
                    _lru.Remove(existing);
                    _map.Remove(key);
                }

                var node = new LinkedListNode<Entry>(new Entry { Key = key, Result = result, Bytes = bytes });
                _lru.AddFirst(node);
                _map[key] = node;
                _bytes += bytes;

                while (_lru.Last != null && (_lru.Count > _maxEntries || _bytes > _maxBytes))
                {
                    var last = _lru.Last;
                    _lru.RemoveLast();
                    _map.Remove(last.Value.Key);
                    _bytes -= last.Value.Bytes;
                }
            }
        }

        public void Clear()
        {
            lock (_sync)
            {
                _map.Clear();
                _lru.Clear();
                _bytes = 0;
            }
        }

        private static long EstimateBytes(PreviewResult result)
        {
            long bytes = 4096; // metadata, sections and strings
            if (result.JpegBytes != null)
                bytes += result.JpegBytes.Length;
            if (result.RgbPixels != null)
                bytes += result.RgbPixels.Length;
            return bytes;
        }
    }
}
