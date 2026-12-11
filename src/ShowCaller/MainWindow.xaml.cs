using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using ShowCaller.Control;
using ShowCaller.Core.Control;
using ShowCaller.Core.Engine;
using ShowCaller.Core.Import;
using ShowCaller.Core.Models;
using ShowCaller.Core.Util;
using ShowCaller.Core.Web;
using ShowCaller.Dialogs;
using ShowCaller.Outputs;
using ShowModel = ShowCaller.Core.Models.Show;

namespace ShowCaller;

public partial class MainWindow : Window
{
    private Show _show;
    private readonly ShowEngine _engine;
    private readonly OutputManager _outputs;
    private readonly WebServer _web;
    private readonly OscServer _osc = new();
    private readonly MidiInput _midi = new();
    private readonly CompanionFeedback _companion = new();
    private readonly DispatcherTimer _timer;
    private ChangeTracker? _tracker;
    private string? _filePath;
    private bool _dirty;
    private DateTime _lastGo = DateTime.MinValue;
    private DateTime _lastAutosave = DateTime.Now;
    private volatile Action<int, int, int>? _midiListener;
    private long _lastSeq = -1;

    private static AppSettings S => App.Settings;

    public MainWindow()
    {
        InitializeComponent();

        _show = ShowModel.CreateNew(Loc.English);
        _engine = new ShowEngine(_show);
        ApplyEngineSettings();
        _engine.Hub.Labels = Loc.OutputLabels();
        _engine.CueChanged += OnCueChanged;

        _outputs = new OutputManager(_engine.Hub, Dispatcher);
        _web = new WebServer(_engine.Hub);
        _web.Command += a => Dispatcher.InvokeAsync(() => Execute(a));
        _osc.Command += a => Dispatcher.InvokeAsync(() => Execute(a));
        _midi.Message += OnMidi;

        AttachShow(_show);
        AddCue(select: false); // começa com uma cue vazia
        MarkClean();

        _timer = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(250) };
        _timer.Tick += (_, _) => OnTick();
        _timer.Start();

        PreviewKeyDown += OnPreviewKeyDown;
        Loaded += async (_, _) => await OnLoadedAsync();
        Closing += OnClosing;

        ShowNameBox.TextChanged += (_, _) => _show.Name = ShowNameBox.Text;
        VenueBox.TextChanged += (_, _) => _show.Venue = VenueBox.Text;
        DateBox.SelectedDateChanged += (_, _) => _show.Date = DateBox.SelectedDate;

        BuildRecentMenu();
        UpdateTitle();
        ApplyScriptPanel();
        CueGrid.SelectionChanged += (_, _) => UpdateScriptPanel();
        // linha vazia no fim da tabela: escrever nela cria logo a cue seguinte
        CueGrid.InitializingNewItem += OnNewCueRow;
    }

    private async Task OnLoadedAsync()
    {
        await StartServicesAsync();
        _outputs.Apply(S, _show);
        UpdateStatus();
        if (S.CheckUpdatesOnStartup)
        {
            await Task.Delay(1500);
            await CheckUpdatesAsync(manual: false);
        }
    }

    private void ApplyEngineSettings()
    {
        _engine.StandbySeconds = S.StandbySeconds;
        _engine.UpcomingCount = S.UpcomingCount;
    }

    // =====================================================================
    // Evento (ficheiro, colunas, alterações)
    // =====================================================================

    private void AttachShow(Show show)
    {
        _tracker?.Dispose();
        _show = show;
        _engine.Show = show;
        CueGrid.ItemsSource = show.Cues;
        _tracker = new ChangeTracker(show);
        _tracker.Changed += MarkDirty;

        _lastSheetSig = "";
        _lastSync = DateTime.MinValue;
        UpdateSheetStatus();
        ShowNameBox.Text = show.Name;
        VenueBox.Text = show.Venue;
        DateBox.SelectedDate = show.Date;
        BuildColumns();
        if (IsLoaded) _outputs.Apply(S, show);
        _engine.Update();
        UpdateLivePanel();
    }

    private void MarkDirty()
    {
        if (_dirty) return;
        _dirty = true;
        UpdateTitle();
    }

    private void MarkClean()
    {
        _dirty = false;
        UpdateTitle();
    }

    private void UpdateTitle()
    {
        var name = _filePath is null ? (Loc.English ? "Untitled" : "Sem título") : Path.GetFileName(_filePath);
        Title = $"SHOWCALLER — {name}{(_dirty ? " *" : "")}";
    }

    private Style? _wrapStyle, _editStyle, _dimStyle, _boldStyle, _deltaStyle, _scriptStyle, _scriptEditStyle;

    private void BuildStyles()
    {
        if (_wrapStyle is not null) return;
        _wrapStyle = new Style(typeof(TextBlock));
        _wrapStyle.Setters.Add(new Setter(TextBlock.TextWrappingProperty, TextWrapping.Wrap));
        _wrapStyle.Setters.Add(new Setter(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center));
        // linhas da tabela nunca ficam gigantes: texto longo é cortado com "…" (vê-se tudo ao editar)
        _wrapStyle.Setters.Add(new Setter(TextBlock.MaxHeightProperty, 80.0));
        _wrapStyle.Setters.Add(new Setter(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis));

        _editStyle = new Style(typeof(TextBox));
        _editStyle.Setters.Add(new Setter(TextBox.BackgroundProperty, FindResource("Panel2")));
        _editStyle.Setters.Add(new Setter(TextBox.ForegroundProperty, FindResource("Text")));
        _editStyle.Setters.Add(new Setter(TextBox.CaretBrushProperty, FindResource("Text")));
        _editStyle.Setters.Add(new Setter(TextBox.BorderThicknessProperty, new Thickness(0)));
        _editStyle.Setters.Add(new Setter(TextBox.PaddingProperty, new Thickness(0)));
        _editStyle.Setters.Add(new Setter(TextBox.TextWrappingProperty, TextWrapping.Wrap));

        // guião: mostra até 3 linhas na tabela; ao editar, Enter muda de linha (sai com Tab ou clicando fora)
        _scriptStyle = new Style(typeof(TextBlock), _wrapStyle);
        _scriptStyle.Setters.Add(new Setter(TextBlock.MaxHeightProperty, 62.0));
        _scriptStyle.Setters.Add(new Setter(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis));
        _scriptStyle.Setters.Add(new Setter(TextBlock.FontStyleProperty, FontStyles.Italic));
        _scriptEditStyle = new Style(typeof(TextBox), _editStyle);
        _scriptEditStyle.Setters.Add(new Setter(TextBox.AcceptsReturnProperty, true));
        _scriptEditStyle.Setters.Add(new Setter(TextBox.MinHeightProperty, 80.0));
        _scriptEditStyle.Setters.Add(new Setter(TextBox.MaxHeightProperty, 240.0));
        _scriptEditStyle.Setters.Add(new Setter(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Auto));

        _dimStyle = new Style(typeof(TextBlock), _wrapStyle);
        _dimStyle.Setters.Add(new Setter(TextBlock.ForegroundProperty, FindResource("Dim")));

        _boldStyle = new Style(typeof(TextBlock), _wrapStyle);
        _boldStyle.Setters.Add(new Setter(TextBlock.FontWeightProperty, FontWeights.Black));
        _boldStyle.Setters.Add(new Setter(TextBlock.FontSizeProperty, 16.0));

        _deltaStyle = new Style(typeof(TextBlock), _wrapStyle);
        _deltaStyle.Setters.Add(new Setter(TextBlock.FontFamilyProperty, new FontFamily("Consolas")));
        _deltaStyle.Setters.Add(new Setter(TextBlock.TextWrappingProperty, TextWrapping.NoWrap));
        var late = new DataTrigger { Binding = new Binding(nameof(Cue.DeltaSign)), Value = 1 };
        late.Setters.Add(new Setter(TextBlock.ForegroundProperty, FindResource("Live")));
        var early = new DataTrigger { Binding = new Binding(nameof(Cue.DeltaSign)), Value = -1 };
        early.Setters.Add(new Setter(TextBlock.ForegroundProperty, FindResource("Ok")));
        _deltaStyle.Triggers.Add(late);
        _deltaStyle.Triggers.Add(early);
    }

    private DataGridTextColumn TextCol(object header, string path, double width, GridUnitType unit = GridUnitType.Pixel,
        bool readOnly = false, Style? style = null)
    {
        return new DataGridTextColumn
        {
            Header = header,
            Binding = new Binding(path) { Mode = readOnly ? BindingMode.OneWay : BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.LostFocus },
            Width = new DataGridLength(width, unit == GridUnitType.Star ? DataGridLengthUnitType.Star : DataGridLengthUnitType.Pixel),
            MinWidth = unit == GridUnitType.Star ? 110 : width, // colunas não encolhem até ficarem ilegíveis
            IsReadOnly = readOnly,
            ElementStyle = style ?? _wrapStyle,
            EditingElementStyle = _editStyle,
        };
    }

    /// <summary>Colunas fixas + uma coluna por departamento.</summary>
    private void BuildColumns()
    {
        BuildStyles();
        var cols = CueGrid.Columns;
        cols.Clear();
        cols.Add(WithConverter(TextCol("", nameof(Cue.State), 30, readOnly: true, style: _boldStyle)));
        cols.Add(TextCol(Loc.T("col.cue"), nameof(Cue.Number), 60, style: _boldStyle));
        cols.Add(TextCol(Loc.T("col.start"), nameof(Cue.PlannedStartText), 64));
        cols.Add(TextCol(Loc.T("col.projected"), nameof(Cue.ProjectedText), 72, readOnly: true, style: _dimStyle));
        cols.Add(TextCol("Δ", nameof(Cue.DeltaText), 84, readOnly: true, style: _deltaStyle));
        cols.Add(TextCol(Loc.T("col.duration"), nameof(Cue.DurationText), 72));
        var titleCol = TextCol(Loc.T("col.title"), nameof(Cue.Title), 2.2, GridUnitType.Star);
        titleCol.MinWidth = 180;
        cols.Add(titleCol);
        var speakerCol = TextCol(Loc.T("col.speaker"), nameof(Cue.Speaker), 1.1, GridUnitType.Star);
        speakerCol.MinWidth = 120;
        cols.Add(speakerCol);
        var scriptCol = TextCol(Loc.T("col.script"), nameof(Cue.Script), 1.8, GridUnitType.Star, style: _scriptStyle);
        scriptCol.MinWidth = 160;
        scriptCol.EditingElementStyle = _scriptEditStyle;
        cols.Add(scriptCol);

        foreach (var d in _show.Departments)
        {
            var header = new StackPanel { Orientation = Orientation.Horizontal };
            header.Children.Add(new Border
            {
                Width = 10, Height = 10, CornerRadius = new CornerRadius(5), Margin = new Thickness(0, 0, 6, 0),
                Background = DeptView.BrushFrom(d.Color, Brushes.Gray), VerticalAlignment = VerticalAlignment.Center,
            });
            header.Children.Add(new TextBlock { Text = d.Name, Foreground = (Brush)FindResource("Text") });
            var col = TextCol(header, $"Values[{d.Id}]", 1.5, GridUnitType.Star);
            col.MinWidth = 110;
            cols.Add(col);
        }

        cols.Add(TextCol(Loc.T("col.notes"), nameof(Cue.Notes), 1.2, GridUnitType.Star, style: _dimStyle));
        cols.Add(new DataGridCheckBoxColumn
        {
            Header = Loc.T("col.auto"),
            Binding = new Binding(nameof(Cue.AutoFollow)) { UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged },
            Width = new DataGridLength(48),
        });
    }

    private static DataGridTextColumn WithConverter(DataGridTextColumn c)
    {
        if (c.Binding is Binding b) b.Converter = new StateGlyphConverter();
        return c;
    }

    // ---------- Ficheiros ----------

    private bool ConfirmDiscard()
    {
        if (!_dirty) return true;
        var r = Ui.Ask(this, Loc.T("dlg.unsaved"), MessageBoxButton.YesNoCancel);
        if (r == MessageBoxResult.Cancel) return false;
        if (r == MessageBoxResult.Yes) return Save();
        return true;
    }

    private void New_Click(object sender, RoutedEventArgs e)
    {
        if (!ConfirmDiscard()) return;
        _filePath = null;
        AttachShow(ShowModel.CreateNew(Loc.English));
        AddCue(select: false);
        MarkClean();
    }

    private void Open_Click(object sender, RoutedEventArgs e)
    {
        if (!ConfirmDiscard()) return;
        var dlg = new OpenFileDialog { Filter = Loc.T("dlg.filter") };
        if (dlg.ShowDialog(this) == true) OpenFile(dlg.FileName, skipConfirm: true);
    }

    public void OpenFile(string path, bool skipConfirm = false)
    {
        if (!skipConfirm && !ConfirmDiscard()) return;
        try
        {
            var load = path;
            var auto = AutosavePath(path);
            if (File.Exists(auto) && File.GetLastWriteTime(auto) > File.GetLastWriteTime(path).AddSeconds(5)
                && Ui.Ask(this, Loc.T("dlg.recover")) == MessageBoxResult.Yes)
                load = auto;

            var show = ShowModel.Load(load);
            _filePath = path;
            AttachShow(show);
            if (load == path) MarkClean(); else MarkDirty();
            S.AddRecent(path); S.Save();
            BuildRecentMenu();
            ShowStatus(Path.GetFileName(path));
        }
        catch (Exception ex)
        {
            App.Log("OPEN", ex);
            Ui.Error(this, string.Format(Loc.T("dlg.openFailed"), ex.Message));
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e) => Save();
    private void SaveAs_Click(object sender, RoutedEventArgs e) => SaveAs();

    private bool Save()
    {
        if (_filePath is null) return SaveAs();
        CommitGridEdits();
        try
        {
            _show.Save(_filePath);
            MarkClean();
            TryDelete(AutosavePath(_filePath));
            ShowStatus(Loc.T("status.saved"));
            return true;
        }
        catch (Exception ex)
        {
            App.Log("SAVE", ex);
            Ui.Error(this, string.Format(Loc.T("dlg.saveFailed"), ex.Message));
            return false;
        }
    }

    private bool SaveAs()
    {
        CommitGridEdits();
        var dlg = new SaveFileDialog
        {
            Filter = Loc.T("dlg.filter"),
            FileName = PdfExportName(_show.Name.Length > 0 ? _show.Name : "evento") + ".showcaller",
        };
        if (dlg.ShowDialog(this) != true) return false;
        _filePath = dlg.FileName;
        S.AddRecent(_filePath); S.Save();
        BuildRecentMenu();
        return Save();
    }

    private static string PdfExportName(string s) => ShowCaller.Export.PdfExporter.SafeFileName(s);

    private void BuildRecentMenu()
    {
        RecentMenu.Items.Clear();
        foreach (var p in S.RecentFiles.Where(File.Exists))
        {
            var item = new MenuItem { Header = p.Replace("_", "__") };
            var path = p;
            item.Click += (_, _) => OpenFile(path);
            RecentMenu.Items.Add(item);
        }
        RecentMenu.IsEnabled = RecentMenu.Items.Count > 0;
    }

    private static string AutosavePath(string? file)
    {
        var key = file ?? "untitled";
        uint h = 2166136261;
        foreach (var ch in key.ToLowerInvariant()) { h ^= ch; h *= 16777619; }
        var name = file is null ? "sem-titulo" : Path.GetFileNameWithoutExtension(file);
        return Path.Combine(AppSettings.Folder, "autosave", $"{PdfExportName(name)}-{h:x8}.showcaller");
    }

    private void Autosave()
    {
        if (!_dirty || S.AutosaveMinutes <= 0) return;
        if ((DateTime.Now - _lastAutosave).TotalMinutes < S.AutosaveMinutes) return;
        _lastAutosave = DateTime.Now;
        try
        {
            var p = AutosavePath(_filePath);
            Directory.CreateDirectory(Path.GetDirectoryName(p)!);
            _show.Save(p);
            ShowStatus(Loc.T("status.autosaved"));
        }
        catch (Exception ex) { App.Log("AUTOSAVE", ex); }
    }

    private static void TryDelete(string p)
    {
        try { if (File.Exists(p)) File.Delete(p); if (File.Exists(p + ".bak")) File.Delete(p + ".bak"); } catch { }
    }

    private void Exit_Click(object sender, RoutedEventArgs e) => Close();

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_engine.LiveCue is not null && Ui.Ask(this, Loc.T("dlg.exitLive")) != MessageBoxResult.Yes) { e.Cancel = true; return; }
        if (!ConfirmDiscard()) { e.Cancel = true; return; }
        _timer.Stop();
        try { _outputs.Dispose(); } catch { }
        try { _osc.Dispose(); } catch { }
        try { _midi.Dispose(); } catch { }
        try { _companion.Dispose(); } catch { }
        try { _web.StopAsync().Wait(2000); } catch { }
        S.Save();
    }

    // ---------- Importar / colar ----------

    private void Import_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = Loc.T("dlg.importFilter") };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            ImportRows(TableReader.ReadFile(dlg.FileName));
        }
        catch (Exception ex)
        {
            App.Log("IMPORT", ex);
            Ui.Error(this, string.Format(Loc.T("dlg.openFailed"), ex.Message));
        }
    }

    private void Paste_Click(object sender, RoutedEventArgs e)
    {
        string text = "";
        try { text = Clipboard.ContainsText() ? Clipboard.GetText() : ""; } catch { }
        if (text.Trim().Length == 0) { Ui.Info(this, Loc.T("dlg.clipboardEmpty")); return; }
        ImportRows(TableReader.ReadDelimited(text));
    }

    private void ImportRows(List<string[]> rows)
    {
        CommitGridEdits();
        var res = ImportWindow.Show(this, _show, rows);
        if (res is null) return;
        if (res.Cues.Count == 0) { Ui.Info(this, Loc.T("dlg.importEmpty")); return; }

        bool hasContent = _show.Cues.Any(c => c.Title.Length > 0 || c.Values.Data.Count > 0);
        if (hasContent)
        {
            var r = Ui.Ask(this, Loc.T("dlg.replaceOrAppend"), MessageBoxButton.YesNoCancel);
            if (r == MessageBoxResult.Cancel) return;
            if (r == MessageBoxResult.Yes) { _engine.Reset(); _show.Cues.Clear(); }
        }
        else _show.Cues.Clear();

        foreach (var d in res.NewDepartments) _show.Departments.Add(d);
        // números repetidos ao acrescentar: renumera só os importados
        var existing = new HashSet<string>(_show.Cues.Select(c => c.Number), StringComparer.OrdinalIgnoreCase);
        foreach (var c in res.Cues)
        {
            if (existing.Contains(c.Number)) c.Number = _show.NextCueNumber();
            existing.Add(c.Number);
            _show.Cues.Add(c);
        }
        BuildColumns();
        _outputs.Apply(S, _show);
        var msg = string.Format(Loc.T("dlg.importDone"), res.Cues.Count);
        if (res.NewDepartments.Count > 0) msg += "\n" + string.Format(Loc.T("dlg.importNewDepts"), string.Join(", ", res.NewDepartments.Select(d => d.Name)));
        if (res.Warnings.Count > 0) msg += "\n\n" + string.Join("\n", res.Warnings.Take(10));
        Ui.Info(this, msg);
    }

    private void ExportPdf_Click(object sender, RoutedEventArgs e)
    {
        CommitGridEdits();
        ExportWindow.Show(this, _show, S.LastExportFolder);
    }

    // =====================================================================
    // Edição de cues
    // =====================================================================

    private void CommitGridEdits()
    {
        try
        {
            CueGrid.CommitEdit(DataGridEditingUnit.Cell, true);
            CueGrid.CommitEdit(DataGridEditingUnit.Row, true);
        }
        catch { }
    }

    private List<Cue> SelectedCues() =>
        CueGrid.SelectedItems.OfType<Cue>().OrderBy(c => _show.Cues.IndexOf(c)).ToList();

    private Cue NewCueAfter(Cue? reference)
    {
        var c = new Cue { Number = _show.NextCueNumber() };
        if (reference is not null)
        {
            c.Duration = reference.Duration;
            if (reference.PlannedStart is { } ps) c.PlannedStart = ps + reference.Duration;
        }
        return c;
    }

    private void AddCue(bool select = true)
    {
        CommitGridEdits();
        var sel = SelectedCues().LastOrDefault();
        var last = sel ?? _show.Cues.LastOrDefault();
        var c = NewCueAfter(last);
        int idx = sel is null ? _show.Cues.Count : _show.Cues.IndexOf(sel) + 1;
        _show.Cues.Insert(idx, c);
        if (select) SelectAndEdit(c, 6);
    }

    private void SelectAndEdit(Cue c, int column)
    {
        CueGrid.SelectedItem = c;
        CueGrid.ScrollIntoView(c);
        Dispatcher.InvokeAsync(() =>
        {
            try
            {
                if (column < CueGrid.Columns.Count)
                {
                    CueGrid.CurrentCell = new DataGridCellInfo(c, CueGrid.Columns[column]);
                    CueGrid.Focus();
                    CueGrid.BeginEdit();
                }
            }
            catch { }
        }, DispatcherPriority.Background);
    }

    private void AddCue_Click(object sender, RoutedEventArgs e) => AddCue();

    /// <summary>Nova cue criada na linha vazia do fim: número seguinte, hora e duração a partir da anterior.</summary>
    private void OnNewCueRow(object? sender, InitializingNewItemEventArgs e)
    {
        if (e.NewItem is not Cue c) return;
        var prev = _show.Cues.LastOrDefault(x => !ReferenceEquals(x, c));
        c.Number = _show.NextCueNumber();
        if (prev is not null)
        {
            c.Duration = prev.Duration;
            if (prev.PlannedStart is { } ps) c.PlannedStart = ps + prev.Duration;
        }
    }

    private void InsertCue_Click(object sender, RoutedEventArgs e)
    {
        CommitGridEdits();
        var sel = SelectedCues().FirstOrDefault();
        int idx = sel is null ? 0 : _show.Cues.IndexOf(sel);
        var prev = idx > 0 ? _show.Cues[idx - 1] : null;
        var c = NewCueAfter(prev);
        if (prev is null && sel?.PlannedStart is { } ps) c.PlannedStart = ps;
        _show.Cues.Insert(idx, c);
        SelectAndEdit(c, 6);
    }

    private void DupCue_Click(object sender, RoutedEventArgs e)
    {
        CommitGridEdits();
        var sel = SelectedCues();
        if (sel.Count == 0) return;
        int idx = _show.Cues.IndexOf(sel[^1]) + 1;
        Cue? lastNew = null;
        foreach (var c in sel)
        {
            var copy = c.Clone();
            copy.Number = _show.NextCueNumber();
            _show.Cues.Insert(idx++, copy);
            lastNew = copy;
        }
        if (lastNew is not null) { CueGrid.SelectedItem = lastNew; CueGrid.ScrollIntoView(lastNew); }
    }

    private void DelCue_Click(object sender, RoutedEventArgs e)
    {
        CommitGridEdits();
        var sel = SelectedCues();
        if (sel.Count == 0) return;
        var label = sel.Count == 1 ? sel[0].Number + " " + sel[0].Title : $"{sel.Count}";
        if (Ui.Ask(this, string.Format(Loc.T("dlg.deleteCue"), label.Trim())) != MessageBoxResult.Yes) return;
        int first = _show.Cues.IndexOf(sel[0]);
        foreach (var c in sel) _show.Cues.Remove(c);
        if (_show.Cues.Count > 0) CueGrid.SelectedItem = _show.Cues[Math.Clamp(first, 0, _show.Cues.Count - 1)];
        _engine.Update();
    }

    private void Move(int dir)
    {
        CommitGridEdits();
        var sel = SelectedCues();
        if (sel.Count == 0) return;
        var ordered = dir < 0 ? sel : Enumerable.Reverse(sel).ToList();
        foreach (var c in ordered)
        {
            int i = _show.Cues.IndexOf(c);
            int j = i + dir;
            if (j < 0 || j >= _show.Cues.Count || sel.Contains(_show.Cues[j])) continue;
            _show.Cues.Move(i, j);
        }
        CueGrid.SelectedItems.Clear();
        foreach (var c in sel) CueGrid.SelectedItems.Add(c);
        CueGrid.ScrollIntoView(sel[0]);
        _engine.Update();
    }

    private void Up_Click(object sender, RoutedEventArgs e) => Move(-1);
    private void Down_Click(object sender, RoutedEventArgs e) => Move(1);

    private void Renumber_Click(object sender, RoutedEventArgs e)
    {
        CommitGridEdits();
        for (int i = 0; i < _show.Cues.Count; i++) _show.Cues[i].Number = (i + 1).ToString();
    }

    private void Depts_Click(object sender, RoutedEventArgs e)
    {
        CommitGridEdits();
        if (DepartmentsWindow.Show(this, _show))
        {
            BuildColumns();
            _outputs.Apply(S, _show);
            _engine.Update();
        }
    }

    // =====================================================================
    // Espetáculo ao vivo
    // =====================================================================

    private void Go()
    {
        var now = DateTime.UtcNow;
        if ((now - _lastGo).TotalMilliseconds < S.GoDebounceMs) return; // evita GO duplo acidental
        _lastGo = now;
        CommitGridEdits();
        _engine.Go();
    }

    private void Back()
    {
        CommitGridEdits();
        _engine.Back();
    }

    private void GotoSelected()
    {
        var c = SelectedCues().FirstOrDefault();
        if (c is null) return;
        CommitGridEdits();
        _engine.GoTo(_show.Cues.IndexOf(c));
    }

    private void Go_Click(object sender, RoutedEventArgs e) => Go();
    private void Back_Click(object sender, RoutedEventArgs e) => Back();
    private void GotoSel_Click(object sender, RoutedEventArgs e) => GotoSelected();
    private void Restart_Click(object sender, RoutedEventArgs e) => _engine.RestartLiveTimer();
    private void Reset_Click(object sender, RoutedEventArgs e) => _engine.Reset();

    private void Execute(RemoteAction a)
    {
        switch (a.Command)
        {
            case RemoteCommand.Go: Go(); break;
            case RemoteCommand.Back: Back(); break;
            case RemoteCommand.Reset: _engine.Reset(); break;
            case RemoteCommand.RestartTimer: _engine.RestartLiveTimer(); break;
            case RemoteCommand.GoTo:
                if (a.Argument is { } n && !_engine.GoToNumber(n)) ShowStatus($"{a.Source}: cue {n} ?");
                break;
        }
        if (a.Source.Length > 0 && a.Command != RemoteCommand.GoTo) ShowStatus($"{a.Source}: {a.Command}");
    }

    private void OnMidi(int status, int d1, int d2)
    {
        var listener = _midiListener;
        if (listener is not null) { listener(status, d1, d2); return; }
        if (S.MidiGo?.Matches(status, d1, d2) == true) Dispatcher.InvokeAsync(() => Execute(new RemoteAction(RemoteCommand.Go, Source: "MIDI")));
        else if (S.MidiBack?.Matches(status, d1, d2) == true) Dispatcher.InvokeAsync(() => Execute(new RemoteAction(RemoteCommand.Back, Source: "MIDI")));
    }

    private void OnCueChanged()
    {
        UpdateLivePanel();
        if (_engine.LiveCue is { } c)
        {
            try { CueGrid.ScrollIntoView(c); } catch { }
        }
    }

    private void OnTick()
    {
        try
        {
            _engine.Tick();
            UpdateLivePanel();
            if (_companion.IsRunning) _companion.Update(_engine.Hub.Get(OutputKeys.All));
            if (_show.Source is not null && _show.SyncSeconds > 0 && !_syncing
                && (DateTime.UtcNow - _lastSync).TotalSeconds >= _show.SyncSeconds)
                _ = SyncSheetAsync(manual: false);
            Autosave();
        }
        catch (Exception ex) { App.Log("TICK", ex); }
    }

    private void UpdateLivePanel()
    {
        var s = _engine.Hub.Get(OutputKeys.All);
        var live = s.Live;
        LiveNum.Text = live?.Number is { Length: > 0 } n ? n : "—";
        LiveTitle.Text = live?.Title ?? (s.Ended ? Loc.T("live.ended") : Loc.T("live.notStarted"));
        LiveSpeaker.Text = live?.Speaker ?? "";

        var next = s.Next;
        NextLabel.Text = s.Standby ? "STANDBY" : Loc.T("live.next");
        NextBox.BorderBrush = (Brush)FindResource(s.Standby ? "Live" : "Next");
        NextNum.Text = next?.Number is { Length: > 0 } nn ? nn : "—";
        NextTitle.Text = next?.Title ?? "";
        NextWhen.Text = next is null ? "" : $"{Loc.T("out.at")} {next.ProjectedText}" + (next.PlannedText.Length > 0 ? $" · {Loc.T("out.planned")} {next.PlannedText}" : "");

        RemainingText.Text = live is null ? "--:--" : s.Remaining;
        RemainingText.Foreground = (Brush)FindResource(s.Overrun ? "Live" : s.Standby ? "Next" : "Text");
        ProgressScale.ScaleX = s.Progress;
        ProgressFill.Background = (Brush)FindResource(s.Overrun ? "Live" : "Ok");
        ElapsedText.Text = live is null ? "" : $"{Loc.T("live.elapsed")} {s.Elapsed} / {live.DurationText}";
        ClockText.Text = s.Clock;
        DelayText.Text = s.ShowDelay.Length > 0 ? $"{Loc.T("live.delay")} {s.ShowDelay}" : "";
        DelayText.Foreground = (Brush)FindResource(s.ShowDelaySign > 0 ? "Live" : s.ShowDelaySign < 0 ? "Ok" : "Dim");

        UpdateScriptPanel();

        if (s.GoSequence != _lastSeq)
        {
            _lastSeq = s.GoSequence;
            ScriptScroll.ScrollToTop();
            GoButton.Content = next is null && live is not null ? (Loc.English ? "END ■" : "FIM ■") : "GO ▶";
        }
    }

    // ---------- Teclado ----------

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        var key = Shortcuts.RealKey(e);
        var mods = Keyboard.Modifiers;
        bool typing = Keyboard.FocusedElement is TextBox or ComboBox or DatePicker || IsInside<TextBox>(Keyboard.FocusedElement as DependencyObject);
        bool fKey = key is >= Key.F1 and <= Key.F24;

        // atalhos de ficheiro/edição (funcionam sempre)
        if (mods == ModifierKeys.Control)
        {
            switch (key)
            {
                case Key.N: New_Click(this, e); e.Handled = true; return;
                case Key.O: Open_Click(this, e); e.Handled = true; return;
                case Key.S: Save(); e.Handled = true; return;
                case Key.I: Import_Click(this, e); e.Handled = true; return;
                case Key.P: ExportPdf_Click(this, e); e.Handled = true; return;
                case Key.Return when !typing: AddCue(); e.Handled = true; return;
                case Key.D when !typing: DupCue_Click(this, e); e.Handled = true; return;
                case Key.Up when !typing: Move(-1); e.Handled = true; return;
                case Key.Down when !typing: Move(1); e.Handled = true; return;
            }
        }
        if (mods == (ModifierKeys.Control | ModifierKeys.Shift))
        {
            switch (key)
            {
                case Key.S: SaveAs(); e.Handled = true; return;
                case Key.V: Paste_Click(this, e); e.Handled = true; return;
                case Key.Return when !typing: InsertCue_Click(this, e); e.Handled = true; return;
            }
        }
        if (key == Key.F5 && mods == ModifierKeys.None)
        {
            _ = SyncSheetAsync(manual: true); e.Handled = true; return;
        }
        if (key == Key.Delete && mods == ModifierKeys.None && !typing && CueGrid.IsKeyboardFocusWithin)
        {
            DelCue_Click(this, e); e.Handled = true; return;
        }

        // atalhos de espetáculo: ao escrever numa célula só valem os que usam Ctrl/Alt ou teclas F
        if (typing && !fKey && (mods & (ModifierKeys.Control | ModifierKeys.Alt)) == 0) return;
        foreach (var (name, gesture) in S.Shortcuts)
        {
            if (!Shortcuts.Matches(gesture, key, mods)) continue;
            e.Handled = true;
            switch (name)
            {
                case "go": Go(); break;
                case "back": Back(); break;
                case "gotoSel": GotoSelected(); break;
                case "restart": _engine.RestartLiveTimer(); break;
                case "toggleOutputs": ToggleOutputs(); break;
            }
            return;
        }
    }

    private static bool IsInside<T>(DependencyObject? d) where T : DependencyObject
    {
        while (d is not null)
        {
            if (d is T) return true;
            d = d is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
        }
        return false;
    }

    // =====================================================================
    // Saídas, rede, MIDI
    // =====================================================================

    private void Outputs_Click(object sender, RoutedEventArgs e) => OpenOutputs();

    private void OpenOutputs()
    {
        if (OutputsWindow.Show(this, S, _show))
        {
            _outputs.Apply(S, _show);
            UpdateStatus();
        }
    }

    private void ToggleOutputs_Click(object sender, RoutedEventArgs e) => ToggleOutputs();

    private void ToggleOutputs()
    {
        S.OutputsOn = !S.OutputsOn;
        S.Save();
        _outputs.Apply(S, _show);
        UpdateStatus();
    }

    private void NdiAll_Click(object sender, RoutedEventArgs e)
    {
        var names = new List<string> { OutputKeys.All };
        names.AddRange(_show.Departments.Select(d => d.Name));
        foreach (var n in names)
            if (!S.Outputs.Any(o => o.Kind == OutputKind.Ndi && string.Equals(o.Department, n, StringComparison.OrdinalIgnoreCase)))
                S.Outputs.Add(new OutputConfig { Kind = OutputKind.Ndi, Department = n });
        S.OutputsOn = true;
        S.Save();
        _outputs.Apply(S, _show);
        UpdateStatus();
        if (!Ndi.Available) Ui.Error(this, Loc.T("out.ndiInfo") + "\nhttps://ndi.video/tools/");
    }

    private string WebUrl()
    {
        var ip = S.NetworkAddress.Length > 0 ? S.NetworkAddress
            : WebServer.LocalAddresses().Select(a => a.Address).FirstOrDefault() ?? "localhost";
        return $"http://{ip}:{S.WebPort}/";
    }

    private void OpenWeb_Click(object sender, RoutedEventArgs e) => OpenUrl(WebUrl());
    private void OpenCaller_Click(object sender, RoutedEventArgs e) => OpenUrl(WebUrl() + "caller");

    // ---------- Guião ao lado da tabela ----------

    private string _scriptShownKey = "";

    private void UpdateScriptPanel()
    {
        if (ScriptPanel.Visibility != Visibility.Visible) return;
        // durante o espetáculo: cue no ar; antes de começar: a selecionada (ou a primeira)
        var cue = _engine.LiveCue ?? SelectedCues().FirstOrDefault() ?? _engine.NextCue;
        var next = cue is null ? null : _show.Cues.ElementAtOrDefault(_show.Cues.IndexOf(cue) + 1);
        var key = cue is null ? "" : cue.Id + "|" + cue.Script + "|" + cue.Title + "|" + cue.Number;
        if (key != _scriptShownKey)
        {
            bool sameCue = cue is not null && _scriptShownKey.StartsWith(cue.Id + "|");
            _scriptShownKey = key;
            ScriptCueTitle.Text = cue is null ? "" : $"{cue.Number}  {cue.Title}" + (cue.Speaker.Length > 0 ? $" — {cue.Speaker}" : "");
            ScriptText.Text = cue is null || cue.Script.Length == 0 ? Loc.T("out.noScript") : cue.Script;
            ScriptText.Foreground = (Brush)FindResource(cue is null || cue.Script.Length == 0 ? "Dim" : "Text");
            if (!sameCue) ScriptScroll.ScrollToTop();
        }
        ScriptHeader.Text = Loc.T("live.script") + (_engine.LiveCue is not null ? " · " + Loc.T("live.onAir") : "");
        NextScriptHeader.Text = next is null ? "" : $"{Loc.T("live.nextScript")}: {next.Number} {next.Title}";
        NextScriptText.Text = next?.Script ?? "";
    }

    private void ApplyScriptPanel()
    {
        bool on = S.ShowScriptPanel;
        ScriptPanel.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        ScriptSplitter.Visibility = ScriptPanel.Visibility;
        ScriptSplitCol.Width = new GridLength(on ? 8 : 0);
        ScriptCol.Width = on ? new GridLength(380) : new GridLength(0);
        ScriptPanelMenu.IsChecked = on;
        ScriptText.FontSize = Math.Clamp(S.ScriptFontSize, 12, 60);
        ScriptText.LineHeight = ScriptText.FontSize * 1.35;
        _scriptShownKey = "";
        UpdateScriptPanel();
    }

    private void ScriptPanel_Click(object sender, RoutedEventArgs e)
    {
        S.ShowScriptPanel = !S.ShowScriptPanel;
        S.Save();
        ApplyScriptPanel();
    }

    private void ScriptBigger_Click(object sender, RoutedEventArgs e) { S.ScriptFontSize = Math.Min(60, S.ScriptFontSize + 2); S.Save(); ApplyScriptPanel(); }
    private void ScriptSmaller_Click(object sender, RoutedEventArgs e) { S.ScriptFontSize = Math.Max(12, S.ScriptFontSize - 2); S.Save(); ApplyScriptPanel(); }

    // ---------- Google Sheets / Excel ligado ----------

    private bool _syncing;
    private DateTime _lastSync = DateTime.MinValue;
    private string _lastSheetSig = "";

    private void Sheets_Click(object sender, RoutedEventArgs e)
    {
        CommitGridEdits();
        bool hadSource = _show.Source is not null;
        var choice = SheetsWindow.Show(this, _show);
        if (choice == SheetsChoice.Cancel) return;
        MarkDirty();
        UpdateSheetStatus();
        if (choice == SheetsChoice.Connect)
        {
            bool hasContent = _show.Cues.Any(c => c.Title.Length > 0 || c.Values.Data.Count > 0 || c.Script.Length > 0);
            if (!hadSource && hasContent && Ui.Ask(this, Loc.T("sh.replace")) != MessageBoxResult.Yes) return;
            _lastSheetSig = "";
            _ = SyncSheetAsync(manual: true);
        }
    }

    private void SheetsSync_Click(object sender, RoutedEventArgs e) => _ = SyncSheetAsync(manual: true);

    private void SheetButton_Click(object sender, RoutedEventArgs e)
    {
        if (_show.Source is null) Sheets_Click(sender, e);
        else _ = SyncSheetAsync(manual: true);
    }

    private void UpdateSheetStatus()
    {
        SheetButton.ToolTip = _show.Source is null ? Loc.T("sh.off") : $"{Loc.T("sh.status")}: {_show.Source}";
        if (_show.Source is null) SheetStatus.Text = "";
    }

    /// <summary>Vai buscar a folha e aplica as diferenças. Automático: nunca interrompe uma edição em curso.</summary>
    private async Task SyncSheetAsync(bool manual)
    {
        var source = _show.Source;
        if (source is null)
        {
            if (manual) Sheets_Click(this, new RoutedEventArgs());
            return;
        }
        if (_syncing) return;
        if (!manual && Keyboard.FocusedElement is TextBox && CueGrid.IsKeyboardFocusWithin)
        {
            SheetStatus.Text = Loc.T("sh.skipEditing");
            _lastSync = DateTime.UtcNow.AddSeconds(-Math.Max(0, _show.SyncSeconds - 5)); // tenta de novo daqui a 5 s
            return;
        }
        _syncing = true;
        _lastSync = DateTime.UtcNow;
        SheetButton.IsEnabled = false;
        try
        {
            var (rows, sig) = await SheetSync.FetchAsync(source);
            if (!ReferenceEquals(source, _show.Source)) return; // mudou de evento entretanto
            var time = DateTime.Now.ToString("HH:mm:ss");
            if (sig == _lastSheetSig)
            {
                SheetStatus.Text = string.Format(Loc.T("sh.none"), time);
                return;
            }
            if (manual) CommitGridEdits();
            var res = SheetSync.Apply(_show, rows);
            _lastSheetSig = sig;
            if (res.NewDepartments.Count > 0)
            {
                BuildColumns();
                _outputs.Apply(S, _show);
            }
            _engine.Update();
            SheetStatus.Text = res.Changed
                ? string.Format(Loc.T("sh.done"), res.Added, res.Updated, res.Removed, time)
                : string.Format(Loc.T("sh.none"), time);
            SheetStatus.Foreground = (Brush)FindResource("Dim");
        }
        catch (UnauthorizedAccessException)
        {
            SheetStatus.Text = "⚠ " + Loc.T("sh.notShared").Split('\n')[0];
            SheetStatus.Foreground = (Brush)FindResource("Live");
            if (manual) Ui.Error(this, Loc.T("sh.notShared"));
        }
        catch (Exception ex)
        {
            App.Log("SHEETS", ex);
            SheetStatus.Text = "⚠ " + ex.GetBaseException().Message;
            SheetStatus.Foreground = (Brush)FindResource("Live");
            if (manual) Ui.Error(this, string.Format(Loc.T("sh.failed"), ex.GetBaseException().Message));
        }
        finally
        {
            _syncing = false;
            SheetButton.IsEnabled = true;
        }
    }

    // ---------- Exemplo de Excel ----------

    private void SampleExcel_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            Filter = "Excel (*.xlsx)|*.xlsx",
            FileName = Loc.English ? "showcaller-sample-event.xlsx" : "showcaller-exemplo-evento.xlsx",
        };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            using (var src = typeof(MainWindow).Assembly.GetManifestResourceStream("ShowCaller.exemplo-evento.xlsx"))
            using (var dst = File.Create(dlg.FileName))
                src!.CopyTo(dst);
            OpenUrl(dlg.FileName);
        }
        catch (Exception ex)
        {
            App.Log("SAMPLE", ex);
            Ui.Error(this, ex.Message);
        }
    }
    private void StatusWeb_Click(object sender, MouseButtonEventArgs e) { if (_web.IsRunning) OpenUrl(WebUrl()); }

    private static void OpenUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
    }

    private IPAddress? BindAddress()
        => S.NetworkAddress.Length > 0 && IPAddress.TryParse(S.NetworkAddress, out var ip) ? ip : null;

    private async Task StartServicesAsync()
    {
        var bind = BindAddress();

        _web.AllowRemoteControl = S.WebAllowControl;
        _web.CallerPin = S.CallerPin ?? "";
        if (S.CompanionEnabled) _companion.Start(S.CompanionHost, S.CompanionPort); else _companion.Stop();
        if (S.WebEnabled)
        {
            if (!_web.IsRunning || _web.Port != S.WebPort) await _web.StartAsync(S.WebPort, bind);
        }
        else await _web.StopAsync();

        if (S.OscEnabled) _osc.Start(S.OscPort, bind); else _osc.Stop();

        if (S.MidiDevice.Length > 0) { if (_midi.DeviceName != S.MidiDevice) _midi.Open(S.MidiDevice); }
        else _midi.Close();

        UpdateStatus();
    }

    private void UpdateStatus()
    {
        var outs = _outputs.On ? $"{Loc.T("status.outputsOn")} ({_outputs.Count})" : Loc.T("status.outputsOff");
        if (S.Outputs.Any(o => o.Enabled && o.Kind == OutputKind.Ndi) && _outputs.On && !Ndi.Available) outs += " · " + Loc.T("status.ndiMissing");
        StatusOutputs.Text = outs;
        StatusOutputs.ToolTip = string.Join("\n", _outputs.Statuses);
        ToggleOutputsMenu.IsChecked = _outputs.On;

        StatusWeb.Text = _web.IsRunning ? string.Format(Loc.T("status.web"), WebUrl())
            : S.WebEnabled && _web.LastError is { } we ? "Web: ⚠ " + we : Loc.T("status.webOff");
        StatusOsc.Text = _osc.IsRunning ? string.Format(Loc.T("status.osc"), "UDP " + _osc.Port)
            : S.OscEnabled && _osc.LastError is { } oe ? "OSC: ⚠ " + oe : Loc.T("status.oscOff");
        if (_companion.IsRunning) StatusMidi.ToolTip = $"Companion: {S.CompanionHost}:{S.CompanionPort}";
        StatusMidi.Text = (_companion.IsRunning ? "Companion ✓ · " : "") + (_midi.IsOpen ? string.Format(Loc.T("status.midi"), _midi.DeviceName)
            : S.MidiDevice.Length > 0 ? "MIDI: ⚠ " + S.MidiDevice : Loc.T("status.midiOff"));
    }

    private DispatcherTimer? _statusTimer;

    public void ShowStatus(string text)
    {
        StatusMsg.Text = text;
        _statusTimer?.Stop();
        _statusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6) };
        _statusTimer.Tick += (_, _) => { StatusMsg.Text = ""; _statusTimer?.Stop(); };
        _statusTimer.Start();
    }

    // =====================================================================
    // Definições, ajuda, atualizações
    // =====================================================================

    private void OpenSettings(string? tab = null)
    {
        var hooks = new SettingsHooks
        {
            SetMidiListener = l => _midiListener = l,
            OpenOutputs = OpenOutputs,
            CheckUpdates = () => CheckUpdatesAsync(manual: true),
        };
        if (SettingsWindow.Show(this, S, hooks, tab))
        {
            ApplyEngineSettings();
            _ = StartServicesAsync();
            _engine.Update();
        }
    }

    private void Settings_Click(object sender, RoutedEventArgs e) => OpenSettings();
    private void HowTo_Click(object sender, RoutedEventArgs e) => OpenSettings("set.howto");
    private void Shortcuts_Click(object sender, RoutedEventArgs e) => OpenSettings("set.shortcuts");
    private void WhatsNew_Click(object sender, RoutedEventArgs e) => OpenSettings("set.whatsNew");
    private void About_Click(object sender, RoutedEventArgs e) => OpenSettings("set.about");
    private async void Updates_Click(object sender, RoutedEventArgs e) => await CheckUpdatesAsync(manual: true);

    private async Task CheckUpdatesAsync(bool manual)
    {
        try
        {
            var info = await UpdateChecker.CheckAsync();
            if (info is null)
            {
                if (manual) Ui.Info(this, string.Format(Loc.T("upd.none"), UpdateChecker.CurrentVersionText));
                return;
            }
            if (!manual && _engine.LiveCue is not null) { ShowStatus(Loc.T("upd.live")); return; }
            var notes = info.Notes.Length > 600 ? info.Notes[..600] + "…" : info.Notes;
            if (Ui.Ask(this, string.Format(Loc.T("upd.available"), info.Tag, notes)) != MessageBoxResult.Yes) return;
            if (!ConfirmDiscard()) return;

            ShowStatus(Loc.T("upd.downloading"));
            var progress = new Progress<double>(p => StatusMsg.Text = $"{Loc.T("upd.downloading")} {p:P0}");
            var installer = await UpdateChecker.DownloadAsync(info, progress);
            Process.Start(new ProcessStartInfo(installer, "/SILENT /CLOSEAPPLICATIONS /RESTARTAPPLICATIONS") { UseShellExecute = true });
            _dirty = false;
            Application.Current.Shutdown();
        }
        catch (Exception ex)
        {
            App.Log("UPDATE", ex);
            if (manual) Ui.Error(this, string.Format(Loc.T("upd.failed"), ex.Message));
        }
    }
}

/// <summary>Símbolo do estado da cue na primeira coluna.</summary>
public sealed class StateGlyphConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value switch
    {
        CueState.Live => "▶",
        CueState.Next => "›",
        CueState.Done => "✓",
        _ => "",
    };

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}
