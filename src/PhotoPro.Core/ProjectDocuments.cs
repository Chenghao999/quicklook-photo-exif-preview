using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Xml.Linq;

namespace PhotoPro.Core
{
    /// <summary>XMP fields read from design documents (Photoshop resource 1060, AI / KRA / Sketch metadata).</summary>
    internal sealed class ProjectXmpInfo
    {
        public string Title { get; set; }
        public string Creator { get; set; }
        public string Copyright { get; set; }
        public string CreatorTool { get; set; }
        public string CreateDate { get; set; }
        public string ModifyDate { get; set; }
        public int? Rating { get; set; }
    }

    /// <summary>
    /// Read-only previews for design / editing project files: Photoshop .psd/.psb, Illustrator
    /// .ai (PDF-compatible), Lightroom catalogs .lrcat, Krita .kra and Sketch .sketch. Project
    /// files never carry camera EXIF, so their metadata is built here instead of ExifReader.
    /// </summary>
    public static class ProjectDocuments
    {
        public static PreviewResult Build(string path, PhotoKind kind, UiLanguage language, CancellationToken cancellationToken)
        {
            language = language ?? UiLanguage.Chinese;
            var result = new PreviewResult
            {
                FilePath = path,
                Kind = kind,
                Language = language,
                IsProject = true,
                Source = PreviewSourceKind.None,
            };
            var meta = new PhotoMetadata
            {
                FilePath = path,
                FileName = Path.GetFileName(path),
                FormatLabel = PhotoFormats.DescribeKind(kind, path),
            };
            try
            {
                var info = new FileInfo(path);
                if (info.Exists)
                    meta.FileSizeDisplay = FormatFileSize(info.Length);
            }
            catch
            {
                // Best-effort file size.
            }
            result.Metadata = meta;

            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                switch (kind)
                {
                    case PhotoKind.Psd:
                        BuildPsd(path, language, result, meta);
                        break;
                    case PhotoKind.Illustrator:
                        BuildIllustrator(path, language, result, meta);
                        break;
                    case PhotoKind.LightroomCatalog:
                        BuildLightroom(path, language, result, meta);
                        break;
                    case PhotoKind.Krita:
                    case PhotoKind.Sketch:
                        BuildZipProject(path, kind, language, result, meta);
                        break;
                    default:
                        result.ErrorMessage = language.Get(LocKeys.T0131);
                        break;
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                result.ErrorMessage = ex.Message;
                result.InfoTitle = language.Get(LocKeys.T0130);
                result.InfoDetail = ex.Message;
            }
            return result;
        }

        // ------------------------------------------------------------------------------------
        // Photoshop
        // ------------------------------------------------------------------------------------

        private static void BuildPsd(string path, UiLanguage lang, PreviewResult result, PhotoMetadata meta)
        {
            PsdReadResult psd = PsdReader.Read(path, PsdReader.MaxEdge);
            meta.Width = psd.Width;
            meta.Height = psd.Height;
            meta.BitsPerSample = psd.Depth;
            meta.Orientation = 1;
            meta.Software = null;

            ProjectXmpInfo xmp = ProjectXmp.Parse(psd.XmpText);
            meta.Rating = ExifReader.ReadSidecarRating(path) ?? (xmp != null ? xmp.Rating : null);

            IccProfile profile = null;
            if (psd.IccBytes != null)
            {
                profile = IccProfile.TryParse(psd.IccBytes);
                if (profile != null && !string.IsNullOrEmpty(profile.Description))
                    meta.IccProfile = profile.Description;
            }

            // Document section.
            var doc = new InfoSection(lang.Get(LocKeys.T0275));
            AddItem(doc, lang.Get(LocKeys.T0276), psd.ColorModeName);
            AddItem(doc, lang.Get(LocKeys.T0042), psd.Depth + " bit");
            AddItem(doc, lang.Get(LocKeys.T0277), psd.Channels.ToString(CultureInfo.InvariantCulture));
            if (psd.LayerCount.HasValue)
                AddItem(doc, lang.Get(LocKeys.T0278), psd.LayerCount.Value.ToString(CultureInfo.InvariantCulture));
            if (psd.ResolutionX.HasValue || psd.ResolutionY.HasValue)
            {
                double rx = psd.ResolutionX ?? psd.ResolutionY ?? 0;
                double ry = psd.ResolutionY ?? psd.ResolutionX ?? 0;
                string resolution = Math.Abs(rx - ry) < 0.05
                    ? rx.ToString("0.#", CultureInfo.InvariantCulture) + " dpi"
                    : rx.ToString("0.#", CultureInfo.InvariantCulture) + " × " + ry.ToString("0.#", CultureInfo.InvariantCulture) + " dpi";
                AddItem(doc, lang.Get(LocKeys.T0279), resolution);
            }
            AddItem(doc, lang.Get(LocKeys.T0041), meta.DimensionsDisplay);
            if (!string.IsNullOrEmpty(meta.IccProfile))
                AddItem(doc, lang.Get(LocKeys.T0046), meta.IccProfile);
            AddItem(doc, lang.Get(LocKeys.T0049), meta.FormatLabel);
            AddItem(doc, lang.Get(LocKeys.T0050), meta.FileSizeDisplay);
            meta.Sections.Add(doc);

            AddCreditSection(meta, lang, xmp);

            if (psd.Layers != null && psd.Layers.Count > 0)
            {
                var layerSection = new InfoSection(lang.Get(LocKeys.T0289));
                for (int i = 0; i < psd.Layers.Count; i++)
                {
                    var layer = psd.Layers[i];
                    string value = layer.Name;
                    if (layer.Opacity < 100)
                        value += " · " + layer.Opacity.ToString(CultureInfo.InvariantCulture) + "%";
                    layerSection.Items.Add(new InfoItem((i + 1).ToString(CultureInfo.InvariantCulture), value));
                }
                meta.Sections.Add(layerSection);
            }

            if (psd.HasComposite)
            {
                byte[] pixels = psd.RgbPixels;
                string detail = psd.PreviewWidth + " × " + psd.PreviewHeight;
                if (psd.PreviewScale > 1)
                    detail += string.Format(CultureInfo.InvariantCulture, " ({0} × {1})", psd.Width, psd.Height);
                detail += " · " + psd.Depth + "-bit " + psd.ColorModeName;
                if (profile != null && profile.IsSupported && profile.NeedsConversion && profile.RawBytes != null)
                {
                    try
                    {
                        profile.ConvertToSrgb(pixels, psd.PreviewWidth, psd.PreviewHeight);
                        result.ColorProfileName = profile.Description;
                        detail += " · " + profile.ShortName + " → sRGB";
                    }
                    catch
                    {
                        // Keep the unconverted pixels if the ICC conversion fails.
                    }
                }
                result.RgbPixels = pixels;
                result.PixelWidth = psd.PreviewWidth;
                result.PixelHeight = psd.PreviewHeight;
                result.Source = PreviewSourceKind.ProjectComposite;
                result.SourceLabel = lang.Get(LocKeys.T0280);
                result.SourceDetail = detail;
                return;
            }

            if (psd.ThumbnailJpeg != null)
            {
                int w = psd.ThumbnailWidth;
                int h = psd.ThumbnailHeight;
                if (w <= 0 || h <= 0)
                    ZipProjectReader.ReadImageSize(psd.ThumbnailJpeg, out w, out h);
                result.JpegBytes = psd.ThumbnailJpeg;
                result.PixelWidth = w;
                result.PixelHeight = h;
                result.Source = PreviewSourceKind.ProjectEmbeddedPreview;
                result.SourceLabel = lang.Get(LocKeys.T0281);
                result.SourceDetail = w + " × " + h;
                result.Warning = psd.Warning;
                return;
            }

            result.ErrorMessage = string.IsNullOrEmpty(psd.Warning) ? lang.Get(LocKeys.T0131) : psd.Warning;
            result.InfoTitle = lang.Get(LocKeys.T0130);
            result.InfoDetail = result.ErrorMessage;
        }

        // ------------------------------------------------------------------------------------
        // Illustrator
        // ------------------------------------------------------------------------------------

        private static void BuildIllustrator(string path, UiLanguage lang, PreviewResult result, PhotoMetadata meta)
        {
            IllustratorReadResult ai = IllustratorReader.Read(path);
            ProjectXmpInfo xmp = ProjectXmp.Parse(ai.XmpText);
            meta.Orientation = 1;
            meta.Rating = ExifReader.ReadSidecarRating(path) ?? (xmp != null ? xmp.Rating : null);

            if (ai.HasPreview)
            {
                int w = ai.PreviewWidth;
                int h = ai.PreviewHeight;
                if (w <= 0 || h <= 0)
                    ZipProjectReader.ReadImageSize(ai.JpegBytes, out w, out h);
                meta.Width = w;
                meta.Height = h;
                result.JpegBytes = ai.JpegBytes;
                result.PixelWidth = w;
                result.PixelHeight = h;
                result.Source = PreviewSourceKind.ProjectEmbeddedPreview;
                result.SourceLabel = lang.Get(LocKeys.T0281);
                result.SourceDetail = w + " × " + h;
            }
            else
            {
                result.Source = PreviewSourceKind.ProjectSummary;
                result.SourceLabel = lang.Get(LocKeys.T0040);
                result.Warning = ai.Warning;
                result.InfoTitle = lang.Get(LocKeys.T0130);
                result.InfoDetail = lang.Get(LocKeys.T0288);
            }

            var file = new InfoSection(lang.Get(LocKeys.T0040));
            AddItem(file, lang.Get(LocKeys.T0041), meta.DimensionsDisplay);
            AddItem(file, lang.Get(LocKeys.T0049), meta.FormatLabel);
            AddItem(file, lang.Get(LocKeys.T0050), meta.FileSizeDisplay);
            if (xmp != null)
                AddItem(file, lang.Get(LocKeys.T0048), xmp.CreatorTool);
            meta.Sections.Add(file);
            AddCreditSection(meta, lang, xmp);
        }

        // ------------------------------------------------------------------------------------
        // Lightroom catalog
        // ------------------------------------------------------------------------------------

        private static void BuildLightroom(string path, UiLanguage lang, PreviewResult result, PhotoMetadata meta)
        {
            LightroomCatalogInfo info = LightroomCatalogReader.Read(path);
            meta.Orientation = 1;
            meta.Rating = ExifReader.ReadSidecarRating(path);

            result.Source = PreviewSourceKind.ProjectSummary;
            result.SourceLabel = lang.Get(LocKeys.T0282);
            result.SourceDetail = SummarizeCatalog(info, lang);
            result.InfoTitle = lang.Get(LocKeys.T0282);
            result.InfoDetail = lang.Get(LocKeys.T0287);

            var doc = new InfoSection(lang.Get(LocKeys.T0282));
            AddItem(doc, lang.Get(LocKeys.T0286), info.CatalogVersion);
            if (info.HasPhotoCount)
                AddItem(doc, lang.Get(LocKeys.T0283), info.PhotoCount.ToString("N0", CultureInfo.InvariantCulture));
            if (info.HasFolderCount)
                AddItem(doc, lang.Get(LocKeys.T0284), info.FolderCount.ToString("N0", CultureInfo.InvariantCulture));
            if (info.HasCollectionCount)
                AddItem(doc, lang.Get(LocKeys.T0285), info.CollectionCount.ToString("N0", CultureInfo.InvariantCulture));
            AddItem(doc, lang.Get(LocKeys.T0049), meta.FormatLabel);
            AddItem(doc, lang.Get(LocKeys.T0050), meta.FileSizeDisplay);
            meta.Sections.Add(doc);
        }

        private static string SummarizeCatalog(LightroomCatalogInfo info, UiLanguage lang)
        {
            var parts = new System.Collections.Generic.List<string>();
            if (info.HasPhotoCount)
                parts.Add(lang.Get(LocKeys.T0283) + " " + info.PhotoCount.ToString("N0", CultureInfo.InvariantCulture));
            if (info.HasFolderCount)
                parts.Add(lang.Get(LocKeys.T0284) + " " + info.FolderCount.ToString("N0", CultureInfo.InvariantCulture));
            if (info.HasCollectionCount)
                parts.Add(lang.Get(LocKeys.T0285) + " " + info.CollectionCount.ToString("N0", CultureInfo.InvariantCulture));
            return string.Join(" · ", parts);
        }

        // ------------------------------------------------------------------------------------
        // Krita / Sketch (zip projects)
        // ------------------------------------------------------------------------------------

        private static void BuildZipProject(string path, PhotoKind kind, UiLanguage lang, PreviewResult result, PhotoMetadata meta)
        {
            ZipProjectReadResult zip = ZipProjectReader.Read(path, kind);
            meta.Orientation = 1;
            meta.Rating = ExifReader.ReadSidecarRating(path);
            meta.Width = zip.Width;
            meta.Height = zip.Height;
            meta.Software = zip.CreatorTool;

            if (zip.HasPreview)
            {
                result.JpegBytes = zip.ImageBytes;
                result.PixelWidth = zip.Width;
                result.PixelHeight = zip.Height;
                result.Source = PreviewSourceKind.ProjectEmbeddedPreview;
                result.SourceLabel = lang.Get(LocKeys.T0281);
                result.SourceDetail = zip.Width + " × " + zip.Height;
            }
            else
            {
                result.Source = PreviewSourceKind.ProjectSummary;
                result.SourceLabel = lang.Get(LocKeys.T0040);
                result.InfoTitle = lang.Get(LocKeys.T0130);
                result.InfoDetail = lang.Get(LocKeys.T0131);
                result.Warning = zip.Warning;
            }

            var file = new InfoSection(lang.Get(LocKeys.T0040));
            AddItem(file, lang.Get(LocKeys.T0041), meta.DimensionsDisplay);
            if (zip.LayerCount.HasValue)
                AddItem(file, lang.Get(LocKeys.T0278), zip.LayerCount.Value.ToString(CultureInfo.InvariantCulture));
            AddItem(file, lang.Get(LocKeys.T0049), meta.FormatLabel);
            AddItem(file, lang.Get(LocKeys.T0050), meta.FileSizeDisplay);
            AddItem(file, lang.Get(LocKeys.T0048), zip.CreatorTool);
            meta.Sections.Add(file);
        }

        // ------------------------------------------------------------------------------------
        // shared helpers
        // ------------------------------------------------------------------------------------

        private static void AddCreditSection(PhotoMetadata meta, UiLanguage lang, ProjectXmpInfo xmp)
        {
            if (xmp == null)
                return;
            var credit = new InfoSection(lang.Get(LocKeys.T0065));
            AddItem(credit, lang.Get(LocKeys.T0253), xmp.Title);
            AddItem(credit, lang.Get(LocKeys.T0066), xmp.Creator);
            AddItem(credit, lang.Get(LocKeys.T0067), xmp.Copyright);
            AddItem(credit, lang.Get(LocKeys.T0048), xmp.CreatorTool);
            AddItem(credit, lang.Get(LocKeys.T0262), xmp.CreateDate);
            AddItem(credit, lang.Get(LocKeys.T0055), xmp.ModifyDate);
            if (credit.Items.Count > 0)
                meta.Sections.Add(credit);
        }

        private static void AddItem(InfoSection section, string label, string value)
        {
            if (string.IsNullOrEmpty(label) || string.IsNullOrWhiteSpace(value))
                return;
            section.Items.Add(new InfoItem(label, value.Trim()));
        }

        private static string FormatFileSize(long bytes)
        {
            if (bytes < 1024)
                return bytes.ToString(CultureInfo.InvariantCulture) + " B";
            if (bytes < 1024 * 1024)
                return (bytes / 1024.0).ToString("0.#", CultureInfo.InvariantCulture) + " KB";
            if (bytes < 1024L * 1024 * 1024)
                return (bytes / (1024.0 * 1024)).ToString("0.#", CultureInfo.InvariantCulture) + " MB";
            return (bytes / (1024.0 * 1024 * 1024)).ToString("0.##", CultureInfo.InvariantCulture) + " GB";
        }
    }

    /// <summary>Small namespace-agnostic XMP reader for design document metadata.</summary>
    internal static class ProjectXmp
    {
        public static ProjectXmpInfo Parse(string xmpText)
        {
            if (string.IsNullOrWhiteSpace(xmpText))
                return null;
            XDocument document = null;
            string text = xmpText.Trim('\uFEFF', ' ', '\r', '\n', '\t', '\0');
            int start = text.IndexOf('<');
            int end = text.LastIndexOf('>');
            if (start < 0 || end <= start)
                return null;
            try
            {
                document = XDocument.Parse(text.Substring(start, end - start + 1), LoadOptions.None);
            }
            catch
            {
                return null;
            }
            if (document.Root == null)
                return null;

            var info = new ProjectXmpInfo();
            foreach (var element in document.Root.DescendantsAndSelf())
            {
                // XMP stores most simple properties as attributes (xmp:CreatorTool, xmp:CreateDate,
                // xmp:ModifyDate, xmp:Rating, ...) on rdf:Description.
                foreach (var attribute in element.Attributes())
                {
                    string attrName = attribute.Name.LocalName;
                    string attrValue = attribute.Value != null ? attribute.Value.Trim() : string.Empty;
                    if (attrValue.Length == 0)
                        continue;
                    switch (attrName)
                    {
                        case "CreatorTool": if (info.CreatorTool == null) info.CreatorTool = attrValue; break;
                        case "CreateDate": if (info.CreateDate == null) info.CreateDate = attrValue; break;
                        case "ModifyDate": if (info.ModifyDate == null) info.ModifyDate = attrValue; break;
                        case "Rating":
                            int attrRating;
                            if (!info.Rating.HasValue && int.TryParse(attrValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out attrRating))
                                info.Rating = Math.Max(0, Math.Min(5, attrRating));
                            break;
                    }
                }
                string name = element.Name.LocalName;
                if (element.HasElements)
                {
                    if (name == "title" || name == "creator" || name == "rights")
                    {
                        var values = new System.Collections.Generic.List<string>();
                        foreach (var li in element.Descendants())
                        {
                            if (li.Name.LocalName == "li" && !string.IsNullOrWhiteSpace(li.Value))
                                values.Add(li.Value.Trim());
                        }
                        string joined = string.Join(name == "creator" ? ", " : " ", values.ToArray());
                        if (joined.Length > 0)
                        {
                            if (name == "title" && info.Title == null) info.Title = joined;
                            else if (name == "creator" && info.Creator == null) info.Creator = joined;
                            else if (name == "rights" && info.Copyright == null) info.Copyright = joined;
                        }
                    }
                    continue;
                }
                string value = element.Value != null ? element.Value.Trim() : string.Empty;
                if (value.Length == 0)
                    continue;
                switch (name)
                {
                    case "CreatorTool": if (info.CreatorTool == null) info.CreatorTool = value; break;
                    case "CreateDate": if (info.CreateDate == null) info.CreateDate = value; break;
                    case "ModifyDate": if (info.ModifyDate == null) info.ModifyDate = value; break;
                    case "Rating":
                        int rating;
                        if (!info.Rating.HasValue && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out rating))
                            info.Rating = Math.Max(0, Math.Min(5, rating));
                        break;
                }
            }
            return info;
        }
    }
}
