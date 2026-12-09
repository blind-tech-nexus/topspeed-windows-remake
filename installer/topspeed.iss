; ============================================================================
;  Top Speed - Inno Setup installer script
; ----------------------------------------------------------------------------
;  Compatible with Inno Setup 6.3 or newer, including 6.7.x and 7.x.
;
;  Source layout:
;    The release build leaves its production, self-contained outputs in the
;    projects' own Publish directories, so this script reads them from there:
;      game   -> top_speed_net\TopSpeed\bin\Publish
;      server -> top_speed_net\TopSpeed.Server\bin\Publish
;
;    Both paths can be overridden without editing this file, for example:
;      ISCC.exe /DSourceWin64="D:\build\game" /DSourceServer="D:\build\server" topspeed.iss
;
;  Architecture note:
;    This script deliberately builds a 32-bit Setup executable that installs
;    in 64-bit mode (ArchitecturesInstallIn64BitMode=x64compatible). It does
;    NOT use the Inno Setup 7-only SetupArchitecture directive, so it compiles
;    identically on 6.x and 7.x. "x64compatible" also covers Windows 11 on ARM
;    (x64 emulation).
;
;  Windows 11 note:
;    Replacing files that a running game/server still holds open is the most
;    common cause of "error while copying files" on Windows 11 (and of files
;    that end up truncated). Setup therefore force-closes running copies with
;    Restart Manager, refuses to start while an instance mutex exists, and
;    verifies the extracted binaries and translation catalogs after copying.
;
;  Pascal Script note:
;    Registry root keys (HKLM32, HKLM64, ...) are only ever referenced as
;    constants here and never stored in a typed variable or parameter. Their
;    declared type is Integer in Inno Setup 6.x but HKEY in 7.x, and the HKEY
;    type does not exist in 6.x ("Unknown type 'HKEY'"). Not naming the type
;    keeps this script valid on both.
; ============================================================================

#define MyAppName                "Top-Speed"
#define MyAppDisplayName         "Top Speed"
#define MyServerDisplayName      "Top Speed Server"
#define MyAppGroupName           "Top Speed"
#define MyAppVersion             "1.0.0"
#define MyAppNumericVersion      "1.0.0.0"
#define MySeriesVersion          "1"
#define MyAppPublisher           "Sujan Rai"
#define MyAppURL                 "https://t.me/blindtechnexus"
#define MyAppCopyright           "Copyright (C) 2024 " + MyAppPublisher
#define MyAppExeName             "TopSpeed.exe"
#define MyServerExeName          "TopSpeed.Server.exe"
#define MyIconName               "topspeed.ico"
#define MyRegKey                 "Software\Top-Speed\TopSpeed"
#define MyShortcutIconTask       "iconlogo"

; The game and server published/built outputs stay inside each project's bin
; directory. Override with /DSourceWin64=... and /DSourceServer=... when
; packaging a different layout.
#ifndef SourceWin64
  #define SourceWin64 "..\top_speed_net\TopSpeed\bin\Publish"
#endif
#ifndef SourceServer
  #define SourceServer "..\top_speed_net\TopSpeed.Server\bin\Publish"
#endif

#if !DirExists(SourceWin64) && !DirExists(SourcePath + '\' + SourceWin64)
  #error The game publish directory does not exist. Build it first: dotnet publish top_speed_net/TopSpeed/TopSpeed.csproj -c Release -f net10.0-windows -r win-x64
#endif
#if !DirExists(SourceServer) && !DirExists(SourcePath + '\' + SourceServer)
  #error The server publish directory does not exist. Build it first: dotnet publish top_speed_net/TopSpeed.Server/TopSpeed.Server.csproj -c Release -p:ServerPublishProfile=ReleaseWinX64
#endif
#if !FileExists(MyIconName) && !FileExists(SourcePath + '\' + MyIconName)
  #error Missing installer icon topspeed.ico. It must live next to topspeed.iss.
#endif

[Setup]
; Never change AppId between releases: it is how upgrades and uninstall find
; this product. The doubled "{{" is Inno's escape for a literal "{".
AppId={{F47A1D5C-3B8E-4A7D-9E2B-6C1D8A9F0B23}
AppName={#MyAppDisplayName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}
AppCopyright={#MyAppCopyright}

; {code:...} strips trailing spaces/dots from a previous install path before it
; is reused. Paths like "C:\Program Files\Top-Speed " are accepted by the
; registry but rejected or normalized by Windows 11, which then makes file
; replacement fail.
DefaultDirName={code:GetDefaultInstallDir}
DefaultGroupName={#MyAppGroupName}
DisableProgramGroupPage=yes
PrivilegesRequired=admin
UsePreviousAppDir=no
AllowNoIcons=yes

; x64-compatible Windows only (includes Windows 11 on ARM), installed in 64-bit
; mode so {autopf} resolves to C:\Program Files.
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

OutputDir=Output
OutputBaseFilename={#MyAppName}-Setup-{#MyAppVersion}-x64
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern

SetupIconFile={#MyIconName}
UninstallDisplayIcon={app}\{#MyIconName}
UninstallDisplayName={#MyAppDisplayName} {#MyAppVersion} (Series {#MySeriesVersion})

; Closing a running game/server is required before its DLLs can be replaced.
; "force" closes them even when Restart Manager reports them as busy instead of
; letting the copy fail on the first locked file. They are not relaunched.
CloseApplications=force
CloseApplicationsFilter=*.exe,*.dll,*.exe.config,*.json,*.mo
RestartApplications=no
AppMutex=TopSpeedGameMutex,Global\TopSpeedGameMutex,TopSpeedServerMutex,Global\TopSpeedServerMutex
SetupLogging=yes

VersionInfoVersion={#MyAppNumericVersion}
VersionInfoCompany={#MyAppPublisher}
VersionInfoCopyright={#MyAppCopyright}
VersionInfoDescription={#MyAppDisplayName} Setup
VersionInfoProductName={#MyAppDisplayName}
VersionInfoProductVersion={#MyAppVersion}
VersionInfoTextVersion={#MyAppVersion}

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
; Unchecked by default: no desktop shortcuts and no custom logo icon unless the
; user asks for them. The start menu shortcuts themselves always exist.
Name: "{#MyShortcutIconTask}"; Description: "Add icon logo to the desktop and start menu."; GroupDescription: "Additional shortcuts:"; Flags: unchecked

[Files]
; settings.json is user data and is intentionally excluded: an upgrade must
; never overwrite it, and a running game may hold it open.
Source: "{#SourceWin64}\*"; DestDir: "{app}"; Excludes: "*.pdb,settings.json,*.log,*.binlog"; Flags: ignoreversion restartreplace recursesubdirs createallsubdirs
Source: "{#SourceServer}\*"; DestDir: "{app}\server"; Excludes: "*.pdb,settings.json,*.log,*.binlog"; Flags: ignoreversion restartreplace recursesubdirs createallsubdirs
Source: "{#MyIconName}"; DestDir: "{app}"; Flags: ignoreversion

[Registry]
; The parent key is listed first so that, on uninstall (which runs in reverse
; order), it is removed last and only if nothing else lives under it.
Root: HKLM64; Subkey: "Software\Top-Speed"; Flags: uninsdeletekeyifempty
Root: HKLM64; Subkey: "{#MyRegKey}"; ValueType: string; ValueName: "SeriesVersion"; ValueData: "{#MySeriesVersion}"; Flags: uninsdeletekey
Root: HKLM64; Subkey: "{#MyRegKey}"; ValueType: string; ValueName: "AppVersion"; ValueData: "{#MyAppVersion}"
Root: HKLM64; Subkey: "{#MyRegKey}"; ValueType: string; ValueName: "InstallPath"; ValueData: "{app}"
Root: HKLM64; Subkey: "{#MyRegKey}"; ValueType: string; ValueName: "MainExecutable"; ValueData: "{app}\{#MyAppExeName}"
Root: HKLM64; Subkey: "{#MyRegKey}"; ValueType: string; ValueName: "ServerExecutable"; ValueData: "{app}\server\{#MyServerExeName}"

[Icons]
; Start menu shortcuts always exist. Their icon is the bundled logo only when
; the user selected the icon task; otherwise the executable's own icon is used.
Name: "{autoprograms}\{#MyAppGroupName}\{#MyAppDisplayName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; IconFilename: "{code:GetShortcutIcon|{#MyAppExeName}}"; IconIndex: 0; Comment: "Start {#MyAppDisplayName}"
Name: "{autoprograms}\{#MyAppGroupName}\{#MyServerDisplayName}"; Filename: "{app}\server\{#MyServerExeName}"; WorkingDir: "{app}\server"; IconFilename: "{code:GetShortcutIcon|server\{#MyServerExeName}}"; IconIndex: 0; Comment: "Start {#MyServerDisplayName}"
Name: "{autoprograms}\{#MyAppGroupName}\Uninstall {#MyAppDisplayName}"; Filename: "{uninstallexe}"; Comment: "Uninstall {#MyAppDisplayName}"
; Desktop shortcuts only when the icon task is selected.
Name: "{autodesktop}\{#MyAppDisplayName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; IconFilename: "{app}\{#MyIconName}"; IconIndex: 0; Tasks: {#MyShortcutIconTask}; Comment: "Start {#MyAppDisplayName}"
Name: "{autodesktop}\{#MyServerDisplayName}"; Filename: "{app}\server\{#MyServerExeName}"; WorkingDir: "{app}\server"; IconFilename: "{app}\{#MyIconName}"; IconIndex: 0; Tasks: {#MyShortcutIconTask}; Comment: "Start {#MyServerDisplayName}"

[Run]
; Launch as the user who started Setup, not as the elevated administrator.
Filename: "{app}\{#MyAppExeName}"; Description: "Launch {#MyAppDisplayName}"; WorkingDir: "{app}"; Flags: nowait postinstall skipifsilent runasoriginaluser

[Code]
var
  ExistingInstallFound: Boolean;
  ExistingInstallPath: String;
  ExistingSeriesVersion: String;
  ExistingInstallationLoaded: Boolean;

{ Reads a REG_SZ value from HKEY_LOCAL_MACHINE, in either the 64-bit view
  (View64 = True) or the 32-bit view (View64 = False). The root key is chosen
  with a constant on each branch rather than passed around as a parameter; see
  the Pascal Script note at the top of this file. }
function QueryHKLMString(View64: Boolean; const SubKeyName, ValueName: String;
  var Value: String): Boolean;
begin
  if View64 then
    Result := RegQueryStringValue(HKLM64, SubKeyName, ValueName, Value)
  else
    Result := RegQueryStringValue(HKLM32, SubKeyName, ValueName, Value);
end;

{ Same as QueryHKLMString, but also tolerates older registry entries whose key
  or value name carries a trailing space. }
function ReadExistingStringValue(View64: Boolean; const SubKeyName, ValueName: String;
  var Value: String): Boolean;
begin
  Result := QueryHKLMString(View64, SubKeyName, ValueName, Value);

  if not Result then
    Result := QueryHKLMString(View64, SubKeyName + ' ', ValueName, Value);

  if not Result then
    Result := QueryHKLMString(View64, SubKeyName, ValueName + ' ', Value);

  if not Result then
    Result := QueryHKLMString(View64, SubKeyName + ' ', ValueName + ' ', Value);
end;

{ Looks for an existing installation in one registry view. On success it fills
  ExistingSeriesVersion and, when present, ExistingInstallPath. }
function TryLoadInstallationFromView(View64: Boolean): Boolean;
var
  S: String;
begin
  S := '';
  Result := ReadExistingStringValue(View64, '{#MyRegKey}', 'SeriesVersion', S);

  if Result then
  begin
    ExistingSeriesVersion := Trim(S);

    S := '';
    if ReadExistingStringValue(View64, '{#MyRegKey}', 'InstallPath', S) then
      ExistingInstallPath := Trim(S);
  end;
end;

function LoadExistingInstallation: Boolean;
begin
  if ExistingInstallationLoaded then
  begin
    Result := ExistingInstallFound;
    Exit;
  end;

  ExistingInstallationLoaded := True;
  ExistingInstallPath := '';
  ExistingSeriesVersion := '';

  { Prefer the 64-bit view (where this installer writes), then fall back to the
    32-bit view. }
  ExistingInstallFound := TryLoadInstallationFromView(True);

  if not ExistingInstallFound then
    ExistingInstallFound := TryLoadInstallationFromView(False);

  Result := ExistingInstallFound;
end;

{ Keeps an existing installation folder across upgrades, but repairs paths that
  Windows normalizes or rejects (trailing spaces and dots). Such paths make
  file replacement fail with an access error on Windows 11. }
function GetDefaultInstallDir(Param: String): String;
var
  Path: String;
begin
  Path := '';
  if LoadExistingInstallation then
    Path := Trim(ExistingInstallPath);

  if Path <> '' then
  begin
    while (Length(Path) > 3)
      and ((Path[Length(Path)] = ' ') or (Path[Length(Path)] = '.')
        or (Path[Length(Path)] = #92)) do
      Delete(Path, Length(Path), 1);
  end;

  if Path = '' then
    Path := ExpandConstant('{autopf}\{#MyAppName}');

  Result := Path;
end;

{ Returns the shortcut icon. A selected icon task switches the start menu
  entries to the bundled logo; without it the executable keeps its own icon. }
function GetShortcutIcon(Param: String): String;
begin
  if WizardIsTaskSelected('{#MyShortcutIconTask}')
    and FileExists(ExpandConstant('{app}\{#MyIconName}')) then
    Result := ExpandConstant('{app}\{#MyIconName}')
  else
    Result := ExpandConstant('{app}\' + Param);
end;
{ Verifies that every installed DLL is present and non-empty. A truncated DLL
  is what a failed replacement over a still-running game leaves behind. }
procedure CheckFileSizes(const Pattern: String; var Errors: String);
var
  FindRec: TFindRec;
  FileName: String;
begin
  if not FindFirst(Pattern, FindRec) then
    Exit;

  try
    repeat
      FileName := ExtractFileDir(Pattern) + '\' + FindRec.Name;
      if FileSize(FileName) <= 0 then
        Errors := Errors + 'The file is empty or unreadable: ' + FileName + #13#10;
    until not FindNext(FindRec);
  finally
    FindClose(FindRec);
  end;
end;

{ Verifies each gettext catalog. A valid compiled catalog starts with the
  little-endian 0x950412de magic; a partial msgfmt run or a failed copy leaves
  anything else on disk, and the game then reports the .mo file as corrupted. }
procedure CheckMoFiles(const BaseDir: String; var Errors: String);
const
  MoMagic1 = $DE;
  MoMagic2 = $12;
  MoMagic3 = $04;
  MoMagic4 = $95;
var
  FindRec: TFindRec;
  FileName: String;
  Data: AnsiString;
begin
  if not DirExists(BaseDir) then
    Exit;

  if not FindFirst(BaseDir + '\*', FindRec) then
    Exit;

  try
    repeat
      if (FindRec.Attributes and $10) <> 0 then
      begin
        FileName := BaseDir + '\' + FindRec.Name + '\messages.mo';
        if FileExists(FileName) then
        begin
          if not LoadStringFromFile(FileName, Data) then
            Errors := Errors + 'The translation catalog is unreadable: ' + FileName + #13#10
          else if (Length(Data) < 12)
            or (Ord(Data[1]) <> MoMagic1)
            or (Ord(Data[2]) <> MoMagic2)
            or (Ord(Data[3]) <> MoMagic3)
            or (Ord(Data[4]) <> MoMagic4) then
            Errors := Errors + 'The translation catalog is corrupted: ' + FileName + #13#10;
        end;
      end;
    until not FindNext(FindRec);
  finally
    FindClose(FindRec);
  end;
end;

{ Post-install sanity check. It does not roll the install back, but it turns a
  silent "some files do not work" report into a precise message naming the
  damaged file, and it logs the result. }
procedure VerifyInstalledFiles;
var
  Errors: String;
begin
  Errors := '';

  if not FileExists(ExpandConstant('{app}\{#MyAppExeName}')) then
    Errors := Errors + 'The game executable is missing.' + #13#10;
  if not FileExists(ExpandConstant('{app}\server\{#MyServerExeName}')) then
    Errors := Errors + 'The server executable is missing.' + #13#10;

  CheckFileSizes(ExpandConstant('{app}\*.dll'), Errors);
  CheckFileSizes(ExpandConstant('{app}\lib\*.dll'), Errors);
  CheckFileSizes(ExpandConstant('{app}\server\*.dll'), Errors);
  CheckMoFiles(ExpandConstant('{app}\languages\client'), Errors);
  CheckMoFiles(ExpandConstant('{app}\server\languages\server'), Errors);

  if Errors = '' then
  begin
    Log('Post-install verification passed.');
    Exit;
  end;

  Log('Post-install verification failed:' + #13#10 + Errors);
  SuppressibleMsgBox(
    'Setup could not verify some installed files.' + #13#10 + #13#10
      + Errors + #13#10
      + 'Close every Top Speed window (and any antivirus scan of the game folder), then run this installer again.',
    mbError, MB_OK, IDOK);
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
    VerifyInstalledFiles;
end;

function InitializeSetup: Boolean;
var
  Prompt: String;
  CRLF: String;
begin
  Result := True;
  CRLF := #13#10;

  if LoadExistingInstallation then
  begin
    { Never show a custom confirmation during silent installs. }
    if not WizardSilent then
    begin
      Prompt := '{#MyAppDisplayName} is already installed.' + CRLF + CRLF;

      if ExistingSeriesVersion <> '' then
        Prompt := Prompt + 'Installed series version: ' + ExistingSeriesVersion + CRLF;

      Prompt := Prompt + 'Installer series version: {#MySeriesVersion}' + CRLF;

      if ExistingInstallPath <> '' then
        Prompt := Prompt + 'Installation folder: ' + ExistingInstallPath + CRLF;

      Prompt := Prompt + CRLF +
                'Do you want to continue and overwrite the existing installation?' + CRLF +
                'Choose No to cancel Setup.';

      { Defaults to No when shown, but answers Yes if message boxes are
        suppressed (/SUPPRESSMSGBOXES) so unattended runs are not cancelled. }
      if SuppressibleMsgBox(Prompt, mbConfirmation, MB_YESNO or MB_DEFBUTTON2, IDYES) = IDNO then
        Result := False;
    end;
  end;
end;
