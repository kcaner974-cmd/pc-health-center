using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using BilgisayarSaglikKontrol.Wpf.Models;
using Microsoft.CSharp.RuntimeBinder;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public sealed class WindowsUpdateService : IWindowsUpdateService
{
    private static readonly TimeSpan QueryTimeout = TimeSpan.FromSeconds(90);
    private static readonly TimeSpan InstallationTimeout = TimeSpan.FromMinutes(30);
    private const string SearchCriteria =
        "IsInstalled=0 and IsHidden=0 and Type='Software'";
    private const int HistoryLimit = 10;

    private readonly object _sync = new();
    private readonly Func<WindowsUpdateScanResult> _query;
    private readonly TimeSpan _defenderConfirmationDelay;
    private Task<WindowsUpdateScanResult>? _activeQuery;

    public WindowsUpdateService()
        : this(QueryWindowsUpdateAgent, TimeSpan.FromSeconds(2))
    {
    }

    internal WindowsUpdateService(
        Func<WindowsUpdateScanResult> query,
        TimeSpan defenderConfirmationDelay)
    {
        _query = query ?? throw new ArgumentNullException(nameof(query));
        _defenderConfirmationDelay = defenderConfirmationDelay;
    }

    public async Task<WindowsUpdateScanResult> ScanAsync(
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Task<WindowsUpdateScanResult> operation;
        lock (_sync)
        {
            if (_activeQuery is null || _activeQuery.IsCompleted)
            {
                _activeQuery = QueryWithDefenderConfirmationAsync();
            }

            operation = _activeQuery;
        }

        try
        {
            return await operation
                .WaitAsync(QueryTimeout, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            return Failed(
                $"Windows Update sorgusu {QueryTimeout.TotalSeconds:0} saniye içinde tamamlanamadı.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            return Failed($"Windows Update sorgusu başarısız oldu: {exception.Message}");
        }
    }

    private async Task<WindowsUpdateScanResult> QueryWithDefenderConfirmationAsync()
    {
        WindowsUpdateScanResult initial = await Task.Run(_query)
            .ConfigureAwait(false);
        if (!RequiresDefenderConfirmation(initial))
        {
            return initial;
        }

        Trace.TraceInformation(
            "Yakın zamanda kurulmuş görünen Defender tanım güncellemesi yeniden doğrulanıyor.");
        if (_defenderConfirmationDelay > TimeSpan.Zero)
        {
            await Task.Delay(_defenderConfirmationDelay).ConfigureAwait(false);
        }

        WindowsUpdateScanResult confirmation = await Task.Run(_query)
            .ConfigureAwait(false);
        return confirmation.State == WindowsUpdateQueryState.Failed
            ? initial
            : confirmation;
    }

    internal static bool RequiresDefenderConfirmation(
        WindowsUpdateScanResult result) =>
        result.State == WindowsUpdateQueryState.Succeeded &&
        result.PendingUpdates.Count > 0 &&
        result.PendingUpdates.All(IsDefenderDefinitionUpdate) &&
        result.PendingUpdates.All(update =>
            !string.IsNullOrWhiteSpace(update.Title) &&
            result.History.Any(history =>
                string.Equals(history.Result, "Başarılı", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(
                    history.Title?.Trim(),
                    update.Title.Trim(),
                    StringComparison.OrdinalIgnoreCase)));

    private static bool IsDefenderDefinitionUpdate(WindowsUpdateItem update) =>
        update.KbArticleIds.Any(kb =>
            string.Equals(kb, "2267602", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(kb, "KB2267602", StringComparison.OrdinalIgnoreCase)) ||
        IsDefenderDefinitionTitle(update.Title);

    private static bool IsDefenderDefinitionTitle(string? title) =>
        !string.IsNullOrWhiteSpace(title) &&
        title.Contains("Defender", StringComparison.OrdinalIgnoreCase) &&
        (title.Contains("Security Intelligence", StringComparison.OrdinalIgnoreCase) ||
         title.Contains("Definition", StringComparison.OrdinalIgnoreCase) ||
         title.Contains("Güvenlik Zekası", StringComparison.OrdinalIgnoreCase) ||
         title.Contains("Tanım", StringComparison.OrdinalIgnoreCase));

    public async Task<WindowsUpdateInstallationResult> DownloadAndInstallAsync(
        IReadOnlyCollection<WindowsUpdateIdentity> updates,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(updates);
        cancellationToken.ThrowIfCancellationRequested();
        if (updates.Count == 0)
        {
            return new WindowsUpdateInstallationResult(
                false,
                false,
                null,
                0,
                "Kurulacak Windows guncellemesi secilmedi.");
        }

        try
        {
            return await Task.Run(
                    () => DownloadAndInstallCore(updates),
                    CancellationToken.None)
                .WaitAsync(InstallationTimeout, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            return new WindowsUpdateInstallationResult(
                false,
                false,
                null,
                updates.Count,
                $"Windows Update islemi {InstallationTimeout.TotalMinutes:0} dakika icinde tamamlanamadi.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            return new WindowsUpdateInstallationResult(
                false,
                false,
                null,
                updates.Count,
                $"Windows Update islemi basarisiz oldu: {UnwrapMessage(exception)}");
        }
    }

    private static WindowsUpdateScanResult QueryWindowsUpdateAgent()
    {
        object? session = null;
        object? searcher = null;
        var pendingUpdates = new List<WindowsUpdateItem>();
        var history = new List<WindowsUpdateHistoryItem>();
        string? searchError = null;
        string? historyError = null;

        try
        {
            Type sessionType = Type.GetTypeFromProgID("Microsoft.Update.Session")
                ?? throw new InvalidOperationException(
                    "Windows Update Agent COM bileşeni bulunamadı.");
            session = Activator.CreateInstance(sessionType)
                ?? throw new InvalidOperationException(
                    "Windows Update Agent oturumu oluşturulamadı.");
            dynamic updateSession = session;
            searcher = updateSession.CreateUpdateSearcher();

            try
            {
                ReadPendingUpdates(searcher, pendingUpdates);
            }
            catch (Exception exception)
            {
                searchError = UnwrapMessage(exception);
            }

            try
            {
                ReadHistory(searcher, history);
            }
            catch (Exception exception)
            {
                historyError = UnwrapMessage(exception);
            }
        }
        catch (Exception exception)
        {
            searchError = UnwrapMessage(exception);
            historyError ??= "Windows Update geçmişi alınamadı.";
        }
        finally
        {
            ReleaseComObject(searcher);
            ReleaseComObject(session);
        }

        DateTimeOffset checkedAt = DateTimeOffset.Now;
        return new WindowsUpdateScanResult(
            searchError is null
                ? WindowsUpdateQueryState.Succeeded
                : WindowsUpdateQueryState.Failed,
            pendingUpdates,
            history,
            checkedAt,
            searchError,
            historyError);
    }

    private static void ReadPendingUpdates(
        object searcherObject,
        ICollection<WindowsUpdateItem> destination)
    {
        object? searchResult = null;
        object? updates = null;
        try
        {
            dynamic searcher = searcherObject;
            searchResult = searcher.Search(SearchCriteria);
            dynamic result = searchResult;
            updates = result.Updates;
            dynamic updateCollection = updates;
            int count = Convert.ToInt32(
                updateCollection.Count,
                CultureInfo.InvariantCulture);

            for (int index = 0; index < count; index++)
            {
                object? updateObject = null;
                try
                {
                    updateObject = updateCollection.Item(index);
                    dynamic update = updateObject;
                    WindowsUpdateIdentity? identity = ReadIdentity(update);
                    destination.Add(new WindowsUpdateItem(
                        identity?.UpdateId,
                        identity?.RevisionNumber,
                        Clean(Convert.ToString(
                            TryRead(() => update.Title),
                            CultureInfo.CurrentCulture)),
                        ReadStringCollection(TryRead(() => update.KBArticleIDs)),
                        Clean(Convert.ToString(
                            TryRead(() => update.Description),
                            CultureInfo.CurrentCulture)),
                        ReadCategories(TryRead(() => update.Categories)),
                        ReadDownloadSize(TryRead(() => update.MaxDownloadSize)),
                        ReadRebootBehavior(update),
                        Clean(Convert.ToString(
                            TryRead(() => update.MsrcSeverity),
                            CultureInfo.CurrentCulture)),
                        ToNullableBoolean(TryRead(() => update.IsDownloaded)),
                        ToNullableBoolean(TryRead(() => update.IsInstalled))));
                }
                finally
                {
                    ReleaseComObject(updateObject);
                }
            }
        }
        finally
        {
            ReleaseComObject(updates);
            ReleaseComObject(searchResult);
        }
    }

    private static WindowsUpdateInstallationResult DownloadAndInstallCore(
        IReadOnlyCollection<WindowsUpdateIdentity> requestedUpdates)
    {
        object? session = null;
        object? searcher = null;
        object? searchResult = null;
        object? availableUpdates = null;
        object? selectedUpdates = null;
        object? downloader = null;
        object? downloadResult = null;
        object? installer = null;
        object? installationResult = null;

        try
        {
            Type sessionType = Type.GetTypeFromProgID("Microsoft.Update.Session")
                ?? throw new InvalidOperationException(
                    "Windows Update Agent COM bileşeni bulunamadı.");
            Type collectionType = Type.GetTypeFromProgID("Microsoft.Update.UpdateColl")
                ?? throw new InvalidOperationException(
                    "Windows Update koleksiyonu oluşturulamadı.");
            session = Activator.CreateInstance(sessionType)
                ?? throw new InvalidOperationException(
                    "Windows Update Agent oturumu oluşturulamadı.");
            selectedUpdates = Activator.CreateInstance(collectionType)
                ?? throw new InvalidOperationException(
                    "Windows Update koleksiyonu oluşturulamadı.");

            dynamic updateSession = session;
            searcher = updateSession.CreateUpdateSearcher();
            dynamic updateSearcher = searcher;
            searchResult = updateSearcher.Search(SearchCriteria);
            dynamic result = searchResult;
            availableUpdates = result.Updates;
            dynamic available = availableUpdates;
            dynamic selected = selectedUpdates;
            var requestedKeys = requestedUpdates
                .Select(update => (update.UpdateId, update.RevisionNumber))
                .ToHashSet();

            int availableCount = Convert.ToInt32(
                available.Count,
                CultureInfo.InvariantCulture);
            for (int index = 0; index < availableCount; index++)
            {
                object? updateObject = null;
                try
                {
                    updateObject = available.Item(index);
                    dynamic update = updateObject;
                    WindowsUpdateIdentity? identity = ReadIdentity(update);
                    if (identity is null || !requestedKeys.Contains(
                            (identity.UpdateId, identity.RevisionNumber)))
                    {
                        continue;
                    }

                    if (ToNullableBoolean(TryRead(() => update.EulaAccepted)) == false)
                    {
                        update.AcceptEula();
                    }

                    selected.Add(updateObject);
                }
                finally
                {
                    ReleaseComObject(updateObject);
                }
            }

            int selectedCount = Convert.ToInt32(selected.Count, CultureInfo.InvariantCulture);
            if (selectedCount == 0)
            {
                return new WindowsUpdateInstallationResult(
                    false,
                    false,
                    null,
                    requestedUpdates.Count,
                    "Seçilen güncellemeler artık uygulanabilir değil. Lütfen yeniden kontrol edin.");
            }

            downloader = updateSession.CreateUpdateDownloader();
            dynamic updateDownloader = downloader;
            updateDownloader.Updates = selectedUpdates;
            downloadResult = updateDownloader.Download();
            dynamic downloaded = downloadResult;
            int? downloadCode = ToNullableInt32(
                TryRead(() => downloaded.ResultCode));
            if (downloadCode is not 2 and not 3)
            {
                return new WindowsUpdateInstallationResult(
                    false,
                    false,
                    downloadCode,
                    selectedCount,
                    "Windows guncellemeleri indirilemedi.");
            }

            installer = updateSession.CreateUpdateInstaller();
            dynamic updateInstaller = installer;
            updateInstaller.Updates = selectedUpdates;
            installationResult = updateInstaller.Install();
            dynamic installed = installationResult;
            int? installCode = ToNullableInt32(
                TryRead(() => installed.ResultCode));
            bool rebootRequired = ToNullableBoolean(
                TryRead(() => installed.RebootRequired)) == true;
            bool succeeded = installCode is 2 or 3;

            return new WindowsUpdateInstallationResult(
                succeeded,
                rebootRequired,
                installCode,
                selectedCount,
                succeeded ? null : "Windows guncellemeleri kurulamadı.");
        }
        finally
        {
            ReleaseComObject(installationResult);
            ReleaseComObject(installer);
            ReleaseComObject(downloadResult);
            ReleaseComObject(downloader);
            ReleaseComObject(selectedUpdates);
            ReleaseComObject(availableUpdates);
            ReleaseComObject(searchResult);
            ReleaseComObject(searcher);
            ReleaseComObject(session);
        }
    }

    private static WindowsUpdateIdentity? ReadIdentity(dynamic update)
    {
        object? identityObject = TryRead(() => update.Identity);
        if (identityObject is null)
        {
            return null;
        }

        try
        {
            dynamic identity = identityObject;
            string? updateId = Clean(Convert.ToString(
                TryRead(() => identity.UpdateID),
                CultureInfo.InvariantCulture));
            int? revision = ToNullableInt32(
                TryRead(() => identity.RevisionNumber));
            return updateId is not null && revision.HasValue
                ? new WindowsUpdateIdentity(updateId, revision.Value)
                : null;
        }
        finally
        {
            ReleaseComObject(identityObject);
        }
    }

    private static void ReadHistory(
        object searcherObject,
        ICollection<WindowsUpdateHistoryItem> destination)
    {
        dynamic searcher = searcherObject;
        int total = Convert.ToInt32(
            searcher.GetTotalHistoryCount(),
            CultureInfo.InvariantCulture);
        if (total <= 0)
        {
            return;
        }

        object? entries = null;
        try
        {
            entries = searcher.QueryHistory(0, Math.Min(total, HistoryLimit));
            dynamic historyCollection = entries;
            int count = Convert.ToInt32(
                historyCollection.Count,
                CultureInfo.InvariantCulture);
            for (int index = 0; index < count; index++)
            {
                object? entryObject = null;
                try
                {
                    entryObject = historyCollection.Item(index);
                    dynamic entry = entryObject;
                    int? resultCode = ToNullableInt32(
                        TryRead(() => entry.ResultCode));
                    int? operation = ToNullableInt32(
                        TryRead(() => entry.Operation));
                    destination.Add(new WindowsUpdateHistoryItem(
                        ToNullableDateTimeOffset(TryRead(() => entry.Date)),
                        Clean(Convert.ToString(
                            TryRead(() => entry.Title),
                            CultureInfo.CurrentCulture)),
                        MapResultCode(resultCode),
                        MapOperation(operation),
                        ToNullableInt32(TryRead(() => entry.HResult))));
                }
                finally
                {
                    ReleaseComObject(entryObject);
                }
            }
        }
        finally
        {
            ReleaseComObject(entries);
        }
    }

    private static IReadOnlyList<string> ReadStringCollection(object? collection)
    {
        var result = new List<string>();
        if (collection is null)
        {
            return result;
        }

        try
        {
            dynamic values = collection;
            int count = Convert.ToInt32(values.Count, CultureInfo.InvariantCulture);
            for (int index = 0; index < count; index++)
            {
                string? value = Clean(Convert.ToString(
                    values.Item(index),
                    CultureInfo.CurrentCulture));
                if (value is not null)
                {
                    result.Add(value);
                }
            }
        }
        finally
        {
            ReleaseComObject(collection);
        }

        return result;
    }

    private static string? ReadCategories(object? collection)
    {
        var result = new List<string>();
        if (collection is null)
        {
            return null;
        }

        try
        {
            dynamic categories = collection;
            int count = Convert.ToInt32(categories.Count, CultureInfo.InvariantCulture);
            for (int index = 0; index < count; index++)
            {
                object? categoryObject = null;
                try
                {
                    categoryObject = categories.Item(index);
                    dynamic category = categoryObject;
                    string? name = Clean(Convert.ToString(
                        TryRead(() => category.Name),
                        CultureInfo.CurrentCulture));
                    if (name is not null)
                    {
                        result.Add(name);
                    }
                }
                finally
                {
                    ReleaseComObject(categoryObject);
                }
            }
        }
        finally
        {
            ReleaseComObject(collection);
        }

        return result.Count == 0 ? null : string.Join(", ", result);
    }

    private static bool? ReadRebootBehavior(dynamic update)
    {
        object? behaviorObject = TryRead(() => update.InstallationBehavior);
        if (behaviorObject is null)
        {
            return ToNullableBoolean(TryRead(() => update.RebootRequired));
        }

        try
        {
            dynamic behavior = behaviorObject;
            int? rebootBehavior = ToNullableInt32(
                TryRead(() => behavior.RebootBehavior));
            return rebootBehavior switch
            {
                0 => false,
                1 or 2 => true,
                _ => null
            };
        }
        finally
        {
            ReleaseComObject(behaviorObject);
        }
    }

    private static long? ReadDownloadSize(object? value)
    {
        if (value is null)
        {
            return null;
        }

        try
        {
            decimal bytes = Convert.ToDecimal(value, CultureInfo.InvariantCulture);
            return bytes is >= 0 and <= long.MaxValue ? (long)bytes : null;
        }
        catch
        {
            return null;
        }
    }

    private static object? TryRead(Func<object?> reader)
    {
        try
        {
            return reader();
        }
        catch
        {
            return null;
        }
    }

    private static bool? ToNullableBoolean(object? value)
    {
        try
        {
            return value is null
                ? null
                : Convert.ToBoolean(value, CultureInfo.InvariantCulture);
        }
        catch
        {
            return null;
        }
    }

    private static int? ToNullableInt32(object? value)
    {
        try
        {
            return value is null
                ? null
                : Convert.ToInt32(value, CultureInfo.InvariantCulture);
        }
        catch
        {
            return null;
        }
    }

    private static DateTimeOffset? ToNullableDateTimeOffset(object? value)
    {
        try
        {
            return value switch
            {
                DateTime date => new DateTimeOffset(date),
                DateTimeOffset date => date,
                _ => null
            };
        }
        catch
        {
            return null;
        }
    }

    private static string? MapResultCode(int? value) => value switch
    {
        0 => "Başlatılmadı",
        1 => "Devam ediyor",
        2 => "Başarılı",
        3 => "Hatalarla tamamlandı",
        4 => "Başarısız",
        5 => "İptal edildi",
        _ => null
    };

    private static string? MapOperation(int? value) => value switch
    {
        1 => "Kurulum",
        2 => "Kaldırma",
        3 => "Diğer",
        _ => null
    };

    private static WindowsUpdateScanResult Failed(string error) =>
        new(
            WindowsUpdateQueryState.Failed,
            [],
            [],
            DateTimeOffset.Now,
            error,
            "Windows Update geçmişi alınamadı.");

    private static string UnwrapMessage(Exception exception) =>
        exception is RuntimeBinderException && exception.InnerException is not null
            ? exception.InnerException.Message
            : exception.InnerException?.Message ?? exception.Message;

    private static string? Clean(string? value)
    {
        string? result = value?.Trim();
        return string.IsNullOrWhiteSpace(result) ? null : result;
    }

    private static void ReleaseComObject(object? value)
    {
        if (value is not null && Marshal.IsComObject(value))
        {
            try
            {
                Marshal.ReleaseComObject(value);
            }
            catch
            {
                // Yerel COM RCW kapanışı en iyi çabayla yapılır.
            }
        }
    }
}
