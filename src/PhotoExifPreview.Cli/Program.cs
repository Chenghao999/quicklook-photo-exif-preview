using System.Text;
using PhotoExifPreview.Core;
using L = PhotoExifPreview.Core.Localized;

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
                        language = UiLanguageDetector.TryGetChineseVariant(value, out var variant) && variant == UiLanguage.ChineseTraditional
                            ? UiLanguage.ChineseTraditional
                            : UiLanguage.Chinese;
                    else
                        language = UiLanguage.Chinese;
                    break;
                default:
                    if (path == null)
                        path = args[i];
                    break;
            }
        }

        string T(string zh, string en) => L.Pick(language, zh, en);

        if (path == null || !File.Exists(path))
        {
            Console.Error.WriteLine(T("找不到文件：", "File not found: ") + path);
            return 2;
        }

        PreviewResult result;
        try
        {
            result = PreviewPipeline.Build(path, language);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(T("预览流程异常：", "Preview pipeline error: ") + ex);
            return 3;
        }

        var report = new StringBuilder();
        report.AppendLine(Pad(T("文件", "File")) + ": " + Path.GetFileName(path));
        report.AppendLine(Pad(T("格式", "Format")) + ": " + PhotoFormats.DescribeKind(result.Kind, path));
        report.AppendLine(Pad(T("耗时", "Elapsed")) + ": " + result.ElapsedMs + " ms");
        if (result.ErrorMessage != null)
            report.AppendLine(Pad(T("预览失败", "Preview failed")) + ": " + result.ErrorMessage);
        else
        {
            report.AppendLine(Pad(T("预览来源", "Source")) + ": " + result.SourceLabel + " (" + result.Source + ")");
            report.AppendLine(Pad(T("来源详情", "Detail")) + ": " + result.SourceDetail);
            report.AppendLine(Pad(T("预览像素", "Preview pixels")) + ": " + result.PixelWidth + " × " + result.PixelHeight +
                              (result.ApplyOrientation ? T(" · 应用方向 ", " · apply orientation ") + result.Orientation : string.Empty));
            if (result.JpegBytes != null)
                report.AppendLine(Pad(T("JPEG 字节数", "JPEG bytes")) + ": " + result.JpegBytes.Length);
            if (result.RgbPixels != null)
                report.AppendLine(Pad(T("RGB 字节数", "RGB bytes")) + ": " + result.RgbPixels.Length);
            if (result.IsOriginalFile)
                report.AppendLine(Pad(T("显示方式", "Display")) + ": " + T("由界面直接解码原始文件 (WIC)", "original file decoded by the UI (WIC)"));
        }
        if (result.Warning != null)
            report.AppendLine(Pad(T("提示", "Note")) + ": " + result.Warning);

        var meta = result.Metadata;
        report.AppendLine();
        report.AppendLine("=== " + T("拍摄参数速览", "Shooting summary") + " ===");
        report.AppendLine(Pad(T("相机", "Camera")) + ": " + meta.CameraDisplay);
        report.AppendLine(Pad(T("镜头", "Lens")) + ": " + meta.LensDisplay);
        report.AppendLine(Pad(T("快门", "Shutter")) + ": " + meta.Shutter);
        report.AppendLine(Pad(T("光圈", "Aperture")) + ": " + meta.Aperture);
        report.AppendLine(Pad(T("ISO", "ISO")) + ": " + meta.Iso);
        report.AppendLine(Pad(T("焦距", "Focal")) + ": " + meta.Focal +
                              (meta.Focal35 != null ? T(" (等效 ", " (35mm eq. ") + meta.Focal35 + ")" : string.Empty));
        report.AppendLine(Pad(T("曝光补偿", "Exposure comp.")) + ": " + meta.ExposureComp);
        report.AppendLine(Pad(T("拍摄时间", "Date taken")) + ": " + meta.DateTimeDisplay);
        report.AppendLine(Pad(T("尺寸", "Dimensions")) + ": " + meta.DimensionsDisplay);
        report.AppendLine(Pad(T("RAW 信息", "RAW info")) + ": " + meta.RawInfo);
        report.AppendLine(Pad(T("色彩空间", "Color space")) + ": " + meta.ColorSpace);
        if (!string.IsNullOrEmpty(meta.IccProfile))
            report.AppendLine(Pad(T("ICC 配置文件", "ICC profile")) + ": " + meta.IccProfile);
        if (!string.IsNullOrEmpty(result.ColorProfileName))
            report.AppendLine(Pad(T("色彩管理", "Color management")) + ": " + result.ColorProfileName +
                                  (result.SourceIccProfile != null ? " → sRGB" : string.Empty));
        if (meta.Rating.HasValue)
        {
            int r = Math.Max(0, Math.Min(5, meta.Rating.Value));
            report.AppendLine(Pad(T("评分", "Rating")) + ": " + new string('★', r) + new string('☆', 5 - r) + " (" + r + "/5)");
        }
        if (meta.Error != null)
            report.AppendLine(Pad(T("EXIF 错误", "EXIF error")) + ": " + meta.Error);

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
            report.AppendLine("=== " + T("全部 EXIF 标签", "All EXIF tags") + " (" + meta.AllTagCount + ") ===");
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
                    Console.WriteLine(T("已写出预览：", "Preview written: ") + jpegPath);
                }
                else if (result.RgbPixels != null && result.PixelWidth > 0 && result.PixelHeight > 0)
                {
                    var bmpPath = Path.Combine(outDir, "preview.bmp");
                    WriteBmp24(bmpPath, result.RgbPixels, result.PixelWidth, result.PixelHeight);
                    Console.WriteLine(T("已写出预览：", "Preview written: ") + bmpPath);
                }
            }

            var reportPath = Path.Combine(outDir, "report.txt");
            File.WriteAllText(reportPath, report.ToString(), new UTF8Encoding(false));
            Console.WriteLine(T("已写出报告：", "Report written: ") + reportPath);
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
