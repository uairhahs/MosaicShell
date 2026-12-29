; MosaicShell Inno Setup script (UniGetUI-style).
; Compile with: ISCC.exe packaging\MosaicShell.iss
; Expects packaging\stage\ with Host\, Tiles\, VERSION.txt
;
; Versioning is date-build (yyyy.M.d-bN), not semver.
; AppVersion / filenames use the full tag; VersionInfoVersion is numeric PE metadata only.

#ifndef MyAppVersion
  #define MyAppVersion "0.0.0-dev"
#endif
#ifndef MyVersionInfoVersion
  #define MyVersionInfoVersion "0.0.0.0"
#endif

#define MyAppName "MosaicShell"
#define MyAppPublisher "MosaicShell"
#define MyAppURL "https://github.com/uairhahs/MosaicShell"
#define MyAppExeName "MosaicShell.Host.exe"
#define StageDir "stage"

[Setup]
AppId={{A7C3E9F1-4B2D-4E8A-9C1F-6D5E0B8A2C34}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
VersionInfoVersion={#MyVersionInfoVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}
DefaultDirName={localappdata}\Programs\MosaicShell
DefaultGroupName=MosaicShell
DisableProgramGroupPage=yes
; Always for the current user: the folder below is theirs, so there is no "all users" to offer.
PrivilegesRequired=lowest
OutputDir=output
OutputBaseFilename=MosaicShell-Setup-{#MyAppVersion}
SetupIconFile=..\host\MosaicShell.Host\Assets\mosaicshell.ico
UninstallDisplayIcon={app}\Host\{#MyAppExeName}
Compression=lzma
SolidCompression=yes
; MosaicShell's own look: its violet, its logo, and a picture for each display scale (packaging\setup).
WizardStyle=modern dark hidebevels includetitlebar
WizardBackColor=#130A30
WizardImageFile=setup\panel-*.png
WizardImageBackColor=#130A30
WizardSmallImageFile=setup\logo-*.png
WizardSmallImageBackColor=none
MinVersion=10.0
CloseApplications=yes
RestartIfNeededByRun=no
UsePreviousAppDir=yes
DisableWelcomePage=no
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Messages]
WelcomeLabel1=Welcome to MosaicShell
WelcomeLabel2=Volume and media pop-ups, a mixer, clocks and widgets for your desktop, all managed from one window.%n%nThis installs [name/ver].%n%nIf MosaicShell is open, Setup closes it first. Your settings are kept.
FinishedHeadingLabel=MosaicShell is ready
FinishedLabel=Open it from the Start menu at any time. While it runs, its icon is in the tray.
FinishedLabelNoIcons=Open it from the Start menu at any time. While it runs, its icon is in the tray.
ClickFinish=Choose Finish to close Setup.

[Tasks]
Name: "desktopicon"; Description: "Add a desktop shortcut"; GroupDescription: "Shortcuts:"; Flags: unchecked
Name: "startupicon"; Description: "Start MosaicShell when I sign in, in the tray"; GroupDescription: "At sign-in:"

[Files]
; Application payload
Source: "{#StageDir}\Host\*"; DestDir: "{app}\Host"; Excludes: "\MosaicShell.BrowserRelay.exe"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#StageDir}\Tiles\*"; DestDir: "{app}\Tiles"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#StageDir}\VERSION.txt"; DestDir: "{app}"; Flags: ignoreversion skipifsourcedoesntexist
; Deploy this Setup into the app folder for repair / reinstall (UniGetUI pattern)
Source: "{srcexe}"; DestDir: "{app}"; DestName: "MosaicShell-Setup.exe"; Flags: external ignoreversion
; Last on purpose: a browser starts the relay as soon as its program is there, which locks files it shares with the Host.
Source: "{#StageDir}\Host\MosaicShell.BrowserRelay.exe"; DestDir: "{app}\Host"; Flags: ignoreversion

[InstallDelete]
; Releases before this one shipped Mosaicist, a console installer the Host has replaced.
Type: filesandordirs; Name: "{app}\Mosaicist"

[Icons]
Name: "{group}\MosaicShell"; Filename: "{app}\Host\{#MyAppExeName}"; WorkingDir: "{app}\Host"
Name: "{autodesktop}\MosaicShell"; Filename: "{app}\Host\{#MyAppExeName}"; WorkingDir: "{app}\Host"; Tasks: desktopicon
Name: "{userstartup}\MosaicShell"; Filename: "{app}\Host\{#MyAppExeName}"; Parameters: "--tray-only"; WorkingDir: "{app}\Host"; Tasks: startupicon

[Run]
; The Host installs the default modules (Tessera, Mixdeck) itself on its first run.
Filename: "{app}\Host\{#MyAppExeName}"; Description: "Open MosaicShell"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: files; Name: "{app}\MosaicShell-Setup.exe"
Type: files; Name: "{app}\Host\MosaicShell.BrowserRelay.exe.old"
Type: files; Name: "{userstartup}\MosaicShell.lnk"
Type: files; Name: "{userstartup}\MosaicShell.url"
; Written by the Hub's "Start MosaicShell when I sign in"
Type: files; Name: "{userstartup}\MosaicShell.Host.lnk"
Type: files; Name: "{userstartup}\MosaicShell.Host.url"

[Code]
{ The browser starts the relay for Grout, and starts it again within a second of losing it. Closing it is therefore not
  enough to replace its files: Setup first moves its program aside, so there is nothing to start, then closes it, and
  installs the new program after every other file. }

var
  RelayPath: String;

{ Closes every relay started from this folder, and returns how many there were. Another copy's relay is left alone. }
function CloseRelays: Integer;
var
  Locator, Service, Found, Process: Variant;
  I: Integer;
  Path: String;
begin
  Result := 0;
  try
    Locator := CreateOleObject('WbemScripting.SWbemLocator');
    Service := Locator.ConnectServer('.', 'root\CIMV2');
    Found := Service.ExecQuery('SELECT * FROM Win32_Process WHERE Name LIKE ''MosaicShell.BrowserRelay.exe%''');
    for I := 0 to Found.Count - 1 do
    begin
      Process := Found.ItemIndex(I);
      if not VarIsNull(Process.ExecutablePath) then
      begin
        Path := Process.ExecutablePath;
        if (CompareText(Path, RelayPath) = 0) or (CompareText(Path, RelayPath + '.old') = 0) then
        begin
          Result := Result + 1;
          Process.Terminate(0);
        end;
      end;
    end;
  except
    { The relay may have closed by itself in between: the caller asks again. }
    Log('Closing the browser relay: ' + GetExceptionMessage);
    Result := 1;
  end;
end;

procedure SetRelayAside;
var
  Attempt: Integer;
begin
  RelayPath := ExpandConstant('{app}\Host\MosaicShell.BrowserRelay.exe');
  if not FileExists(RelayPath) then
    Exit;
  DeleteFile(RelayPath + '.old');
  if not RenameFile(RelayPath, RelayPath + '.old') then
    Log('The browser relay could not be moved aside.');
  for Attempt := 1 to 20 do
  begin
    if CloseRelays = 0 then
    begin
      Log('The browser relay is closed.');
      Exit;
    end;
    Sleep(250);
  end;
  Log('The browser relay is still open.');
end;

{ After an install the old program goes. After a cancelled one it comes back. }
procedure SettleRelay;
begin
  if (RelayPath = '') or not FileExists(RelayPath + '.old') then
    Exit;
  if FileExists(RelayPath) then
    DeleteFile(RelayPath + '.old')
  else
    RenameFile(RelayPath + '.old', RelayPath);
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssInstall then
    SetRelayAside
  else if CurStep = ssPostInstall then
    SettleRelay;
end;

procedure DeinitializeSetup;
begin
  SettleRelay;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
    SetRelayAside;
end;
