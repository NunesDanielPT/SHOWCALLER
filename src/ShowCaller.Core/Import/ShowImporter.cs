using System.Globalization;
using System.Text;
using ShowCaller.Core.Models;
using ShowCaller.Core.Util;

namespace ShowCaller.Core.Import;

public enum ColumnRole { Ignore, Number, Start, Duration, Title, Speaker, Script, Notes, Department }

public sealed class ColumnMap
{
    public int Index { get; init; }
    public string Header { get; init; } = "";
    public ColumnRole Role { get; set; }
    public override string ToString() => $"{Header} → {Role}";
}

public sealed class ImportResult
{
    public List<Cue> Cues { get; } = new();
    public List<Department> NewDepartments { get; } = new();
    public List<ColumnMap> Columns { get; } = new();
    public List<string> Warnings { get; } = new();
}

/// <summary>
/// Converte uma tabela (alinhamento enviado pelo cliente) em cues.
/// Reconhece cabeçalhos em PT e EN; colunas desconhecidas tornam-se departamentos.
/// </summary>
public static class ShowImporter
{
    private static readonly (ColumnRole role, string[] words)[] Synonyms =
    {
        (ColumnRole.Number,   new[] { "cue", "nº", "n.º", "no", "n", "#", "numero", "number", "num", "deixa", "q" }),
        (ColumnRole.Start,    new[] { "hora", "horas", "inicio", "início", "hora inicio", "hora de inicio", "start", "time", "start time", "horario", "horário" }),
        (ColumnRole.Duration, new[] { "duracao", "duração", "dur", "duration", "tempo", "length", "min", "minutos" }),
        (ColumnRole.Title,    new[] { "titulo", "título", "momento", "title", "item", "descricao", "descrição", "description", "segmento", "segment", "programa", "conteudo", "conteúdo", "assunto" }),
        (ColumnRole.Speaker,  new[] { "orador", "oradores", "speaker", "speakers", "quem", "responsavel", "responsável", "who", "apresentador", "convidado", "talent" }),
        (ColumnRole.Script,   new[] { "guiao", "guião", "script", "texto", "fala", "falas", "cartao", "cartão", "cartoes", "cartões", "teleponto", "discurso", "o que diz", "o que vai dizer", "texto do apresentador", "prompter", "teleprompter" }),
        (ColumnRole.Notes,    new[] { "notas", "nota", "notes", "obs", "observacoes", "observações", "comentarios", "comentários", "remarks" }),
        (ColumnRole.Ignore,   new[] { "fim", "end", "hora fim", "end time", "" }),
    };

    public static string Normalize(string s)
    {
        var formD = s.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var ch in formD)
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark) sb.Append(ch);
        return sb.ToString().Normalize(NormalizationForm.FormC).Trim(' ', '.', ':');
    }

    public static ColumnRole Guess(string header, Show show)
    {
        var h = Normalize(header);
        if (show.FindDepartment(header) is not null) return ColumnRole.Department;
        foreach (var (role, words) in Synonyms)
            if (words.Any(w => Normalize(w) == h)) return role;
        return ColumnRole.Department;
    }

    /// <summary>Deteta se a primeira linha é um cabeçalho (tem pelo menos um nome conhecido e nenhuma hora).</summary>
    public static bool LooksLikeHeader(string[] row, Show show)
    {
        int known = row.Count(c => Guess(c, show) is not ColumnRole.Department || show.FindDepartment(c) is not null);
        bool hasTime = row.Any(c => TimeParse.TryClock(c, out _) && c.Contains(':'));
        return known > 0 && !hasTime;
    }

    public static List<ColumnMap> GuessColumns(List<string[]> rows, Show show, out bool hasHeader)
    {
        var cols = new List<ColumnMap>();
        if (rows.Count == 0) { hasHeader = false; return cols; }
        int width = rows.Max(r => r.Length);
        hasHeader = LooksLikeHeader(rows[0], show);
        if (hasHeader)
        {
            var header = rows[0];
            var used = new HashSet<ColumnRole>();
            for (int i = 0; i < width; i++)
            {
                var name = i < header.Length ? header[i] : "";
                var role = Guess(name, show);
                // só uma coluna por papel (exceto departamentos e ignorar)
                if (role is not ColumnRole.Department and not ColumnRole.Ignore && !used.Add(role))
                    role = ColumnRole.Department;
                if (role == ColumnRole.Department && name.Trim().Length == 0) role = ColumnRole.Ignore;
                cols.Add(new ColumnMap { Index = i, Header = name, Role = role });
            }
        }
        else
        {
            // sem cabeçalho: Hora | Duração | Momento | Orador | resto ignorado
            var defaults = new[] { ColumnRole.Start, ColumnRole.Duration, ColumnRole.Title, ColumnRole.Speaker };
            for (int i = 0; i < width; i++)
                cols.Add(new ColumnMap { Index = i, Header = $"#{i + 1}", Role = i < defaults.Length ? defaults[i] : ColumnRole.Notes });
        }
        return cols;
    }

    public static ImportResult Import(List<string[]> rows, Show show, List<ColumnMap> columns, bool hasHeader)
    {
        var result = new ImportResult();
        result.Columns.AddRange(columns);

        // departamentos para as colunas de departamento
        var deptForCol = new Dictionary<int, Department>();
        foreach (var col in columns.Where(c => c.Role == ColumnRole.Department))
        {
            var name = col.Header.Trim();
            if (name.Length == 0) continue;
            var d = show.FindDepartment(name) ?? result.NewDepartments.FirstOrDefault(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (d is null)
            {
                d = new Department { Name = name, Color = Department.Palette[(show.Departments.Count + result.NewDepartments.Count) % Department.Palette.Length] };
                result.NewDepartments.Add(d);
            }
            deptForCol[col.Index] = d;
        }

        int startNumber = 1;
        foreach (var c in show.Cues)
            if (int.TryParse(new string(c.Number.TakeWhile(char.IsDigit).ToArray()), out var n) && n >= startNumber) startNumber = n + 1;

        var body = hasHeader ? rows.Skip(1) : rows;
        int line = hasHeader ? 1 : 0;
        foreach (var row in body)
        {
            line++;
            string Get(ColumnRole role)
            {
                var col = columns.FirstOrDefault(c => c.Role == role);
                return col is not null && col.Index < row.Length ? row[col.Index] : "";
            }

            var cue = new Cue { Duration = TimeSpan.Zero };
            cue.Number = Get(ColumnRole.Number);
            cue.Title = Get(ColumnRole.Title);
            cue.Speaker = Get(ColumnRole.Speaker);
            cue.Notes = Get(ColumnRole.Notes);
            cue.Script = Get(ColumnRole.Script);

            var start = Get(ColumnRole.Start);
            if (start.Length > 0)
            {
                if (TableReader.TryExcelFraction(start, out var t) || TimeParse.TryClock(start, out t)) cue.PlannedStart = t;
                else result.Warnings.Add($"Linha {line}: hora \"{start}\" não reconhecida.");
            }

            var dur = Get(ColumnRole.Duration);
            if (dur.Length > 0)
            {
                // no Excel, uma duração formatada como hora vem como fração do dia (ex.: 0.0104 = 15 min)
                if (dur.Contains('.') && TableReader.TryExcelFraction(dur, out var df) && df < TimeSpan.FromHours(12)) cue.Duration = df;
                else if (TimeParse.TryDuration(dur, out var d)) cue.Duration = d;
                else result.Warnings.Add($"Linha {line}: duração \"{dur}\" não reconhecida.");
            }

            foreach (var (idx, dept) in deptForCol)
                if (idx < row.Length && row[idx].Length > 0) cue.Values[dept.Id] = row[idx];

            if (cue.Title.Length == 0 && cue.Speaker.Length == 0 && cue.Script.Length == 0 && cue.PlannedStart is null && cue.Values.Data.Count == 0)
                continue;

            if (cue.Number.Length == 0) cue.Number = (startNumber++).ToString();
            result.Cues.Add(cue);
        }

        // sem duração mas com horas: deduz pela hora da cue seguinte
        for (int i = 0; i < result.Cues.Count; i++)
        {
            var c = result.Cues[i];
            if (c.Duration > TimeSpan.Zero || c.PlannedStart is null) continue;
            var nextStart = result.Cues.Skip(i + 1).FirstOrDefault(x => x.PlannedStart is not null)?.PlannedStart;
            if (nextStart is { } ns && ns > c.PlannedStart) c.Duration = ns - c.PlannedStart.Value;
            else c.Duration = TimeSpan.FromMinutes(5);
        }
        foreach (var c in result.Cues.Where(c => c.Duration == TimeSpan.Zero)) c.Duration = TimeSpan.FromMinutes(5);

        return result;
    }
}
