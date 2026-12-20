; ============================================================================
;  InkTeach 安装包（Inno Setup 6；由 publish.ps1 自动调用，不用手动跑）
;
;  几条设计决定，都和"自动更新"绑在一起看：
;
;   1. PrivilegesRequired=lowest → **每用户安装**（默认装到
;      %LOCALAPPDATA%\Programs\InkTeach-Safe）。三个理由：
;        ① 教室机器多半没有管理员权限，装"只给当前用户"不用输密码；
;        ② 不弹 UAC：双击 → 直接装完（用户 2026-09-29 要的"简单点操作"；
;           目录页允许教室还原卡用户选 D 盘的专用安装目录；其他页面沿用简化流程）；
;        ③ **最关键**：App 的"下载 → 换壳 → 重启"更新需要能写自己的目录。
;           装到 Program Files 就得每次更新弹 UAC（或者干脆失败）。
;
;   2. 卸载仅处理 Inno 安装清单内的文件，禁止递归删除安装目录。
;
;   3. 请先正常退出 InkTeach，安装器交给 Restart Manager 处理占用，不强杀进程。
;
;   4. 中文界面用社区翻译 ChineseSimplified.isl（Inno 官方不带中文；取自
;      kira-96/Inno-Setup-Chinese-Simplified-Translation，MIT），随仓库放在
;      installer\ 下，见 THIRD-PARTY-NOTICES.md。
;
;   5. 保留所有历史更新备份，避免清理用户个人文件。
;
;  版本号 / 包目录由 publish.ps1 用 /D 传进来（保证和 exe 里的版本同源）。
; ============================================================================

#define AppName "InkTeach"
#define AppExeName "InkTeach.exe"
#define AppPublisher "XueRenYi0"
#define AppUrl "https://github.com/XueRenYi0/InkTeach"

#ifndef AppVersion
  #define AppVersion "0.0.0-dev"
#endif
#ifndef PayloadDir
  #define PayloadDir "..\dist\InkTeach-0.0.0-win-x64"
#endif
#ifndef OutDir
  #define OutDir "..\dist"
#endif
#ifndef OutputBaseName
  #define OutputBaseName "InkTeach-Setup-" + AppVersion
#endif

[Setup]
; AppId 是"同一个软件"的身份证：升级时按它找旧版本，不会装成两份。
AppId={{7E2C4B1A-9D3F-4A6E-B8C1-5F0A2D7E9C34}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL={#AppUrl}
AppSupportURL={#AppUrl}
AppUpdatesURL={#AppUrl}
; 语言：默认按系统 UI 语言自动匹配；显式打开选择页，让用户能改。
; 多语言文案见 [Languages]；App 自己的语言在设置里另选（安装语言只做首次默认值）。
ShowLanguageDialog=yes
UsePreviousLanguage=no
DefaultDirName={localappdata}\Programs\InkTeach-Safe
UsePreviousAppDir=yes
; 旧版卸载日志包含整目录删除规则，必须覆盖而非继续追加。
UninstallLogMode=overwrite
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
; 除目录页之外继续保留简化流程，用户可以把程序和数据装到非系统盘。
; 桌面图标不再问（原来是个 checkedonce 任务页），直接建——教室机器上没人会拒绝它。
DisableWelcomePage=yes
DisableDirPage=no
DisableReadyPage=yes
DisableFinishedPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
OutputDir={#OutDir}
OutputBaseFilename={#OutputBaseName}
SetupIconFile=..\src\InkTeach\assets\InkTeach.ico
UninstallDisplayIcon={app}\{#AppExeName}
UninstallDisplayName={#AppName}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
AllowNoIcons=yes
VersionInfoVersion={#AppVersion}
VersionInfoCompany={#AppPublisher}
VersionInfoDescription={#AppName}
VersionInfoProductName={#AppName}
VersionInfoProductVersion={#AppVersion}

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "chinese"; MessagesFile: "ChineseSimplified.isl"
Name: "japanese"; MessagesFile: "compiler:Languages\Japanese.isl"
Name: "korean"; MessagesFile: "compiler:Languages\Korean.isl"
Name: "german"; MessagesFile: "compiler:Languages\German.isl"
Name: "french"; MessagesFile: "compiler:Languages\French.isl"
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"
Name: "italian"; MessagesFile: "compiler:Languages\Italian.isl"

[Files]
; 预检用清单也保存在安装器内，安装前提取到临时目录。
Source: "{#PayloadDir}\assets\inkteach-files.sha256"; Flags: dontcopy
; 递归包含 payload
Source: "{#PayloadDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Tasks]
Name: "extraicons"; Description: "在桌面创建「白板」和「视频展台」独立快捷图标"; GroupDescription: "桌面快捷方式："

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExeName}"; WorkingDir: "{app}"; Comment: "{#AppName}"
; 桌面图标：**无条件建**（原来挂在 Tasks 上，为了让"零点击安装"成立，任务页整个不要了）
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExeName}"; WorkingDir: "{app}"; Comment: "{#AppName}"
Name: "{autodesktop}\{#AppName} 白板"; Filename: "{app}\{#AppExeName}"; Parameters: "--board"; WorkingDir: "{app}"; IconFilename: "{app}\assets\InkTeach-Board.ico"; Comment: "直接打开 {#AppName} 白板"; Tasks: extraicons
Name: "{autodesktop}\{#AppName} 视频展台"; Filename: "{app}\{#AppExeName}"; Parameters: "--doccam"; WorkingDir: "{app}"; IconFilename: "{app}\assets\InkTeach-DocCam.ico"; Comment: "直接打开 {#AppName} 视频展台"; Tasks: extraicons
Name: "{autoprograms}\{#AppName} 白板"; Filename: "{app}\{#AppExeName}"; Parameters: "--board"; WorkingDir: "{app}"; IconFilename: "{app}\assets\InkTeach-Board.ico"; Comment: "直接打开 {#AppName} 白板"
Name: "{autoprograms}\{#AppName} 视频展台"; Filename: "{app}\{#AppExeName}"; Parameters: "--doccam"; WorkingDir: "{app}"; IconFilename: "{app}\assets\InkTeach-DocCam.ico"; Comment: "直接打开 {#AppName} 视频展台"

[Registry]
; 只注册“打开方式/右键”，**不写 .pdf/.pptx 的默认关联**。
Root: HKCU; Subkey: "Software\Classes\Applications\InkTeach.exe"; ValueType: string; ValueName: "FriendlyAppName"; ValueData: "InkTeach 批注"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\Applications\InkTeach.exe\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\InkTeach.exe"" --doc ""%1"""; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\Applications\InkTeach.exe\SupportedTypes"; ValueType: string; ValueName: ".pdf"; ValueData: ""; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\Applications\InkTeach.exe\SupportedTypes"; ValueType: string; ValueName: ".ppt"; ValueData: ""; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\Applications\InkTeach.exe\SupportedTypes"; ValueType: string; ValueName: ".pptx"; ValueData: ""; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\Applications\InkTeach.exe\SupportedTypes"; ValueType: string; ValueName: ".pps"; ValueData: ""; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\Applications\InkTeach.exe\SupportedTypes"; ValueType: string; ValueName: ".ppsx"; ValueData: ""; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\.pdf\OpenWithList"; ValueType: string; ValueName: "InkTeach.exe"; ValueData: ""; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Classes\.ppt\OpenWithList"; ValueType: string; ValueName: "InkTeach.exe"; ValueData: ""; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Classes\.pptx\OpenWithList"; ValueType: string; ValueName: "InkTeach.exe"; ValueData: ""; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Classes\.pps\OpenWithList"; ValueType: string; ValueName: "InkTeach.exe"; ValueData: ""; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Classes\.ppsx\OpenWithList"; ValueType: string; ValueName: "InkTeach.exe"; ValueData: ""; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\.pdf\shell\InkTeach"; ValueType: string; ValueName: ""; ValueData: "用 InkTeach 打开"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\.pdf\shell\InkTeach"; ValueType: string; ValueName: "Icon"; ValueData: "{app}\InkTeach.exe"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\.pdf\shell\InkTeach\command"; ValueType: string; ValueName: ""; ValueData: """{app}\InkTeach.exe"" --doc ""%1"""; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\.ppt\shell\InkTeach"; ValueType: string; ValueName: ""; ValueData: "用 InkTeach 放映"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\.ppt\shell\InkTeach\command"; ValueType: string; ValueName: ""; ValueData: """{app}\InkTeach.exe"" --doc ""%1"""; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\.pptx\shell\InkTeach"; ValueType: string; ValueName: ""; ValueData: "用 InkTeach 放映"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\.pptx\shell\InkTeach\command"; ValueType: string; ValueName: ""; ValueData: """{app}\InkTeach.exe"" --doc ""%1"""; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\.pps\shell\InkTeach"; ValueType: string; ValueName: ""; ValueData: "用 InkTeach 放映"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\.pps\shell\InkTeach\command"; ValueType: string; ValueName: ""; ValueData: """{app}\InkTeach.exe"" --doc ""%1"""; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\.ppsx\shell\InkTeach"; ValueType: string; ValueName: ""; ValueData: "用 InkTeach 放映"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\.ppsx\shell\InkTeach\command"; ValueType: string; ValueName: ""; ValueData: """{app}\InkTeach.exe"" --doc ""%1"""; Flags: uninsdeletekey

[Run]
Filename: "{app}\{#AppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(AppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent

[Code]
procedure SHChangeNotify(EventId: Integer; Flags: Cardinal; Item1: Integer; Item2: Integer);
  external 'SHChangeNotify@shell32.dll stdcall';

function GetFileAttributesW(Path: String): LongWord;
  external 'GetFileAttributesW@kernel32.dll stdcall';

function PlainPath(P: String): Boolean;
var Parent: String; Attr: LongWord;
begin
  Result := False;
  while P <> '' do
  begin
    Attr := GetFileAttributesW(P);
    if (Attr <> $FFFFFFFF) and ((Attr and $400) <> 0) then Exit;
    Parent := ExtractFileDir(P);
    if Parent = P then Break;
    P := Parent;
  end;
  Result := True;
end;

function EmptyOrDataOnlyDir(P: String): Boolean;
var Rec: TFindRec;
begin
  Result := False;
  if FindFirst(AddBackslash(P) + '*', Rec) then
  try
    Result := True;
    repeat
      if (Rec.Name <> '.') and (Rec.Name <> '..') then
        if (CompareText(Rec.Name, 'InkTeach-data') <> 0) or ((Rec.Attributes and $10) = 0)
          or ((Rec.Attributes and $400) <> 0) then
        begin Result := False; Exit; end;
    until not FindNext(Rec);
  finally FindClose(Rec); end;
end;

function ManifestHash(const Lines: TArrayOfString; Name: String): String;
var I, Tab: Integer;
begin
  Result := '';
  for I := 0 to GetArrayLength(Lines) - 1 do
  begin
    Tab := Pos(#9, Lines[I]);
    if (Tab = 65) and (CompareText(Copy(Lines[I], Tab + 1, MaxInt), Name) = 0) then
    begin Result := Copy(Lines[I], 1, 64); Exit; end;
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Root, OldManifest, NewManifest, Relative, Target, Expected: String;
  OldLines, NewLines: TArrayOfString;
  I, Tab: Integer;
  Attr: LongWord;
begin
  Root := RemoveBackslash(WizardDirValue);
  Result := '请选择专用安装目录（如 D:\InkTeach-Safe）。已有其他文件或非安全安装记录的目录不能覆盖。';
  { 允许其他盘，但仍要求安全版专用目录名，不复用旧的任意安装目录。 }
  if CompareText(ExtractFileName(Root), 'InkTeach-Safe') <> 0 then Exit;
  if Length(ExtractFileDrive(Root)) <> 2 then Exit;
  if not PlainPath(Root) then Exit;
  if not PlainPath(AddBackslash(Root) + 'InkTeach-data') then Exit;
  OldManifest := AddBackslash(Root) + 'assets\inkteach-files.sha256';
  if not PlainPath(OldManifest) then Exit;
  if (not DirExists(Root)) or EmptyOrDataOnlyDir(Root) then
  begin Result := ''; Exit; end;
  if not LoadStringsFromFile(OldManifest, OldLines) then Exit;
  Expected := ManifestHash(OldLines, 'InkTeach.exe');
  if (Expected = '') or (not FileExists(AddBackslash(Root) + 'InkTeach.exe')) then Exit;
  if not PlainPath(AddBackslash(Root) + 'InkTeach.exe') then Exit;
  if CompareText(GetSHA256OfFile(AddBackslash(Root) + 'InkTeach.exe'), Expected) <> 0 then Exit;

  ExtractTemporaryFile('inkteach-files.sha256');
  NewManifest := ExpandConstant('{tmp}\inkteach-files.sha256');
  if not LoadStringsFromFile(NewManifest, NewLines) then Exit;
  for I := 0 to GetArrayLength(NewLines) - 1 do
  begin
    Tab := Pos(#9, NewLines[I]);
    if Tab <> 65 then Exit;
    Relative := Copy(NewLines[I], Tab + 1, MaxInt);
    if Relative = '' then Exit;
    if (Relative[1] = '/') or (Pos('..', Relative) > 0)
      or (Pos(':', Relative) > 0) or (Pos('\', Relative) > 0) then Exit;
    Target := Relative;
    StringChangeEx(Target, '/', '\', True);
    Target := AddBackslash(Root) + Target;
    if not PlainPath(Target) then Exit;
    Attr := GetFileAttributesW(Target);
    if Attr <> $FFFFFFFF then
    begin
      if (Attr and $10) <> 0 then Exit;
      Expected := ManifestHash(OldLines, Relative);
      if Expected = '' then Exit;
      if CompareText(GetSHA256OfFile(Target), Expected) <> 0 then Exit;
    end;
  end;
  Result := '';
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  LangFile: String;
begin
  { 把安装时选的语言写给 App 首次启动用。App 的 ui.lang 设置优先；
    这里只是“没设置过时的默认值”。 }
  if CurStep = ssPostInstall then
  begin
    if CompareText(ExtractFileDrive(ExpandConstant('{app}')), ExtractFileDrive(ExpandConstant('{win}'))) <> 0 then
      LangFile := ExpandConstant('{app}\InkTeach-data\install-language.txt')
    else
      LangFile := ExpandConstant('{userappdata}\InkTeach\install-language.txt');
    if PlainPath(LangFile) and not FileExists(LangFile) then
    begin
      ForceDirectories(ExtractFileDir(LangFile));
      SaveStringToFile(LangFile, ActiveLanguage, False);
    end;
    { 让资源管理器立刻刷新“打开方式/右键菜单”。 }
    SHChangeNotify($08000000, 0, 0, 0);
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  { 卸载时清掉“开机自动启动”的当前用户登记（不需要管理员）。
    Run 值由软件设置页写入；StartupApproved 里是任务管理器的开关状态。 }
  if CurUninstallStep = usPostUninstall then
  begin
    RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'InkTeach');
    RegDeleteValue(HKCU,
      'Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run',
      'InkTeach');
  end;
end;
