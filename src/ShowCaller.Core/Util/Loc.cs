namespace ShowCaller.Core.Util;

/// <summary>Textos da app em português (PT) e inglês (EN).</summary>
public static class Loc
{
    public static string Language { get; set; } = "pt";
    public static bool English => Language == "en";

    public static string T(string key)
    {
        var dict = English ? En : Pt;
        if (dict.TryGetValue(key, out var v)) return v;
        if (Pt.TryGetValue(key, out var p)) return p;
        return key;
    }

    public static string F(string key, params object[] args) => string.Format(T(key), args);

    /// <summary>Textos usados pelas saídas (NDI/HDMI/web).</summary>
    public static Dictionary<string, string> OutputLabels() => new()
    {
        ["onAir"] = T("out.onAir"), ["next"] = T("out.next"), ["standby"] = T("out.standby"),
        ["upcoming"] = T("out.upcoming"), ["delay"] = T("out.delay"), ["general"] = T("out.general"),
        ["waiting"] = T("out.waiting"), ["ended"] = T("out.ended"), ["lastCue"] = T("out.lastCue"),
        ["at"] = T("out.at"), ["planned"] = T("out.planned"), ["elapsed"] = T("out.elapsed"),
        ["duration"] = T("out.duration"), ["noInstruction"] = T("out.noInstruction"),
        ["chooseDept"] = T("out.chooseDept"),
        ["script"] = T("out.script"), ["noScript"] = T("out.noScript"), ["readOnly"] = T("out.readOnly"),
        ["callerHint"] = T("out.callerHint"),
    };

    private static readonly Dictionary<string, string> Pt = new()
    {
        // menus
        ["m.file"] = "_Ficheiro", ["m.new"] = "_Novo evento", ["m.open"] = "_Abrir…", ["m.save"] = "_Guardar",
        ["m.saveAs"] = "Guardar _como…", ["m.import"] = "_Importar alinhamento (Excel/CSV)…",
        ["m.paste"] = "Colar alinhamento da área de transferência", ["m.exportPdf"] = "_Exportar PDF por departamento…",
        ["m.recent"] = "Recentes", ["m.exit"] = "_Sair",
        ["m.edit"] = "_Editar", ["m.addCue"] = "Adicionar cue", ["m.insertCue"] = "Inserir cue acima",
        ["m.dupCue"] = "Duplicar cue", ["m.delCue"] = "Apagar cue", ["m.up"] = "Mover para cima", ["m.down"] = "Mover para baixo",
        ["m.depts"] = "_Departamentos…", ["m.renumber"] = "Renumerar cues",
        ["m.outputs"] = "_Saídas", ["m.manageOutputs"] = "Gerir saídas (HDMI / NDI)…", ["m.toggleOutputs"] = "Ligar / desligar saídas",
        ["m.ndiAll"] = "Criar NDI para todos os departamentos", ["m.openWeb"] = "Abrir vista web no browser",
        ["m.show"] = "_Espetáculo", ["m.go"] = "GO (próxima cue)", ["m.back"] = "BACK (cue anterior)",
        ["m.gotoSel"] = "Ir para a cue selecionada", ["m.restart"] = "Reiniciar tempo da cue", ["m.reset"] = "Repor (antes do início)",
        ["m.help"] = "_Ajuda", ["m.howto"] = "Como usar", ["m.shortcuts"] = "Atalhos", ["m.updates"] = "Verificar atualizações",
        ["m.whatsNew"] = "Novidades da versão", ["m.about"] = "Sobre o SHOWCALLER",
        ["m.settings"] = "_Definições",

        // janela principal
        ["main.showName"] = "Evento", ["main.venue"] = "Local", ["main.date"] = "Data",
        ["col.state"] = "", ["col.cue"] = "Cue", ["col.start"] = "Hora", ["col.projected"] = "Prevista",
        ["col.delta"] = "Δ", ["col.duration"] = "Duração", ["col.title"] = "Momento", ["col.speaker"] = "Orador",
        ["col.notes"] = "Notas", ["col.auto"] = "Auto",
        ["live.onAir"] = "NO AR", ["live.next"] = "PRÓXIMA", ["live.remaining"] = "Restante", ["live.elapsed"] = "Decorrido",
        ["live.delay"] = "Atraso", ["live.clock"] = "Hora", ["live.notStarted"] = "Ainda não começou — carrega GO",
        ["live.ended"] = "Fim do alinhamento", ["live.none"] = "—",
        ["status.outputsOn"] = "Saídas: ligadas", ["status.outputsOff"] = "Saídas: desligadas",
        ["status.web"] = "Web: {0}", ["status.webOff"] = "Web: desligada", ["status.osc"] = "OSC: {0}", ["status.oscOff"] = "OSC: desligado",
        ["status.midi"] = "MIDI: {0}", ["status.midiOff"] = "MIDI: —", ["status.ndiMissing"] = "NDI Runtime não encontrado",
        ["status.saved"] = "Guardado", ["status.autosaved"] = "Cópia de segurança automática guardada",

        // diálogos
        ["dlg.unsaved"] = "Há alterações por guardar. Guardar antes de continuar?",
        ["dlg.deleteCue"] = "Apagar a cue {0}?", ["dlg.error"] = "Erro", ["dlg.openFailed"] = "Não foi possível abrir o ficheiro:\n{0}",
        ["dlg.saveFailed"] = "Não foi possível guardar:\n{0}", ["dlg.filter"] = "Evento SHOWCALLER (*.showcaller)|*.showcaller",
        ["dlg.importFilter"] = "Alinhamento (*.xlsx;*.csv;*.tsv;*.txt)|*.xlsx;*.xlsm;*.csv;*.tsv;*.txt",
        ["dlg.importDone"] = "Importadas {0} cues.", ["dlg.importNewDepts"] = "Novos departamentos: {0}",
        ["dlg.importEmpty"] = "Não encontrei linhas para importar.", ["dlg.clipboardEmpty"] = "A área de transferência não tem texto.\nCopia as linhas no Excel e tenta de novo.",
        ["dlg.replaceOrAppend"] = "Substituir o alinhamento atual?\n\nSim = substituir · Não = acrescentar no fim",
        ["dlg.recover"] = "Foi encontrada uma cópia de segurança automática mais recente do que o ficheiro.\nRecuperar?",
        ["dlg.exitLive"] = "O espetáculo está a decorrer. Sair mesmo?",

        // importação
        ["imp.title"] = "Importar alinhamento", ["imp.header"] = "A primeira linha é cabeçalho",
        ["imp.columns"] = "Colunas", ["imp.preview"] = "Pré-visualização", ["imp.ok"] = "Importar", ["imp.cancel"] = "Cancelar",
        ["role.Ignore"] = "(ignorar)", ["role.Number"] = "Nº da cue", ["role.Start"] = "Hora", ["role.Duration"] = "Duração",
        ["role.Title"] = "Momento", ["role.Speaker"] = "Orador", ["role.Notes"] = "Notas", ["role.Department"] = "Departamento",

        // departamentos
        ["dep.title"] = "Departamentos", ["dep.add"] = "Adicionar", ["dep.remove"] = "Remover", ["dep.name"] = "Nome",
        ["dep.color"] = "Cor", ["dep.removeConfirm"] = "Remover o departamento \"{0}\" e as suas indicações em todas as cues?",
        ["dep.newName"] = "Novo departamento", ["common.close"] = "Fechar", ["common.ok"] = "OK", ["common.cancel"] = "Cancelar",
        ["common.up"] = "▲", ["common.down"] = "▼",

        // saídas
        ["out.title"] = "Saídas", ["out.add"] = "Adicionar saída", ["out.remove"] = "Remover", ["out.kind"] = "Tipo",
        ["out.dept"] = "Conteúdo", ["out.screen"] = "Ecrã (HDMI)", ["out.ndiName"] = "Nome NDI", ["out.enabled"] = "Ativa",
        ["out.identify"] = "Identificar ecrãs", ["out.preview"] = "Pré-visualização", ["out.resolution"] = "Resolução NDI",
        ["out.fps"] = "Imagens/seg. NDI", ["out.ndiInfo"] = "Para NDI é preciso o NDI Runtime (vem com o NDI Tools).",
        ["out.onAir"] = "NO AR", ["out.next"] = "PRÓXIMA", ["out.standby"] = "STANDBY", ["out.upcoming"] = "A SEGUIR",
        ["out.delay"] = "Atraso", ["out.general"] = "GERAL", ["out.waiting"] = "A aguardar início", ["out.ended"] = "FIM",
        ["out.lastCue"] = "Última cue", ["out.at"] = "Prevista às", ["out.planned"] = "alinhamento", ["out.elapsed"] = "Decorrido",
        ["out.duration"] = "Duração", ["out.noInstruction"] = "Sem indicações", ["out.chooseDept"] = "Escolhe o teu departamento",
        ["out.script"] = "CARTÃO / GUIÃO", ["out.noScript"] = "Sem guião para esta cue.", ["out.callerHint"] = "Guião e GO",
        ["out.readOnly"] = "Só leitura — ativa \"Permitir GO/BACK na vista do Show Caller\" nas Definições ▸ Rede.",
        ["col.script"] = "Guião / cartão", ["role.Script"] = "Guião / cartão", ["m.sampleExcel"] = "Exemplo de Excel para importar…",
        ["m.openCaller"] = "Abrir vista do Show Caller (guião + GO)", ["m.scriptPanel"] = "Mostrar guião ao lado da tabela",
        ["exp.script"] = "Guião / cartões (para os apresentadores)",
        ["set.callerPin"] = "PIN da vista do Show Caller (vazio = sem PIN)",
        ["set.companion"] = "Enviar estado para o Companion (variáveis)", ["set.companionHost"] = "IP do Companion",
        ["set.companionPort"] = "Porta OSC do Companion",
        ["set.companionHelp"] = "No Companion: Settings ▸ OSC ligado (porta 12321) e criar em Variables ▸ Custom Variables: sc_live_num, sc_live_title, sc_live_speaker, sc_next_num, sc_next_title, sc_remaining, sc_elapsed, sc_delay, sc_clock, sc_standby, sc_overrun. Nos botões usa $(custom:sc_live_title), etc.",
        ["live.script"] = "GUIÃO", ["live.nextScript"] = "A seguir",
        ["m.sheets"] = "Ligar ao Google Sheets / Excel…", ["m.sheetsSync"] = "Atualizar da folha agora",
        ["sh.title"] = "Google Sheets / Excel ligado", ["sh.url"] = "Link do Google Sheets (ou ficheiro Excel/CSV)",
        ["sh.browse"] = "Escolher ficheiro…", ["sh.interval"] = "Atualizar automaticamente",
        ["sh.manual"] = "Não (só com o botão ⟳ / F5)", ["sh.connect"] = "Ligar e atualizar agora", ["sh.disconnect"] = "Desligar",
        ["sh.help"] = "Google Sheets: abre a folha ▸ Partilhar ▸ Acesso geral: \"Qualquer pessoa com o link\" (Leitor) ▸ Copiar link, e cola aqui. Se tiveres várias folhas (separadores), abre a que queres antes de copiar o link.\n\nA folha manda: cues novas entram, alteradas são atualizadas e apagadas saem. As cues são reconhecidas pela coluna Cue — usa-a para que a cue no ar nunca mude durante o evento. Edições feitas no SHOWCALLER às colunas que vêm da folha são substituídas na próxima atualização.",
        ["sh.replace"] = "A folha vai substituir o alinhamento atual. Continuar?",
        ["sh.notShared"] = "A folha não está partilhada.\n\nNo Google Sheets: Partilhar ▸ Acesso geral ▸ \"Qualquer pessoa com o link\" ▸ Leitor.",
        ["sh.failed"] = "Não foi possível atualizar da folha:\n{0}", ["sh.none"] = "Folha: sem alterações · {0}",
        ["sh.done"] = "Folha: +{0} ~{1} −{2} · {3}", ["sh.status"] = "Folha ligada", ["sh.off"] = "Sem folha ligada",
        ["sh.button"] = "⟳ Folha", ["sh.skipEditing"] = "Folha: atualização adiada (a editar)",

        // definições
        ["set.title"] = "Definições", ["set.general"] = "Geral", ["set.language"] = "Idioma", ["set.languageRestart"] = "O idioma muda depois de reiniciar a app.",
        ["set.standby"] = "Mostrar STANDBY quando faltarem (segundos)", ["set.upcoming"] = "Cues \"a seguir\" nas saídas",
        ["set.autosave"] = "Cópia de segurança automática a cada (minutos)", ["set.confirmGo"] = "Bloquear GO repetido durante (ms)",
        ["set.network"] = "Rede", ["set.nic"] = "Placa de rede", ["set.nicAll"] = "Todas as placas",
        ["set.web"] = "Vista web na rede", ["set.webPort"] = "Porta web", ["set.webControl"] = "Permitir GO/BACK na vista do Show Caller (browser)",
        ["set.osc"] = "OSC", ["set.oscPort"] = "Porta OSC (UDP)", ["set.oscHelp"] = "Endereços: /showcaller/go · /showcaller/back · /showcaller/goto <nº> · /showcaller/reset · /showcaller/restart",
        ["set.midi"] = "MIDI", ["set.midiDevice"] = "Dispositivo MIDI", ["set.midiNone"] = "(nenhum)", ["set.midiGo"] = "GO",
        ["set.midiBack"] = "BACK", ["set.learn"] = "Aprender", ["set.learning"] = "Toca na tecla/botão…", ["set.clear"] = "Limpar",
        ["set.outputs"] = "Saídas", ["set.shortcuts"] = "Atalhos", ["set.press"] = "Carrega numa tecla…",
        ["set.about"] = "Sobre", ["set.howto"] = "Como usar", ["set.whatsNew"] = "Novidades", ["set.updates"] = "Atualizações",
        ["set.checkUpdates"] = "Verificar ao abrir", ["set.checkNow"] = "Verificar agora", ["set.apply"] = "Aplicar",
        ["set.performance"] = "Desempenho",

        ["sc.go"] = "GO", ["sc.back"] = "BACK", ["sc.gotoSel"] = "Ir para a cue selecionada", ["sc.toggleOutputs"] = "Ligar/desligar saídas",
        ["sc.restart"] = "Reiniciar tempo da cue",

        // sobre / atualizações
        ["about.text"] = "SHOWCALLER — cues e alinhamento de eventos para todos os departamentos.\n\nFeito por Daniel Nunes\ngithub.com/NunesDanielPT\n\nParte do ShowKit.",
        ["upd.available"] = "Há uma nova versão ({0}). Atualizar agora?\n\n{1}", ["upd.none"] = "Tens a versão mais recente ({0}).",
        ["upd.failed"] = "Não foi possível verificar atualizações:\n{0}", ["upd.downloading"] = "A transferir atualização…",
        ["upd.live"] = "Há uma atualização disponível — instala depois do evento.",

        ["howto.text"] =
            "1. Ficheiro ▸ Novo evento, ou importa o alinhamento do cliente (Excel/CSV) ou cola-o diretamente do Excel.\n" +
            "2. Em Editar ▸ Departamentos define as equipas (Câmaras, Som, Vídeo, Luz…). Cada departamento é uma coluna.\n" +
            "3. Em cada cue escreve a hora, a duração, o momento, o orador e o que cada departamento tem de fazer.\n" +
            "4. Em Saídas cria uma saída por departamento: HDMI (ecrã inteiro num monitor) ou NDI. \"Criar NDI para todos\" faz tudo de uma vez.\n" +
            "5. No evento carrega GO (Espaço) para avançar. Todos veem o que está NO AR, a PRÓXIMA e o tempo restante.\n" +
            "6. Tablets/telemóveis: abre o endereço da vista web (barra de estado) e escolhe o departamento.\n" +
            "7. Controlo externo: OSC (/showcaller/go) ou MIDI (Definições ▸ MIDI ▸ Aprender).\n" +
            "8. Ficheiro ▸ Exportar PDF cria uma folha de cues por departamento para imprimir.\n" +
            "9. Guião / cartão: escreve na coluna \"Guião\" o que o orador vai dizer. Quem chama as cues abre a vista do Show Caller (Saídas ▸ Abrir vista do Show Caller, ou http://IP:8080/caller num tablet) e vê o texto e o GO.\n" +
            "10. Excel: Ficheiro ▸ Exemplo de Excel para importar… cria um modelo com as colunas certas.\n" +
            "11. Companion: botão com OSC para a porta 8000 (/showcaller/go). Para ver a cue nos botões, ativa \"Enviar estado para o Companion\" em Definições ▸ Rede.\n" +
            "12. Google Sheets: Ficheiro ▸ Ligar ao Google Sheets / Excel… — a produção edita a folha e o SHOWCALLER atualiza sozinho (ou com ⟳ / F5).",
        ["whatsnew.text"] =
            "1.2\n• Google Sheets (ou Excel) ligado: atualiza sozinho ou com o botão ⟳ / F5\n\n1.1\n• Guião / cartão por cue e vista do Show Caller (browser, com PIN)\n• Variáveis no Companion (cue no ar, próxima, tempo)\n• Exemplo de Excel para importar\n• PDF de cartões para os apresentadores\n\n1.0\n• Alinhamento com cues e colunas por departamento\n• GO/BACK, no ar, próxima, contagem e atraso\n• Saídas HDMI e NDI por departamento\n" +
            "• Vista web na rede\n• GO por OSC, MIDI e atalhos\n• Importar Excel/CSV e colar do Excel\n• Exportar PDF por departamento",
    };

    private static readonly Dictionary<string, string> En = new()
    {
        ["m.file"] = "_File", ["m.new"] = "_New event", ["m.open"] = "_Open…", ["m.save"] = "_Save",
        ["m.saveAs"] = "Save _as…", ["m.import"] = "_Import rundown (Excel/CSV)…",
        ["m.paste"] = "Paste rundown from clipboard", ["m.exportPdf"] = "_Export PDF per department…",
        ["m.recent"] = "Recent", ["m.exit"] = "E_xit",
        ["m.edit"] = "_Edit", ["m.addCue"] = "Add cue", ["m.insertCue"] = "Insert cue above",
        ["m.dupCue"] = "Duplicate cue", ["m.delCue"] = "Delete cue", ["m.up"] = "Move up", ["m.down"] = "Move down",
        ["m.depts"] = "_Departments…", ["m.renumber"] = "Renumber cues",
        ["m.outputs"] = "_Outputs", ["m.manageOutputs"] = "Manage outputs (HDMI / NDI)…", ["m.toggleOutputs"] = "Outputs on / off",
        ["m.ndiAll"] = "Create NDI for every department", ["m.openWeb"] = "Open web view in browser",
        ["m.show"] = "_Show", ["m.go"] = "GO (next cue)", ["m.back"] = "BACK (previous cue)",
        ["m.gotoSel"] = "Go to selected cue", ["m.restart"] = "Restart cue timer", ["m.reset"] = "Reset (before start)",
        ["m.help"] = "_Help", ["m.howto"] = "How to use", ["m.shortcuts"] = "Shortcuts", ["m.updates"] = "Check for updates",
        ["m.whatsNew"] = "What's new", ["m.about"] = "About SHOWCALLER",
        ["m.settings"] = "_Settings",

        ["main.showName"] = "Event", ["main.venue"] = "Venue", ["main.date"] = "Date",
        ["col.cue"] = "Cue", ["col.start"] = "Time", ["col.projected"] = "Projected",
        ["col.duration"] = "Duration", ["col.title"] = "Segment", ["col.speaker"] = "Speaker",
        ["col.notes"] = "Notes", ["col.auto"] = "Auto",
        ["live.onAir"] = "ON AIR", ["live.next"] = "NEXT", ["live.remaining"] = "Remaining", ["live.elapsed"] = "Elapsed",
        ["live.delay"] = "Delay", ["live.clock"] = "Time", ["live.notStarted"] = "Not started — press GO",
        ["live.ended"] = "End of rundown",
        ["status.outputsOn"] = "Outputs: on", ["status.outputsOff"] = "Outputs: off",
        ["status.web"] = "Web: {0}", ["status.webOff"] = "Web: off", ["status.osc"] = "OSC: {0}", ["status.oscOff"] = "OSC: off",
        ["status.midi"] = "MIDI: {0}", ["status.ndiMissing"] = "NDI Runtime not found",
        ["status.saved"] = "Saved", ["status.autosaved"] = "Automatic backup saved",

        ["dlg.unsaved"] = "There are unsaved changes. Save before continuing?",
        ["dlg.deleteCue"] = "Delete cue {0}?", ["dlg.error"] = "Error", ["dlg.openFailed"] = "Could not open the file:\n{0}",
        ["dlg.saveFailed"] = "Could not save:\n{0}", ["dlg.filter"] = "SHOWCALLER event (*.showcaller)|*.showcaller",
        ["dlg.importFilter"] = "Rundown (*.xlsx;*.csv;*.tsv;*.txt)|*.xlsx;*.xlsm;*.csv;*.tsv;*.txt",
        ["dlg.importDone"] = "Imported {0} cues.", ["dlg.importNewDepts"] = "New departments: {0}",
        ["dlg.importEmpty"] = "No rows found to import.", ["dlg.clipboardEmpty"] = "The clipboard has no text.\nCopy the rows in Excel and try again.",
        ["dlg.replaceOrAppend"] = "Replace the current rundown?\n\nYes = replace · No = append at the end",
        ["dlg.recover"] = "A newer automatic backup was found.\nRecover it?",
        ["dlg.exitLive"] = "The show is running. Exit anyway?",

        ["imp.title"] = "Import rundown", ["imp.header"] = "First row is a header",
        ["imp.columns"] = "Columns", ["imp.preview"] = "Preview", ["imp.ok"] = "Import", ["imp.cancel"] = "Cancel",
        ["role.Ignore"] = "(ignore)", ["role.Number"] = "Cue no.", ["role.Start"] = "Time", ["role.Duration"] = "Duration",
        ["role.Title"] = "Segment", ["role.Speaker"] = "Speaker", ["role.Notes"] = "Notes", ["role.Department"] = "Department",

        ["dep.title"] = "Departments", ["dep.add"] = "Add", ["dep.remove"] = "Remove", ["dep.name"] = "Name",
        ["dep.color"] = "Colour", ["dep.removeConfirm"] = "Remove department \"{0}\" and its notes in every cue?",
        ["dep.newName"] = "New department", ["common.close"] = "Close", ["common.cancel"] = "Cancel",

        ["out.title"] = "Outputs", ["out.add"] = "Add output", ["out.remove"] = "Remove", ["out.kind"] = "Type",
        ["out.dept"] = "Content", ["out.screen"] = "Screen (HDMI)", ["out.ndiName"] = "NDI name", ["out.enabled"] = "Active",
        ["out.identify"] = "Identify screens", ["out.preview"] = "Preview", ["out.resolution"] = "NDI resolution",
        ["out.fps"] = "NDI frames/sec", ["out.ndiInfo"] = "NDI needs the NDI Runtime (included with NDI Tools).",
        ["out.onAir"] = "ON AIR", ["out.next"] = "NEXT", ["out.standby"] = "STANDBY", ["out.upcoming"] = "UP NEXT",
        ["out.delay"] = "Delay", ["out.general"] = "ALL", ["out.waiting"] = "Waiting to start", ["out.ended"] = "END",
        ["out.lastCue"] = "Last cue", ["out.at"] = "Projected", ["out.planned"] = "rundown", ["out.elapsed"] = "Elapsed",
        ["out.duration"] = "Duration", ["out.noInstruction"] = "No notes", ["out.chooseDept"] = "Choose your department",
        ["out.script"] = "CARD / SCRIPT", ["out.noScript"] = "No script for this cue.", ["out.callerHint"] = "Script and GO",
        ["out.readOnly"] = "Read only — enable \"Allow GO/BACK in the Show Caller view\" in Settings ▸ Network.",
        ["col.script"] = "Script / card", ["role.Script"] = "Script / card", ["m.sampleExcel"] = "Sample Excel to import…",
        ["m.openCaller"] = "Open Show Caller view (script + GO)", ["m.scriptPanel"] = "Show script next to the table",
        ["exp.script"] = "Script / cards (for presenters)",
        ["set.callerPin"] = "Show Caller view PIN (empty = no PIN)",
        ["set.companion"] = "Send state to Companion (variables)", ["set.companionHost"] = "Companion IP",
        ["set.companionPort"] = "Companion OSC port",
        ["set.companionHelp"] = "In Companion: Settings ▸ OSC enabled (port 12321) and create in Variables ▸ Custom Variables: sc_live_num, sc_live_title, sc_live_speaker, sc_next_num, sc_next_title, sc_remaining, sc_elapsed, sc_delay, sc_clock, sc_standby, sc_overrun. Use $(custom:sc_live_title) etc. on buttons.",
        ["live.script"] = "SCRIPT", ["live.nextScript"] = "Next",
        ["m.sheets"] = "Link Google Sheets / Excel…", ["m.sheetsSync"] = "Update from sheet now",
        ["sh.title"] = "Linked Google Sheets / Excel", ["sh.url"] = "Google Sheets link (or Excel/CSV file)",
        ["sh.browse"] = "Choose file…", ["sh.interval"] = "Update automatically",
        ["sh.manual"] = "No (only with the ⟳ button / F5)", ["sh.connect"] = "Link and update now", ["sh.disconnect"] = "Unlink",
        ["sh.help"] = "Google Sheets: open the sheet ▸ Share ▸ General access: \"Anyone with the link\" (Viewer) ▸ Copy link, and paste it here. If there are several tabs, open the one you want before copying the link.\n\nThe sheet is in charge: new cues come in, changed ones are updated and deleted ones go away. Cues are matched by the Cue column — use it so the cue on air never changes during the event. Edits made in SHOWCALLER to columns that come from the sheet are replaced on the next update.",
        ["sh.replace"] = "The sheet will replace the current rundown. Continue?",
        ["sh.notShared"] = "The sheet is not shared.\n\nIn Google Sheets: Share ▸ General access ▸ \"Anyone with the link\" ▸ Viewer.",
        ["sh.failed"] = "Could not update from the sheet:\n{0}", ["sh.none"] = "Sheet: no changes · {0}",
        ["sh.done"] = "Sheet: +{0} ~{1} −{2} · {3}", ["sh.status"] = "Sheet linked", ["sh.off"] = "No linked sheet",
        ["sh.button"] = "⟳ Sheet", ["sh.skipEditing"] = "Sheet: update postponed (editing)",

        ["set.title"] = "Settings", ["set.general"] = "General", ["set.language"] = "Language", ["set.languageRestart"] = "Language changes after restarting the app.",
        ["set.standby"] = "Show STANDBY when remaining (seconds)", ["set.upcoming"] = "\"Up next\" cues on outputs",
        ["set.autosave"] = "Automatic backup every (minutes)", ["set.confirmGo"] = "Block repeated GO for (ms)",
        ["set.network"] = "Network", ["set.nic"] = "Network card", ["set.nicAll"] = "All network cards",
        ["set.web"] = "Web view on the network", ["set.webPort"] = "Web port", ["set.webControl"] = "Allow GO/BACK in the Show Caller view (browser)",
        ["set.osc"] = "OSC", ["set.oscPort"] = "OSC port (UDP)", ["set.oscHelp"] = "Addresses: /showcaller/go · /showcaller/back · /showcaller/goto <no.> · /showcaller/reset · /showcaller/restart",
        ["set.midi"] = "MIDI", ["set.midiDevice"] = "MIDI device", ["set.midiNone"] = "(none)",
        ["set.learn"] = "Learn", ["set.learning"] = "Press the key/button…", ["set.clear"] = "Clear",
        ["set.outputs"] = "Outputs", ["set.shortcuts"] = "Shortcuts", ["set.press"] = "Press a key…",
        ["set.about"] = "About", ["set.howto"] = "How to use", ["set.whatsNew"] = "What's new", ["set.updates"] = "Updates",
        ["set.checkUpdates"] = "Check on startup", ["set.checkNow"] = "Check now", ["set.apply"] = "Apply",
        ["set.performance"] = "Performance",
        ["sc.gotoSel"] = "Go to selected cue", ["sc.toggleOutputs"] = "Outputs on/off", ["sc.restart"] = "Restart cue timer",

        ["about.text"] = "SHOWCALLER — event cues and rundown for every department.\n\nMade by Daniel Nunes\ngithub.com/NunesDanielPT\n\nPart of ShowKit.",
        ["upd.available"] = "A new version is available ({0}). Update now?\n\n{1}", ["upd.none"] = "You have the latest version ({0}).",
        ["upd.failed"] = "Could not check for updates:\n{0}", ["upd.downloading"] = "Downloading update…",
        ["upd.live"] = "An update is available — install it after the event.",

        ["howto.text"] =
            "1. File ▸ New event, or import the client's rundown (Excel/CSV) or paste it straight from Excel.\n" +
            "2. In Edit ▸ Departments set the teams (Cameras, Sound, Video, Lighting…). Each department is a column.\n" +
            "3. For each cue enter time, duration, segment, speaker and what each department must do.\n" +
            "4. In Outputs create one output per department: HDMI (full screen on a monitor) or NDI. \"Create NDI for every department\" does it all at once.\n" +
            "5. During the event press GO (Space) to advance. Everyone sees ON AIR, NEXT and the remaining time.\n" +
            "6. Tablets/phones: open the web view address (status bar) and choose the department.\n" +
            "7. External control: OSC (/showcaller/go) or MIDI (Settings ▸ MIDI ▸ Learn).\n" +
            "8. File ▸ Export PDF creates a cue sheet per department for printing.\n" +
            "9. Script / card: write what the speaker will say in the \"Script\" column. The show caller opens the Show Caller view (Outputs ▸ Open Show Caller view, or http://IP:8080/caller on a tablet) to see the text and GO.\n" +
            "10. Excel: File ▸ Sample Excel to import… creates a template with the right columns.\n" +
            "11. Companion: an OSC button to port 8000 (/showcaller/go). To show the cue on buttons, enable \"Send state to Companion\" in Settings ▸ Network.\n" +
            "12. Google Sheets: File ▸ Link Google Sheets / Excel… — production edits the sheet and SHOWCALLER updates by itself (or with ⟳ / F5).",
        ["whatsnew.text"] =
            "1.2\n• Linked Google Sheets (or Excel): updates by itself or with the ⟳ button / F5\n\n1.1\n• Script / card per cue and Show Caller view (browser, with PIN)\n• Companion variables (cue on air, next, time)\n• Sample Excel to import\n• Card PDF for presenters\n\n1.0\n• Rundown with cues and per-department columns\n• GO/BACK, on air, next, countdown and delay\n• HDMI and NDI outputs per department\n" +
            "• Web view on the network\n• GO via OSC, MIDI and shortcuts\n• Import Excel/CSV and paste from Excel\n• Export PDF per department",
    };
}
