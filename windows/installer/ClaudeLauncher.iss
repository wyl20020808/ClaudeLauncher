; Claude 多开启动器 Windows 安装程序（Inno Setup 6）。由 scripts/setup.ps1 调用 ISCC 生成。
; 按当前用户安装到 %LOCALAPPDATA%\Programs，不需要管理员权限。应用内更新下载本 Setup，以
; /SILENT /SUPPRESSMSGBOXES /NORESTART /RELAUNCH=1 运行（只显示中文进度窗口），装好后重新打开启动器。
; 卸载只删除本程序安装的文件和更新残留；绝不删除任何账号数据目录
; （%APPDATA%\Claude-*、%LOCALAPPDATA%\Claude-Data、商店版 Packages 目录）或启动器日志/状态目录。

#ifndef AppVersion
  #define AppVersion "2.0.5"
#endif
#ifndef FileVersion
  #define FileVersion "2.0.5.0"
#endif
#ifndef SourceExe
  #define SourceExe "..\artifacts\bin\ClaudeLauncher.exe"
#endif
#ifndef OutputDir
  #define OutputDir "..\artifacts\setup"
#endif

[Setup]
AppId={{7E3C2B5A-4F1D-4C8E-9A61-2D5B8E0C6F14}
AppName=Claude Master
AppVersion={#AppVersion}
AppVerName=Claude Master {#AppVersion}
VersionInfoVersion={#FileVersion}
VersionInfoProductName=Claude Master
VersionInfoDescription=Claude Master 安装程序
DefaultDirName={autopf}\Claude 多开启动器
DefaultGroupName=Claude Master
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
; 与清单 minimumOS 一致。
MinVersion=10.0.19041
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir={#OutputDir}
OutputBaseFilename=ClaudeLauncherSetup-{#AppVersion}
SetupIconFile=..\assets\app.ico
UninstallDisplayIcon={app}\ClaudeLauncher.exe
UninstallDisplayName=Claude Master
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
; 旧版 Master 未退出就中止，不通过 Restart Manager 或窗口消息关闭任何程序。
CloseApplications=no
RestartApplications=no

[Languages]
; 简体中文向导文字，取自 Inno Setup 官方源码 Files/Languages/ChineseSimplified.isl（6.5.0+）。
Name: "chs"; MessagesFile: "ChineseSimplified.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#SourceExe}"; DestDir: "{app}"; DestName: "ClaudeLauncher.exe"; Flags: ignoreversion
Source: "{#ExtractFilePath(SourceExe)}ClaudeNetworkObserver.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\Claude Master"; Filename: "{app}\ClaudeLauncher.exe"
Name: "{group}\卸载 Claude Master"; Filename: "{uninstallexe}"
Name: "{autodesktop}\Claude Master"; Filename: "{app}\ClaudeLauncher.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\ClaudeLauncher.exe"; Description: "{cm:LaunchProgram,Claude Master}"; Flags: nowait postinstall skipifsilent unchecked
; 应用内更新的静默安装：完成后重新打开启动器。


[UninstallDelete]
; 自建更新在程序旁留下的备份与中间文件，仅限安装目录内。
Type: files; Name: "{app}\ClaudeLauncher.exe.previous-*.exe"
Type: files; Name: "{app}\ClaudeLauncher.exe.new-*"
Type: files; Name: "{app}\ClaudeLauncher.exe.failed-*.exe"

[Code]
// 用户确认安装后，只等旧版 Master 自行退出。检测失败或超时均在卸载前中止。
const
  AppKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{7E3C2B5A-4F1D-4C8E-9A61-2D5B8E0C6F14}_is1';

var
  OldUninstaller, OldVersion, OldLocation: String;

function LauncherRunning(): Boolean;
var
  Locator, Service, Items: Variant;
  Path: String;
begin
  Path := AddBackslash(OldLocation) + 'ClaudeLauncher.exe';
  StringChangeEx(Path, '\', '\\', True);
  StringChangeEx(Path, '''', '\''', True);
  Locator := CreateOleObject('WbemScripting.SWbemLocator');
  Service := Locator.ConnectServer('.', 'root\CIMV2');
  Items := Service.ExecQuery('SELECT ProcessId FROM Win32_Process WHERE ExecutablePath = ''' + Path + '''');
  Result := Items.Count > 0;
end;

function RelaunchRequested(): Boolean;
begin
  Result := WizardSilent and (ExpandConstant('{param:RELAUNCH|0}') = '1');
end;

function InitializeSetup(): Boolean;
begin
  Result := True;
  if RegQueryStringValue(HKCU, AppKey, 'UninstallString', OldUninstaller) then begin
    OldUninstaller := RemoveQuotes(OldUninstaller);
    if not RegQueryStringValue(HKCU, AppKey, 'DisplayVersion', OldVersion) then OldVersion := '';
    if not RegQueryStringValue(HKCU, AppKey, 'InstallLocation', OldLocation) then OldLocation := '';
    Result := SuppressibleMsgBox('检测到已安装 ' + OldVersion + '，将先卸载再安装新版。' + #13#10 +
      '只卸载启动器程序本身，不删除任何账号数据，不退出 Claude。', mbConfirmation, MB_OKCANCEL, IDOK) = IDOK;
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  I, Code: Integer;
begin
  Result := '';
  if OldUninstaller = '' then Exit;
  if OldLocation <> '' then begin
    try
      for I := 1 to 50 do begin
        if not LauncherRunning() then Break;
        Sleep(200);
      end;
      if LauncherRunning() then begin
        Result := '旧版 Master 仍在运行，安装已中止。请从托盘手动退出 Master 后再试，无需退出 Claude。';
        Exit;
      end;
    except
      Result := '无法检查启动器是否正在运行：' + GetExceptionMessage + '。已中止安装，旧版仍可使用。';
      Exit;
    end;
  end;
  // 进度窗口里告诉用户当前在做什么（卸载程序本身静默运行）。
  WizardForm.PreparingLabel.Caption := '正在卸载旧版 ' + OldVersion + '（只卸载启动器程序，账号数据不受影响）…';
  WizardForm.PreparingLabel.Visible := True;
  if not Exec(OldUninstaller, '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART', '', SW_HIDE, ewWaitUntilTerminated, Code) or (Code <> 0) then begin
    Result := '旧版卸载失败（代码 ' + IntToStr(Code) + '）。已中止安装，旧版仍可使用。';
    Exit;
  end;
  // 卸载程序会复制到临时目录继续运行，等卸载项和旧卸载程序文件都消失才算完成。
  for I := 1 to 150 do begin
    if not RegKeyExists(HKCU, AppKey) and not FileExists(OldUninstaller) then Exit;
    Sleep(200);
  end;
  Result := '旧版卸载未在 30 秒内完成，已中止安装。请稍后重试。';
end;

procedure CurStepChanged(CurStep: TSetupStep);
var ResultCode: Integer;
begin
  if (CurStep = ssDone) and RelaunchRequested() then begin
    if not Exec(ExpandConstant('{app}\ClaudeLauncher.exe'), '', '', SW_SHOWNORMAL, ewNoWait, ResultCode) then
      MsgBox('安装已完成，但启动器未能重新打开。请从开始菜单启动，或重新运行安装程序。' + #13#10 + ExpandConstant('{app}\ClaudeLauncher.exe'), mbError, MB_OK);
  end;
end;
