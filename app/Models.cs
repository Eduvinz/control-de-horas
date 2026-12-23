using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace ControlDeHoras;

public static class Fmt
{
    public static string Hm(double s) { int t = (int)Math.Round(s); return $"{t / 3600}h {t % 3600 / 60:00}m"; }
    public static string Clock(double s) { int t = (int)s; return $"{t / 3600:00}:{t % 3600 / 60:00}:{t % 60:00}"; }
    public static string Money(double v, string cur) => cur + " " + v.ToString("N2", Lang.Culture);
    public static bool Num(string s, out double v)
    {
        s = (s ?? "").Trim();
        if (Regex.IsMatch(s, @"^\d{1,3}(\.\d{3})+$")) s = s.Replace(".", "");
        bool ok = double.TryParse(s, NumberStyles.Float, CultureInfo.CurrentCulture, out v)
            || double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v);
        // "Infinity", "NaN" or 1e300 would make the data impossible to save
        if (!ok || !double.IsFinite(v) || Math.Abs(v) > 1e9) { v = 0; return false; }
        return true;
    }
    public static bool Duration(string s, out double seconds)
    {
        s = (s ?? "").Trim().ToLowerInvariant(); seconds = 0;
        var m = Regex.Match(s, @"^(\d{1,5}):([0-5]?\d)$");
        if (m.Success) { seconds = int.Parse(m.Groups[1].Value) * 3600 + int.Parse(m.Groups[2].Value) * 60; return seconds > 0; }
        var hm = Regex.Match(s, @"^(\d{1,5})\s*h\s*([0-5]?\d)\s*m?$");
        if (hm.Success) { seconds = int.Parse(hm.Groups[1].Value) * 3600 + int.Parse(hm.Groups[2].Value) * 60; return seconds > 0; }
        if (s.EndsWith("m") && Num(s.TrimEnd('m'), out double mi)) { seconds = mi * 60; return seconds > 0; }
        if (Num(s.TrimEnd('h'), out double h)) { seconds = h * 3600; return seconds > 0; }
        return false;
    }
}

public class Entry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Task { get; set; } = "";
    public DateTime Start { get; set; }
    public double Seconds { get; set; }
    public double Rate { get; set; }
    public string Currency { get; set; } = "$";
    public bool Manual { get; set; }
    [JsonIgnore] public string Date
    {
        get => Start.ToString("yyyy-MM-dd");
        set { if (DateTime.TryParseExact((value ?? "").Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)) Start = d.Date + Start.TimeOfDay; }
    }
    [JsonIgnore] public string Time
    {
        get => Manual ? Lang.T("manual") : Start.ToString("HH:mm");
        set
        {
            if ((value ?? "").Trim() == Time) return;
            var m = Regex.Match((value ?? "").Trim(), @"^(\d{1,2})[:.h](\d{2})$");
            if (m.Success && int.Parse(m.Groups[1].Value) < 24 && int.Parse(m.Groups[2].Value) < 60)
            { Start = Start.Date.AddHours(int.Parse(m.Groups[1].Value)).AddMinutes(int.Parse(m.Groups[2].Value)); Manual = false; }
        }
    }
    [JsonIgnore] public string Dur
    {
        get => Fmt.Hm(Seconds);
        // an untouched cell must not round the stored seconds to whole minutes
        set { if ((value ?? "").Trim() != Fmt.Hm(Seconds) && Fmt.Duration(value, out double sec)) Seconds = sec; }
    }
    [JsonIgnore] public string Money => Fmt.Money(Seconds / 3600 * Rate, Currency);
}

public class Todo
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Text { get; set; } = "";
    public bool Done { get; set; }
    public DateTime Created { get; set; } = DateTime.Now;
    public string Link { get; set; } = "";   // legacy (single link); migrated to Links
    public List<string> Links { get; set; } = new();
    public string Notes { get; set; } = "";
    public List<string> Photos { get; set; } = new();
    [JsonIgnore] public string Tracked { get; set; } = "";
    [JsonIgnore] public string Extra => (string.IsNullOrWhiteSpace(Notes) ? "" : Lang.T("note ")) + (Links.Any(l => !string.IsNullOrWhiteSpace(l)) || !string.IsNullOrWhiteSpace(Link) ? $"{Lang.T("links:")}{Math.Max(Links.Count(l => !string.IsNullOrWhiteSpace(l)), 1)} " : "") + (Photos.Count > 0 ? $"{Lang.T("photos:")}{Photos.Count}" : "");
}

public class Store
{
    public double Rate { get; set; }
    public string Currency { get; set; } = "$";
    public string Lang { get; set; } = "";
    public string InvoiceFrom { get; set; } = "";
    public string InvoiceTo { get; set; } = "";
    public string InvoiceNote { get; set; } = "";
    public bool InvoicePrices { get; set; } = true;
    public bool InvoicePhotos { get; set; } = true;
    public bool InvoiceNotes { get; set; } = true;
    public List<ExtraItem> InvoiceExtras { get; set; } = new();
    public double TimerFont { get; set; } = 40;
    public double Zoom { get; set; } = 1;
    public string Dock { get; set; } = "Top";
    public double Left { get; set; } = double.NaN;
    public double Top { get; set; } = double.NaN;
    public bool Pinned { get; set; } = true;
    public bool Expanded { get; set; }
    public string State { get; set; } = "Stopped";
    public string CurrentTask { get; set; } = "";
    public DateTime? SessionStart { get; set; }
    public double Acc { get; set; }
    public DateTime? ResumedAt { get; set; }
    public List<Entry> Entries { get; set; } = new();
    public List<Todo> Todos { get; set; } = new();
}

// A manual amount added to the invoice total (e.g. "Monthly support", 250).
public class ExtraItem
{
    public string Description { get; set; } = "";
    public double Amount { get; set; }
}

public class Row
{
    public string Name { get; set; }
    public string Hours { get; set; }
    public string Notes { get; set; } = "";
    public string Money { get; set; }
    public int Count { get; set; }
    public string Link { get; set; } = "";   // legacy (single link); migrated to Links
    public List<string> Links { get; set; } = new();
    public string Photos { get; set; } = "";
}
