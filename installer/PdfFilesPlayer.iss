; The installer of Pdf Files Player, for Inno Setup 6.3 or newer.
; Don't compile this file directly: installer\build.ps1 publishes the application first and passes the version.

#ifndef AppVersion
  #error Run installer\build.ps1. It passes the version from Directory.Build.props.
#endif

#define AppName "Pdf Files Player"
#define AppExe "RubyPdfPlayer.UI.exe"
#define DotNetFile "windowsdesktop-runtime-win-x64.exe"

[Setup]
; Never change the AppId: Windows uses it to find the installed version for an update.
AppId={{6D0B5C5E-3B0F-4E57-9E0B-6B7D0E2C41A7}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=Mikhail Rogachev
VersionInfoVersion={#AppVersion}
; Only for the current user, so the application itself needs no administrator.
PrivilegesRequired=lowest
DefaultDirName={autopf}\{#AppName}
DisableProgramGroupPage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
AppMutex=PdfFilesPlayer
SetupIconFile=..\src\RubyPdfPlayer.UI\app.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
WizardStyle=modern
Compression=lzma2
SolidCompression=yes
OutputDir=output
OutputBaseFilename=PdfFilesPlayer-{#AppVersion}-Setup

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "de"; MessagesFile: "compiler:Languages\German.isl"
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"

[CustomMessages]
en.NeedsWindows11=Pdf Files Player needs Windows 11. This PC has an older version of Windows, so the application can't be installed.
de.NeedsWindows11=Pdf Files Player benötigt Windows 11. Auf diesem PC läuft eine ältere Windows-Version, deshalb kann die Anwendung nicht installiert werden.
ru.NeedsWindows11=Для Pdf Files Player нужна Windows 11. На этом компьютере установлена более старая версия Windows, поэтому установить приложение нельзя.

en.NeedsDotNet=Pdf Files Player needs the Microsoft .NET 10 Desktop Runtime, which is not installed on this PC.%n%nDownload it from Microsoft and install it now? Windows will ask for an administrator.%n%nIf you choose No, the installation stops.
de.NeedsDotNet=Pdf Files Player benötigt die Microsoft .NET 10 Desktop Runtime. Sie ist auf diesem PC nicht installiert.%n%nJetzt von Microsoft herunterladen und installieren? Windows fragt dabei nach einem Administrator.%n%nBei „Nein“ wird die Installation beendet.
ru.NeedsDotNet=Для Pdf Files Player нужна среда Microsoft .NET 10 Desktop Runtime. На этом компьютере она не установлена.%n%nСкачать её с сайта Microsoft и установить сейчас? Windows запросит права администратора.%n%nЕсли выбрать «Нет», установка будет прекращена.

en.DotNetDownloading=Downloading the .NET 10 Desktop Runtime from Microsoft
de.DotNetDownloading=.NET 10 Desktop Runtime wird von Microsoft heruntergeladen
ru.DotNetDownloading=Загрузка .NET 10 Desktop Runtime с сайта Microsoft

en.DotNetFailed=The .NET 10 Desktop Runtime was not installed, so Pdf Files Player can't be installed.%n%n%1%n%nYou can install it yourself from https://dotnet.microsoft.com/download/dotnet/10.0 (Desktop Runtime, x64) and start this setup again.
de.DotNetFailed=Die .NET 10 Desktop Runtime wurde nicht installiert, deshalb kann Pdf Files Player nicht installiert werden.%n%n%1%n%nSie können sie selbst von https://dotnet.microsoft.com/download/dotnet/10.0 installieren (Desktop Runtime, x64) und dieses Setup danach erneut starten.
ru.DotNetFailed=Среда .NET 10 Desktop Runtime не установлена, поэтому установить Pdf Files Player нельзя.%n%n%1%n%nВы можете установить её самостоятельно с https://dotnet.microsoft.com/download/dotnet/10.0 (Desktop Runtime, x64), а затем снова запустить эту программу установки.

en.DeleteData=Also delete your exercises, MP3 files, settings and API keys?%n%nThey are in this folder:%n%1%n%nThis can't be undone. Choose No to keep them.
de.DeleteData=Auch Ihre Übungen, MP3-Dateien, Einstellungen und API-Schlüssel löschen?%n%nSie befinden sich in diesem Ordner:%n%1%n%nDas kann nicht rückgängig gemacht werden. Mit „Nein“ bleiben sie erhalten.
ru.DeleteData=Удалить также ваши упражнения, файлы MP3, настройки и ключи API?%n%nОни находятся в папке:%n%1%n%nЭто действие нельзя отменить. Выберите «Нет», чтобы сохранить их.

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent

[Code]
const
  // The first version of Windows 11.
  Windows11Build = 22000;
  // Always the newest 10.0 version, from Microsoft.
  DotNetUrl = 'https://aka.ms/dotnet/10.0/windowsdesktop-runtime-win-x64.exe';

var
  DownloadPage: TDownloadWizardPage;
  InstallDotNet: Boolean;

function IsWindows11: Boolean;
var
  Version: TWindowsVersion;
begin
  GetWindowsVersionEx(Version);
  Result := (Version.Major > 10) or ((Version.Major = 10) and (Version.Build >= Windows11Build));
end;

// Looks for a final version, such as 10.0.1. A preview, such as 10.0.0-rc.1, is not enough to start the application.
function IsDotNetInstalled: Boolean;
var
  Folder: String;
  Found: TFindRec;
begin
  Result := False;
  if not RegQueryStringValue(HKLM32, 'SOFTWARE\dotnet\Setup\InstalledVersions\x64', 'InstallLocation', Folder) then
    Folder := ExpandConstant('{commonpf64}\dotnet');

  if FindFirst(AddBackslash(Folder) + 'shared\Microsoft.WindowsDesktop.App\10.*', Found) then
  try
    repeat
      if ((Found.Attributes and FILE_ATTRIBUTE_DIRECTORY) <> 0) and (Pos('-', Found.Name) = 0) then
        Result := True;
    until Result or not FindNext(Found);
  finally
    FindClose(Found);
  end;
end;

function InitializeSetup: Boolean;
begin
  Result := False;
  if not IsWindows11 then
  begin
    SuppressibleMsgBox(CustomMessage('NeedsWindows11'), mbCriticalError, MB_OK, IDOK);
    Exit;
  end;

  InstallDotNet := not IsDotNetInstalled;
  Result := not InstallDotNet
    or (SuppressibleMsgBox(CustomMessage('NeedsDotNet'), mbConfirmation, MB_YESNO, IDNO) = IDYES);
end;

procedure InitializeWizard;
begin
  DownloadPage := CreateDownloadPage(CustomMessage('DotNetDownloading'), SetupMessage(msgPreparingDesc), nil);
end;

// Returns why it failed, or an empty text.
function DownloadAndInstallDotNet: String;
var
  ExitCode: Integer;
begin
  Result := '';
  DownloadPage.Clear;
  DownloadPage.Add(DotNetUrl, '{#DotNetFile}', '');
  DownloadPage.Show;
  try
    try
      DownloadPage.Download;
    except
      Result := GetExceptionMessage;
    end;
  finally
    DownloadPage.Hide;
  end;

  if Result <> '' then
    Exit;

  // Windows asks for an administrator here, and shows that the file is from Microsoft.
  if not ShellExec('runas', ExpandConstant('{tmp}\{#DotNetFile}'), '/install /passive /norestart', '',
    SW_SHOWNORMAL, ewWaitUntilTerminated, ExitCode) then
  begin
    Result := SysErrorMessage(ExitCode);
    Exit;
  end;

  Log(Format('The .NET setup ended with code %d.', [ExitCode]));
  if not IsDotNetInstalled then
    Result := Format('Code %d', [ExitCode]);
end;

// A text as the result stops the installation and is shown to the user.
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Error: String;
begin
  Result := '';
  if not InstallDotNet then
    Exit;

  Error := DownloadAndInstallDotNet;
  if Error <> '' then
    Result := FmtMessage(CustomMessage('DotNetFailed'), [Error])
  else
    InstallDotNet := False;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Folder: String;
begin
  if CurUninstallStep <> usPostUninstall then
    Exit;

  // The same folder as AppFolders.Root in RubyPdfPlayer.Core.
  Folder := ExpandConstant('{%USERPROFILE}\.rubypdfplayer');
  if DirExists(Folder)
    and (SuppressibleMsgBox(FmtMessage(CustomMessage('DeleteData'), [Folder]),
      mbConfirmation, MB_YESNO or MB_DEFBUTTON2, IDNO) = IDYES) then
    DelTree(Folder, True, True, True);
end;
