using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace PhotoPro.Core
{
    /// <summary>Summary of a Lightroom catalog (.lrcat, a SQLite database).</summary>
    public sealed class LightroomCatalogInfo
    {
        public bool Valid { get; set; }
        public string CatalogVersion { get; set; }
        public long PhotoCount { get; set; }
        public long FolderCount { get; set; }
        public long CollectionCount { get; set; }
        public long KeywordCount { get; set; }
        public bool HasPhotoCount { get; set; }
        public bool HasFolderCount { get; set; }
        public bool HasCollectionCount { get; set; }
    }

    /// <summary>
    /// Reads a Lightroom catalog database without any SQLite dependency: a small read-only parser
    /// for the SQLite file format (page 1 header, table B-trees, varint records, overflow pages).
    /// Only row counts and the small key/value tables are read, so large catalogs stay fast.
    /// </summary>
    public static class LightroomCatalogReader
    {
        private const int MaxRowsForValues = 2000;

        public static bool IsSqlite(string path)
        {
            try
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    var header = new byte[16];
                    return stream.Read(header, 0, 16) == 16 &&
                           header[0] == 'S' && header[1] == 'Q' && header[2] == 'L' && header[3] == 'i' &&
                           header[4] == 't' && header[5] == 'e' && header[6] == ' ' && header[7] == 'f' &&
                           header[8] == 'o' && header[9] == 'r' && header[10] == 'm' && header[11] == 'a' &&
                           header[12] == 't' && header[13] == ' ' && header[14] == '3' && header[15] == 0;
                }
            }
            catch
            {
                return false;
            }
        }

        public static LightroomCatalogInfo Read(string path)
        {
            var info = new LightroomCatalogInfo();
            using (var db = new SqliteReader(path))
            {
                if (!db.Valid || !db.HeaderIsValid)
                    throw new InvalidDataException("Not a Lightroom catalog (invalid SQLite database).");
                info.Valid = true;
                var tables = db.ReadMasterTables();
                int root;
                if (tables.TryGetValue("Adobe_images", out root))
                {
                    info.PhotoCount = db.CountRows(root);
                    info.HasPhotoCount = true;
                }
                if (tables.TryGetValue("AgLibraryFolder", out root))
                {
                    info.FolderCount = db.CountRows(root);
                    info.HasFolderCount = true;
                }
                if (tables.TryGetValue("AgLibraryCollection", out root))
                {
                    info.CollectionCount = db.CountRows(root);
                    info.HasCollectionCount = true;
                }
                if (tables.TryGetValue("AgLibraryKeyword", out root))
                    info.KeywordCount = db.CountRows(root);

                // Catalog version is stored as a key/value row in Adobe_variablesTable
                // (e.g. "Adobe_CatalogVersion").
                if (tables.TryGetValue("Adobe_variablesTable", out root))
                    info.CatalogVersion = db.FindKeyValue(root, "version");
                if (string.IsNullOrEmpty(info.CatalogVersion) &&
                    tables.TryGetValue("AgLibraryCatalogMetadata", out root))
                    info.CatalogVersion = db.FindKeyValue(root, "version");
            }
            return info;
        }

        // ------------------------------------------------------------------------------------
        // Minimal read-only SQLite reader
        // ------------------------------------------------------------------------------------

        private sealed class SqliteReader : IDisposable
        {
            private readonly FileStream _stream;
            private readonly int _pageSize;
            private readonly int _usableSize;
            private readonly int _encoding;

            public bool Valid { get; private set; }
            public bool HeaderIsValid { get; private set; }

            public SqliteReader(string path)
            {
                try
                {
                    _stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 14);
                    var header = new byte[100];
                    if (_stream.Read(header, 0, 100) != 100)
                        return;
                    if (!(header[0] == 'S' && header[1] == 'Q' && header[2] == 'L' && header[3] == 'i' &&
                          header[4] == 't' && header[5] == 'e' && header[6] == ' ' && header[7] == 'f' &&
                          header[8] == 'o' && header[9] == 'r' && header[10] == 'm' && header[11] == 'a' &&
                          header[12] == 't' && header[13] == ' ' && header[14] == '3' && header[15] == 0))
                        return;
                    int pageSize = (header[16] << 8) | header[17];
                    if (pageSize == 1)
                        pageSize = 65536;
                    if (pageSize < 512 || pageSize > 65536 || (pageSize & (pageSize - 1)) != 0)
                        return;
                    int reserved = header[20];
                    if (reserved >= pageSize)
                        return;
                    _pageSize = pageSize;
                    _usableSize = pageSize - reserved;
                    int encoding = (header[56] << 24) | (header[57] << 16) | (header[58] << 8) | header[59];
                    _encoding = encoding == 2 || encoding == 3 ? encoding : 1;
                    Valid = true;
                    HeaderIsValid = true;
                }
                catch
                {
                    Valid = false;
                }
            }

            public void Dispose()
            {
                try { _stream?.Dispose(); } catch { }
            }

            private byte[] ReadPage(long pageNumber)
            {
                if (pageNumber < 1 || _pageSize <= 0)
                    return null;
                long offset = (pageNumber - 1) * (long)_pageSize;
                if (offset < 0 || offset + _pageSize > _stream.Length)
                    return null;
                var page = new byte[_pageSize];
                _stream.Seek(offset, SeekOrigin.Begin);
                int total = 0;
                while (total < _pageSize)
                {
                    int n = _stream.Read(page, total, _pageSize - total);
                    if (n <= 0)
                        return null;
                    total += n;
                }
                return page;
            }

            private static int PageHeaderOffset(long pageNumber)
            {
                return pageNumber == 1 ? 100 : 0;
            }

            /// <summary>Reads sqlite_master (table names and root pages).</summary>
            public Dictionary<string, int> ReadMasterTables()
            {
                var tables = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                var rows = ReadTablePage(1, null, 5000);
                foreach (var row in rows)
                {
                    if (row.Length < 4)
                        continue;
                    string type = AsString(row[0]);
                    string name = AsString(row[1]);
                    long root = AsLong(row[3]);
                    if (type == "table" && name != null && root > 0)
                        tables[name] = (int)root;
                }
                return tables;
            }

            /// <summary>Counts the rows in a table B-tree without decoding any row payload.</summary>
            public long CountRows(int rootPage)
            {
                long count = 0;
                var stack = new Stack<long>();
                var visited = new HashSet<long>();
                stack.Push(rootPage);
                long pagesVisited = 0;
                while (stack.Count > 0)
                {
                    long pageNumber = stack.Pop();
                    if (pageNumber < 1 || !visited.Add(pageNumber))
                        continue;
                    if (++pagesVisited > 5_000_000)
                        break;
                    var page = ReadPage(pageNumber);
                    if (page == null)
                        break;
                    int h = PageHeaderOffset(pageNumber);
                    byte pageType = page[h];
                    int cellCount = (page[h + 3] << 8) | page[h + 4];
                    if (pageType == 0x0D) // leaf table
                    {
                        count += cellCount;
                    }
                    else if (pageType == 0x05) // interior table
                    {
                        int ptrBase = h + 12;
                        for (int i = 0; i < cellCount; i++)
                        {
                            int cell = (page[ptrBase + i * 2] << 8) | page[ptrBase + i * 2 + 1];
                            if (cell + 4 <= page.Length)
                                stack.Push(ReadU32(page, cell));
                        }
                        long rightMost = ReadU32(page, h + 8);
                        if (rightMost > 0)
                            stack.Push(rightMost);
                    }
                    else
                    {
                        break;
                    }
                }
                return count;
            }

            /// <summary>
            /// Scans a small table (column list from its CREATE TABLE statement) for a row whose
            /// "name" column contains <paramref name="keyPart"/> and returns its "value" column.
            /// </summary>
            public string FindKeyValue(int rootPage, string keyPart)
            {
                string sql;
                var columns = ReadTableColumns(rootPage, out sql);
                if (columns == null)
                    return null;
                int nameIndex = IndexOfColumn(columns, "name");
                int valueIndex = IndexOfColumn(columns, "value");
                if (nameIndex < 0 || valueIndex < 0)
                    return null;
                var rows = ReadTablePage(rootPage, null, MaxRowsForValues);
                foreach (var row in rows)
                {
                    if (row.Length <= Math.Max(nameIndex, valueIndex))
                        continue;
                    string name = AsString(row[nameIndex]);
                    string value = AsString(row[valueIndex]);
                    if (name != null && value != null && name.IndexOf(keyPart, StringComparison.OrdinalIgnoreCase) >= 0)
                        return value;
                }
                return null;
            }

            private List<string> ReadTableColumns(int rootPage, out string sql)
            {
                sql = null;
                var tables = new List<object[]>();
                // Locate the CREATE TABLE statement for this root page in sqlite_master.
                var master = ReadTablePage(1, null, 5000);
                foreach (var row in master)
                {
                    if (row.Length < 5)
                        continue;
                    if (AsLong(row[3]) == rootPage)
                    {
                        sql = AsString(row[4]);
                        break;
                    }
                }
                if (string.IsNullOrEmpty(sql))
                    return null;
                int open = sql.IndexOf('(');
                int close = sql.LastIndexOf(')');
                if (open < 0 || close <= open)
                    return null;
                string body = sql.Substring(open + 1, close - open - 1);
                var columns = new List<string>();
                foreach (string part in SplitTopLevel(body))
                {
                    string trimmed = part.Trim();
                    if (trimmed.Length == 0)
                        continue;
                    string upper = trimmed.ToUpperInvariant();
                    if (upper.StartsWith("PRIMARY ") || upper.StartsWith("UNIQUE ") || upper.StartsWith("CHECK ") ||
                        upper.StartsWith("FOREIGN ") || upper.StartsWith("CONSTRAINT "))
                        continue;
                    string name = trimmed;
                    int space = IndexOfWhitespace(trimmed);
                    if (space > 0)
                        name = trimmed.Substring(0, space);
                    name = name.Trim('"', '[', ']', '`');
                    columns.Add(name);
                }
                return columns;
            }

            private static int IndexOfColumn(List<string> columns, string name)
            {
                for (int i = 0; i < columns.Count; i++)
                {
                    if (string.Equals(columns[i], name, StringComparison.OrdinalIgnoreCase))
                        return i;
                }
                return -1;
            }

            private static IEnumerable<string> SplitTopLevel(string text)
            {
                int depth = 0;
                int start = 0;
                bool inQuote = false;
                char quote = '\0';
                for (int i = 0; i < text.Length; i++)
                {
                    char c = text[i];
                    if (inQuote)
                    {
                        if (c == quote)
                            inQuote = false;
                        continue;
                    }
                    if (c == '\'' || c == '"' || c == '`')
                    {
                        inQuote = true;
                        quote = c;
                    }
                    else if (c == '(')
                        depth++;
                    else if (c == ')')
                        depth--;
                    else if (c == ',' && depth == 0)
                    {
                        yield return text.Substring(start, i - start);
                        start = i + 1;
                    }
                }
                yield return text.Substring(start);
            }

            private static int IndexOfWhitespace(string text)
            {
                for (int i = 0; i < text.Length; i++)
                {
                    if (char.IsWhiteSpace(text[i]))
                        return i;
                }
                return -1;
            }

            private List<object[]> ReadTablePage(long rootPage, HashSet<long> visited, int maxRows)
            {
                var rows = new List<object[]>();
                if (visited == null)
                    visited = new HashSet<long>();
                var stack = new Stack<long>();
                stack.Push(rootPage);
                long pagesVisited = 0;
                while (stack.Count > 0 && rows.Count < maxRows)
                {
                    long pageNumber = stack.Pop();
                    if (pageNumber < 1 || !visited.Add(pageNumber))
                        continue;
                    if (++pagesVisited > 200_000)
                        break;
                    var page = ReadPage(pageNumber);
                    if (page == null)
                        continue;
                    int h = PageHeaderOffset(pageNumber);
                    byte pageType = page[h];
                    int cellCount = (page[h + 3] << 8) | page[h + 4];
                    int ptrBase = h + (pageType == 0x0D ? 8 : 12);
                    if (pageType == 0x0D)
                    {
                        for (int i = 0; i < cellCount && rows.Count < maxRows; i++)
                        {
                            int cell = (page[ptrBase + i * 2] << 8) | page[ptrBase + i * 2 + 1];
                            object[] record;
                            if (TryReadLeafCell(page, cell, out record))
                                rows.Add(record);
                        }
                    }
                    else if (pageType == 0x05)
                    {
                        // Push children in reverse so rows stay roughly in rowid order.
                        var children = new List<long>();
                        for (int i = 0; i < cellCount; i++)
                        {
                            int cell = (page[ptrBase + i * 2] << 8) | page[ptrBase + i * 2 + 1];
                            if (cell + 4 <= page.Length)
                                children.Add(ReadU32(page, cell));
                        }
                        long rightMost = ReadU32(page, h + 8);
                        for (int i = children.Count - 1; i >= 0; i--)
                            stack.Push(children[i]);
                        stack.Push(rightMost);
                    }
                    else
                    {
                        break;
                    }
                }
                return rows;
            }

            private bool TryReadLeafCell(byte[] page, int cellOffset, out object[] record)
            {
                record = null;
                try
                {
                    int pos = cellOffset;
                    long payloadSize = ReadVarint(page, ref pos);
                    ReadVarint(page, ref pos); // rowid
                    if (payloadSize < 0 || payloadSize > 16 * 1024 * 1024)
                        return false;
                    int usable = _usableSize;
                    int maxLocal = usable - 35;
                    int minLocal = ((usable - 12) * 32 / 255) - 23;
                    int local;
                    if (payloadSize <= maxLocal)
                    {
                        local = (int)payloadSize;
                    }
                    else
                    {
                        int k = minLocal + (int)((payloadSize - minLocal) % (usable - 4));
                        local = k <= maxLocal ? k : minLocal;
                    }
                    if (pos + local > page.Length)
                        return false;
                    var payload = new byte[payloadSize];
                    Buffer.BlockCopy(page, pos, payload, 0, local);
                    pos += local;
                    if (payloadSize > local)
                    {
                        long overflow = ReadU32(page, pos);
                        int copied = local;
                        var visited = new HashSet<long>();
                        while (copied < payloadSize && overflow > 1 && visited.Add(overflow))
                        {
                            var ovPage = ReadPage(overflow);
                            if (ovPage == null)
                                break;
                            overflow = ReadU32(ovPage, 0);
                            int chunk = (int)Math.Min(usable - 4, payloadSize - copied);
                            Buffer.BlockCopy(ovPage, 4, payload, copied, chunk);
                            copied += chunk;
                        }
                        if (copied < payloadSize)
                            return false;
                    }
                    record = ParseRecord(payload);
                    return record != null;
                }
                catch
                {
                    return false;
                }
            }

            private object[] ParseRecord(byte[] payload)
            {
                int pos = 0;
                int headerSize = (int)ReadVarint(payload, ref pos);
                if (headerSize <= 0 || headerSize > payload.Length)
                    return null;
                var types = new List<long>();
                while (pos < headerSize)
                    types.Add(ReadVarint(payload, ref pos));
                var values = new object[types.Count];
                int body = headerSize;
                for (int i = 0; i < types.Count; i++)
                {
                    long t = types[i];
                    int length;
                    if (t == 0)
                    {
                        values[i] = null;
                        continue;
                    }
                    if (t >= 1 && t <= 6)
                    {
                        length = t == 1 ? 1 : t == 2 ? 2 : t == 3 ? 3 : t == 4 ? 4 : t == 5 ? 6 : 8;
                        if (body + length > payload.Length)
                            return null;
                        long v = payload[body] >= 128 ? -1 : 0;
                        for (int b = 0; b < length; b++)
                            v = (v << 8) | payload[body + b];
                        values[i] = v;
                    }
                    else if (t == 7)
                    {
                        if (body + 8 > payload.Length)
                            return null;
                        var bytes = new byte[8];
                        for (int b = 0; b < 8; b++)
                            bytes[7 - b] = payload[body + b];
                        values[i] = BitConverter.ToDouble(bytes, 0);
                        length = 8;
                    }
                    else if (t == 8 || t == 9)
                    {
                        values[i] = t == 9 ? 1L : 0L;
                        continue;
                    }
                    else if (t >= 12)
                    {
                        bool blob = (t & 1) == 0;
                        length = (int)((t - (blob ? 12 : 13)) / 2);
                        if (body + length > payload.Length)
                            return null;
                        if (blob)
                        {
                            var bytes = new byte[length];
                            Buffer.BlockCopy(payload, body, bytes, 0, length);
                            values[i] = bytes;
                        }
                        else
                        {
                            if (_encoding == 1)
                                values[i] = Encoding.UTF8.GetString(payload, body, length);
                            else if (_encoding == 2)
                                values[i] = Encoding.Unicode.GetString(payload, body, length);
                            else
                                values[i] = Encoding.BigEndianUnicode.GetString(payload, body, length);
                        }
                    }
                    else
                    {
                        return null;
                    }
                    body += length;
                }
                return values;
            }

            private static long ReadVarint(byte[] buffer, ref int pos)
            {
                long value = 0;
                for (int i = 0; i < 9; i++)
                {
                    if (pos >= buffer.Length)
                        throw new InvalidDataException("varint past end of record");
                    byte b = buffer[pos++];
                    if (i == 8)
                    {
                        value = (value << 8) | b;
                        break;
                    }
                    value = (value << 7) | (long)(b & 0x7F);
                    if ((b & 0x80) == 0)
                        break;
                }
                return value;
            }

            private static long ReadU32(byte[] buffer, int offset)
            {
                return ((long)buffer[offset] << 24) | ((long)buffer[offset + 1] << 16) | ((long)buffer[offset + 2] << 8) | buffer[offset + 3];
            }

            private static string AsString(object value)
            {
                if (value == null)
                    return null;
                if (value is string s)
                    return s;
                if (value is long l)
                    return l.ToString(CultureInfo.InvariantCulture);
                if (value is double d)
                    return d.ToString(CultureInfo.InvariantCulture);
                return null;
            }

            private static long AsLong(object value)
            {
                if (value is long l)
                    return l;
                if (value is double d)
                    return (long)d;
                if (value is string s)
                {
                    long parsed;
                    long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed);
                    return parsed;
                }
                return 0;
            }
        }
    }
}
