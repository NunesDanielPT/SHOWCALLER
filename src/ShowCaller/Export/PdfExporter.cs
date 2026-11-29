using System.IO;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using ShowCaller.Core.Engine;
using ShowCaller.Core.Models;
using ShowCaller.Core.Util;

namespace ShowCaller.Export;

/// <summary>Folha de cues em PDF: uma por departamento, ou geral com todas as colunas.</summary>
internal static class PdfExporter
{
    public static string SafeFileName(string s)
    {
        foreach (var c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
        return s.Trim();
    }

    /// <summary>Cartões para os apresentadores: cada cue com número, momento, orador e o guião em letra grande.</summary>
    public static string ExportScript(Show show, string folder)
    {
        var file = Path.Combine(folder, SafeFileName($"{(show.Name.Length > 0 ? show.Name : "SHOWCALLER")} - {Loc.T("col.script").Replace("/", "-")}.pdf"));
        var cues = show.Cues.Where(c => c.Script.Trim().Length > 0 || c.Title.Length > 0).ToList();
        Document.Create(doc =>
        {
            doc.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(1.6f, Unit.Centimetre);
                page.DefaultTextStyle(t => t.FontSize(13).FontColor("#111111"));
                page.Header().PaddingBottom(8).Text(t =>
                {
                    t.Span(Loc.T("col.script").ToUpperInvariant() + "  ").FontSize(18).Bold().FontColor("#FF3B3B");
                    t.Span(show.Name).FontSize(13).SemiBold();
                });
                page.Content().Column(col =>
                {
                    foreach (var c in cues)
                    {
                        col.Item().ShowEntire().PaddingBottom(14).Border(1).BorderColor("#D5D9DF").Padding(12).Column(card =>
                        {
                            card.Item().Row(r =>
                            {
                                r.ConstantItem(60).Text(c.Number).FontSize(24).Bold();
                                r.RelativeItem().Column(h =>
                                {
                                    h.Item().Text(c.Title).FontSize(15).Bold();
                                    var meta = string.Join(" · ", new[] { c.Speaker, c.PlannedStartText, c.DurationText }.Where(x => x.Length > 0));
                                    h.Item().Text(meta).FontColor("#666666");
                                });
                            });
                            if (c.Script.Trim().Length > 0)
                                card.Item().PaddingTop(8).Text(c.Script).FontSize(17).LineHeight(1.35f);
                        });
                    }
                });
                page.Footer().AlignRight().Text(t =>
                {
                    t.DefaultTextStyle(x => x.FontSize(8).FontColor("#999999"));
                    t.CurrentPageNumber(); t.Span(" / "); t.TotalPages();
                });
            });
        }).GeneratePdf(file);
        return file;
    }

    /// <summary>Exporta. key = "all" ou id do departamento. Devolve o caminho do ficheiro.</summary>
    public static string Export(Show show, string key, string folder)
    {
        var dept = key == OutputKeys.All ? null : show.Departments.FirstOrDefault(d => d.Id == key);
        var deptName = dept?.Name ?? Loc.T("out.general");
        var file = Path.Combine(folder, SafeFileName($"{(show.Name.Length > 0 ? show.Name : "SHOWCALLER")} - {deptName}.pdf"));
        var accent = dept?.Color ?? "#222222";
        bool all = dept is null;
        var cues = show.Cues.ToList();
        var depts = show.Departments.ToList();

        Document.Create(doc =>
        {
            doc.Page(page =>
            {
                page.Size(all && depts.Count > 2 ? PageSizes.A4.Landscape() : PageSizes.A4);
                page.Margin(1.2f, Unit.Centimetre);
                page.DefaultTextStyle(t => t.FontSize(all ? 8.5f : 10).FontColor("#111111"));

                page.Header().PaddingBottom(10).Row(row =>
                {
                    row.ConstantItem(6).Background(accent);
                    row.RelativeItem().PaddingLeft(10).Column(col =>
                    {
                        col.Item().Text(deptName.ToUpperInvariant()).FontSize(20).Bold().FontColor(accent);
                        col.Item().Text(t =>
                        {
                            t.Span(show.Name).FontSize(12).SemiBold();
                            var extra = string.Join(" · ", new[] { show.Venue, show.Date?.ToString("dd/MM/yyyy") ?? "" }.Where(x => x.Length > 0));
                            if (extra.Length > 0) t.Span("   " + extra).FontSize(11).FontColor("#666666");
                        });
                    });
                    row.ConstantItem(120).AlignRight().AlignMiddle().Text("SHOWCALLER").FontSize(10).Bold().FontColor("#999999");
                });

                page.Content().Table(table =>
                {
                    table.ColumnsDefinition(c =>
                    {
                        c.ConstantColumn(34);  // cue
                        c.ConstantColumn(40);  // hora
                        c.ConstantColumn(42);  // duração
                        c.RelativeColumn(all ? 2.2f : 2.6f); // momento + orador
                        if (all) foreach (var _ in depts) c.RelativeColumn(1.6f);
                        else c.RelativeColumn(3.2f);
                        c.RelativeColumn(all ? 1.4f : 1.8f); // notas
                    });

                    table.Header(h =>
                    {
                        void H(string text, string? color = null) =>
                            h.Cell().Background(color ?? "#EDEFF2").BorderBottom(1).BorderColor("#C8CDD4").Padding(4)
                                .Text(text).Bold().FontSize(all ? 8 : 9).FontColor(color is null ? "#333333" : "#FFFFFF");
                        H(Loc.T("col.cue"));
                        H(Loc.T("col.start"));
                        H(Loc.T("col.duration"));
                        H(Loc.T("col.title") + " / " + Loc.T("col.speaker"));
                        if (all) foreach (var d in depts) H(d.Name, d.Color);
                        else H(deptName, accent);
                        H(Loc.T("col.notes"));
                    });

                    int i = 0;
                    foreach (var cue in cues)
                    {
                        var bg = i++ % 2 == 0 ? "#FFFFFF" : "#F6F7F9";
                        IContainer Cell(IContainer c) => c.Background(bg).BorderBottom(0.5f).BorderColor("#DDE1E6").PaddingVertical(4).PaddingHorizontal(4);

                        table.Cell().Element(Cell).Text(cue.Number).Bold().FontSize(all ? 10 : 12);
                        table.Cell().Element(Cell).Text(cue.PlannedStartText);
                        table.Cell().Element(Cell).Text(cue.DurationText);
                        table.Cell().Element(Cell).Column(col =>
                        {
                            col.Item().Text(cue.Title).SemiBold();
                            if (cue.Speaker.Length > 0) col.Item().Text(cue.Speaker).FontColor("#666666");
                        });
                        if (all)
                            foreach (var d in depts) table.Cell().Element(Cell).Text(cue.Values[d.Id]);
                        else
                            table.Cell().Element(Cell).Text(dept is null ? "" : cue.Values[dept.Id]).Bold();
                        table.Cell().Element(Cell).Text(cue.Notes).FontColor("#555555").Italic();
                    }
                });

                page.Footer().Row(r =>
                {
                    r.RelativeItem().Text($"SHOWCALLER · {DateTime.Now:dd/MM/yyyy HH:mm}").FontSize(8).FontColor("#999999");
                    r.RelativeItem().AlignRight().Text(t =>
                    {
                        t.DefaultTextStyle(x => x.FontSize(8).FontColor("#999999"));
                        t.CurrentPageNumber();
                        t.Span(" / ");
                        t.TotalPages();
                    });
                });
            });
        }).GeneratePdf(file);

        return file;
    }
}
