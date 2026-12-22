; 安裝程式。裝在使用者自己的資料夾，不用系統管理員密碼。
#ifndef Version
  #define Version "0.1.0"
#endif
[Setup]
AppId={{6B0F6D5E-6C0B-4B7F-9A53-3F0B2B7C9A11}
AppName=游標助教
AppVersion={#Version}
AppPublisher=heycheng
AppPublisherURL=https://github.com/howard118008y-commits/cursor-tutor-mobile
VersionInfoVersion={#Version}
DefaultDirName={localappdata}\Programs\CursorTutor
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
DisableWelcomePage=yes
DisableDirPage=yes
DisableProgramGroupPage=yes
CloseApplications=force
RestartApplications=no
WizardStyle=modern
SetupIconFile=CursorTutor\icon.ico
UninstallDisplayIcon={app}\CursorTutor.exe
UninstallDisplayName=游標助教
OutputDir=out
OutputBaseFilename=cursor-tutor-{#Version}-windows
Compression=none

[Files]
Source: "out\app\CursorTutor.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\游標助教"; Filename: "{app}\CursorTutor.exe"
Name: "{autodesktop}\游標助教"; Filename: "{app}\CursorTutor.exe"; Tasks: desktop

[Tasks]
Name: desktop; Description: "在桌面放一個圖示"

[Registry]
; 移除時，順便拿掉「開機時自己打開」。
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "CursorTutor"; Flags: uninsdeletevalue dontcreatekey

[Run]
Filename: "{app}\CursorTutor.exe"; Description: "現在打開游標助教"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/f /im CursorTutor.exe"; Flags: runhidden; RunOnceId: "StopApp"

[UninstallDelete]
; 設定和鑰匙一起刪掉，不留在電腦裡。
Type: filesandordirs; Name: "{userappdata}\CursorTutor"
Type: filesandordirs; Name: "{localappdata}\CursorTutor"

[Messages]
SetupAppTitle=安裝
SetupWindowTitle=安裝 %1
UninstallAppTitle=移除
UninstallAppFullTitle=移除 %1
ButtonBack=上一步(&B)
ButtonNext=下一步(&N)
ButtonInstall=安裝(&I)
ButtonCancel=取消
ButtonFinish=完成(&F)
ExitSetupTitle=離開安裝
ExitSetupMessage=還沒裝完，現在離開就不會裝好。%n%n要離開嗎？
WizardSelectTasks=要不要放圖示
SelectTasksDesc=選好後按「下一步」。
SelectTasksLabel2=想要的打勾：
WizardReady=準備好了
ReadyLabel1=按「安裝」就會把 [name] 裝到這台電腦。
ReadyLabel2a=按「安裝」開始，想改設定就按「上一步」。
ReadyLabel2b=按「安裝」開始。
ReadyMemoTasks=要做的事：
WizardPreparing=正在準備
PreparingDesc=正在準備安裝 [name]。
WizardInstalling=正在安裝
InstallingLabel=請等一下，正在安裝 [name]。
FinishedHeadingLabel=[name] 裝好了
FinishedLabelNoIcons=已經可以用了。
FinishedLabel=已經可以用了。之後從開始功能表就能打開。
ClickFinish=按「完成」結束安裝。
StatusClosingApplications=正在關閉舊的版本…
StatusCreateDirs=正在建立資料夾…
StatusExtractFiles=正在放檔案…
StatusCreateIcons=正在建立圖示…
StatusCreateRegistryEntries=正在寫入設定…
StatusSavingUninstall=正在記錄怎麼移除…
StatusRunProgram=快好了…
ConfirmUninstall=要把 %1 從這台電腦移除嗎？你的設定和鑰匙也會一起刪掉。
UninstallStatusLabel=請等一下，正在移除 %1。
UninstalledAll=%1 已經移除了。
StatusUninstalling=正在移除 %1…
