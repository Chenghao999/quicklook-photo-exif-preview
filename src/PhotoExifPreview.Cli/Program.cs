using System.Text;
using PhotoExifPreview.Core;

namespace PhotoExifPreview.Cli;

/// <summary>
/// Console verifier for the preview + EXIF pipeline (works on macOS, Linux and Windows for
/// everything except the Windows-only LibRaw/libheif native decoders).
///
///   photoexif &lt;photo&gt; [--out-dir DIR] [--all-tags] [--lang zh|zh-tw|en] [--no-preview-file]
/// </summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;

        if (args.Length == 0 || args[0] == "-h" || args[0] == "--help")
        {
            PrintUsage();
            return args.Length == 0 ? 1 : 0;
        }

        string path = null;
        string outDir = null;
        bool allTags = false;
        bool writePreview = true;
        var language = UiLanguage.Chinese;

        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--out-dir":
                    outDir = i + 1 < args.Length ? args[++i] : null;
                    break;
                case "--all-tags":
                    allTags = true;
                    break;
                case "--no-preview-file":
                    writePreview = false;
                    break;
                case "--lang":
                    var value = i + 1 < args.Length ? args[++i] : string.Empty;
                    if (value.StartsWith("en", StringComparison.OrdinalIgnoreCase))
                        language = UiLanguage.English;
                    else if (value.IndexOf("zh", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        var detected = UiLanguageDetector.TryGetChineseVariant(value, out var variant) ? variant : UiLanguage.Chinese;
                        language = detected.IsTraditionalChinese ? UiLanguage.ChineseTraditional : UiLanguage.Chinese;
                    }
                    else
                        language = UiLanguage.FromLocale(value);
                    break;
                default:
                    if (path == null)
                        path = args[i];
                    break;
            }
        }

        string T(string key) => language.Get(key);

        if (path == null || !File.Exists(path))
        {
            Console.Error.WriteLine(T(LocKeys.T0144) + path);
            return 2;
        }

        PreviewResult result;
        try
        {
            result = PreviewPipeline.Build(path, language);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(T(LocKeys.T0145) + ex);
            return 3;
        }

        var report = new StringBuilder();
        report.AppendLine(Pad(T(LocKeys.T0146)) + ": " + Path.GetFileName(path));
        report.AppendLine(Pad(T(LocKeys.T0147)) + ": " + PhotoFormats.DescribeKind(result.Kind, path));
        report.AppendLine(Pad(T(LocKeys.T0148)) + ": " + result.ElapsedMs + " ms");
        if (result.ErrorMessage != null)
            report.AppendLine(Pad(T(LocKeys.T0134)) + ": " + result.ErrorMessage);
        else
        {
            report.AppendLine(Pad(T(LocKeys.T0149)) + ": " + result.SourceLabel + " (" + result.Source + ")");
            report.AppendLine(Pad(T(LocKeys.T0150)) + ": " + result.SourceDetail);
            report.AppendLine(Pad(T(LocKeys.T0151)) + ": " + result.PixelWidth + " × " + result.PixelHeight +
                              (result.ApplyOrientation ? T(LocKeys.T0152) + result.Orientation : string.Empty));
            if (result.JpegBytes != null)
                report.AppendLine(Pad(T(LocKeys.T0153)) + ": " + result.JpegBytes.Length);
            if (result.RgbPixels != null)
                report.AppendLine(Pad(T(LocKeys.T0154)) + ": " + result.RgbPixels.Length);
            if (result.IsOriginalFile)
                report.AppendLine(Pad(T(LocKeys.T0155)) + ": " + T(LocKeys.T0156));
        }
        if (result.Warning != null)
            report.AppendLine(Pad(T(LocKeys.T0157)) + ": " + result.Warning);

        var meta = result.Metadata;
        report.AppendLine();
        report.AppendLine("=== " + T(LocKeys.T0158) + " ===");
        report.AppendLine(Pad(T(LocKeys.T0032)) + ": " + meta.CameraDisplay);
        report.AppendLine(Pad(T(LocKeys.T0034)) + ": " + meta.LensDisplay);
        report.AppendLine(Pad(T(LocKeys.T0140)) + ": " + meta.Shutter);
        report.AppendLine(Pad(T(LocKeys.T0012)) + ": " + meta.Aperture);
        report.AppendLine(Pad(T(LocKeys.T0159)) + ": " + meta.Iso);
        report.AppendLine(Pad(T(LocKeys.T0160)) + ": " + meta.Focal +
                              (meta.Focal35 != null ? T(LocKeys.T0161) + meta.Focal35 + ")" : string.Empty));
        report.AppendLine(Pad(T(LocKeys.T0162)) + ": " + meta.ExposureComp);
        report.AppendLine(Pad(T(LocKeys.T0053)) + ": " + meta.DateTimeDisplay);
        report.AppendLine(Pad(T(LocKeys.T0163)) + ": " + meta.DimensionsDisplay);
        report.AppendLine(Pad(T(LocKeys.T0164)) + ": " + meta.RawInfo);
        report.AppendLine(Pad(T(LocKeys.T0044)) + ": " + meta.ColorSpace);
        if (!string.IsNullOrEmpty(meta.IccProfile))
            report.AppendLine(Pad(T(LocKeys.T0046)) + ": " + meta.IccProfile);
        if (!string.IsNullOrEmpty(result.ColorProfileName))
            report.AppendLine(Pad(T(LocKeys.T0165)) + ": " + result.ColorProfileName +
                                  (result.SourceIccProfile != null ? " → sRGB" : string.Empty));
        if (meta.Rating.HasValue)
        {
            int r = Math.Max(0, Math.Min(5, meta.Rating.Value));
            report.AppendLine(Pad(T(LocKeys.T0138)) + ": " + new string('★', r) + new string('☆', 5 - r) + " (" + r + "/5)");
        }
        if (meta.Error != null)
            report.AppendLine(Pad(T(LocKeys.T0166)) + ": " + meta.Error);

        foreach (var section in meta.Sections)
        {
            report.AppendLine();
            report.AppendLine("=== " + section.Title + " ===");
            foreach (var item in section.Items)
                report.AppendLine(item.Label.PadRight(14) + ": " + item.Value);
        }

        if (allTags)
        {
            report.AppendLine();
            report.AppendLine("=== " + T(LocKeys.T0167) + " (" + meta.AllTagCount + ") ===");
            foreach (var section in meta.AllSections)
            {
                report.AppendLine("[" + section.Title + "]");
                foreach (var item in section.Items)
                    report.AppendLine("  " + item.Label + " = " + item.Value);
            }
        }

        Console.WriteLine(report.ToString());

        if (outDir != null)
        {
            Directory.CreateDirectory(outDir);

            if (writePreview)
            {
                if (result.JpegBytes != null)
                {
                    var jpegPath = Path.Combine(outDir, "preview.jpg");
                    File.WriteAllBytes(jpegPath, result.JpegBytes);
                    Console.WriteLine(T(LocKeys.T0168) + jpegPath);
                }
                else if (result.RgbPixels != null && result.PixelWidth > 0 && result.PixelHeight > 0)
                {
                    var bmpPath = Path.Combine(outDir, "preview.bmp");
                    WriteBmp24(bmpPath, result.RgbPixels, result.PixelWidth, result.PixelHeight);
                    Console.WriteLine(T(LocKeys.T0168) + bmpPath);
                }
            }

            var reportPath = Path.Combine(outDir, "report.txt");
            File.WriteAllText(reportPath, report.ToString(), new UTF8Encoding(false));
            Console.WriteLine(T(LocKeys.T0169) + reportPath);
        }

        return result.ErrorMessage == null && result.HasPreview ? 0 : 1;
    }

    private static string Pad(string label)
    {
        return label.PadRight(10);
    }

    private static void PrintUsage()
    {
        Console.WriteLine("Usage: photoexif <photo> [--out-dir DIR] [--all-tags] [--lang zh|zh-tw|en] [--no-preview-file]");
        Console.WriteLine("  用法: photoexif <照片> [--out-dir 目录] [--all-tags] [--lang zh|zh-tw|en] [--no-preview-file]");
        Console.WriteLine("  Verifies the QuickLook Photo EXIF Preview preview + EXIF pipeline.");
        Console.WriteLine("  验证 QuickLook Photo EXIF Preview 的预览与 EXIF 读取链路。");
        Console.WriteLine("  --out-dir DIR       write preview.jpg / preview.bmp and report.txt");
        Console.WriteLine("  --all-tags          also print every tag read by MetadataExtractor");
        Console.WriteLine("  --lang zh|zh-tw|en  language of the report and EXIF labels: zh (default), zh-tw / zh-Hant for Traditional Chinese, en");
    }

    private static void WriteBmp24(string filePath, byte[] rgb, int width, int height)
    {
        int stride = (width * 3 + 3) & ~3;
        int pixelBytes = stride * height;
        int fileSize = 54 + pixelBytes;

        using var stream = new FileStream(filePath, FileMode.Create, FileAccess.Write);
        using var writer = new BinaryWriter(stream);

        writer.Write((byte)'B');
        writer.Write((byte)'M');
        writer.Write(fileSize);
        writer.Write(0);
        writer.Write(54);

        writer.Write(40);           // BITMAPINFOHEADER size
        writer.Write(width);
        writer.Write(height);
        writer.Write((short)1);     // planes
        writer.Write((short)24);    // bits per pixel
        writer.Write(0);            // BI_RGB
        writer.Write(pixelBytes);
        writer.Write(2835);         // 72 dpi
        writer.Write(2835);
        writer.Write(0);
        writer.Write(0);

        var row = new byte[stride];
        for (int y = height - 1; y >= 0; y--)
        {
            int src = y * width * 3;
            for (int x = 0; x < width; x++)
            {
                row[x * 3] = rgb[src + x * 3 + 2];
                row[x * 3 + 1] = rgb[src + x * 3 + 1];
                row[x * 3 + 2] = rgb[src + x * 3];
            }
            writer.Write(row);
        }
    }
}
