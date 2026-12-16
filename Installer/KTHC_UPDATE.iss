#define MyAppName "KTHC UPDATE - VĂN PHÒNG HÀ NỘI 11"
#ifndef MyAppVersion
  #define MyAppVersion "24.2.0"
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
; Một bộ cài tự chọn đúng EXE theo kiến trúc Windows.
; Windows 11 chỉ có bản 64-bit; Windows 10 có thể là 32-bit hoặc 64-bit.

[Languages]
Name: "vietnamese"; MessagesFile: "compiler:Languages\Vietnamese.isl"


[Files]
Source: "..\publish\win-x64\KTHCUpdateAgent.exe"; DestDir: "{app}"; DestName: "{#MyAppExeName}"; Flags: ignoreversion; Check: Is64BitInstallMode
Source: "..\publish\win-x86\KTHCUpdateAgent.exe"; DestDir: "{app}"; DestName: "{#MyAppExeName}"; Flags: ignoreversion; Check: not Is64BitInstallMode

[Icons]
Name: "{autoprograms}\KTHC UPDATE"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\KTHC UPDATE"; Filename: "{app}\{#MyAppExeName}"

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Mở KTHC UPDATE"; Flags: postinstall nowait skipifsilent
