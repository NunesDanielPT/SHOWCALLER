using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;

namespace ShowCaller.Core.Import;

/// <summary>
/// Lê tabelas de CSV, TSV (texto colado do Excel/Google Sheets) e XLSX, sem dependências externas.
/// Cada célula vem como texto; números do Excel vêm como texto invariante ("0.375").
/// </summary>
public static class TableReader
{
    public static List<string[]> ReadFile(string path)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        if (ext is ".xlsx" or ".xlsm") return ReadXlsx(path);
        var text = ReadTextAutoEncoding(path);
        return ReadDelimited(text);
    }

    private static string ReadTextAutoEncoding(string path)
    {
        var bytes = File.ReadAllBytes(path);
        try
        {
            return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes).TrimStart('﻿');
        }
        catch (DecoderFallbackException)
        {
            // CSV exportado pelo Excel em PT costuma vir em Windows-1252
            return Encoding.Latin1.GetString(bytes);
        }
    }

    /// <summary>Deteta o separador (tab, ;, ,) e lê com suporte a aspas.</summary>
    public static List<string[]> ReadDelimited(string text)
    {
        var firstLine = text.Split('\n').FirstOrDefault(l => l.Trim().Length > 0) ?? "";
        char sep = firstLine.Contains('\t') ? '\t'
                 : firstLine.Count(c => c == ';') >= firstLine.Count(c => c == ',') && firstLine.Contains(';') ? ';'
                 : ',';

        var rows = new List<string[]>();
        var row = new List<string>();
        var cell = new StringBuilder();
        bool inQuotes = false;
        for (int i = 0; i < text.Length; i++)
        {
            char ch = text[i];
            if (inQuotes)
            {
                if (ch == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                    else inQuotes = false;
                }
                else cell.Append(ch);
                continue;
            }
            if (ch == '"' && cell.Length == 0) { inQuotes = true; continue; }
            if (ch == sep) { row.Add(cell.ToString()); cell.Clear(); continue; }
            if (ch == '\r') continue;
            if (ch == '\n')
            {
                row.Add(cell.ToString()); cell.Clear();
                rows.Add(row.ToArray()); row.Clear();
                continue;
            }
            cell.Append(ch);
        }
        if (cell.Length > 0 || row.Count > 0) { row.Add(cell.ToString()); rows.Add(row.ToArray()); }
        return rows.Where(r => r.Any(c => c.Trim().Length > 0)).Select(r => r.Select(c => c.Trim()).ToArray()).ToList();
    }

    // ---------------- XLSX (primeira folha) ----------------

    private static readonly XNamespace S = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace PR = "http://schemas.openxmlformats.org/package/2006/relationships";

    public static List<string[]> ReadXlsx(string path)
    {
        // FileShare.ReadWrite: permite importar mesmo com o ficheiro aberto no Excel
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var zip = new ZipArchive(fs, ZipArchiveMode.Read);

        var shared = new List<string>();
        var sst = zip.GetEntry("xl/sharedStrings.xml");
        if (sst != null)
        {
            using var s = sst.Open();
            var doc = XDocument.Load(s);
            foreach (var si in doc.Root!.Elements(S + "si"))
                shared.Add(string.Concat(si.Descendants(S + "t").Select(t => t.Value)));
        }

        string sheetPath = "xl/worksheets/sheet1.xml";
        var wb = zip.GetEntry("xl/workbook.xml");
        var rels = zip.GetEntry("xl/_rels/workbook.xml.rels");
        if (wb != null && rels != null)
        {
            using var ws = wb.Open();
            var wdoc = XDocument.Load(ws);
            var firstSheet = wdoc.Root!.Element(S + "sheets")?.Elements(S + "sheet").FirstOrDefault();
            var rid = firstSheet?.Attribute(R + "id")?.Value;
            using var rs = rels.Open();
            var rdoc = XDocument.Load(rs);
            var target = rdoc.Root!.Elements(PR + "Relationship")
                .FirstOrDefault(e => e.Attribute("Id")?.Value == rid)?.Attribute("Target")?.Value;
            if (!string.IsNullOrEmpty(target))
                sheetPath = target.StartsWith('/') ? target.TrimStart('/') : "xl/" + target;
        }

        var sheet = zip.GetEntry(sheetPath) ?? throw new InvalidDataException("Folha não encontrada no ficheiro Excel.");
        using var sheetStream = sheet.Open();
        var sdoc = XDocument.Load(sheetStream);
        var rows = new List<string[]>();
        foreach (var r in sdoc.Descendants(S + "row"))
        {
            var cells = new SortedDictionary<int, string>();
            int autoCol = 0;
            foreach (var c in r.Elements(S + "c"))
            {
                int col = c.Attribute("r") is { } refAttr ? ColumnIndex(refAttr.Value) : autoCol;
                autoCol = col + 1;
                var type = c.Attribute("t")?.Value;
                string value = type switch
                {
                    "s" => int.TryParse(c.Element(S + "v")?.Value, out var idx) && idx < shared.Count ? shared[idx] : "",
                    "inlineStr" => string.Concat(c.Descendants(S + "t").Select(t => t.Value)),
                    _ => c.Element(S + "v")?.Value ?? "",
                };
                cells[col] = value.Trim();
            }
            if (cells.Count == 0) continue;
            var arr = new string[cells.Keys.Max() + 1];
            for (int i = 0; i < arr.Length; i++) arr[i] = cells.TryGetValue(i, out var v) ? v : "";
            if (arr.Any(x => x.Length > 0)) rows.Add(arr);
        }
        return rows;
    }

    private static int ColumnIndex(string cellRef)
    {
        int col = 0;
        foreach (char ch in cellRef)
        {
            if (!char.IsLetter(ch)) break;
            col = col * 26 + (char.ToUpperInvariant(ch) - 'A' + 1);
        }
        return Math.Max(0, col - 1);
    }

    /// <summary>Número do Excel (fração do dia) para TimeSpan.</summary>
    public static bool TryExcelFraction(string s, out TimeSpan t)
    {
        t = default;
        if (!double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var d)) return false;
        if (d < 0 || d >= 1) return false;
        t = TimeSpan.FromSeconds(Math.Round(d * 86400));
        return true;
    }
}
