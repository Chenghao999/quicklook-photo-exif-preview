using System.IO.Compression;
using System.Text;
using PhotoPro.Core;
using Xunit;

namespace PhotoPro.Tests;

public class ProjectDocumentsTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("photopro-project-tests-").FullName;

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch { }
    }

    private string WriteTemp(string name, byte[] data)
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllBytes(path, data);
        return path;
    }

    // ------------------------------------------------------------------------------------
    // PSD / PSB builders
    // ------------------------------------------------------------------------------------

    private static void Be16(Stream s, int v)
    {
        s.WriteByte((byte)(v >> 8));
        s.WriteByte((byte)v);
    }

    private static void Be32(Stream s, long v)
    {
        s.WriteByte((byte)(v >> 24));
        s.WriteByte((byte)(v >> 16));
        s.WriteByte((byte)(v >> 8));
        s.WriteByte((byte)v);
    }

    private static void Be64(Stream s, long v)
    {
        Be32(s, v >> 32);
        Be32(s, v & 0xFFFFFFFF);
    }

    private static byte[] Resource(int id, byte[] data)
    {
        var ms = new MemoryStream();
        ms.Write(Encoding.ASCII.GetBytes("8BIM"));
        Be16(ms, id);
        ms.WriteByte(0); // empty Pascal name
        ms.WriteByte(0); // pad to even
        Be32(ms, data.Length);
        ms.Write(data);
        if ((data.Length & 1) != 0)
            ms.WriteByte(0);
        return ms.ToArray();
    }

    private static byte[] ResolutionResource(double dpi)
    {
        var data = new byte[16];
        int fixedValue = (int)Math.Round(dpi * 65536.0);
        data[0] = (byte)(fixedValue >> 24);
        data[1] = (byte)(fixedValue >> 16);
        data[2] = (byte)(fixedValue >> 8);
        data[3] = (byte)fixedValue;
        data[4] = 0; data[5] = 1; // hResUnit = pixels/inch
        data[6] = 0; data[7] = 2; // widthUnit = inches
        data[8] = (byte)(fixedValue >> 24);
        data[9] = (byte)(fixedValue >> 16);
        data[10] = (byte)(fixedValue >> 8);
        data[11] = (byte)fixedValue;
        data[12] = 0; data[13] = 1;
        data[14] = 0; data[15] = 2;
        return data;
    }

    private static byte[] ThumbnailResource(byte[] jpeg, int width, int height)
    {
        var ms = new MemoryStream();
        Be32(ms, 1); // format = kJpegRGB
        Be32(ms, width);
        Be32(ms, height);
        Be32(ms, width * 3);
        Be32(ms, 28 + jpeg.Length);
        Be32(ms, jpeg.Length);
        Be16(ms, 24);
        Be16(ms, 1);
        ms.Write(jpeg);
        return ms.ToArray();
    }

    private sealed class TestLayer
    {
        public string PascalName;
        public string UnicodeName;
        public int Opacity = 255;
        public int Flags;
        public long SectionType; // -1 = none, otherwise lsct type (3 = group end)
    }

    private static byte[] LayerRecord(TestLayer layer)
    {
        var extra = new MemoryStream();
        Be32(extra, 0); // mask data length
        Be32(extra, 0); // blending ranges length
        byte[] pascal = Encoding.ASCII.GetBytes(layer.PascalName ?? string.Empty);
        extra.WriteByte((byte)pascal.Length);
        extra.Write(pascal);
        int pad = (4 - ((1 + pascal.Length) & 3)) & 3;
        for (int i = 0; i < pad; i++)
            extra.WriteByte(0);
        if (layer.UnicodeName != null)
        {
            var block = new MemoryStream();
            Be32(block, layer.UnicodeName.Length);
            foreach (char ch in layer.UnicodeName)
            {
                block.WriteByte((byte)(ch >> 8));
                block.WriteByte((byte)ch);
            }
            var data = block.ToArray();
            extra.Write(Encoding.ASCII.GetBytes("8BIM"));
            extra.Write(Encoding.ASCII.GetBytes("luni"));
            Be32(extra, data.Length);
            extra.Write(data);
        }
        if (layer.SectionType >= 0)
        {
            extra.Write(Encoding.ASCII.GetBytes("8BIM"));
            extra.Write(Encoding.ASCII.GetBytes("lsct"));
            Be32(extra, 4);
            Be32(extra, layer.SectionType);
        }

        var ms = new MemoryStream();
        Be32(ms, 0); Be32(ms, 0); Be32(ms, 2); Be32(ms, 2); // rect
        Be16(ms, 3);
        for (int c = 0; c < 3; c++)
        {
            Be16(ms, c);
            Be32(ms, 0); // channel data length
        }
        ms.Write(Encoding.ASCII.GetBytes("8BIM"));
        ms.Write(Encoding.ASCII.GetBytes("norm"));
        ms.WriteByte((byte)layer.Opacity);
        ms.WriteByte(0); // clipping
        ms.WriteByte((byte)layer.Flags);
        ms.WriteByte(0); // filler
        var extraBytes = extra.ToArray();
        Be32(ms, extraBytes.Length);
        ms.Write(extraBytes);
        return ms.ToArray();
    }

    private static byte[] BuildPsd(int width, int height, int depth, int mode, int channels, byte compression,
        byte[] imageData, IEnumerable<byte[]> resources = null, int version = 1, short layerCount = 0, byte[] palette = null,
        IEnumerable<TestLayer> layers = null)
    {
        var ms = new MemoryStream();
        ms.Write(Encoding.ASCII.GetBytes("8BPS"));
        Be16(ms, version);
        ms.Write(new byte[6]);
        Be16(ms, channels);
        Be32(ms, height);
        Be32(ms, width);
        Be16(ms, depth);
        Be16(ms, mode);

        if (palette != null)
        {
            Be32(ms, palette.Length);
            ms.Write(palette);
        }
        else
        {
            Be32(ms, 0);
        }

        var resourceBytes = (resources ?? Enumerable.Empty<byte[]>()).SelectMany(r => r).ToArray();
        Be32(ms, resourceBytes.Length);
        ms.Write(resourceBytes);

        if (layerCount != 0 || layers != null)
        {
            var section = new MemoryStream();
            var layerInfo = new MemoryStream();
            Be16(layerInfo, (ushort)layerCount);
            foreach (var layer in layers ?? Enumerable.Empty<TestLayer>())
                layerInfo.Write(LayerRecord(layer));
            var layerInfoBytes = layerInfo.ToArray();
            if (version == 2)
                Be64(section, layerInfoBytes.Length);
            else
                Be32(section, layerInfoBytes.Length);
            section.Write(layerInfoBytes);
            var sectionBytes = section.ToArray();
            if (version == 2)
                Be64(ms, sectionBytes.Length);
            else
                Be32(ms, sectionBytes.Length);
            ms.Write(sectionBytes);
        }
        else
        {
            if (version == 2)
                Be64(ms, 0);
            else
                Be32(ms, 0);
        }

        Be16(ms, compression);
        ms.Write(imageData);
        return ms.ToArray();
    }

    private static byte[] RleEncodeRows(byte[][] rows)
    {
        // Literal PackBits runs only (each row < 128 bytes in these tests).
        var ms = new MemoryStream();
        foreach (byte[] row in rows)
        {
            ms.WriteByte((byte)(row.Length - 1));
            ms.Write(row);
        }
        return ms.ToArray();
    }

    private static byte[] RleImage(byte[][] rowsPerChannel, int version)
    {
        var lengths = new MemoryStream();
        var data = new MemoryStream();
        foreach (byte[] row in rowsPerChannel)
        {
            var encoded = RleEncodeRows(new[] { row });
            if (version == 2)
                Be32(lengths, encoded.Length);
            else
                Be16(lengths, encoded.Length);
            data.Write(encoded);
        }
        return lengths.ToArray().Concat(data.ToArray()).ToArray();
    }

    private static byte[] ZipImage(byte[][] rowsPerChannel, bool prediction)
    {
        var raw = new MemoryStream();
        foreach (byte[] row in rowsPerChannel)
        {
            if (prediction)
            {
                var delta = new byte[row.Length];
                delta[0] = row[0];
                for (int i = 1; i < row.Length; i++)
                    delta[i] = (byte)(row[i] - row[i - 1]);
                raw.Write(delta);
            }
            else
            {
                raw.Write(row);
            }
        }
        var output = new MemoryStream();
        using (var zlib = new ZLibStream(output, CompressionLevel.Optimal, leaveOpen: true))
            zlib.Write(raw.ToArray());
        return output.ToArray();
    }

    private static byte[] ZipImage16Prediction(byte[][] rowsBigEndian)
    {
        var raw = new MemoryStream();
        foreach (byte[] row in rowsBigEndian)
        {
            int prev = 0;
            for (int i = 0; i + 1 < row.Length; i += 2)
            {
                int value = (row[i] << 8) | row[i + 1];
                int delta = (value - prev) & 0xFFFF;
                raw.WriteByte((byte)(delta >> 8));
                raw.WriteByte((byte)delta);
                prev = value;
            }
        }
        var output = new MemoryStream();
        using (var zlib = new ZLibStream(output, CompressionLevel.Optimal, leaveOpen: true))
            zlib.Write(raw.ToArray());
        return output.ToArray();
    }

    private static readonly byte[] RgbPlanes =
    {
        10, 40, 70, 100,     // R
        20, 50, 80, 110,     // G
        30, 60, 90, 120,     // B
    };

    private static readonly byte[] RgbExpected = { 10, 20, 30, 40, 50, 60, 70, 80, 90, 100, 110, 120 };

    // ------------------------------------------------------------------------------------
    // PSD decoding
    // ------------------------------------------------------------------------------------

    [Fact]
    public void Psd_RgbRaw_DecodesPixels()
    {
        var psd = BuildPsd(2, 2, 8, 3, 3, 0, RgbPlanes);
        var path = WriteTemp("raw.psd", psd);
        var result = PsdReader.Read(path);
        Assert.Equal(2, result.Width);
        Assert.Equal(2, result.Height);
        Assert.Equal(3, result.ColorMode);
        Assert.Equal("RGB", result.ColorModeName);
        Assert.Equal(8, result.Depth);
        Assert.True(result.HasComposite);
        Assert.Equal(RgbExpected, result.RgbPixels);
    }

    [Fact]
    public void Psd_Rle_DecodesPixels()
    {
        var rows = new[]
        {
            new byte[] { 10, 40 }, new byte[] { 70, 100 },
            new byte[] { 20, 50 }, new byte[] { 80, 110 },
            new byte[] { 30, 60 }, new byte[] { 90, 120 },
        };
        var psd = BuildPsd(2, 2, 8, 3, 3, 1, RleImage(rows, 1));
        var result = PsdReader.Read(WriteTemp("rle.psd", psd));
        Assert.Equal(RgbExpected, result.RgbPixels);
    }

    [Fact]
    public void Psd_RleWithRepeatRun_DecodesPixels()
    {
        // 4x1 RGB; each channel row is one PackBits repeat run (control 253 = 4 bytes of the value).
        var lengths = new MemoryStream();
        var data = new MemoryStream();
        foreach (byte value in new byte[] { 10, 20, 30 })
        {
            lengths.Write(new byte[] { 0, 2 });
            data.Write(new byte[] { 253, value });
        }
        var imageData = lengths.ToArray().Concat(data.ToArray()).ToArray();
        var psd = BuildPsd(4, 1, 8, 3, 3, 1, imageData);
        var result = PsdReader.Read(WriteTemp("rle-repeat.psd", psd));
        var expected = new byte[12];
        for (int i = 0; i < 4; i++)
        {
            expected[i * 3] = 10;
            expected[i * 3 + 1] = 20;
            expected[i * 3 + 2] = 30;
        }
        Assert.Equal(expected, result.RgbPixels);
    }

    [Fact]
    public void Psd_ZipWithoutPrediction_DecodesPixels()
    {
        var rows = new[]
        {
            new byte[] { 10, 40 }, new byte[] { 70, 100 },
            new byte[] { 20, 50 }, new byte[] { 80, 110 },
            new byte[] { 30, 60 }, new byte[] { 90, 120 },
        };
        var psd = BuildPsd(2, 2, 8, 3, 3, 2, ZipImage(rows, false));
        var result = PsdReader.Read(WriteTemp("zip.psd", psd));
        Assert.Equal(RgbExpected, result.RgbPixels);
    }

    [Fact]
    public void Psd_ZipWithPrediction_DecodesPixels()
    {
        var rows = new[]
        {
            new byte[] { 10, 40 }, new byte[] { 70, 100 },
            new byte[] { 20, 50 }, new byte[] { 80, 110 },
            new byte[] { 30, 60 }, new byte[] { 90, 120 },
        };
        var psd = BuildPsd(2, 2, 8, 3, 3, 3, ZipImage(rows, true));
        var result = PsdReader.Read(WriteTemp("zip-pred.psd", psd));
        Assert.Equal(RgbExpected, result.RgbPixels);
    }

    [Fact]
    public void Psd_Psb_Rle_UsesFourByteRowLengths()
    {
        var rows = new[]
        {
            new byte[] { 10, 40 }, new byte[] { 70, 100 },
            new byte[] { 20, 50 }, new byte[] { 80, 110 },
            new byte[] { 30, 60 }, new byte[] { 90, 120 },
        };
        var psd = BuildPsd(2, 2, 8, 3, 3, 1, RleImage(rows, 2), version: 2);
        var path = WriteTemp("doc.psb", psd);
        Assert.Equal(PhotoKind.Psd, PhotoFormats.GetKind(path));
        var result = PsdReader.Read(path);
        Assert.Equal(RgbExpected, result.RgbPixels);
    }

    [Fact]
    public void Psd_SixteenBitZipWithPrediction_DecodesPixels()
    {
        var rows = new[]
        {
            new byte[] { 0x12, 0x34, 0x12, 0x40 },
            new byte[] { 0x56, 0x78, 0x56, 0x80 },
            new byte[] { 0x9A, 0xBC, 0x9A, 0xC0 },
        };
        var psd = BuildPsd(2, 1, 16, 3, 3, 3, ZipImage16Prediction(rows));
        var result = PsdReader.Read(WriteTemp("zip16.psd", psd));
        Assert.Equal(new byte[] { 0x12, 0x56, 0x9A, 0x12, 0x56, 0x9A }, result.RgbPixels);
    }

    [Fact]
    public void Psd_Lab_DecodesToSrgb()
    {
        // Three Lab pixels: white, mid grey and black (a = b = 128 is neutral).
        var data = new byte[]
        {
            255, 135, 0,        // L
            128, 128, 128,      // a
            128, 128, 128,      // b
        };
        var psd = BuildPsd(3, 1, 8, 9, 3, 0, data);
        var result = PsdReader.Read(WriteTemp("lab8.psd", psd));
        Assert.True(result.HasComposite);
        Assert.Null(result.Warning);
        var rgb = result.RgbPixels;
        Assert.InRange(rgb[0], 252, 255);
        Assert.InRange(rgb[1], 252, 255);
        Assert.InRange(rgb[2], 252, 255);
        Assert.InRange(rgb[3], 123, 132);
        Assert.InRange(rgb[4], 123, 132);
        Assert.InRange(rgb[5], 123, 132);
        Assert.InRange(rgb[6], 0, 2);
        Assert.InRange(rgb[7], 0, 2);
        Assert.InRange(rgb[8], 0, 2);
    }

    [Fact]
    public void Psd_ThirtyTwoBitFloat_DecodesRawAndZipPrediction()
    {
        // Three 32-bit big-endian floats: 0.5, 1.0 and 0.0 -> 128, 255, 0.
        byte[] oneChannelRow = { 0x3F, 0x00, 0x00, 0x00, 0x3F, 0x80, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 };
        // Raw image data is channel-major: R row, G row, B row (the same pixels in each channel).
        var raw = oneChannelRow.Concat(oneChannelRow).Concat(oneChannelRow).ToArray();
        var psdRaw = BuildPsd(3, 1, 32, 3, 3, 0, raw);
        var resultRaw = PsdReader.Read(WriteTemp("float32.psd", psdRaw));
        Assert.Equal(new byte[] { 128, 128, 128, 255, 255, 255, 0, 0, 0 }, resultRaw.RgbPixels);

        // ZIP with prediction: each row is stored as four byte planes (byte 0 of every sample,
        // then byte 1, ...) with a byte delta running across the whole row.
        byte[][] samples =
        {
            new byte[] { 0x3F, 0x00, 0x00, 0x00 },
            new byte[] { 0x3F, 0x80, 0x00, 0x00 },
            new byte[] { 0x00, 0x00, 0x00, 0x00 },
        };
        var planeRow = new byte[12];
        for (int x = 0; x < samples.Length; x++)
            for (int j = 0; j < 4; j++)
                planeRow[j * samples.Length + x] = samples[x][j];
        var encodedRow = new byte[planeRow.Length];
        encodedRow[0] = planeRow[0];
        for (int i = 1; i < planeRow.Length; i++)
            encodedRow[i] = (byte)(planeRow[i] - planeRow[i - 1]);
        var pred = new MemoryStream();
        using (var zlib = new ZLibStream(pred, CompressionLevel.Optimal, leaveOpen: true))
        {
            for (int c = 0; c < 3; c++)
                zlib.Write(encodedRow);
        }
        var psdZip = BuildPsd(3, 1, 32, 3, 3, 3, pred.ToArray());
        var resultZip = PsdReader.Read(WriteTemp("float32-pred.psd", psdZip));
        Assert.Equal(new byte[] { 128, 128, 128, 255, 255, 255, 0, 0, 0 }, resultZip.RgbPixels);
    }

    [Fact]
    public void Psd_SixteenBitRgb_UsesHighByte()
    {
        var data = new byte[]
        {
            0x12, 0x34,             // R
            0x56, 0x78,             // G
            0x9A, 0xBC,             // B
        };
        var psd = BuildPsd(1, 1, 16, 3, 3, 0, data);
        var result = PsdReader.Read(WriteTemp("16bit.psd", psd));
        Assert.Equal(new byte[] { 0x12, 0x56, 0x9A }, result.RgbPixels);
    }

    [Fact]
    public void Psd_Grayscale_Cmyk_Indexed_Bitmap_AreDecoded()
    {
        var gray = PsdReader.Read(WriteTemp("gray.psd", BuildPsd(2, 1, 8, 1, 1, 0, new byte[] { 100, 200 })));
        Assert.Equal(new byte[] { 100, 100, 100, 200, 200, 200 }, gray.RgbPixels);

        var cmyk = PsdReader.Read(WriteTemp("cmyk.psd", BuildPsd(1, 1, 8, 4, 4, 0, new byte[] { 255, 128, 0, 255 })));
        Assert.Equal(new byte[] { 255, 128, 0 }, cmyk.RgbPixels);

        var palette = new byte[768];
        palette[3] = 1; palette[4] = 2; palette[5] = 3;
        var indexed = PsdReader.Read(WriteTemp("indexed.psd", BuildPsd(1, 1, 8, 2, 1, 0, new byte[] { 1 }, palette: palette)));
        Assert.Equal(new byte[] { 1, 2, 3 }, indexed.RgbPixels);

        // Bitmap mode: set bit = black (0xA0 = 10100000 -> black, white, black, white...).
        var bitmap = PsdReader.Read(WriteTemp("bitmap.psd", BuildPsd(8, 1, 1, 0, 1, 0, new byte[] { 0xA0 })));
        Assert.Equal(new byte[] { 0, 255, 0, 255, 255, 255, 255, 255 }.SelectMany(v => new[] { v, v, v }).ToArray(), bitmap.RgbPixels);
    }

    [Fact]
    public void Psd_DownscalesLargeDocumentsWhileDecoding()
    {
        // 4x2 image, max edge 2 -> scale 2 -> preview 2x1, sampling columns 0 and 2.
        var data = new byte[]
        {
            1, 2, 3, 4,
            5, 6, 7, 8,
            11, 12, 13, 14,
            15, 16, 17, 18,
            21, 22, 23, 24,
            25, 26, 27, 28,
        };
        var psd = BuildPsd(4, 2, 8, 3, 3, 0, data);
        var result = PsdReader.Read(WriteTemp("large.psd", psd), maxEdge: 2);
        Assert.Equal(2, result.PreviewWidth);
        Assert.Equal(1, result.PreviewHeight);
        Assert.Equal(2, result.PreviewScale);
        Assert.Equal(new byte[] { 1, 11, 21, 3, 13, 23 }, result.RgbPixels);
    }

    [Fact]
    public void Psd_ReadsResourcesAndXmp()
    {
        const string xmp = "<x:xmpmeta xmlns:x=\"adobe:ns:meta/\"><rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\">" +
            "<rdf:Description xmlns:dc=\"http://purl.org/dc/elements/1.1/\" xmlns:xmp=\"http://ns.adobe.com/xap/1.0/\" " +
            "xmp:CreatorTool=\"Adobe Photoshop 2026\" xmp:CreateDate=\"2026-01-01T00:00:00Z\" xmp:ModifyDate=\"2026-01-02T00:00:00Z\" xmp:Rating=\"4\">" +
            "<dc:title><rdf:Alt><rdf:li xml:lang=\"x-default\">Poster Title</rdf:li></rdf:Alt></dc:title>" +
            "<dc:creator><rdf:Seq><rdf:li>Jane Doe</rdf:li></rdf:Seq></dc:creator>" +
            "<dc:rights><rdf:Alt><rdf:li xml:lang=\"x-default\">(c) 2026 Jane</rdf:li></rdf:Alt></dc:rights>" +
            "</rdf:Description></rdf:RDF></x:xmpmeta>";
        var resources = new[]
        {
            Resource(1005, ResolutionResource(300)),
            Resource(1060, Encoding.UTF8.GetBytes(xmp)),
        };
        var psd = BuildPsd(2, 2, 8, 3, 3, 0, RgbPlanes, resources, layerCount: -3);
        var path = WriteTemp("poster.psd", psd);
        var result = PreviewPipeline.Build(path, UiLanguage.English);

        Assert.True(result.IsProject);
        Assert.False(result.HasPreview == false);
        Assert.Null(result.ErrorMessage);
        Assert.Equal(PreviewSourceKind.ProjectComposite, result.Source);
        Assert.Equal(2, result.PixelWidth);
        Assert.Equal(2, result.Metadata.Width);
        Assert.Equal(8, result.Metadata.BitsPerSample);
        Assert.Equal(4, result.Metadata.Rating);

        var doc = Assert.Single(result.Metadata.Sections, s => s.Title == "Photoshop document");
        Assert.Contains(doc.Items, i => i.Label == "Color mode" && i.Value == "RGB");
        Assert.Contains(doc.Items, i => i.Label == "Channels" && i.Value == "3");
        Assert.Contains(doc.Items, i => i.Label == "Layers" && i.Value == "3");
        Assert.Contains(doc.Items, i => i.Label == "Resolution" && i.Value == "300 dpi");
        Assert.Contains(doc.Items, i => i.Label == "Bit depth" && i.Value == "8 bit");
        var credit = Assert.Single(result.Metadata.Sections, s => s.Title == "Author & copyright");
        Assert.Contains(credit.Items, i => i.Label == "Title" && i.Value == "Poster Title");
        Assert.Contains(credit.Items, i => i.Label == "Artist" && i.Value == "Jane Doe");
        Assert.Contains(credit.Items, i => i.Label == "Copyright" && i.Value == "(c) 2026 Jane");
        Assert.Contains(credit.Items, i => i.Label == "Software / firmware" && i.Value == "Adobe Photoshop 2026");
        Assert.Contains(credit.Items, i => i.Label == "Date created" && i.Value == "2026-01-01T00:00:00Z");
        Assert.Contains(credit.Items, i => i.Label == "Date modified" && i.Value == "2026-01-02T00:00:00Z");
    }

    [Fact]
    public void Psd_LayerRecords_NameOpacityVisibilityAndUnicodeNames()
    {
        var layers = new[]
        {
            new TestLayer { PascalName = "Background", Opacity = 255, Flags = 0 },
            new TestLayer { PascalName = "layer2", UnicodeName = "图层 2", Opacity = 128, Flags = 0x02 },
            new TestLayer { PascalName = "</Layer group>", SectionType = 3 },
        };
        var psd = BuildPsd(2, 2, 8, 3, 3, 0, RgbPlanes, layerCount: 3, layers: layers);
        var path = WriteTemp("layers.psd", psd);
        var result = PreviewPipeline.Build(path, UiLanguage.English);
        Assert.Null(result.ErrorMessage);
        Assert.Equal("3", result.Metadata.Sections.Single(s => s.Title == "Photoshop document").Items.Single(i => i.Label == "Layers").Value);

        var layerSection = Assert.Single(result.Metadata.Sections, s => s.Title == "Layers");
        Assert.Equal(2, layerSection.Items.Count);
        Assert.Equal("Background", layerSection.Items[0].Value);
        Assert.Equal("图层 2 · 50%", layerSection.Items[1].Value);

        var parsed = PsdReader.Read(path);
        Assert.Equal(2, parsed.Layers.Count);
        Assert.False(parsed.Layers[0].Hidden);
        Assert.True(parsed.Layers[1].Hidden);
        Assert.Equal(50, parsed.Layers[1].Opacity);
    }

    [Fact]
    public void Psd_UnsupportedComposite_FallsBackToThumbnailResource()
    {
        var jpeg = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, (byte)'J', (byte)'F', (byte)'I', (byte)'F', 0, 1, 1, 0, 0, 1, 0, 1, 0, 0, 0xFF, 0xD9 };
        var resources = new[] { Resource(1036, ThumbnailResource(jpeg, 2, 2)) };
        // Multichannel mode cannot be decoded here; the embedded thumbnail is used instead.
        var psd = BuildPsd(2, 2, 8, 7, 3, 0, RgbPlanes, resources);
        var path = WriteTemp("multichannel.psd", psd);
        var result = PreviewPipeline.Build(path, UiLanguage.English);
        Assert.Null(result.ErrorMessage);
        Assert.True(result.HasPreview);
        Assert.Equal(PreviewSourceKind.ProjectEmbeddedPreview, result.Source);
        Assert.Equal(jpeg, result.JpegBytes);
        Assert.Equal(2, result.PixelWidth);
        Assert.Equal(2, result.PixelHeight);
        Assert.NotNull(result.Warning);
    }

    [Fact]
    public void Psd_NotAPsd_ReturnsErrorWithoutThrowing()
    {
        var path = WriteTemp("broken.psd", Encoding.ASCII.GetBytes("8BPS"));
        var result = PreviewPipeline.Build(path, UiLanguage.English);
        Assert.True(result.IsProject);
        Assert.False(result.HasPreview);
        Assert.NotNull(result.ErrorMessage);
        Assert.Equal("Preview unavailable", result.InfoTitle);
    }

    // ------------------------------------------------------------------------------------
    // Illustrator
    // ------------------------------------------------------------------------------------

    private static readonly byte[] TinyJpeg =
        { 0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, (byte)'J', (byte)'F', (byte)'I', (byte)'F', 0, 1, 1, 0, 0, 1, 0, 1, 0, 0, 0xFF, 0xD9 };

    private const string AiXmp = "<x:xmpmeta xmlns:x=\"adobe:ns:meta/\"><rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\">" +
        "<rdf:Description xmlns:dc=\"http://purl.org/dc/elements/1.1/\" xmlns:xmp=\"http://ns.adobe.com/xap/1.0/\" " +
        "xmp:CreatorTool=\"Adobe Illustrator 2026\" xmp:CreateDate=\"2026-02-01T00:00:00Z\">" +
        "<dc:title><rdf:Alt><rdf:li xml:lang=\"x-default\">Logo</rdf:li></rdf:Alt></dc:title>" +
        "</rdf:Description></rdf:RDF></x:xmpmeta>";

    [Fact]
    public void Ai_PdfCompatible_ExtractsLargestEmbeddedJpegAndXmp()
    {
        var ms = new MemoryStream();
        ms.Write(Encoding.ASCII.GetBytes("%PDF-1.7\n"));
        // A smaller image first, then the larger one that should win.
        ms.Write(Encoding.ASCII.GetBytes("1 0 obj\n<< /Type /XObject /Subtype /Image /Width 1 /Height 1 /Filter /DCTDecode /Length 22 >>\nstream\r\n"));
        ms.Write(TinyJpeg);
        ms.Write(Encoding.ASCII.GetBytes("\nendstream\nendobj\n"));
        ms.Write(Encoding.ASCII.GetBytes("2 0 obj\n<< /Type /XObject /Subtype /Image /Width 6 /Height 4 /Filter /DCTDecode /Length 22 >>\nstream\n"));
        ms.Write(TinyJpeg);
        ms.Write(Encoding.ASCII.GetBytes("\nendstream\nendobj\n3 0 obj\n<< /Type /Metadata /Subtype /XML /Length 10 >>\nstream\n"));
        ms.Write(Encoding.UTF8.GetBytes(AiXmp));
        ms.Write(Encoding.ASCII.GetBytes("\nendstream\nendobj\n%%EOF\n"));
        var path = WriteTemp("logo.ai", ms.ToArray());

        var result = PreviewPipeline.Build(path, UiLanguage.English);
        Assert.True(result.IsProject);
        Assert.Null(result.ErrorMessage);
        Assert.Equal(PreviewSourceKind.ProjectEmbeddedPreview, result.Source);
        Assert.Equal(TinyJpeg, result.JpegBytes);
        Assert.Equal(6, result.PixelWidth);
        Assert.Equal(4, result.PixelHeight);
        Assert.Equal(6, result.Metadata.Width);
        var credit = Assert.Single(result.Metadata.Sections, s => s.Title == "Author & copyright");
        Assert.Contains(credit.Items, i => i.Label == "Title" && i.Value == "Logo");
        Assert.Contains(credit.Items, i => i.Label == "Software / firmware" && i.Value == "Adobe Illustrator 2026");
    }

    [Fact]
    public void Ai_FlateCompressedXmpMetadata_IsInflated()
    {
        var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
            zlib.Write(Encoding.UTF8.GetBytes(AiXmp));
        var ms = new MemoryStream();
        ms.Write(Encoding.ASCII.GetBytes("%PDF-1.7\n1 0 obj\n<< /Type /Metadata /Subtype /XML /Filter /FlateDecode /Length " + compressed.Length + " >>\nstream\n"));
        ms.Write(compressed.ToArray());
        ms.Write(Encoding.ASCII.GetBytes("\nendstream\nendobj\n%%EOF\n"));
        var path = WriteTemp("vector-compressed.ai", ms.ToArray());
        var result = PreviewPipeline.Build(path, UiLanguage.English);
        var credit = Assert.Single(result.Metadata.Sections, s => s.Title == "Author & copyright");
        Assert.Contains(credit.Items, i => i.Label == "Title" && i.Value == "Logo");
        Assert.Contains(credit.Items, i => i.Label == "Software / firmware" && i.Value == "Adobe Illustrator 2026");
    }

    [Fact]
    public void Ai_WithoutEmbeddedImage_IsMetadataOnlyWithInfoCard()
    {
        var ms = new MemoryStream();
        ms.Write(Encoding.ASCII.GetBytes("%PDF-1.7\n"));
        ms.Write(Encoding.UTF8.GetBytes(AiXmp));
        ms.Write(Encoding.ASCII.GetBytes("\n%%EOF\n"));
        var path = WriteTemp("vector.ai", ms.ToArray());
        var result = PreviewPipeline.Build(path, UiLanguage.English);
        Assert.True(result.IsProject);
        Assert.False(result.HasPreview);
        Assert.Equal("Preview unavailable", result.InfoTitle);
        Assert.Contains("No embedded raster image", result.InfoDetail);
        Assert.Equal(PreviewSourceKind.ProjectSummary, result.Source);
        var file = Assert.Single(result.Metadata.Sections, s => s.Title == "Image & file");
        Assert.Contains(file.Items, i => i.Label == "File format" && i.Value == "AI · Illustrator");
    }

    [Fact]
    public void Ai_LegacyEps_ReportsUnsupportedWithoutThrowing()
    {
        var path = WriteTemp("old.ai", Encoding.ASCII.GetBytes("%!PS-Adobe-3.0 EPSF-3.0\n%%EOF\n"));
        var result = PreviewPipeline.Build(path, UiLanguage.English);
        Assert.True(result.IsProject);
        Assert.False(result.HasPreview);
        Assert.Contains("No embedded raster image", result.InfoDetail);
        Assert.NotNull(result.Warning);
    }

    // ------------------------------------------------------------------------------------
    // Lightroom catalog
    // ------------------------------------------------------------------------------------

    [Fact]
    public void LightroomCatalog_ReadsCountsVersionAndOverflowRows()
    {
        var path = TestFixtures.FixturePath("sample.lrcat");
        var info = LightroomCatalogReader.Read(path);
        Assert.True(info.Valid);
        Assert.Equal(50, info.PhotoCount);
        Assert.Equal(3, info.FolderCount);
        Assert.Equal(2, info.CollectionCount);
        Assert.Equal(4, info.KeywordCount);
        Assert.Equal("13.0", info.CatalogVersion);
    }

    [Fact]
    public void LightroomCatalog_PipelineReturnsSummaryWithoutPicture()
    {
        var path = TestFixtures.FixturePath("sample.lrcat");
        var result = PreviewPipeline.Build(path, UiLanguage.English);
        Assert.True(result.IsProject);
        Assert.False(result.HasPreview);
        Assert.Null(result.ErrorMessage);
        Assert.Equal(PhotoKind.LightroomCatalog, result.Kind);
        Assert.Equal(PreviewSourceKind.ProjectSummary, result.Source);
        Assert.Equal("Lightroom catalog", result.InfoTitle);
        Assert.Contains("A Lightroom catalog is a database", result.InfoDetail);
        Assert.Contains("Photos 50", result.SourceDetail);

        var doc = Assert.Single(result.Metadata.Sections, s => s.Title == "Lightroom catalog");
        Assert.Contains(doc.Items, i => i.Label == "Catalog version" && i.Value == "13.0");
        Assert.Contains(doc.Items, i => i.Label == "Photos" && i.Value == "50");
        Assert.Contains(doc.Items, i => i.Label == "Folders" && i.Value == "3");
        Assert.Contains(doc.Items, i => i.Label == "Collections" && i.Value == "2");
    }

    [Fact]
    public void LightroomCatalog_InvalidSqlite_ReturnsError()
    {
        var path = WriteTemp("broken.lrcat", Encoding.ASCII.GetBytes("SQLite format 3\0not really"));
        var result = PreviewPipeline.Build(path, UiLanguage.English);
        Assert.True(result.IsProject);
        Assert.False(result.HasPreview);
        Assert.NotNull(result.ErrorMessage);
    }

    // ------------------------------------------------------------------------------------
    // Krita / Sketch zip projects
    // ------------------------------------------------------------------------------------

    private static readonly byte[] OnePixelPng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    private static void AddEntry(ZipArchive zip, string name, byte[] data)
    {
        var entry = zip.CreateEntry(name);
        using var output = entry.Open();
        output.Write(data);
    }

    [Fact]
    public void Kra_ExtractsMergedImageAndLayers()
    {
        var path = Path.Combine(_dir, "art.kra");
        using (var fs = File.Create(path))
        using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
        {
            AddEntry(zip, "mimetype", Encoding.ASCII.GetBytes("application/x-krita"));
            AddEntry(zip, "mergedimage.png", OnePixelPng);
            AddEntry(zip, "maindoc.xml", Encoding.UTF8.GetBytes(
                "<image width=\"64\" height=\"48\" editor=\"5.2.6\"><layers><layer name=\"a\"/><layer name=\"b\"/></layers></image>"));
        }
        var result = PreviewPipeline.Build(path, UiLanguage.English);
        Assert.True(result.IsProject);
        Assert.True(result.HasPreview);
        Assert.Equal(PreviewSourceKind.ProjectEmbeddedPreview, result.Source);
        Assert.Equal(OnePixelPng, result.JpegBytes);
        Assert.Equal(1, result.PixelWidth);
        Assert.Equal(1, result.PixelHeight);
        var file = Assert.Single(result.Metadata.Sections, s => s.Title == "Image & file");
        Assert.Contains(file.Items, i => i.Label == "Layers" && i.Value == "2");
        Assert.Contains(file.Items, i => i.Label == "Software / firmware" && i.Value == "Krita 5.2.6");
        Assert.Contains(file.Items, i => i.Label == "File format" && i.Value == "KRA · Krita");
    }

    [Fact]
    public void Sketch_ExtractsPreviewAndAppVersion()
    {
        var path = Path.Combine(_dir, "design.sketch");
        using (var fs = File.Create(path))
        using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
        {
            AddEntry(zip, "previews/preview.png", OnePixelPng);
            AddEntry(zip, "meta.json", Encoding.UTF8.GetBytes("{\"appVersion\":\"101.2\",\"app\":\"com.bohemiancoding.sketch3\"}"));
        }
        var result = PreviewPipeline.Build(path, UiLanguage.English);
        Assert.True(result.IsProject);
        Assert.True(result.HasPreview);
        Assert.Equal(OnePixelPng, result.JpegBytes);
        Assert.Equal("Sketch 101.2", result.Metadata.Software);
        var file = Assert.Single(result.Metadata.Sections, s => s.Title == "Image & file");
        Assert.Contains(file.Items, i => i.Label == "Software / firmware" && i.Value == "Sketch 101.2");
        Assert.Contains(file.Items, i => i.Label == "File format" && i.Value == "SKETCH · Sketch");
    }

    // ------------------------------------------------------------------------------------
    // Format routing and cache
    // ------------------------------------------------------------------------------------

    [Theory]
    [InlineData("poster.psd", PhotoKind.Psd)]
    [InlineData("poster.PSB", PhotoKind.Psd)]
    [InlineData("template.psdt", PhotoKind.Psd)]
    [InlineData("logo.ai", PhotoKind.Illustrator)]
    [InlineData("My Catalog.lrcat", PhotoKind.LightroomCatalog)]
    [InlineData("art.kra", PhotoKind.Krita)]
    [InlineData("design.sketch", PhotoKind.Sketch)]
    public void ProjectExtensionsMapToKinds(string name, PhotoKind expected)
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllBytes(path, new byte[] { 1, 2, 3, 4 });
        Assert.Equal(expected, PhotoFormats.GetKind(path));
        Assert.True(PhotoFormats.CanHandle(path));
        Assert.True(PhotoFormats.IsProjectKind(expected));
    }

    [Fact]
    public void PsdMagicIsSniffedEvenWithoutExtension()
    {
        Assert.Equal(PhotoKind.Psd, PhotoFormats.Sniff(Encoding.ASCII.GetBytes("8BPS"), 4));
        var sqlite = new byte[16];
        Encoding.ASCII.GetBytes("SQLite format 3").CopyTo(sqlite, 0);
        Assert.Equal(PhotoKind.LightroomCatalog, PhotoFormats.Sniff(sqlite, 16));
    }

    [Fact]
    public void PlainSqliteFileWithoutLrcatExtensionIsNotClaimed()
    {
        var data = new byte[16];
        Encoding.ASCII.GetBytes("SQLite format 3").CopyTo(data, 0);
        var path = WriteTemp("some.db", data);
        Assert.NotEqual(PhotoKind.LightroomCatalog, PhotoFormats.SniffKind(path));
        Assert.False(PhotoFormats.CanHandle(path));
    }

    [Fact]
    public void DiskCacheRoundTripsProjectResultFields()
    {
        var source = WriteTemp("poster.psd", BuildPsd(2, 2, 8, 3, 3, 0, RgbPlanes));
        var built = PreviewPipeline.Build(source, UiLanguage.English);
        var cacheDir = Path.Combine(_dir, "cache");
        new PreviewDiskCache(cacheDir, maxBytes: 10 * 1024 * 1024).Save(source, UiLanguage.English, built);
        Assert.True(new PreviewDiskCache(cacheDir, maxBytes: 10 * 1024 * 1024).TryLoad(source, UiLanguage.English, out var loaded));
        Assert.True(loaded.IsProject);
        Assert.Equal(PreviewSourceKind.ProjectComposite, loaded.Source);
        Assert.Equal(RgbExpected, loaded.RgbPixels);
        Assert.Equal("PSD · Photoshop", loaded.Metadata.FormatLabel);

        var catalog = TestFixtures.FixturePath("sample.lrcat");
        var summary = PreviewPipeline.Build(catalog, UiLanguage.English);
        new PreviewDiskCache(cacheDir, maxBytes: 10 * 1024 * 1024).Save(catalog, UiLanguage.English, summary);
        Assert.True(new PreviewDiskCache(cacheDir, maxBytes: 10 * 1024 * 1024).TryLoad(catalog, UiLanguage.English, out var loadedSummary));
        Assert.True(loadedSummary.IsProject);
        Assert.False(loadedSummary.HasPreview);
        Assert.Equal("Lightroom catalog", loadedSummary.InfoTitle);
        Assert.Contains("A Lightroom catalog is a database", loadedSummary.InfoDetail);
    }
}
