#define MyAppName "KTHC UPDATE - VĂN PHÒNG HÀ NỘI 11"
#ifndef MyAppVersion
  #define MyAppVersion "1.01.0"
#endif
#define MyAppPublisher "VĂN PHÒNG HÀ NỘI 11"
#define MyAppExeName "KTHCUpdateAgent.exe"

[Setup]
AppId={{A5B44D31-0D77-4E29-9C83-0B5E7C1A2411}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\KTHC UPDATE
DefaultGroupName=KTHC UPDATE
DisableProgramGroupPage=yes
OutputDir=..\installer
OutputBaseFilename=KTHC_UPDATE_Setup
SetupIconFile=..\Updater\app.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=admin
ArchitecturesAllowed=x86 x64
ArchitecturesInstallIn64BitMode=x64

; Không khai báo Vietnamese.isl ở đây vì runner Inno Setup trên GitHub
; trước đó báo thiếu tệp Languages\Vietnamese.isl và làm dừng quá trình build.
; Để Inno Setup dùng ngôn ngữ mặc định, tránh lỗi biên dịch.

[Files]
Source: "..\publish\win-x64\KTHCUpdateAgent.exe"; DestDir: "{app}"; DestName: "{#MyAppExeName}"; Flags: ignoreversion; Check: Is64BitInstallMode
Source: "..\publish\win-x86\KTHCUpdateAgent.exe"; DestDir: "{app}"; DestName: "{#MyAppExeName}"; Flags: ignoreversion; Check: not Is64BitInstallMode

[Icons]
Name: "{autoprograms}\KTHC UPDATE"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\KTHC UPDATE"; Filename: "{app}\{#MyAppExeName}"

[Run]
; Chạy dưới tài khoản người dùng khởi chạy bộ cài.
; app.manifest yêu cầu quyền Administrator nên Windows sẽ hiện UAC riêng cho ứng dụng.
; Chạy ứng dụng bằng quyền của Setup đã được nâng quyền Administrator.
; Không dùng runasoriginaluser vì EXE có manifest requireAdministrator (tránh lỗi 740).
Filename: "{app}\{#MyAppExeName}"; Description: "Mở KTHC UPDATE"; Flags: postinstall nowait skipifsilent
