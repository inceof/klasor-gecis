#define AppName "Klasör Geçiş"
#define AppVersion "0.5.2"
#define AppFileName "KlasorGecis.exe"
#define RootDir AddBackslash(SourcePath) + ".."
#define OutputFolder RootDir + "\release\setup"
#ifndef PayloadDir
  #define PayloadDir RootDir + "\release\win-x64"
#endif
#if GetVersionNumbersString(PayloadDir + "\" + AppFileName) != AppVersion + ".0"
  #error Installer payload version does not match AppVersion; build the current source and specify PayloadDir.
#endif

[Setup]
AppId=KlasorGecis.FolderQuickSwitch
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=Klasör Geçiş
DefaultDirName={localappdata}\Programs\KlasorGecis
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
UsePreviousPrivileges=no
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
SetupIconFile={#RootDir}\src\KlasorGecis\app.ico
UninstallDisplayIcon={app}\{#AppFileName}
OutputDir={#OutputFolder}
OutputBaseFilename=KlasorGecis_Setup_{#AppVersion}_x64
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ShowLanguageDialog=yes
CloseApplications=yes
RestartApplications=no
VersionInfoVersion={#AppVersion}.0
VersionInfoDescription=Klasör Geçiş Windows x64 Setup
VersionInfoProductName={#AppName}
VersionInfoProductVersion={#AppVersion}

[Languages]
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "chinesesimplified"; MessagesFile: "Languages\ChineseSimplified.isl"
Name: "hindi"; MessagesFile: "Languages\Hindi.islu"
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "arabic"; MessagesFile: "compiler:Languages\Arabic.isl"

[CustomMessages]
turkish.DesktopShortcut=Masaüstü kısayolu oluştur
english.DesktopShortcut=Create a desktop shortcut
chinesesimplified.DesktopShortcut=创建桌面快捷方式
hindi.DesktopShortcut=डेस्कटॉप शॉर्टकट बनाएँ
spanish.DesktopShortcut=Crear un acceso directo en el escritorio
arabic.DesktopShortcut=إنشاء اختصار على سطح المكتب
turkish.ExtraOptions=Ek seçenekler:
english.ExtraOptions=Additional options:
chinesesimplified.ExtraOptions=其他选项：
hindi.ExtraOptions=अतिरिक्त विकल्प:
spanish.ExtraOptions=Opciones adicionales:
arabic.ExtraOptions=خيارات إضافية:
turkish.StartWithWindows=Windows ile başlat (mevcut kullanıcı)
english.StartWithWindows=Start with Windows (current user)
chinesesimplified.StartWithWindows=随 Windows 启动（当前用户）
hindi.StartWithWindows=Windows के साथ शुरू करें (वर्तमान उपयोगकर्ता)
spanish.StartWithWindows=Iniciar con Windows (usuario actual)
arabic.StartWithWindows=التشغيل مع Windows (المستخدم الحالي)
turkish.LaunchApp=%1 uygulamasını başlat
english.LaunchApp=Launch %1
chinesesimplified.LaunchApp=启动 %1
hindi.LaunchApp=%1 शुरू करें
spanish.LaunchApp=Iniciar %1
arabic.LaunchApp=تشغيل %1

[Tasks]
Name: "desktopicon"; Description: "{cm:DesktopShortcut}"; GroupDescription: "{cm:ExtraOptions}"; Flags: unchecked
Name: "autostart"; Description: "{cm:StartWithWindows}"; GroupDescription: "{cm:ExtraOptions}"; Flags: unchecked

[Files]
Source: "{#PayloadDir}\KlasorGecis.exe"; DestDir: "{app}"; Flags: ignoreversion

Source: "{#PayloadDir}\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PayloadDir}\THIRD-PARTY-NOTICES.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PayloadDir}\licenses\*"; DestDir: "{app}\licenses"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppFileName}"
Name: "{group}\{cm:UninstallProgram,{#AppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppFileName}"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "KlasorGecis"; ValueData: """{app}\{#AppFileName}"""; Tasks: autostart

[Run]
Filename: "{app}\{#AppFileName}"; Description: "{cm:LaunchApp,{#AppName}}"; Flags: nowait postinstall skipifsilent

[Code]
function IsStartupProfilePath(Path: String): Boolean;
var
  I, ShareStart: Integer;
  Drive: Boolean;
begin
  Result := False;
  if Length(Path) < 3 then Exit;
  Drive := (((Path[1] >= 'A') and (Path[1] <= 'Z')) or
    ((Path[1] >= 'a') and (Path[1] <= 'z'))) and
    (Path[2] = ':') and ((Path[3] = '\') or (Path[3] = '/'));
  if not Drive then
  begin
    // Require an unambiguous UNC server and share, never a device namespace.
    if (Copy(Path, 1, 2) <> '\\') or (Path[3] = '\') or
      (Copy(Path, 1, 4) = '\\.\') or (Copy(Path, 1, 4) = '\\?\') then Exit;
    ShareStart := 3;
    while ShareStart <= Length(Path) do
    begin
      if Path[ShareStart] = '\' then Break;
      ShareStart := ShareStart + 1;
    end;
    if ShareStart >= Length(Path) then Exit;
    if Path[ShareStart + 1] = '\' then Exit;
  end;
  for I := 1 to Length(Path) do
  begin
    if (Ord(Path[I]) < 32) or ((Ord(Path[I]) >= 127) and (Ord(Path[I]) <= 159)) or
      (Pos(Path[I], '*?"<>|') > 0) then Exit;
    if (Path[I] = ':') and not (Drive and (I = 2)) then Exit;
  end;
  Result := True;
end;

function OwnsStartupCommand(Command, InstalledExe: String): Boolean;
var
  ExeCommand, Tail, Profile, ProfilePrefix: String;
  I, Slashes: Integer;
begin
  Result := False;
  ExeCommand := '"' + InstalledExe + '"';
  if CompareText(Command, ExeCommand) = 0 then
  begin
    Result := True;
    Exit;
  end;
  // Only accept the canonical command emitted by StartupSettings.CommandFor.
  // The complete quoted EXE and exact flag delimit the optional single argument.
  if CompareText(Copy(Command, 1, Length(ExeCommand)), ExeCommand) <> 0 then Exit;
  Tail := Copy(Command, Length(ExeCommand) + 1, Length(Command));
  ProfilePrefix := ' --profile-dir "';
  if Copy(Tail, 1, Length(ProfilePrefix)) <> ProfilePrefix then Exit;
  if Length(Tail) <= Length(ProfilePrefix) then Exit;
  if Tail[Length(Tail)] <> '"' then Exit;
  Profile := Copy(Tail, Length(ProfilePrefix) + 1, Length(Tail) - Length(ProfilePrefix) - 1);
  if Pos('"', Profile) <> 0 then Exit;
  Slashes := 0;
  I := Length(Profile);
  while I > 0 do
  begin
    if Profile[I] <> '\' then Break;
    Slashes := Slashes + 1;
    I := I - 1;
  end;
  // Closing quotes preceded by an odd number of slashes are literal quotes.
  if (Slashes mod 2) <> 0 then Exit;
  Delete(Profile, Length(Profile) - (Slashes div 2) + 1, Slashes div 2);
  Result := IsStartupProfilePath(Profile);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  AutoRunValue, InstalledExe: String;
begin
  if CurUninstallStep = usPostUninstall then
  begin
    InstalledExe := ExpandConstant('{app}\KlasorGecis.exe');
    if RegQueryStringValue(HKCU,
      'Software\Microsoft\Windows\CurrentVersion\Run',
      'KlasorGecis', AutoRunValue) then
    begin
      // Remove ONLY the startup entry associated with this installation.
      // Preserve a user's independent portable copy or another installation.
      if OwnsStartupCommand(AutoRunValue, InstalledExe) then
        RegDeleteValue(HKCU,
          'Software\Microsoft\Windows\CurrentVersion\Run', 'KlasorGecis');
    end;
  end;
end;
