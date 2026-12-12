using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Ozzvuchka.Core.Translate;

public interface ITranslator
{
    /// <summary>Translates one subtitle line into Russian. Returns the input when it cannot.</summary>
    Task<string> TranslateAsync(string text, CancellationToken ct = default);

    /// <summary>The name shown in the settings page.</summary>
    string Name { get; }
}

/// <summary>Keeps every line that has already been translated, and remembers failures.</summary>
/// <remarks>
/// Games repeat themselves ("Yes.", "What?"), and a subtitle line is often shown
/// again when the player reloads a checkpoint. The cache is deliberately small
/// and in memory: the same line twice in one session costs nothing, and nothing
/// is written to disk.
/// </remarks>
public sealed class TranslationCache
{
    private const int Capacity = 600;
    private readonly Dictionary<string, string> _map = new(StringComparer.Ordinal);
    private readonly Queue<string> _order = new();
    private readonly object _gate = new();

    public int Count { get { lock (_gate) return _map.Count; } }

    public bool TryGet(string key, out string value)
    {
        lock (_gate) return _map.TryGetValue(key, out value!);
    }

    public void Put(string key, string value)
    {
        lock (_gate)
        {
            if (_map.ContainsKey(key)) return;
            _map[key] = value;
            _order.Enqueue(key);
            while (_order.Count > Capacity)
            {
                var oldest = _order.Dequeue();
                _map.Remove(oldest);
            }
        }
    }
}

/// <summary>MyMemory: free, no key, good enough for short spoken lines.</summary>
public sealed class MyMemoryTranslator : ITranslator
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(8) };
    private readonly TranslationCache _cache;

    public MyMemoryTranslator(TranslationCache cache) => _cache = cache;

    public string Name => "MyMemory (без ключа)";

    public async Task<string> TranslateAsync(string text, CancellationToken ct = default)
    {
        var clean = text.Trim();
        if (clean.Length == 0) return text;
        if (_cache.TryGet(clean, out var hit)) return hit;

        // MyMemory refuses long queries; a subtitle line never comes close, but a
        // mis-read paragraph can, so it is cut at a sentence boundary
        if (clean.Length > 480)
        {
            var cut = clean.LastIndexOfAny(new[] { '.', '!', '?' }, Math.Min(470, clean.Length - 1));
            clean = cut > 0 ? clean[..(cut + 1)] : clean[..470];
        }

        var url = "https://api.mymemory.translated.net/get?q="
            + WebUtility.UrlEncode(clean) + "&langpair=en|ru";
        try
        {
            using var response = await Http.GetAsync(url, ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) return text;
            using var doc = await JsonDocument.ParseAsync(
                await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false), default, ct)
                .ConfigureAwait(false);
            if (!doc.RootElement.TryGetProperty("responseData", out var data)) return text;
            if (!data.TryGetProperty("translatedText", out var translated)) return text;
            var value = translated.GetString();
            if (string.IsNullOrWhiteSpace(value)) return text;
            // MyMemory answers with its own error text inside a 200 response
            if (value.Contains("MYMEMORY WARNING", StringComparison.OrdinalIgnoreCase)) return text;
            if (value.Contains("QUERY LENGTH LIMIT", StringComparison.OrdinalIgnoreCase)) return text;
            value = WebUtility.HtmlDecode(value).Trim();
            if (value.Length == 0) return text;
            _cache.Put(text.Trim(), value);
            return value;
        }
        catch (Exception)
        {
            return text;
        }
    }
}

/// <summary>DeepL: better wording, needs a key the user pastes in the settings.</summary>
public sealed class DeepLTranslator : ITranslator
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };
    private readonly TranslationCache _cache;
    private readonly string _key;
    private readonly bool _free;

    public DeepLTranslator(TranslationCache cache, string apiKey)
    {
        _cache = cache;
        _key = apiKey.Trim();
        // Free keys end in ":fx"
        _free = _key.EndsWith(":fx", StringComparison.Ordinal);
    }

    public string Name => "DeepL";

    public async Task<string> TranslateAsync(string text, CancellationToken ct = default)
    {
        var clean = text.Trim();
        if (clean.Length == 0 || _key.Length == 0) return text;
        if (_cache.TryGet(clean, out var hit)) return hit;

        var host = _free ? "https://api-free.deepl.com" : "https://api.deepl.com";
        using var request = new HttpRequestMessage(HttpMethod.Post, host + "/v2/translate");
        request.Headers.TryAddWithoutValidation("Authorization", "DeepL-Auth-Key " + _key);
        request.Content = JsonContent.Create(new { text = new[] { clean }, source_lang = "EN", target_lang = "RU" });
        try
        {
            using var response = await Http.SendAsync(request, ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) return text;
            using var doc = await JsonDocument.ParseAsync(
                await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false), default, ct)
                .ConfigureAwait(false);
            if (!doc.RootElement.TryGetProperty("translations", out var list)) return text;
            if (list.GetArrayLength() == 0) return text;
            var value = list[0].GetProperty("text").GetString();
            if (string.IsNullOrWhiteSpace(value)) return text;
            value = value.Trim();
            _cache.Put(text.Trim(), value);
            return value;
        }
        catch (Exception)
        {
            return text;
        }
    }
}

/// <summary>The translator that is used when no key is configured.</summary>
public sealed class NullTranslator : ITranslator
{
    public string Name => "Без перевода";

    public Task<string> TranslateAsync(string text, CancellationToken ct = default) => Task.FromResult(text);
}
