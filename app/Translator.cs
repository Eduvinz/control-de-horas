using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace ControlDeHoras;

// Translates texts with the free Google Translate web endpoint (no API key). The text is sent over the internet,
// so the app always asks first. Any language code works (en, es, pt, fr, de, it, ja, zh-CN, ar, ...).
public static class Translator
{
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(25) };

    public static async Task<string> TranslateAsync(string text, string target)
    {
        var url = "https://translate.googleapis.com/translate_a/single?client=gtx&sl=auto&dt=t&tl=" + Uri.EscapeDataString(target);
        var body = new FormUrlEncodedContent(new[] { new KeyValuePair<string, string>("q", text) });
        using var resp = await Http.PostAsync(url, body).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync().ConfigureAwait(false));
        var sb = new StringBuilder();
        foreach (var seg in doc.RootElement[0].EnumerateArray())
            if (seg.ValueKind == JsonValueKind.Array && seg[0].ValueKind == JsonValueKind.String) sb.Append(seg[0].GetString());
        var result = sb.ToString();
        return result.Length > 0 ? result : text;
    }

    // Translates many texts (4 at a time). A text that fails twice is kept as it was.
    public static async Task<Dictionary<string, string>> TranslateManyAsync(IEnumerable<string> texts, string target, IProgress<int> progress)
    {
        var map = new Dictionary<string, string>();
        var list = texts.ToList();
        using var gate = new SemaphoreSlim(4);
        int done = 0, failed = 0;
        var tasks = list.Select(async t =>
        {
            await gate.WaitAsync().ConfigureAwait(false);
            try
            {
                string r = null;
                for (int attempt = 0; attempt < 2 && r == null; attempt++)
                {
                    try { r = await TranslateAsync(t, target).ConfigureAwait(false); }
                    catch { await Task.Delay(400).ConfigureAwait(false); }
                }
                lock (map) { if (r != null) map[t] = r; else failed++; }
            }
            finally { gate.Release(); progress?.Report(Interlocked.Increment(ref done) * 100 / list.Count); }
        }).ToList();
        await Task.WhenAll(tasks).ConfigureAwait(false);
        if (failed == list.Count && list.Count > 0) throw new InvalidOperationException("translation failed");
        return map;
    }
}
