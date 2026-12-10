using System.Collections.Concurrent;
using System.IO;
using BilgisayarSaglikKontrol.Wpf.Models;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public sealed class DiskUsageAnalysisService : IDiskUsageAnalysisService
{
    private const int MaximumVisibleCategories = 5;
    private const int MaximumConcurrentFolderScans = 2;
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(10);
    private static readonly ConcurrentDictionary<string, CachedAnalysis> Cache =
        new(StringComparer.OrdinalIgnoreCase);

    public Task<IReadOnlyList<DiskUsageCategory>> GetTopLevelFolderUsageAsync(
        string driveRoot,
        IProgress<DiskUsageCategory>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(driveRoot);

        string cacheKey = Path.GetFullPath(driveRoot);
        if (Cache.TryGetValue(cacheKey, out CachedAnalysis? cached) &&
            DateTimeOffset.UtcNow - cached.CreatedAt < CacheDuration)
        {
            foreach (DiskUsageCategory category in cached.Categories)
            {
                progress?.Report(category);
            }

            return Task.FromResult(cached.Categories);
        }

        return Task.Run(
            () =>
            {
                IReadOnlyList<DiskUsageCategory> categories = ScanTopLevelFolders(
                    driveRoot,
                    progress,
                    cancellationToken);
                Cache[cacheKey] = new CachedAnalysis(
                    DateTimeOffset.UtcNow,
                    categories);
                return categories;
            },
            cancellationToken);
    }

    private static IReadOnlyList<DiskUsageCategory> ScanTopLevelFolders(
        string driveRoot,
        IProgress<DiskUsageCategory>? progress,
        CancellationToken cancellationToken)
    {
        if (!Directory.Exists(driveRoot))
        {
            return [];
        }

        var categories = new ConcurrentBag<DiskUsageCategory>();
        var topLevelOptions = new EnumerationOptions
        {
            IgnoreInaccessible = true,
            RecurseSubdirectories = false,
            ReturnSpecialDirectories = false,
            AttributesToSkip = FileAttributes.ReparsePoint
        };
        var recursiveOptions = new EnumerationOptions
        {
            IgnoreInaccessible = true,
            RecurseSubdirectories = true,
            ReturnSpecialDirectories = false,
            AttributesToSkip = FileAttributes.ReparsePoint
        };

        string[] directories = Directory.EnumerateDirectories(
                driveRoot,
                "*",
                topLevelOptions)
            .ToArray();
        Parallel.ForEach(
            directories,
            new ParallelOptions
            {
                CancellationToken = cancellationToken,
                MaxDegreeOfParallelism = MaximumConcurrentFolderScans
            },
            directory =>
            {
                long usedBytes = GetDirectorySize(
                    directory,
                    recursiveOptions,
                    cancellationToken);
                if (usedBytes <= 0)
                {
                    return;
                }

                var category = new DiskUsageCategory(
                    new DirectoryInfo(directory).Name,
                    usedBytes);
                categories.Add(category);
                progress?.Report(category);
            });

        long rootFilesBytes = GetDirectoryFileSize(
            driveRoot,
            topLevelOptions,
            cancellationToken);
        if (rootFilesBytes > 0)
        {
            var category = new DiskUsageCategory("Kök dizin dosyaları", rootFilesBytes);
            categories.Add(category);
            progress?.Report(category);
        }

        return LimitCategories(categories);
    }

    private static long GetDirectorySize(
        string directory,
        EnumerationOptions options,
        CancellationToken cancellationToken) =>
        GetDirectoryFileSize(directory, options, cancellationToken);

    private static long GetDirectoryFileSize(
        string directory,
        EnumerationOptions options,
        CancellationToken cancellationToken)
    {
        long totalBytes = 0;
        int fileCount = 0;

        try
        {
            foreach (string file in Directory.EnumerateFiles(directory, "*", options))
            {
                if ((fileCount++ & 0x7F) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                try
                {
                    totalBytes = checked(totalBytes + new FileInfo(file).Length);
                }
                catch (IOException)
                {
                    // File metadata can disappear while the disk is being scanned.
                }
                catch (UnauthorizedAccessException)
                {
                    // Protected files are intentionally excluded from the analysis.
                }
            }
        }
        catch (IOException)
        {
            // Unavailable directories do not block the remaining categories.
        }
        catch (UnauthorizedAccessException)
        {
            // Protected directories do not block the remaining categories.
        }

        return totalBytes;
    }

    private static IReadOnlyList<DiskUsageCategory> LimitCategories(
        IEnumerable<DiskUsageCategory> categories)
    {
        List<DiskUsageCategory> ordered = categories
            .OrderByDescending(category => category.UsedBytes)
            .ToList();
        if (ordered.Count <= MaximumVisibleCategories)
        {
            return ordered;
        }

        long otherBytes = ordered
            .Skip(MaximumVisibleCategories)
            .Sum(category => category.UsedBytes);
        ordered.RemoveRange(MaximumVisibleCategories, ordered.Count - MaximumVisibleCategories);
        if (otherBytes > 0)
        {
            ordered.Add(new DiskUsageCategory("Diğer klasörler", otherBytes));
        }

        return ordered;
    }

    private sealed record CachedAnalysis(
        DateTimeOffset CreatedAt,
        IReadOnlyList<DiskUsageCategory> Categories);
}
