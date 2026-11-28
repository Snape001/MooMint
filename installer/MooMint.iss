; Build with Inno Setup 6.7.4 or later.
#define FileVersion GetVersionNumbersString(AddBackslash(SourcePath) + "..\MooMint.exe")
#define AppVersion (Copy(FileVersion, Len(FileVersion)-1, 2) == ".0" ? Copy(FileVersion, 1, Len(FileVersion)-2) : FileVersion)

[Setup]
AppId={{7E9F727C-E51D-4A40-A5D2-2FE3836E36B1}
AppName=MooMint
AppVersion={#AppVersion}
AppPublisher=MooMint
VersionInfoVersion={#FileVersion}
VersionInfoDescription=MooMint 安装程序
VersionInfoProductName=MooMint
DefaultDirName={localappdata}\Programs\MooMint
PrivilegesRequired=lowest
MinVersion=10.0
DisableWelcomePage=yes
DisableDirPage=no
DisableProgramGroupPage=yes
DisableReadyPage=yes
AppendDefaultDirName=no
UsePreviousAppDir=yes
UninstallDisplayIcon={app}\MooMint.exe
SetupIconFile=..\assets\tray-calf.ico
WizardStyle=modern light hidebevels
WizardBackColor=#FAFAF4
WizardImageFile=cover.png
WizardSmallImageFile=
Compression=lzma2
SolidCompression=yes
CloseApplications=yes
RestartApplications=no
OutputDir=..\dist
OutputBaseFilename=MooMint-{#AppVersion}-Setup

[Languages]
Name: "zhcn"; MessagesFile: "ChineseSimplified.isl"

[LangOptions]
DialogFontName=Microsoft YaHei UI
DialogFontSize=9

[Messages]
SetupWindowTitle=MooMint 安装
ButtonInstall=安装(&I)
ButtonBrowse=浏览(&B)…
FinishedHeadingLabel=安装完成
FinishedLabel=现在可以打开 MooMint，在桌面右下角查看薪资。
FinishedLabelNoIcons=现在可以打开 MooMint，在桌面右下角查看薪资。

[Files]
Source: "..\MooMint.exe"; DestDir: "{app}"

[Icons]
Name: "{userprograms}\MooMint"; Filename: "{app}\MooMint.exe"; WorkingDir: "{app}"

[Run]
Filename: "{app}\MooMint.exe"; Description: "打开 MooMint"; WorkingDir: "{app}"; Flags: nowait postinstall skipifsilent

[Code]
const
  StartupKey = 'Software\Microsoft\Windows\CurrentVersion\Run';

var
  Poster: TBitmapImage;
  Intro, VersionLabel: TNewStaticText;
  InnerLeft, InnerTop, InnerWidth, InnerHeight: Integer;
  PreviousDir: String;

function StartsFrom(Dir: String): Boolean;
var
  Command, Exe: String;
begin
  Result := False;
  if (Dir = '') or not RegQueryStringValue(HKCU, StartupKey, 'MooMint', Command) then Exit;
  Exe := AddBackslash(Dir) + 'MooMint.exe';
  Result := (CompareText(Command, '"' + Exe + '"') = 0) or (CompareText(Command, Exe) = 0);
end;

procedure RegisterPreviousData(PreviousDataKey: Integer);
begin
  SetPreviousData(PreviousDataKey, 'StartupOwnerDir', ExpandConstant('{app}'));
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if (CurStep = ssPostInstall) and (CompareText(PreviousDir, ExpandConstant('{app}')) <> 0)
      and StartsFrom(PreviousDir) then
    RegWriteStringValue(HKCU, StartupKey, 'MooMint', '"' + ExpandConstant('{app}\MooMint.exe') + '"');
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if (CurUninstallStep = usUninstall) and StartsFrom(ExpandConstant('{app}')) then
    RegDeleteValue(HKCU, StartupKey, 'MooMint');
end;

function InitializeSetup(): Boolean;
begin
  Result := IsDotNetInstalled(net48, 0);
  if not Result then
    SuppressibleMsgBox('运行 MooMint 需要 .NET Framework 4.8 或更高版本。请先安装此组件，再重新打开安装程序。', mbInformation, MB_OK, IDOK);
end;

procedure InitializeWizard();
begin
  PreviousDir := GetPreviousData('StartupOwnerDir', '');
  WizardForm.BorderStyle := bsSingle;
  WizardForm.BorderIcons := [biSystemMenu, biMinimize];
  InnerLeft := WizardForm.InnerNotebook.Left;
  InnerTop := WizardForm.InnerNotebook.Top;
  InnerWidth := WizardForm.InnerNotebook.Width;
  InnerHeight := WizardForm.InnerNotebook.Height;

  Poster := TBitmapImage.Create(WizardForm);
  Poster.Parent := WizardForm.SelectDirPage;
  Poster.Stretch := True;
  Poster.PngImage.Assign(WizardForm.WizardBitmapImage.PngImage);

  VersionLabel := TNewStaticText.Create(WizardForm);
  VersionLabel.Parent := WizardForm.SelectDirPage;
  VersionLabel.Caption := 'WINDOWS  /  {#AppVersion}';
  VersionLabel.Font.Name := 'Consolas';
  VersionLabel.Font.Color := $5B755C;

  Intro := TNewStaticText.Create(WizardForm);
  Intro.Parent := WizardForm.SelectDirPage;
  Intro.Caption := '在桌面一角，查看今日与本月的实习薪资。';
  Intro.Font.Color := $546555;
  Intro.AutoSize := False;
  Intro.WordWrap := True;
  WizardForm.SelectDirLabel.Caption := '安装 MooMint';
  WizardForm.SelectDirLabel.Font.Size := 20;
  WizardForm.SelectDirLabel.Font.Style := [fsBold];
  WizardForm.SelectDirLabel.Font.Color := $334020;
  WizardForm.SelectDirBrowseLabel.Caption := '安装位置';
  WizardForm.SelectDirBrowseLabel.Font.Style := [fsBold];
  WizardForm.SelectDirBrowseLabel.Font.Color := $334020;
  WizardForm.SelectDirBitmapImage.Visible := False;
  WizardForm.DiskSpaceLabel.Visible := False;
  WizardForm.FinishedHeadingLabel.Font.Color := $334020;
end;

procedure LayoutLocationPage();
var
  ArtWidth, X, Y, W, H, BrowseW: Integer;
begin
  WizardForm.MainPanel.Visible := False;
  WizardForm.Bevel1.Visible := False;
  WizardForm.InnerNotebook.SetBounds(0, 0, WizardForm.InnerPage.ClientWidth, WizardForm.InnerPage.ClientHeight);
  H := WizardForm.SelectDirPage.ClientHeight;
  ArtWidth := H * 164 div 314;
  Poster.SetBounds(0, 0, ArtWidth, H);
  X := ArtWidth + ScaleX(23);
  W := WizardForm.SelectDirPage.ClientWidth - X - ScaleX(21);
  Y := (H - ScaleY(190)) div 2;
  VersionLabel.SetBounds(X, Y, W, ScaleY(18));
  WizardForm.SelectDirLabel.SetBounds(X, Y + ScaleY(23), W, ScaleY(51));
  Intro.SetBounds(X, Y + ScaleY(80), W, ScaleY(41));
  WizardForm.SelectDirBrowseLabel.SetBounds(X, Y + ScaleY(132), W, ScaleY(21));
  BrowseW := WizardForm.DirBrowseButton.Width;
  WizardForm.DirEdit.SetBounds(X, Y + ScaleY(159), W - BrowseW - ScaleX(6), WizardForm.DirEdit.Height);
  WizardForm.DirBrowseButton.SetBounds(X + W - BrowseW, WizardForm.DirEdit.Top - ScaleY(1), BrowseW, WizardForm.DirBrowseButton.Height);
  WizardForm.NextButton.Caption := SetupMessage(msgButtonInstall);
  WizardForm.ActiveControl := WizardForm.NextButton;
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if CurPageID = wpSelectDir then
    LayoutLocationPage()
  else begin
    WizardForm.MainPanel.Visible := True;
    WizardForm.InnerNotebook.SetBounds(InnerLeft, InnerTop, InnerWidth, InnerHeight);
  end;
end;
