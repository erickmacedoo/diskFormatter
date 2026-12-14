; Script do Instalador Inno Setup 6 para o DiskFormatter
; Compatível com Windows 7 SP1, Windows 8/8.1, Windows 10 e Windows 11

#define MyAppName "DiskFormatter"
#define MyAppVersion "0.1.0"
#define MyAppPublisher "DiskFormatter"
#define MyAppExeName "DiskFormatter.UI.exe"
#define ReleaseDir "..\src\DiskFormatter.UI\bin\Release\net472"

[Setup]
AppId={{8E9E7F12-4A2B-4E11-9D31-8A4C72C91001}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
AllowNoIcons=yes
MinVersion=6.1sp1
PrivilegesRequired=admin
PrivilegesRequiredOverridesAllowed=dialog
OutputDir=output
OutputBaseFilename=DiskFormatter-Setup-{#MyAppVersion}
Compression=lzma
SolidCompression=yes
WizardStyle=modern
InfoBeforeFile=PRIVACY_INSTALLER.txt
SetupIconFile=..\src\DiskFormatter.UI\Assets\app.ico
UninstallDisplayIcon={app}\{#MyAppExeName}

[Languages]
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "{#ReleaseDir}\DiskFormatter.UI.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#ReleaseDir}\DiskFormatter.UI.exe.config"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#ReleaseDir}\DiskFormatter.ElevatedHelper.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#ReleaseDir}\DiskFormatter.ElevatedHelper.exe.config"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#ReleaseDir}\DiskFormatter.Core.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#ReleaseDir}\DiskFormatter.Infrastructure.dll"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent runasoriginaluser

[UninstallDelete]
Type: filesandordirs; Name: "{localappdata}\DiskFormatter\logs"

[Code]
function IsDotNet472OrLaterInstalled(): Boolean;
var
  ReleaseKey: Cardinal;
begin
  Result := False;
  if RegQueryDWordValue(HKLM, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', ReleaseKey) then
  begin
    // 461808 = .NET Framework 4.7.2 (Windows 7 SP1 / 10 / 11)
    Result := ReleaseKey >= 461808;
  end;
end;

function InitializeSetup(): Boolean;
begin
  Result := True;
  if not IsDotNet472OrLaterInstalled() then
  begin
    MsgBox(
      'O DiskFormatter requer o Microsoft .NET Framework 4.7.2 ou superior.' + #13#10 +
      'No Windows 10 e 11 ele já vem incluído. No Windows 7 SP1, instale o .NET Framework 4.7.2 (ou 4.8) da Microsoft e execute este instalador novamente.',
      mbCriticalError,
      MB_OK);
    Result := False;
  end;
end;
