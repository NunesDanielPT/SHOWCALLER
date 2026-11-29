; Instalador do SHOWCALLER (Inno Setup 6)
; Compilado automaticamente no GitHub Actions: iscc /DMyAppVersion=1.0.N installer\ShowCaller.iss

#ifndef MyAppVersion
  #define MyAppVersion "1.0.0"
#endif
#define MyAppName "SHOWCALLER"
#define MyAppExe "ShowCaller.exe"
#define MyAppPublisher "Daniel Nunes"
#define MyAppUrl "https://github.com/NunesDanielPT/SHOWCALLER"

[Setup]
AppId={{8C1F4E2A-6B3D-4A7E-9F21-5D0C3B7A9E44}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppUrl}
AppSupportURL={#MyAppUrl}
AppUpdatesURL={#MyAppUrl}/releases
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
OutputDir=Output
OutputBaseFilename=SHOWCALLER-Setup-{#MyAppVersion}
SetupIconFile=..\assets\showcaller.ico
UninstallDisplayIcon={app}\{#MyAppExe}
UninstallDisplayName={#MyAppName}
WizardStyle=modern
WizardImageFile=..\assets\installer-side.bmp
WizardSmallImageFile=..\assets\installer-small.bmp
Compression=lzma2/max
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
ShowLanguageDialog=yes
CloseApplications=yes
RestartApplications=no
ChangesAssociations=yes
VersionInfoVersion={#MyAppVersion}
VersionInfoCompany={#MyAppPublisher}
VersionInfoDescription=SHOWCALLER — cues e alinhamento de eventos

[Languages]
Name: "pt"; MessagesFile: "compiler:Languages\Portuguese.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
pt.DesktopIcon=Criar atalho no ambiente de trabalho
en.DesktopIcon=Create a desktop shortcut
pt.Launch=Abrir o SHOWCALLER
en.Launch=Launch SHOWCALLER
pt.FileDesc=Evento SHOWCALLER
en.FileDesc=SHOWCALLER event

[Tasks]
Name: "desktopicon"; Description: "{cm:DesktopIcon}"; Flags: unchecked

[Files]
Source: "..\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExe}"; Tasks: desktopicon

[Registry]
; idioma escolhido no instalador -> idioma inicial da app
Root: HKCU; Subkey: "Software\SHOWCALLER"; ValueType: string; ValueName: "InstallLanguage"; ValueData: "{language}"; Flags: uninsdeletekey
; abrir ficheiros .showcaller com duplo clique
Root: HKA; Subkey: "Software\Classes\.showcaller"; ValueType: string; ValueName: ""; ValueData: "SHOWCALLER.Event"; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\SHOWCALLER.Event"; ValueType: string; ValueName: ""; ValueData: "{cm:FileDesc}"; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\Classes\SHOWCALLER.Event\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\{#MyAppExe},0"
Root: HKA; Subkey: "Software\Classes\SHOWCALLER.Event\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExe}"" ""%1"""

[Run]
; firewall: vista web (TCP) e OSC (UDP) na rede local
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""SHOWCALLER"""; Flags: runhidden waituntilterminated
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall add rule name=""SHOWCALLER"" dir=in action=allow program=""{app}\{#MyAppExe}"" enable=yes profile=any"; Flags: runhidden waituntilterminated
Filename: "{app}\{#MyAppExe}"; Description: "{cm:Launch}"; Flags: nowait postinstall; Check: not IsVerySilent

[UninstallRun]
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""SHOWCALLER"""; Flags: runhidden; RunOnceId: "DelFirewall"

[Code]
function IsVerySilent: Boolean;
var
  i: Integer;
begin
  Result := False;
  for i := 1 to ParamCount do
    if CompareText(ParamStr(i), '/VERYSILENT') = 0 then
      Result := True;
end;
