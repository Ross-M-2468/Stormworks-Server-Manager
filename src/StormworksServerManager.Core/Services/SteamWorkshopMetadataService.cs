using System.Net;
using System.Net.Http;
using System.Text.Json;

namespace StormworksServerManager.Core.Services;

public sealed record SteamWorkshopItemInfo(string Id, string? Title, string? PreviewImageUrl, IReadOnlyList<string> Tags);

/// <summary>Result of a metadata fetch: whatever items Steam returned, plus how many of the
/// batches never came back even after retrying (e.g. sustained rate limiting) - the caller can
/// use that count to tell the user some names/thumbnails are still just local best-effort.</summary>
public sealed record SteamWorkshopFetchResult(Dictionary<string, SteamWorkshopItemInfo> Items, int FailedBatchCount);

/// <summary>
/// Looks up real titles and preview images for Workshop items from Steam's public
/// ISteamRemoteStorage/GetPublishedFileDetails endpoint. This is a read-only, unauthenticated
/// call (no API key required) that only sends the numeric Workshop item ids already known
/// from the local install - nothing about the user or their machine.
/// </summary>
public sealed class SteamWorkshopMetadataService : IDisposable
{
    private const string DetailsEndpoint = "https://api.steampowered.com/ISteamRemoteStorage/GetPublishedFileDetails/v1/";

    /// <summary>How many item ids go into a single GetPublishedFileDetails request. Kept well
    /// under what the endpoint nominally allows (up to 100) - smaller requests are individually
    /// cheaper and less likely to get an anonymous, keyless caller flagged, even though it means
    /// more requests overall for a large library.</summary>
    public const int BatchSize = 50;

    /// <summary>
    /// Requests are made strictly one at a time - never in parallel - because concurrent
    /// requests were observed to trigger Steam's rate limiting even with a low concurrency cap
    /// and per-request spacing. A slower fetch that finishes beats a faster one that trips a 429
    /// and comes back empty. The on-disk Workshop metadata cache is what makes this an acceptable
    /// trade-off: this full walk only really happens once per machine, since every
    /// previously-seen item after that is served from disk without hitting Steam at all.
    /// </summary>
    private static readonly TimeSpan MinRequestSpacing = TimeSpan.FromMilliseconds(1200);

    private const int MaxAttemptsPerBatch = 3;

    /// <summary>Upper bound on how long a single retry ever waits, whether that delay came from
    /// our own exponential backoff or from a Retry-After header. Steam has been observed sending
    /// Retry-After values on the order of a minute when truly rate limited; honoring that as-is
    /// would make a large fetch take many minutes just to give up. Capping it means a sustained
    /// rate limit is discovered (and reported to the user) in well under a minute instead.</summary>
    private static readonly TimeSpan MaxRetryDelay = TimeSpan.FromSeconds(8);

    /// <summary>
    /// If this many batches in a row fail outright (every retry exhausted), Steam isn't just
    /// rate-limiting individual bursts - it's rejecting everything from this machine right now,
    /// most likely a sustained, IP-level cooldown that no amount of pacing will get through. In
    /// that case there is no point grinding through retries on every remaining batch (which could
    /// otherwise take many more minutes only to fail the same way); stop early, keep whatever
    /// succeeded before the streak started, and let the caller try again on a later Refresh.
    /// </summary>
    private const int CircuitBreakerThreshold = 3;

    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(20) };
    private DateTime _nextRequestNotBefore = DateTime.MinValue;

    public async Task<SteamWorkshopFetchResult> GetItemDetailsAsync(
        IReadOnlyCollection<string> publishedFileIds, CancellationToken cancellationToken = default)
    {
        var result = new Dictionary<string, SteamWorkshopItemInfo>();
        if (publishedFileIds.Count == 0) return new SteamWorkshopFetchResult(result, 0);

        var chunks = Chunk(publishedFileIds, BatchSize);
        var failedBatches = 0;
        var consecutiveFailures = 0;

        for (var i = 0; i < chunks.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var batchResult = await FetchBatchWithRetryAsync(chunks[i], cancellationToken);
            if (batchResult is null)
            {
                failedBatches++;
                consecutiveFailures++;

                if (consecutiveFailures >= CircuitBreakerThreshold)
                {
                    failedBatches += chunks.Count - i - 1; // remaining batches never attempted
                    break;
                }
            }
            else
            {
                consecutiveFailures = 0;
                foreach (var (id, info) in batchResult)
                    result[id] = info;
            }
        }

        return new SteamWorkshopFetchResult(result, failedBatches);
    }

    /// <summary>Waits out the shared minimum spacing gap, then bumps it forward for the next caller.</summary>
    private async Task WaitForSpacingAsync(CancellationToken cancellationToken)
    {
        var wait = _nextRequestNotBefore - DateTime.UtcNow;
        if (wait > TimeSpan.Zero)
            await Task.Delay(wait, cancellationToken);
        _nextRequestNotBefore = DateTime.UtcNow + MinRequestSpacing;
    }

    /// <summary>
    /// Null return means the batch never succeeded even after retries (its items keep whatever
    /// local fallback name/thumbnail they already had). Every attempt - including the last one -
    /// must fail *gracefully* into a null return rather than throwing, since an uncaught exception
    /// here would abort the whole fetch and discard every batch that already succeeded, not just
    /// this one.
    /// </summary>
    private async Task<Dictionary<string, SteamWorkshopItemInfo>?> FetchBatchWithRetryAsync(
        List<string> batch, CancellationToken cancellationToken)
    {
        for (var attempt = 1; attempt <= MaxAttemptsPerBatch; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await WaitForSpacingAsync(cancellationToken);

            TimeSpan? retryAfter = null;
            try
            {
                using var response = await SendRequestAsync(batch, cancellationToken);

                if (response.IsSuccessStatusCode)
                    return await ParseAsync(response, cancellationToken);

                var isRetryable = response.StatusCode == (HttpStatusCode)429 || (int)response.StatusCode >= 500;
                if (!isRetryable)
                    return null;

                retryAfter = response.Headers.RetryAfter?.Delta;
            }
            catch (HttpRequestException)
            {
                // Network hiccup - fall through to retry/backoff below.
            }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                // Per-request timeout, not caller-initiated cancellation - fall through to retry.
            }

            if (attempt == MaxAttemptsPerBatch) return null;
            await Task.Delay(BackoffDelay(attempt, retryAfter), cancellationToken);
        }

        return null;
    }

    private static TimeSpan BackoffDelay(int attempt, TimeSpan? retryAfter)
    {
        if (retryAfter is { } explicitDelay && explicitDelay > TimeSpan.Zero)
            return explicitDelay > MaxRetryDelay ? MaxRetryDelay : explicitDelay;

        // Exponential backoff with jitter: ~1s, 2s, 4s, ... capped at MaxRetryDelay.
        var baseDelay = Math.Min(MaxRetryDelay.TotalMilliseconds, 1000 * Math.Pow(2, attempt - 1));
        var jitter = Random.Shared.Next(0, 400);
        return TimeSpan.FromMilliseconds(baseDelay + jitter);
    }

    private Task<HttpResponseMessage> SendRequestAsync(List<string> batch, CancellationToken cancellationToken)
    {
        var form = new List<KeyValuePair<string, string>> { new("itemcount", batch.Count.ToString()) };
        for (var i = 0; i < batch.Count; i++)
            form.Add(new KeyValuePair<string, string>($"publishedfileids[{i}]", batch[i]));

        using var content = new FormUrlEncodedContent(form);
        return _http.PostAsync(DetailsEndpoint, content, cancellationToken);
    }

    private static async Task<Dictionary<string, SteamWorkshopItemInfo>> ParseAsync(
        HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var result = new Dictionary<string, SteamWorkshopItemInfo>();

        var json = await response.Content.ReadAsStringAsync(cancellationToken);
        using var doc = JsonDocument.Parse(json);

        if (!doc.RootElement.TryGetProperty("response", out var responseEl)) return result;
        if (!responseEl.TryGetProperty("publishedfiledetails", out var detailsEl)) return result;

        foreach (var item in detailsEl.EnumerateArray())
        {
            var id = item.TryGetProperty("publishedfileid", out var idEl) ? idEl.GetString() : null;
            if (id is null) continue;

            var resultCode = item.TryGetProperty("result", out var resultEl) ? resultEl.GetInt32() : 0;
            if (resultCode != 1) continue; // item not found / deleted / private

            var title = item.TryGetProperty("title", out var titleEl) ? titleEl.GetString() : null;
            var previewUrl = item.TryGetProperty("preview_url", out var previewEl) ? previewEl.GetString() : null;

            var tags = new List<string>();
            if (item.TryGetProperty("tags", out var tagsEl) && tagsEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var tagEl in tagsEl.EnumerateArray())
                {
                    if (tagEl.TryGetProperty("tag", out var tagNameEl) && tagNameEl.GetString() is { Length: > 0 } tagName)
                        tags.Add(tagName);
                }
            }

            result[id] = new SteamWorkshopItemInfo(id, title, previewUrl, tags);
        }

        return result;
    }

    private static List<List<T>> Chunk<T>(IReadOnlyCollection<T> source, int size)
    {
        var chunks = new List<List<T>>();
        var current = new List<T>(size);
        foreach (var item in source)
        {
            current.Add(item);
            if (current.Count != size) continue;
            chunks.Add(current);
            current = new List<T>(size);
        }
        if (current.Count > 0) chunks.Add(current);
        return chunks;
    }

    public void Dispose() => _http.Dispose();
}
