// Testes da lógica do SHOWCALLER (sem UI). Correr: dotnet run --project tests/ShowCaller.Tests [caminho.xlsx]
using System.Net.Sockets;
using ShowCaller.Core.Control;
using ShowCaller.Core.Engine;
using ShowCaller.Core.Import;
using ShowCaller.Core.Models;
using ShowCaller.Core.Util;
using ShowCaller.Core.Web;

int failed = 0, passed = 0;
void Check(bool ok, string name)
{
    if (ok) passed++; else { failed++; Console.WriteLine("FALHOU: " + name); }
}

// ---------- Tempo ----------
Check(TimeParse.TryClock("9:30", out var t1) && t1 == new TimeSpan(9, 30, 0), "clock 9:30");
Check(TimeParse.TryClock("9h30", out var t2) && t2 == new TimeSpan(9, 30, 0), "clock 9h30");
Check(TimeParse.TryClock("0930", out var t3) && t3 == new TimeSpan(9, 30, 0), "clock 0930");
Check(TimeParse.TryClock("14:05:10", out var t4) && t4 == new TimeSpan(14, 5, 10), "clock 14:05:10");
Check(!TimeParse.TryClock("25:00", out _), "clock 25:00 invalid");
Check(TimeParse.TryDuration("5", out var d1) && d1 == TimeSpan.FromMinutes(5), "dur 5");
Check(TimeParse.TryDuration("5:30", out var d2) && d2 == new TimeSpan(0, 5, 30), "dur 5:30");
Check(TimeParse.TryDuration("1:05:00", out var d3) && d3 == new TimeSpan(1, 5, 0), "dur 1:05:00");
Check(TimeParse.TryDuration("90s", out var d4) && d4 == TimeSpan.FromSeconds(90), "dur 90s");
Check(TimeParse.TryDuration("10min", out var d5) && d5 == TimeSpan.FromMinutes(10), "dur 10min");
Check(TimeParse.TryDuration("1h30", out var d6) && d6 == TimeSpan.FromMinutes(90), "dur 1h30");
Check(TimeParse.TryDuration("1h", out var d7) && d7 == TimeSpan.FromHours(1), "dur 1h");
Check(!TimeParse.TryDuration("abc", out _), "dur abc invalid");
Check(TimeFormat.Countdown(TimeSpan.FromSeconds(-12)) == "-00:12", "countdown negative");
Check(TimeFormat.Delta(TimeSpan.FromSeconds(250)) == "+04:10", "delta +");

// ---------- Motor ----------
var show = Show.CreateNew(false);
var cam = show.Departments[0];
for (int i = 0; i < 4; i++)
{
    var c = new Cue { Number = (17 + i).ToString(), Title = "Momento " + i, PlannedStart = new TimeSpan(9, 0, 0) + TimeSpan.FromMinutes(10 * i), Duration = TimeSpan.FromMinutes(10) };
    c.Values[cam.Id] = "Planos fechados " + i;
    show.Cues.Add(c);
}
var now = new DateTime(2026, 12, 1, 8, 50, 0);
var eng = new ShowEngine(show) { Clock = () => now };
eng.Update();
var snap = eng.Hub.Get(cam.Id);
Check(snap.Live is null && snap.Next?.Number == "17", "pre-show next = 17");
Check(show.Cues[0].ProjectedText == "09:00", "pre-show projected = planned 09:00");

now = new DateTime(2026, 12, 1, 9, 2, 0); // começa 2 min atrasado
eng.Go();
snap = eng.Hub.Get(cam.Id);
Check(snap.Live?.Number == "17" && snap.Live.Instruction == "Planos fechados 0", "live 17 with dept instruction");
Check(snap.Next?.Number == "18", "next 18");
Check(show.Cues[0].State == CueState.Live && show.Cues[1].State == CueState.Next, "states");
Check(snap.ShowDelay == "+02:00" && snap.ShowDelaySign == 1, "delay +02:00 got " + snap.ShowDelay);
Check(show.Cues[1].ProjectedText == "09:12", "projected next 09:12 got " + show.Cues[1].ProjectedText);

now = now.AddMinutes(9).AddSeconds(45);
eng.Tick();
snap = eng.Hub.Get(cam.Id);
Check(snap.Standby, "standby near end");
Check(snap.Remaining == "00:15", "remaining 00:15 got " + snap.Remaining);

now = now.AddMinutes(1); // passou do tempo
eng.Tick();
snap = eng.Hub.Get(OutputKeys.All);
Check(snap.Overrun && snap.Remaining.StartsWith('-'), "overrun");
Check(snap.Live!.Departments.Count == show.Departments.Count, "all view has every department");

eng.Go(); eng.Go(); eng.Go();
Check(eng.LiveCue?.Number == "20" && eng.NextCue is null, "last cue live");
eng.Go();
Check(eng.Ended && eng.Hub.Get(cam.Id).Ended, "ended");
eng.Back();
Check(eng.LiveCue?.Number == "20", "back from end");
Check(eng.GoToNumber("18") && eng.LiveCue?.Number == "18", "goto 18");
Check(eng.GoToNumber("19.0") && eng.LiveCue?.Number == "19", "goto 19.0 float");
show.Cues.RemoveAt(2); // apaga a cue no ar (19)
Check(eng.LiveCue?.Number == "20", "live cue deleted keeps position");
show.Cues[2].AutoFollow = true;
var liveStart = now;
now = now.AddMinutes(11);
eng.Tick();
Check(eng.Ended, "autofollow on last cue ends");
eng.Reset();
Check(eng.LiveIndex == -1 && !eng.Ended, "reset");

// ---------- Ficheiro ----------
var tmp = Path.Combine(Path.GetTempPath(), "sc_test.showcaller");
show.Save(tmp);
show.Save(tmp); // segunda gravação usa File.Replace
var loaded = Show.Load(tmp);
Check(loaded.Cues.Count == show.Cues.Count && loaded.Cues[0].Values[cam.Id] == "Planos fechados 0", "save/load values");
Check(loaded.Cues[0].PlannedStart == new TimeSpan(9, 0, 0) && loaded.Cues[0].Duration == TimeSpan.FromMinutes(10), "save/load times");

// ---------- Importação CSV / colar do Excel ----------
var csv = "Hora;Duração;Momento;Orador;Câmaras;Som;Iluminação\n09:00;10;Abertura de sessão;Dr. X;Plano geral;2 lapelas;Frontal\n09:10;;\"Keynote; parte 1\";Eng. Y;Fechados;Headset;\n09:45;15;Coffee break;;;;Ambiente\n";
var rows = TableReader.ReadDelimited(csv);
var target = Show.CreateNew(false);
var cols = ShowImporter.GuessColumns(rows, target, out var hasHeader);
Check(hasHeader, "csv header detected");
Check(cols[0].Role == ColumnRole.Start && cols[1].Role == ColumnRole.Duration && cols[2].Role == ColumnRole.Title && cols[3].Role == ColumnRole.Speaker, "csv roles");
Check(cols[4].Role == ColumnRole.Department && cols[6].Role == ColumnRole.Department, "csv dept roles");
var res = ShowImporter.Import(rows, target, cols, hasHeader);
Check(res.Cues.Count == 3, "csv 3 cues got " + res.Cues.Count);
Check(res.Cues[1].Title == "Keynote; parte 1", "quoted field");
Check(res.Cues[1].Duration == TimeSpan.FromMinutes(35), "duration deduced from next time got " + res.Cues[1].Duration);
Check(res.NewDepartments.Select(d => d.Name).SequenceEqual(new[] { "Iluminação" }), "new dept only Iluminação (Câmaras/Som exist) got " + string.Join(",", res.NewDepartments.Select(d => d.Name)));
var camT = target.FindDepartment("câmaras")!;
Check(res.Cues[0].Values[camT.Id] == "Plano geral", "dept value mapped to existing dept");
Check(res.Cues[0].Number == "1" && res.Cues[2].Number == "3", "auto numbering");

var csvScript = "Cue;Momento;Guião;Câmaras\n1;Abertura;\"Boa tarde a todos.\nSejam bem-vindos.\";Geral\n";
var rs = TableReader.ReadDelimited(csvScript);
var cs = ShowImporter.GuessColumns(rs, Show.CreateNew(false), out var hs);
Check(cs[2].Role == ColumnRole.Script, "script column detected");
var ress = ShowImporter.Import(rs, Show.CreateNew(false), cs, hs);
Check(ress.Cues[0].Script == "Boa tarde a todos.\nSejam bem-vindos.", "multi-line script imported");

var tsv = "9:00\tAbertura\t5\n9:05\tPainel\t30";
var r2 = TableReader.ReadDelimited(tsv);
var c2 = ShowImporter.GuessColumns(r2, target, out var h2);
Check(!h2, "tsv no header");

// ---------- XLSX ----------
if (args.Length > 0 && File.Exists(args[0]))
{
    var xr = TableReader.ReadFile(args[0]);
    var xc = ShowImporter.GuessColumns(xr, target, out var xh);
    var xres = ShowImporter.Import(xr, target, xc, xh);
    Check(xres.Cues.Count == 3, "xlsx 3 cues got " + xres.Cues.Count);
    Check(xres.Cues[0].PlannedStart == new TimeSpan(9, 0, 0), "xlsx time fraction got " + xres.Cues[0].PlannedStart);
    Check(xres.Cues[0].Duration == TimeSpan.FromMinutes(10), "xlsx duration minutes got " + xres.Cues[0].Duration);
    Check(xres.Cues[1].Duration == TimeSpan.FromMinutes(15), "xlsx duration as time got " + xres.Cues[1].Duration);
    Check(xres.Cues[2].Title == "Encerramento", "xlsx shared string");
    Console.WriteLine("xlsx: " + string.Join(" | ", xres.Cues.Select(c => $"{c.Number} {c.PlannedStartText} {c.DurationText} {c.Title}")));
}

// ---------- OSC ----------
var m = OscParser.Parse(OscParser.Encode("/showcaller/goto", 17));
Check(m.Count == 1 && OscCommands.Map(m[0]) is { Command: RemoteCommand.GoTo, Argument: "17" }, "osc goto int");
var mf = OscParser.Parse(OscParser.Encode("/showcaller/go", 0f));
Check(OscCommands.Map(mf[0]) is null, "osc release ignored");
var mg = OscParser.Parse(OscParser.Encode("/go"));
Check(OscCommands.Map(mg[0]) is { Command: RemoteCommand.Go }, "osc /go no args");
var ms = OscParser.Parse(OscParser.Encode("/showcaller/goto", "17.5"));
Check(OscCommands.Map(ms[0]) is { Argument: "17.5" }, "osc goto string");
Check(OscParser.Parse(new byte[] { 1, 2, 3 }).Count == 0, "osc garbage");

var osc = new OscServer();
RemoteAction? got = null;
osc.Command += a => got = a;
Check(osc.Start(18555), "osc start");
using (var udp = new UdpClient())
{
    var pkt = OscParser.Encode("/showcaller/go", 1);
    udp.Send(pkt, pkt.Length, "127.0.0.1", 18555);
}
for (int i = 0; i < 50 && got is null; i++) Thread.Sleep(20);
Check(got?.Command == RemoteCommand.Go, "osc over udp");
osc.Stop();

// ---------- Web ----------
eng.Hub.Labels = Loc.OutputLabels();
eng.GoTo(0);
var web = new WebServer(eng.Hub);
Check(await web.StartAsync(18556), "web start: " + web.LastError);
using (var http = new HttpClient())
{
    var page = await http.GetStringAsync("http://127.0.0.1:18556/d/" + cam.Id);
    Check(page.Contains("SHOWCALLER") && page.Contains("poll()"), "web view page");
    var json = await http.GetStringAsync("http://127.0.0.1:18556/api/state/" + cam.Id);
    Check(json.Contains("\"instruction\":\"Planos fechados 0\"") && json.Contains("\"onAir\""), "web state json");
    var byName = await http.GetStringAsync("http://127.0.0.1:18556/api/state/" + Uri.EscapeDataString(cam.Name));
    Check(byName.Contains("Planos fechados 0"), "web state by dept name");
    var depts = await http.GetStringAsync("http://127.0.0.1:18556/api/departments");
    Check(depts.Contains(cam.Name), "web departments");
    var post = await http.PostAsync("http://127.0.0.1:18556/api/cmd/go", null);
    Check((int)post.StatusCode == 403, "web control blocked by default");
    web.AllowRemoteControl = true;
    RemoteAction? webCmd = null;
    web.Command += a => webCmd = a;
    post = await http.PostAsync("http://127.0.0.1:18556/api/cmd/go", null);
    Check(post.IsSuccessStatusCode && webCmd?.Command == RemoteCommand.Go, "web control allowed");
    web.CallerPin = "4321";
    webCmd = null;
    post = await http.PostAsync("http://127.0.0.1:18556/api/cmd/go", null);
    Check((int)post.StatusCode == 401 && webCmd is null, "web control needs PIN");
    var req = new HttpRequestMessage(HttpMethod.Post, "http://127.0.0.1:18556/api/cmd/go");
    req.Headers.Add("X-Pin", "4321");
    post = await http.SendAsync(req);
    Check(post.IsSuccessStatusCode && webCmd?.Command == RemoteCommand.Go, "web control with PIN");
    var callerPage = await http.GetStringAsync("http://127.0.0.1:18556/caller");
    Check(callerPage.Contains("SHOW") && callerPage.Contains("/api/caller"), "caller page");
    var callerJson = await http.GetStringAsync("http://127.0.0.1:18556/api/caller");
    Check(callerJson.Contains("\"pinRequired\":true") && callerJson.Contains("\"script\""), "caller json");
    var deptJson = await http.GetStringAsync("http://127.0.0.1:18556/api/state/" + cam.Id);
    Check(deptJson.Contains("\"control\":false"), "department views never control");
}
await web.StopAsync();

// ---------- Atualizações ----------
using (var doc = System.Text.Json.JsonDocument.Parse("""{"tag_name":"v1.0.7","body":"notas","assets":[{"name":"SHOWCALLER-Setup-1.0.7.exe","browser_download_url":"https://x/y.exe"}]}"""))
{
    Check(UpdateChecker.Parse(doc.RootElement, new Version(1, 0, 6, 0)) is { InstallerName: "SHOWCALLER-Setup-1.0.7.exe" }, "update newer");
    Check(UpdateChecker.Parse(doc.RootElement, new Version(1, 0, 7, 0)) is null, "update same");
}

// ---------- Companion ----------
var cv = CompanionFeedback.Values(eng.Hub.Get(OutputKeys.All));
Check(cv.Count == CompanionFeedback.VariableNames.Length && cv.ContainsKey("sc_live_title"), "companion variables");
var cm = OscParser.Parse(OscParser.Encode("/custom-variable/sc_live_title/value", "Abertura de sessão"));
Check(cm[0].Address == "/custom-variable/sc_live_title/value" && (string)cm[0].Args[0] == "Abertura de sessão", "companion osc message");
using (var rx = new UdpClient(18557))
{
    var cf = new CompanionFeedback();
    cf.Start("127.0.0.1", 18557);
    cf.Update(eng.Hub.Get(OutputKeys.All));
    rx.Client.ReceiveTimeout = 2000;
    var ep = new System.Net.IPEndPoint(System.Net.IPAddress.Any, 0);
    var got1 = OscParser.Parse(rx.Receive(ref ep));
    Check(got1.Count == 1 && got1[0].Address.StartsWith("/custom-variable/sc_"), "companion feedback sent over udp");
    cf.Stop();
}

// ---------- MIDI ----------
var mb = new MidiBinding { Type = 0x90, Channel = 0, Data1 = 60 };
Check(mb.Matches(0x90, 60, 100) && !mb.Matches(0x90, 60, 0) && !mb.Matches(0x91, 60, 100), "midi binding");

// ---------- Google Sheets ----------
Check(SheetSync.ToCsvUrl("https://docs.google.com/spreadsheets/d/1AbC_d-9/edit#gid=123") == "https://docs.google.com/spreadsheets/d/1AbC_d-9/export?format=csv&gid=123", "sheets edit url");
Check(SheetSync.ToCsvUrl("https://docs.google.com/spreadsheets/d/1AbC/edit?usp=sharing") == "https://docs.google.com/spreadsheets/d/1AbC/export?format=csv", "sheets share url");
Check(SheetSync.ToCsvUrl("https://docs.google.com/spreadsheets/d/e/2PACX-1vX/pubhtml?gid=7&single=true") == "https://docs.google.com/spreadsheets/d/e/2PACX-1vX/pub?output=csv&gid=7", "sheets published url");
{
    var sh = Show.CreateNew(false);
    var v1 = TableReader.ReadDelimited("Cue,Hora,Duração,Momento,Câmaras,Guião\n1,09:00,10,Abertura,Geral,Olá\n2,09:10,20,Keynote,Fechados,\n3,09:30,5,Fecho,,Adeus");
    var r1 = SheetSync.Apply(sh, v1);
    Check(r1.Added == 3 && sh.Cues.Count == 3, "sync first load");
    var eng2 = new ShowEngine(sh);
    eng2.GoTo(1);
    var liveId = sh.Cues[1].Id;
    // a folha muda: cue 2 altera o texto, entra a 2.5, sai a 3, e a 1 passa para o fim
    var v2 = TableReader.ReadDelimited("Cue,Hora,Duração,Momento,Câmaras,Guião\n2,09:10,25,Keynote IA,Fechados + geral,\n2.5,09:35,5,Vídeo,,\n1,09:00,10,Abertura,Geral,Olá");
    var rs2 = SheetSync.Apply(sh, v2);
    Check(rs2.Added == 1 && rs2.Removed == 1 && rs2.Updated == 1, $"sync diff got +{rs2.Added} ~{rs2.Updated} -{rs2.Removed}");
    Check(string.Join(",", sh.Cues.Select(c => c.Number)) == "2,2.5,1", "sync order " + string.Join(",", sh.Cues.Select(c => c.Number)));
    Check(sh.Cues[0].Id == liveId && eng2.LiveCue?.Id == liveId && sh.Cues[0].Title == "Keynote IA", "live cue kept through sync");
    Check(sh.Cues[0].Values[sh.FindDepartment("Câmaras")!.Id] == "Fechados + geral" && sh.Cues[0].Duration == TimeSpan.FromMinutes(25), "sync updated values");
    var r3 = SheetSync.Apply(sh, v2);
    Check(!r3.Changed, "sync no change");
}

// ---------- Alterações ----------
var tracked = Show.CreateNew(false);
tracked.Cues.Add(new Cue { Number = "1", Duration = TimeSpan.FromMinutes(1) });
var trEng = new ShowEngine(tracked);
using (var tr = new ChangeTracker(tracked))
{
    int changes = 0;
    tr.Changed += () => changes++;
    trEng.Go(); trEng.Tick();
    Check(changes == 0, "engine state is not a user change");
    tracked.Cues[0].Title = "x";
    tracked.Cues[0].Values[tracked.Departments[0].Id] = "y";
    tracked.Cues.Add(new Cue());
    tracked.Cues[1].Speaker = "z";
    Check(changes == 4, "user changes tracked got " + changes);
}

Console.WriteLine($"{passed} OK, {failed} falharam");
return failed == 0 ? 0 : 1;
