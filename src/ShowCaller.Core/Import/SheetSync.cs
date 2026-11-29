using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using ShowCaller.Core.Models;

namespace ShowCaller.Core.Import;

public sealed record SyncResult(int Added, int Updated, int Removed, int Moved, IReadOnlyList<Department> NewDepartments, IReadOnlyList<string> Warnings)
{
    public bool Changed => Added + Updated + Removed + Moved > 0 || NewDepartments.Count > 0;
}

/// <summary>
/// Liga o evento a uma folha do Google Sheets (ou a um ficheiro Excel/CSV local) e mantém-no atualizado.
/// A folha manda: cues novas entram, cues alteradas são atualizadas, cues apagadas saem.
/// As cues são reconhecidas pelo número (coluna Cue) — assim a cue no ar continua no ar.
/// </summary>
public static partial class SheetSync
{
    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var c = new HttpClient(new HttpClientHandler { AllowAutoRedirect = true }) { Timeout = TimeSpan.FromSeconds(20) };
        c.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("SHOWCALLER", "1.0"));
        return c;
    }

    /// <summary>
    /// Converte o link que o utilizador cola no link de exportação CSV.
    /// Aceita: .../spreadsheets/d/ID/edit#gid=N · .../d/ID/edit?gid=N · .../d/e/2PACX.../pubhtml · links CSV diretos.
    /// </summary>
    public static string ToCsvUrl(string url)
    {
        url = url.Trim();
        if (url.Length == 0) return url;
        var gid = GidRx().Match(url) is { Success: true } g ? g.Groups[1].Value : null;

        var pub = PubRx().Match(url);
        if (pub.Success)
            return $"https://docs.google.com/spreadsheets/d/e/{pub.Groups[1].Value}/pub?output=csv" + (gid is null ? "" : $"&gid={gid}");

        var m = IdRx().Match(url);
        if (m.Success && m.Groups[1].Value != "e")
            return $"https://docs.google.com/spreadsheets/d/{m.Groups[1].Value}/export?format=csv" + (gid is null ? "" : $"&gid={gid}");

        return url; // já é um link CSV
    }

    public static bool IsLocalFile(string source)
        => !string.IsNullOrWhiteSpace(source) && !source.StartsWith("http", StringComparison.OrdinalIgnoreCase) && File.Exists(source);

    /// <summary>Lê a tabela da fonte (Google Sheets por HTTP ou ficheiro local).</summary>
    public static async Task<(List<string[]> Rows, string Signature)> FetchAsync(string source, CancellationToken ct = default)
    {
        if (IsLocalFile(source))
        {
            var rows = await Task.Run(() => TableReader.ReadFile(source), ct).ConfigureAwait(false);
            return (rows, File.GetLastWriteTimeUtc(source).Ticks + ":" + new FileInfo(source).Length);
        }

        var url = ToCsvUrl(source);
        using var res = await Http.GetAsync(url, ct).ConfigureAwait(false);
        if (!res.IsSuccessStatusCode)
            throw new InvalidOperationException($"HTTP {(int)res.StatusCode}");
        var type = res.Content.Headers.ContentType?.MediaType ?? "";
        var bytes = await res.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
        var text = Encoding.UTF8.GetString(bytes).TrimStart('﻿');
        if (type.Contains("html") || text.TrimStart().StartsWith("<", StringComparison.Ordinal))
            throw new UnauthorizedAccessException("NOT_SHARED");
        return (TableReader.ReadDelimited(text), text.Length + ":" + text.GetHashCode());
    }

    /// <summary>Aplica a tabela ao evento, mantendo os ids das cues que já existiam.</summary>
    public static SyncResult Apply(Show show, List<string[]> rows)
    {
        var empty = new SyncResult(0, 0, 0, 0, Array.Empty<Department>(), Array.Empty<string>());
        if (rows.Count == 0) return empty;

        var cols = ShowImporter.GuessColumns(rows, show, out var hasHeader);
        // na sincronização não há numeração automática a partir das cues existentes: compara-se com a folha
        var temp = new Show();
        foreach (var d in show.Departments) temp.Departments.Add(d);
        var imported = ShowImporter.Import(rows, temp, cols, hasHeader);
        bool hasNumberCol = cols.Any(c => c.Role == ColumnRole.Number);
        var deptCols = cols.Where(c => c.Role == ColumnRole.Department && c.Header.Trim().Length > 0)
            .Select(c => show.FindDepartment(c.Header) ?? imported.NewDepartments.First(d => d.Name.Equals(c.Header.Trim(), StringComparison.OrdinalIgnoreCase)))
            .ToList();

        foreach (var d in imported.NewDepartments) show.Departments.Add(d);

        int added = 0, updated = 0, removed = 0, moved = 0;
        var used = new HashSet<Cue>();
        var target = new List<Cue>();
        for (int i = 0; i < imported.Cues.Count; i++)
        {
            var src = imported.Cues[i];
            Cue? existing = hasNumberCol
                ? show.Cues.FirstOrDefault(c => !used.Contains(c) && string.Equals(c.Number, src.Number, StringComparison.OrdinalIgnoreCase))
                : (i < show.Cues.Count ? show.Cues[i] : null);
            if (existing is null)
            {
                target.Add(src);
                added++;
                continue;
            }
            used.Add(existing);
            if (CopyInto(existing, src, cols, deptCols)) updated++;
            target.Add(existing);
        }

        // remove as que já não estão na folha
        for (int i = show.Cues.Count - 1; i >= 0; i--)
            if (!used.Contains(show.Cues[i])) { show.Cues.RemoveAt(i); removed++; }

        // insere/ordena como na folha
        for (int i = 0; i < target.Count; i++)
        {
            var c = target[i];
            int cur = show.Cues.IndexOf(c);
            if (cur < 0) show.Cues.Insert(i, c);
            else if (cur != i) { show.Cues.Move(cur, i); moved++; }
        }
        return new SyncResult(added, updated, removed, moved, imported.NewDepartments, imported.Warnings);
    }

    private static bool CopyInto(Cue dst, Cue src, List<ColumnMap> cols, List<Department> deptCols)
    {
        bool changed = false;
        bool Has(ColumnRole r) => cols.Any(c => c.Role == r);
        void S(string a, string b, Action<string> set) { if (a != b) { set(b); changed = true; } }

        if (Has(ColumnRole.Number)) S(dst.Number, src.Number, v => dst.Number = v);
        if (Has(ColumnRole.Title)) S(dst.Title, src.Title, v => dst.Title = v);
        if (Has(ColumnRole.Speaker)) S(dst.Speaker, src.Speaker, v => dst.Speaker = v);
        if (Has(ColumnRole.Script)) S(dst.Script, src.Script, v => dst.Script = v);
        if (Has(ColumnRole.Notes)) S(dst.Notes, src.Notes, v => dst.Notes = v);
        if (Has(ColumnRole.Start) && dst.PlannedStart != src.PlannedStart) { dst.PlannedStart = src.PlannedStart; changed = true; }
        if ((Has(ColumnRole.Duration) || Has(ColumnRole.Start)) && dst.Duration != src.Duration) { dst.Duration = src.Duration; changed = true; }
        foreach (var d in deptCols)
            S(dst.Values[d.Id], src.Values[d.Id], v => dst.Values[d.Id] = v);
        return changed;
    }

    [GeneratedRegex(@"[#?&]gid=(\d+)")] private static partial Regex GidRx();
    [GeneratedRegex(@"/spreadsheets/d/e/([A-Za-z0-9_\-]+)")] private static partial Regex PubRx();
    [GeneratedRegex(@"/spreadsheets/d/([A-Za-z0-9_\-]+)")] private static partial Regex IdRx();
}
