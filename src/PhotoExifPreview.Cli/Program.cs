using System.Text;
using PhotoExifPreview.Core;

namespace PhotoExifPreview.Cli;

/// <summary>
/// Console verifier for the preview + EXIF pipeline (works on macOS, Linux and Windows for
/// everything except the Windows-only LibRaw/libheif native decoders).
///
///   photoexif &lt;photo&gt; [--out-dir DIR] [--all-tags] [--no-preview-file]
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
                default:
                    if (path == null)
                        path = args[i];
                    break;
            }
        }

        if (path == null || !File.Exists(path))
        {
            Console.Error.WriteLine("找不到文件：" + path);
            return 2;
        }

        PreviewResult result;
        try
        {
            result = PreviewPipeline.Build(path);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("预览流程异常：" + ex);
            return 3;
        }

        var report = new StringBuilder();
        report.AppendLine("文件        : " + Path.GetFileName(path));
        report.AppendLine("格式        : " + PhotoFormats.DescribeKind(result.Kind, path));
        report.AppendLine("耗时        : " + result.ElapsedMs + " ms");
        if (result.ErrorMessage != null)
            report.AppendLine("预览失败    : " + result.ErrorMessage);
        else
        {
            report.AppendLine("预览来源    : " + result.SourceLabel + " (" + result.Source + ")");
            report.AppendLine("来源详情    : " + result.SourceDetail);
            report.AppendLine("预览像素    : " + result.PixelWidth + " × " + result.PixelHeight +
                              (result.ApplyOrientation ? " · 应用方向 " + result.Orientation : string.Empty));
            if (result.JpegBytes != null)
                report.AppendLine("JPEG 字节数 : " + result.JpegBytes.Length);
            if (result.RgbPixels != null)
                report.AppendLine("RGB 字节数  : " + result.RgbPixels.Length);
            if (result.IsOriginalFile)
                report.AppendLine("显示方式    : 由界面直接解码原始文件 (WIC)");
        }
        if (result.Warning != null)
            report.AppendLine("提示        : " + result.Warning);

        var meta = result.Metadata;
        report.AppendLine();
        report.AppendLine("=== 拍摄参数速览 ===");
        report.AppendLine("相机        : " + meta.CameraDisplay);
        report.AppendLine("镜头        : " + meta.LensDisplay);
        report.AppendLine("快门        : " + meta.Shutter);
        report.AppendLine("光圈        : " + meta.Aperture);
        report.AppendLine("ISO         : " + meta.Iso);
        report.AppendLine("焦距        : " + meta.Focal + (meta.Focal35 != null ? " (等效 " + meta.Focal35 + ")" : string.Empty));
        report.AppendLine("曝光补偿    : " + meta.ExposureComp);
        report.AppendLine("拍摄时间    : " + meta.DateTimeDisplay);
        report.AppendLine("尺寸        : " + meta.DimensionsDisplay);
        report.AppendLine("RAW 信息    : " + meta.RawInfo);
        report.AppendLine("色彩空间    : " + meta.ColorSpace);
        if (meta.Error != null)
            report.AppendLine("EXIF 错误   : " + meta.Error);

        foreach (var section in meta.Sections)
        {
            report.AppendLine();
            report.AppendLine("=== " + section.Title + " ===");
            foreach (var item in section.Items)
                report.AppendLine(item.Label.PadRight(12) + ": " + item.Value);
        }

        if (allTags)
        {
            report.AppendLine();
            report.AppendLine("=== 全部 EXIF 标签 (" + meta.AllTagCount + ") ===");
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
                    Console.WriteLine("已写出预览：" + jpegPath);
                }
                else if (result.RgbPixels != null && result.PixelWidth > 0 && result.PixelHeight > 0)
                {
                    var bmpPath = Path.Combine(outDir, "preview.bmp");
                    WriteBmp24(bmpPath, result.RgbPixels, result.PixelWidth, result.PixelHeight);
                    Console.WriteLine("已写出预览：" + bmpPath);
                }
            }

            var reportPath = Path.Combine(outDir, "report.txt");
            File.WriteAllText(reportPath, report.ToString(), new UTF8Encoding(false));
            Console.WriteLine("已写出报告：" + reportPath);
        }

        return result.ErrorMessage == null && result.HasPreview ? 0 : 1;
    }

    private static void PrintUsage()
    {
        Console.WriteLine("用法: photoexif <photo> [--out-dir DIR] [--all-tags] [--no-preview-file]");
        Console.WriteLine("  验证 QuickLook Photo EXIF Preview 的预览与 EXIF 读取链路。");
        Console.WriteLine("  --out-dir DIR      写出 preview.jpg / preview.bmp 与 report.txt");
        Console.WriteLine("  --all-tags         同时打印 MetadataExtractor 读到的全部标签");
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
