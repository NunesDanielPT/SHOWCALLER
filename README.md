<p align="center"><img src="assets/logo.png" width="420" alt="SHOWCALLER"></p>

# SHOWCALLER

Cues e alinhamento de eventos para **todos os departamentos**. Faz parte do **ShowKit**.

Cada momento do evento (ex.: *Cue 17 — Abertura de sessão — Dr. X*) leva uma indicação por departamento:

| Cue | Hora | Momento | Câmaras | Som | Vídeo | Luz |
|----|------|---------|---------|-----|-------|-----|
| 17 | 09:30 | Abertura de sessão | Planos fechados | 2 lapelas | PowerPoint em PiP | Frontal de palco |

No evento carregas **GO**, e cada departamento vê, no seu ecrã, o que está **NO AR**, a **PRÓXIMA** cue (com STANDBY a piscar quando faltam poucos segundos), as cues **A SEGUIR**, o tempo que falta e o atraso em relação ao horário.

## Funcionalidades

- **Alinhamento** com hora, duração, momento, orador, notas e **uma coluna por departamento** (os departamentos são configuráveis em cada evento)
- **Modo ao vivo**: GO / BACK / ir para a cue selecionada; contagem, tempo excedido, hora prevista real de cada cue e atraso (+/-) em relação ao alinhamento; auto-avanço opcional por cue
- **Saídas**
  - **HDMI**: ecrã inteiro em qualquer monitor
  - **NDI**: uma fonte por departamento (`SHOWCALLER - Câmaras`, `SHOWCALLER - Som`, …) e uma geral, em 1080p, 720p ou 4K
  - **Vista web na rede**: tablets e telemóveis abrem `http://IP:8080` e escolhem o departamento (com GO/BACK a partir do browser, se for permitido nas Definições)
- **Controlo externo**
  - **OSC** (UDP 8000): `/showcaller/go`, `/showcaller/back`, `/showcaller/goto 17`, `/showcaller/reset`, `/showcaller/restart` (funciona com o Companion e com o TouchOSC)
  - **MIDI**: aprende qualquer nota, CC ou program change para o GO e o BACK
  - **Atalhos configuráveis** (Espaço = GO, Backspace = BACK, F11 = ligar/desligar as saídas)
- **Importar** o alinhamento do cliente a partir de Excel (.xlsx) ou CSV, ou **colar diretamente** do Excel ou do Google Sheets. Os cabeçalhos são reconhecidos em PT e EN, e as colunas desconhecidas passam a ser departamentos
- **Google Sheets (ou Excel) ligado**: a produção edita a folha e o SHOWCALLER atualiza sozinho (10 s a 5 min) ou com ⟳ / F5, sem mexer na cue que está no ar
- **Guião / cartão** por cue e **vista do Show Caller** (`http://IP:8080/caller`): o texto de quem fala, a próxima cue com o standby de cada departamento e o GO (com PIN)
- **Companion**: GO por OSC e variáveis `$(custom:sc_live_title)`, `$(custom:sc_remaining)`… para mostrar a cue nos botões
- **Exportar PDF**: uma folha de cues por departamento, e uma geral
- **Seguro**: gravação atómica com `.bak`, cópia de segurança automática, recuperação ao abrir, e nenhum erro fecha a app a meio de um evento (os erros ficam em `%AppData%\SHOWCALLER\showcaller.log`)
- PT/EN, instalador com escolha de idioma, atualizações automáticas a partir das Releases

## Requisitos

- Windows 10/11 x64
- Para NDI: o [NDI Runtime](https://ndi.video/tools/), que vem com o NDI Tools

## Desenvolvimento

```
src/ShowCaller.Core   lógica (modelo, motor, importação, OSC, servidor web, atualizações) — .NET 8, testável em qualquer SO
src/ShowCaller        app WPF (UI, saídas HDMI/NDI, MIDI, PDF)
tests/ShowCaller.Tests testes da lógica: dotnet run --project tests/ShowCaller.Tests
installer/            Inno Setup
```

Cada push para `main` compila, corre os testes, cria o instalador e publica uma Release `v1.0.N` (GitHub Actions).

---
Feito por **Daniel Nunes** · [github.com/NunesDanielPT](https://github.com/NunesDanielPT)
