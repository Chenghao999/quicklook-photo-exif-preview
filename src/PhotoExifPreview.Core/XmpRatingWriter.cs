using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace PhotoExifPreview.Core
{
    /// <summary>
    /// Saves a star rating (xmp:Rating, 0-5) into a Lightroom-style .xmp sidecar next to the photo.
    /// The photo file itself is never modified. An existing sidecar (<c>NAME.xmp</c> or
    /// <c>NAME.EXT.xmp</c>) is updated in place so its other XMP properties survive; when there is
    /// no sidecar yet, <c>NAME.xmp</c> is created with a minimal XMP packet.
    /// </summary>
    public static class XmpRatingWriter
    {
        private const string XmpNamespace = "http://ns.adobe.com/xap/1.0/";

        /// <summary>
        /// Writes <paramref name="rating"/> (clamped to 0-5; 0 clears the rating) for
        /// <paramref name="filePath"/> and returns the full path of the sidecar that was written.
        /// Throws IOException / UnauthorizedAccessException when the sidecar cannot be written.
        /// </summary>
        public static string SetRating(string filePath, int rating)
        {
            if (string.IsNullOrEmpty(filePath))
                throw new ArgumentException("A photo path is required.", nameof(filePath));

            int value = Math.Max(0, Math.Min(5, rating));
            string directory = Path.GetDirectoryName(filePath) ?? string.Empty;
            string withoutExtension = Path.Combine(directory, Path.GetFileNameWithoutExtension(filePath));

            string existing = null;
            foreach (string candidate in SidecarCandidates(filePath, withoutExtension))
            {
                if (File.Exists(candidate))
                {
                    existing = candidate;
                    break;
                }
            }

            string target = existing ?? (withoutExtension + ".xmp");
            string text = null;
            if (existing != null)
            {
                try
                {
                    using (var reader = new StreamReader(existing, Encoding.UTF8, true))
                        text = reader.ReadToEnd();
                }
                catch
                {
                    // Unreadable sidecar: fall back to a fresh packet.
                    text = null;
                }
            }

            string updated = null;
            if (!string.IsNullOrEmpty(text))
                updated = TryUpdateExisting(text, value);
            if (string.IsNullOrEmpty(updated))
                updated = BuildFreshPacket(value);

            WriteAtomically(target, updated);
            return Path.GetFullPath(target);
        }

        private static IEnumerable<string> SidecarCandidates(string filePath, string withoutExtension)
        {
            // Same lookup order as ExifReader.ReadSidecarRating: the Lightroom style NAME.xmp first,
            // then NAME.EXT.xmp.
            yield return withoutExtension + ".xmp";
            yield return withoutExtension + ".XMP";
            yield return filePath + ".xmp";
            yield return filePath + ".XMP";
        }

        /// <summary>
        /// Updates xmp:Rating inside an existing XMP packet. Returns null when the text has no
        /// rdf:Description that a rating attribute could be added to (the caller then writes a
        /// fresh packet).
        /// </summary>
        internal static string TryUpdateExisting(string text, int rating)
        {
            var prefixes = new HashSet<string>(StringComparer.Ordinal);
            foreach (Match m in Regex.Matches(text,
                         @"xmlns:([A-Za-z_][A-Za-z0-9_.-]*)\s*=\s*[""']" + Regex.Escape(XmpNamespace) + @"[""']"))
                prefixes.Add(m.Groups[1].Value);

            foreach (string prefix in prefixes)
            {
                string p = Regex.Escape(prefix);
                var attribute = new Regex(@"(?<![\w:.-])(" + p + @":Rating\s*=\s*)([""'])[^""']*\2");
                Match attrMatch = attribute.Match(text);
                if (attrMatch.Success)
                {
                    string quote = attrMatch.Groups[2].Value;
                    string replaced = attrMatch.Groups[1].Value + quote + rating + quote;
                    return text.Substring(0, attrMatch.Index) + replaced +
                           text.Substring(attrMatch.Index + attrMatch.Length);
                }

                var element = new Regex(@"<" + p + @":Rating(?:\s[^>]*)?>.*?</" + p + @":Rating>",
                    RegexOptions.Singleline);
                Match elemMatch = element.Match(text);
                if (elemMatch.Success)
                    return text.Substring(0, elemMatch.Index) + "<" + prefix + ":Rating>" + rating + "</" +
                           prefix + ":Rating>" + text.Substring(elemMatch.Index + elemMatch.Length);

                var selfClosing = new Regex(@"<" + p + @":Rating(?:\s[^>]*)?/>");
                Match selfMatch = selfClosing.Match(text);
                if (selfMatch.Success)
                    return text.Substring(0, selfMatch.Index) + "<" + prefix + ":Rating>" + rating + "</" +
                           prefix + ":Rating>" + text.Substring(selfMatch.Index + selfMatch.Length);
            }

            // No xmp:Rating yet: add the attribute to the first rdf:Description element.
            var description = new Regex(@"<rdf:Description\b[^>]*>");
            Match descMatch = description.Match(text);
            if (!descMatch.Success)
                return null;

            string tag = descMatch.Value;
            string newTag;
            if (tag.EndsWith("/>", StringComparison.Ordinal))
                newTag = tag.Substring(0, tag.Length - 2).TrimEnd() + @" xmp:Rating=""" + rating + @"""/>";
            else
                newTag = tag.Substring(0, tag.Length - 1).TrimEnd() + @" xmp:Rating=""" + rating + @""">";

            if (!prefixes.Contains("xmp") && !Regex.IsMatch(text, @"xmlns:xmp\s*="))
                newTag = InsertAfterTagName(newTag, @" xmlns:xmp=""" + XmpNamespace + @"""");

            return text.Substring(0, descMatch.Index) + newTag +
                   text.Substring(descMatch.Index + descMatch.Length);
        }

        private static string InsertAfterTagName(string openTag, string insertion)
        {
            int nameEnd = openTag.IndexOf(' ') ;
            int selfClose = openTag.IndexOf("/>", StringComparison.Ordinal);
            if (nameEnd < 0 || (selfClose >= 0 && selfClose < nameEnd))
            {
                int closeStart = selfClose >= 0 ? selfClose : openTag.Length - 1;
                return openTag.Substring(0, closeStart) + insertion + openTag.Substring(closeStart);
            }
            return openTag.Substring(0, nameEnd) + insertion + openTag.Substring(nameEnd);
        }

        internal static string BuildFreshPacket(int rating)
        {
            return "<?xpacket begin=\"\uFEFF\" id=\"W5M0MpCehiHzreSzNTczkc9d\"?>\r\n" +
                   "<x:xmpmeta xmlns:x=\"adobe:ns:meta/\">\r\n" +
                   " <rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\">\r\n" +
                   "  <rdf:Description rdf:about=\"\"\r\n" +
                   "    xmlns:xmp=\"" + XmpNamespace + "\"\r\n" +
                   "   xmp:Rating=\"" + rating + "\"/>\r\n" +
                   " </rdf:RDF>\r\n" +
                   "</x:xmpmeta>\r\n" +
                   "<?xpacket end=\"w\"?>";
        }

        private static void WriteAtomically(string target, string content)
        {
            string directory = Path.GetDirectoryName(target);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);
            string temp = target + ".tmp-" + Guid.NewGuid().ToString("N");
            File.WriteAllText(temp, content, new UTF8Encoding(false));
            try
            {
                if (File.Exists(target))
                {
                    try
                    {
                        File.Replace(temp, target, null);
                        return;
                    }
                    catch
                    {
                        File.Copy(temp, target, true);
                        File.Delete(temp);
                        return;
                    }
                }
                File.Move(temp, target);
            }
            catch
            {
                try
                {
                    if (File.Exists(temp))
                        File.Delete(temp);
                }
                catch
                {
                    // ignore
                }
                throw;
            }
        }
    }
}
