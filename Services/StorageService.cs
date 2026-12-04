using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Portfolio.Models;

namespace Portfolio.Services;

public class StorageException : Exception
{
    public StorageException(string message) : base(message) { }
}

/// <summary>Talks to Supabase Storage with plain HTTP calls (no extra package).</summary>
public class StorageService
{
    public const long MaxFileBytes = 50L * 1024 * 1024;

    private readonly IHttpClientFactory _factory;
    private readonly SupabaseOptions _o;
    private readonly IMemoryCache _cache;

    public StorageService(IHttpClientFactory factory, IOptions<SupabaseOptions> options, IMemoryCache cache)
    {
        _factory = factory;
        _o = options.Value;
        _cache = cache;
    }

    private string Base => _o.Url.TrimEnd('/') + "/storage/v1";

    private static string EscapePath(string path) =>
        string.Join("/", path.Split('/').Select(Uri.EscapeDataString));

    public string PublicUrl(string path) =>
        MediaHelper.IsLink(path) ? path : $"{Base}/object/public/{_o.Bucket}/{EscapePath(path)}";

    public string DownloadUrl(string path) =>
        MediaHelper.IsLink(path) ? path : PublicUrl(path) + "?download=" + Uri.EscapeDataString(MediaHelper.DisplayName(path));

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, HttpContent? content = null, bool upsert = false)
    {
        using var req = new HttpRequestMessage(method, url) { Content = content };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _o.ServiceKey);
        req.Headers.Add("apikey", _o.ServiceKey);
        if (upsert) req.Headers.Add("x-upsert", "true");
        try
        {
            return await _factory.CreateClient("supabase").SendAsync(req);
        }
        catch (HttpRequestException)
        {
            throw new StorageException("Could not reach Supabase Storage. Check SupabaseUrl in make-portfolio.ps1 and your internet connection.");
        }
        catch (TaskCanceledException)
        {
            throw new StorageException("The upload to Supabase Storage timed out. Try a smaller file.");
        }
    }

    public static List<string> ValidateFiles(IEnumerable<IFormFile> files)
    {
        var errors = new List<string>();
        foreach (var f in files.Where(f => f.Length > 0))
        {
            if (!MediaHelper.IsAllowed(f.FileName))
                errors.Add($"'{f.FileName}': this file type is not allowed (use images, videos, PDF, DOCX or text).");
            else if (f.Length > MaxFileBytes)
                errors.Add($"'{f.FileName}' is larger than 50 MB.");
        }
        return errors;
    }

    /// <summary>Uploads files and returns their Storage paths. If one upload fails, the ones already sent are removed.</summary>
    public async Task<List<string>> UploadFilesAsync(IEnumerable<IFormFile> files)
    {
        var uploaded = new List<string>();
        try
        {
            foreach (var f in files.Where(f => f.Length > 0))
            {
                var path = $"uploads/{DateTime.UtcNow:yyyyMM}/{Guid.NewGuid().ToString("N")[..8]}-{MediaHelper.SafeName(f.FileName)}";
                await using var stream = f.OpenReadStream();
                using var content = new StreamContent(stream);
                content.Headers.ContentType = MediaTypeHeaderValue.TryParse(f.ContentType, out var mt)
                    ? mt : new MediaTypeHeaderValue("application/octet-stream");

                using var resp = await SendAsync(HttpMethod.Post, $"{Base}/object/{_o.Bucket}/{EscapePath(path)}", content);
                if (!resp.IsSuccessStatusCode)
                {
                    var body = await resp.Content.ReadAsStringAsync();
                    throw new StorageException($"Upload of '{f.FileName}' failed ({(int)resp.StatusCode}). {Shorten(body)}");
                }
                uploaded.Add(path);
            }
            return uploaded;
        }
        catch
        {
            await DeleteManyAsync(uploaded);
            throw;
        }
    }

    private static string Shorten(string s) => s.Length <= 200 ? s : s[..200];

    /// <summary>Best-effort delete; never throws (links such as GitHub URLs are skipped).</summary>
    public async Task DeleteManyAsync(IEnumerable<string> paths)
    {
        foreach (var path in paths.Where(p => !string.IsNullOrWhiteSpace(p) && !MediaHelper.IsLink(p)))
        {
            try
            {
                using var resp = await SendAsync(HttpMethod.Delete, $"{Base}/object/{_o.Bucket}/{EscapePath(path)}");
            }
            catch
            {
                // ignore: a leftover file is better than a failed request
            }
        }
    }

    // ---- custom project order per course (small JSON file kept in the bucket) ----

    public async Task<List<int>> GetOrderAsync(int courseId)
    {
        var key = "order-" + courseId;
        if (_cache.TryGetValue(key, out List<int>? cached) && cached != null) return cached;

        var result = new List<int>();
        try
        {
            using var resp = await SendAsync(HttpMethod.Get,
                $"{Base}/object/authenticated/{_o.Bucket}/meta/order-{courseId}.json?t={DateTime.UtcNow.Ticks}");
            if (resp.IsSuccessStatusCode)
            {
                var json = await resp.Content.ReadAsStringAsync();
                result = JsonSerializer.Deserialize<List<int>>(json) ?? new List<int>();
            }
        }
        catch
        {
            result = new List<int>();
        }
        _cache.Set(key, result, TimeSpan.FromMinutes(2));
        return result;
    }

    public async Task SaveOrderAsync(int courseId, List<int> ids)
    {
        var json = JsonSerializer.Serialize(ids);
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        using var resp = await SendAsync(HttpMethod.Post,
            $"{Base}/object/{_o.Bucket}/meta/order-{courseId}.json", content, upsert: true);
        if (!resp.IsSuccessStatusCode)
            throw new StorageException("Could not save the new order to Supabase Storage.");
        _cache.Set("order-" + courseId, ids, TimeSpan.FromMinutes(2));
    }
}