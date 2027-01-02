using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace PhotoPro.Core
{
    /// <summary>
    /// Persistent (on-disk) cache of preview results so photos stay instant after a QuickLook restart,
    /// which matters most for slow NAS / cloud folders. Entries are keyed like <see cref="PreviewCache"/>
    /// (absolute path + file length + last-write time + UI language), hashed to a file name, and evicted
    /// oldest-first only when the directory exceeds its (very large) safety budget (default 20 GB).
    ///
    /// The cache is best-effort: every file-system or format error is swallowed and treated as a miss.
    /// Bump <see cref="FormatVersion"/> whenever the serialized layout or the extraction logic changes.
    /// </summary>
    public sealed class PreviewDiskCache
    {
        // No practical limit: the disk cache keeps history until this very large safety cap is hit.
        public const long DefaultMaxBytes = 20L * 1024 * 1024 * 1024; // 20 GB safety cap
        private const int FormatVersion = 11;
        private const long MaxEntryBytes = 256L * 1024 * 1024;
        private const string EntryExtension = ".qlpc";
        private static readonly byte[] Magic = { (byte)'Q', (byte)'L', (byte)'P', (byte)'C' };

        /// <summary>
        /// Shared cache in %LocalAppData%\pooi.moe\QuickLook\PhotoProCache (replaceable in tests;
        /// null disables persistent caching).
        /// </summary>
        public static PreviewDiskCache Shared { get; set; } = CreateShared();

        private readonly string _directory;
        private readonly long _maxBytes;
        private readonly bool _enabled;
        private readonly object _sync = new object();

        public PreviewDiskCache(string directory, long maxBytes = DefaultMaxBytes, bool enabled = true)
        {
            _directory = directory;
            _maxBytes = Math.Max(1024, maxBytes);
            _enabled = enabled && !string.IsNullOrEmpty(directory);
        }

        public string DirectoryPath
        {
            get { return _directory; }
        }

        public bool Enabled
        {
            get { return _enabled; }
        }

        private static PreviewDiskCache CreateShared()
        {
            try
            {
                string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if (string.IsNullOrEmpty(root))
                    return new PreviewDiskCache(null, DefaultMaxBytes, false);
                string dir = Path.Combine(root, "pooi.moe", "QuickLook", "PhotoProCache");
                return new PreviewDiskCache(dir, DefaultMaxBytes, true);
            }
            catch
            {
                return new PreviewDiskCache(null, DefaultMaxBytes, false);
            }
        }

        public bool TryLoad(string path, UiLanguage language, out PreviewResult result)
        {
            result = null;
            if (!_enabled)
                return false;
            string key = PreviewCache.MakeKey(path, language);
            if (key == null)
                return false;

            string file = EntryPath(key);
            try
            {
                if (!File.Exists(file))
                    return false;
                PreviewResult loaded = null;
                bool corrupt = false;
                using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var reader = new BinaryReader(stream, Encoding.UTF8))
                {
                    if (!ReadHeader(reader))
                    {
                        corrupt = true;
                    }
                    else
                    {
                        loaded = ReadResult(reader);
                        if (loaded == null)
                            corrupt = true;
                    }
                }
                // Delete only after the stream is closed: Windows refuses to delete an open file.
                if (corrupt)
                {
                    TryDelete(file);
                    return false;
                }
                loaded.FilePath = path;
                if (loaded.Metadata != null)
                    loaded.Metadata.FilePath = path;
                Touch(file);
                result = loaded;
                return true;
            }
            catch
            {
                TryDelete(file);
                result = null;
                return false;
            }
        }

        public void Save(string path, UiLanguage language, PreviewResult result)
        {
            if (!_enabled || result == null)
                return;
            try
            {
                string key = PreviewCache.MakeKey(path, language);
                if (key == null)
                    return;

                byte[] payload;
                using (var memory = new MemoryStream())
                {
                    using (var writer = new BinaryWriter(memory, Encoding.UTF8, leaveOpen: true))
                    {
                        WriteHeader(writer);
                        WriteResult(writer, result);
                        writer.Flush();
                    }
                    if (memory.Length > MaxEntryBytes)
                        return;
                    payload = memory.ToArray();
                }

                lock (_sync)
                {
                    Directory.CreateDirectory(_directory);
                    string file = EntryPath(key);
                    string temp = file + ".tmp-" + Guid.NewGuid().ToString("N");
                    File.WriteAllBytes(temp, payload);
                    try
                    {
                        if (File.Exists(file))
                            File.Delete(file);
                        File.Move(temp, file);
                    }
                    catch
                    {
                        TryDelete(temp);
                        throw;
                    }
                    EnforceLimit();
                }
            }
            catch
            {
                // Best-effort cache: a read-only or full disk must not break the preview.
            }
        }

        /// <summary>Removes every cache entry in the directory (used by tests and troubleshooting).</summary>
        public void Clear()
        {
            if (!_enabled)
                return;
            try
            {
                lock (_sync)
                {
                    if (!Directory.Exists(_directory))
                        return;
                    foreach (string file in Directory.GetFiles(_directory, "*" + EntryExtension))
                        TryDelete(file);
                }
            }
            catch
            {
                // ignore
            }
        }

        private string EntryPath(string key)
        {
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes("v" + FormatVersion + "|" + key));
                var builder = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                    builder.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
                return Path.Combine(_directory, builder + EntryExtension);
            }
        }

        private void EnforceLimit()
        {
            try
            {
                var files = new DirectoryInfo(_directory).GetFiles("*" + EntryExtension);
                long total = 0;
                var ordered = new List<FileInfo>(files.Length);
                foreach (var file in files)
                {
                    total += file.Length;
                    ordered.Add(file);
                }
                if (total <= _maxBytes)
                    return;
                ordered.Sort((a, b) => a.LastWriteTimeUtc.CompareTo(b.LastWriteTimeUtc));
                foreach (var file in ordered)
                {
                    if (total <= _maxBytes)
                        break;
                    long length = file.Length;
                    try
                    {
                        file.Delete();
                        total -= length;
                    }
                    catch
                    {
                        // keep going; another entry may be removable
                    }
                }
            }
            catch
            {
                // ignore
            }
        }

        private static void Touch(string file)
        {
            try
            {
                File.SetLastWriteTimeUtc(file, DateTime.UtcNow);
            }
            catch
            {
                // ignore
            }
        }

        private static void TryDelete(string file)
        {
            try
            {
                if (File.Exists(file))
                    File.Delete(file);
            }
            catch
            {
                // ignore
            }
        }

        // ------------------------------------------------------------------------------------
        // binary format
        // ------------------------------------------------------------------------------------

        private static void WriteHeader(BinaryWriter writer)
        {
            writer.Write(Magic);
            writer.Write(FormatVersion);
        }

        private static bool ReadHeader(BinaryReader reader)
        {
            byte[] magic = reader.ReadBytes(Magic.Length);
            if (magic.Length != Magic.Length)
                return false;
            for (int i = 0; i < Magic.Length; i++)
            {
                if (magic[i] != Magic[i])
                    return false;
            }
            return reader.ReadInt32() == FormatVersion;
        }

        private static void WriteResult(BinaryWriter writer, PreviewResult result)
        {
            WriteString(writer, result.FilePath);
            writer.Write((int)result.Kind);
            writer.Write((int)result.Source);
            WriteString(writer, result.SourceLabel);
            WriteString(writer, result.SourceDetail);
            WriteString(writer, result.Language != null ? result.Language.Locale : "en");
            WriteBytes(writer, result.JpegBytes);
            WriteBytes(writer, result.RgbPixels);
            writer.Write(result.PixelWidth);
            writer.Write(result.PixelHeight);
            writer.Write(result.IsOriginalFile);
            writer.Write(result.Orientation);
            writer.Write(result.ApplyOrientation);
            WriteString(writer, result.ColorProfileName);
            WriteBytes(writer, result.SourceIccProfile);
            WriteString(writer, result.ErrorMessage);
            WriteString(writer, result.Warning);
            writer.Write(result.IsProject);
            WriteString(writer, result.InfoTitle);
            WriteString(writer, result.InfoDetail);
            writer.Write(result.ElapsedMs);
            writer.Write(result.Metadata != null);
            if (result.Metadata != null)
                WriteMetadata(writer, result.Metadata);
        }

        private static PreviewResult ReadResult(BinaryReader reader)
        {
            var result = new PreviewResult();
            result.FilePath = ReadString(reader);
            result.Kind = (PhotoKind)reader.ReadInt32();
            result.Source = (PreviewSourceKind)reader.ReadInt32();
            result.SourceLabel = ReadString(reader);
            result.SourceDetail = ReadString(reader);
            result.Language = UiLanguage.FromLocale(ReadString(reader) ?? "en");
            result.JpegBytes = ReadBytes(reader);
            result.RgbPixels = ReadBytes(reader);
            result.PixelWidth = reader.ReadInt32();
            result.PixelHeight = reader.ReadInt32();
            result.IsOriginalFile = reader.ReadBoolean();
            result.Orientation = reader.ReadInt32();
            result.ApplyOrientation = reader.ReadBoolean();
            result.ColorProfileName = ReadString(reader);
            result.SourceIccProfile = ReadBytes(reader);
            result.ErrorMessage = ReadString(reader);
            result.Warning = ReadString(reader);
            result.IsProject = reader.ReadBoolean();
            result.InfoTitle = ReadString(reader);
            result.InfoDetail = ReadString(reader);
            result.ElapsedMs = reader.ReadInt64();
            if (reader.ReadBoolean())
                result.Metadata = ReadMetadata(reader);
            return result;
        }

        private static void WriteMetadata(BinaryWriter writer, PhotoMetadata meta)
        {
            WriteString(writer, meta.FilePath);
            WriteString(writer, meta.FileName);
            WriteString(writer, meta.FormatLabel);
            WriteString(writer, meta.FileSizeDisplay);
            writer.Write(meta.IsRaw);
            WriteString(writer, meta.Make);
            WriteString(writer, meta.Model);
            WriteString(writer, meta.CameraDisplay);
            WriteString(writer, meta.LensMake);
            WriteString(writer, meta.LensDisplay);
            WriteString(writer, meta.Shutter);
            WriteString(writer, meta.Aperture);
            WriteString(writer, meta.Iso);
            WriteString(writer, meta.Focal);
            WriteString(writer, meta.Focal35);
            WriteString(writer, meta.ExposureComp);
            WriteString(writer, meta.DateTimeDisplay);
            WriteString(writer, meta.RawInfo);
            WriteString(writer, meta.ColorSpace);
            WriteNullableInt(writer, meta.ColorSpaceValue);
            WriteString(writer, meta.InteropIndex);
            writer.Write(meta.ExifColorSpaceAdobeRgb);
            WriteString(writer, meta.IccProfile);
            WriteString(writer, meta.HdrInfo);
            WriteString(writer, meta.Software);
            WriteNullableInt(writer, meta.Rating);
            writer.Write(meta.Width);
            writer.Write(meta.Height);
            writer.Write(meta.Orientation);
            WriteNullableInt(writer, meta.BitsPerSample);
            writer.Write(meta.HasGps);
            WriteNullableDouble(writer, meta.Latitude);
            WriteNullableDouble(writer, meta.Longitude);
            WriteNullableDouble(writer, meta.Altitude);
            WriteString(writer, meta.Country);
            WriteString(writer, meta.Region);
            WriteString(writer, meta.City);
            WriteString(writer, meta.Suburb);
            writer.Write(meta.AllTagCount);
            WriteString(writer, meta.Error);
            WriteSections(writer, meta.Sections);
            WriteSections(writer, meta.AllSections);
        }

        private static PhotoMetadata ReadMetadata(BinaryReader reader)
        {
            var meta = new PhotoMetadata();
            meta.FilePath = ReadString(reader);
            meta.FileName = ReadString(reader);
            meta.FormatLabel = ReadString(reader);
            meta.FileSizeDisplay = ReadString(reader);
            meta.IsRaw = reader.ReadBoolean();
            meta.Make = ReadString(reader);
            meta.Model = ReadString(reader);
            meta.CameraDisplay = ReadString(reader);
            meta.LensMake = ReadString(reader);
            meta.LensDisplay = ReadString(reader);
            meta.Shutter = ReadString(reader);
            meta.Aperture = ReadString(reader);
            meta.Iso = ReadString(reader);
            meta.Focal = ReadString(reader);
            meta.Focal35 = ReadString(reader);
            meta.ExposureComp = ReadString(reader);
            meta.DateTimeDisplay = ReadString(reader);
            meta.RawInfo = ReadString(reader);
            meta.ColorSpace = ReadString(reader);
            meta.ColorSpaceValue = ReadNullableInt(reader);
            meta.InteropIndex = ReadString(reader);
            meta.ExifColorSpaceAdobeRgb = reader.ReadBoolean();
            meta.IccProfile = ReadString(reader);
            meta.HdrInfo = ReadString(reader);
            meta.Software = ReadString(reader);
            meta.Rating = ReadNullableInt(reader);
            meta.Width = reader.ReadInt32();
            meta.Height = reader.ReadInt32();
            meta.Orientation = reader.ReadInt32();
            meta.BitsPerSample = ReadNullableInt(reader);
            meta.HasGps = reader.ReadBoolean();
            meta.Latitude = ReadNullableDouble(reader);
            meta.Longitude = ReadNullableDouble(reader);
            meta.Altitude = ReadNullableDouble(reader);
            meta.Country = ReadString(reader);
            meta.Region = ReadString(reader);
            meta.City = ReadString(reader);
            meta.Suburb = ReadString(reader);
            meta.AllTagCount = reader.ReadInt32();
            meta.Error = ReadString(reader);
            meta.Sections = ReadSections(reader);
            meta.AllSections = ReadSections(reader);
            return meta;
        }

        private static void WriteSections(BinaryWriter writer, List<InfoSection> sections)
        {
            if (sections == null)
            {
                writer.Write(-1);
                return;
            }
            writer.Write(sections.Count);
            foreach (var section in sections)
            {
                WriteString(writer, section.Title);
                writer.Write(section.Items.Count);
                foreach (var item in section.Items)
                {
                    WriteString(writer, item.Label);
                    WriteString(writer, item.Value);
                }
            }
        }

        private static List<InfoSection> ReadSections(BinaryReader reader)
        {
            int count = reader.ReadInt32();
            var sections = new List<InfoSection>();
            if (count < 0)
                return sections;
            if (count > 10000)
                throw new InvalidDataException("Section count out of range.");
            for (int i = 0; i < count; i++)
            {
                var section = new InfoSection(ReadString(reader));
                int items = reader.ReadInt32();
                if (items < 0 || items > 100000)
                    throw new InvalidDataException("Item count out of range.");
                for (int k = 0; k < items; k++)
                    section.Items.Add(new InfoItem(ReadString(reader), ReadString(reader)));
                sections.Add(section);
            }
            return sections;
        }

        private static void WriteString(BinaryWriter writer, string value)
        {
            if (value == null)
            {
                writer.Write(false);
                return;
            }
            writer.Write(true);
            writer.Write(value);
        }

        private static string ReadString(BinaryReader reader)
        {
            return reader.ReadBoolean() ? reader.ReadString() : null;
        }

        private static void WriteBytes(BinaryWriter writer, byte[] value)
        {
            if (value == null)
            {
                writer.Write(-1);
                return;
            }
            writer.Write(value.Length);
            writer.Write(value);
        }

        private static byte[] ReadBytes(BinaryReader reader)
        {
            int length = reader.ReadInt32();
            if (length < 0)
                return null;
            if (length > MaxEntryBytes)
                throw new InvalidDataException("Blob length out of range.");
            return reader.ReadBytes(length);
        }

        private static void WriteNullableInt(BinaryWriter writer, int? value)
        {
            writer.Write(value.HasValue);
            if (value.HasValue)
                writer.Write(value.Value);
        }

        private static int? ReadNullableInt(BinaryReader reader)
        {
            return reader.ReadBoolean() ? reader.ReadInt32() : (int?)null;
        }

        private static void WriteNullableDouble(BinaryWriter writer, double? value)
        {
            writer.Write(value.HasValue);
            if (value.HasValue)
                writer.Write(value.Value);
        }

        private static double? ReadNullableDouble(BinaryReader reader)
        {
            return reader.ReadBoolean() ? reader.ReadDouble() : (double?)null;
        }
    }
}
