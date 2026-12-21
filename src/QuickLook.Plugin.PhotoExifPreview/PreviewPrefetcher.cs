using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using PhotoExifPreview.Core;

namespace QuickLook.Plugin.PhotoExifPreview
{
    /// <summary>
    /// Warms the preview caches (memory + disk + decoded bitmap) for the previous and next photo in
    /// the same folder once the current photo is on screen, so arrow-key browsing is nearly instant.
    /// Runs on a background task and is cancelled when the user moves on to another file.
    /// </summary>
    internal static class PreviewPrefetcher
    {
        private const int MaxCachedDirectories = 8;

        private static readonly object Sync = new object();
        private static readonly Dictionary<string, string[]> Folders =
            new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        private static readonly LinkedList<string> FolderOrder = new LinkedList<string>();

        public static void PrefetchNeighbours(string currentPath, UiLanguage language, CancellationToken cancellationToken)
        {
            try
            {
                if (string.IsNullOrEmpty(currentPath) || cancellationToken.IsCancellationRequested)
                    return;

                string directory = Path.GetDirectoryName(currentPath);
                string[] files = GetFolderFiles(directory);
                if (files == null || files.Length == 0)
                    return;

                int index = -1;
                for (int i = 0; i < files.Length; i++)
                {
                    if (string.Equals(files[i], currentPath, StringComparison.OrdinalIgnoreCase))
                    {
                        index = i;
                        break;
                    }
                }
                if (index < 0)
                    return;

                // Next first (arrow keys usually move forward), then previous.
                for (int step = 0; step < 2; step++)
                {
                    if (cancellationToken.IsCancellationRequested)
                        return;
                    int neighbour = index + (step == 0 ? 1 : -1);
                    if (neighbour < 0 || neighbour >= files.Length)
                        continue;

                    string candidate = files[neighbour];
                    PreviewResult result;
                    try
                    {
                        bool fromCache;
                        result = PreviewPipeline.BuildCached(candidate, language, cancellationToken, out fromCache);
                    }
                    catch (OperationCanceledException)
                    {
                        return;
                    }

                    if (result == null || !result.HasPreview || !string.IsNullOrEmpty(result.ErrorMessage))
                        continue;
                    if (cancellationToken.IsCancellationRequested)
                        return;

                    try
                    {
                        RenderCache.GetOrRender(candidate, result);
                    }
                    catch
                    {
                        // A neighbour that cannot be rendered here is simply rendered normally later.
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // The user moved on; the next preview builds what it needs.
            }
            catch
            {
                // Prefetching is best-effort and must never surface an error.
            }
        }

        private static string[] GetFolderFiles(string directory)
        {
            if (string.IsNullOrEmpty(directory))
                return null;

            lock (Sync)
            {
                string[] cached;
                if (Folders.TryGetValue(directory, out cached))
                    return cached;
            }

            string[] files;
            try
            {
                var list = new List<string>();
                foreach (string file in Directory.EnumerateFiles(directory))
                {
                    string name = Path.GetFileName(file);
                    if (name.StartsWith("._", StringComparison.Ordinal))
                        continue;
                    if (!PhotoFormats.IsSupportedExtension(Path.GetExtension(name)))
                        continue;
                    list.Add(file);
                }
                list.Sort(StringComparer.OrdinalIgnoreCase);
                files = list.ToArray();
            }
            catch
            {
                return null;
            }

            lock (Sync)
            {
                if (!Folders.ContainsKey(directory))
                {
                    Folders[directory] = files;
                    FolderOrder.AddLast(directory);
                    while (FolderOrder.Count > MaxCachedDirectories && FolderOrder.First != null)
                    {
                        string oldest = FolderOrder.First.Value;
                        FolderOrder.RemoveFirst();
                        Folders.Remove(oldest);
                    }
                }
                return Folders[directory];
            }
        }
    }
}
