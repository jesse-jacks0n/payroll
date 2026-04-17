; ═══════════════════════════════════════════════════════════
;  Inno Setup Script for Payroll Management System
;  Maranatha Faith Assemblies
; ═══════════════════════════════════════════════════════════
;
;  PREREQUISITES:
;    1. Download & install Inno Setup from https://jrsoftware.org/isdl.php
;    2. Build the project in Release mode first:
;       MSBuild payroll.csproj /p:Configuration=Release
;    3. Open THIS file in Inno Setup Compiler and click Build → Compile
;
;  OUTPUT: Creates an installer EXE in the "installer_output" folder
; ═══════════════════════════════════════════════════════════

#define MyAppName "Payroll Management System"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "Maranatha Faith Assemblies"
#define MyAppURL "https://www.maranathafa.org"
#define MyAppExeName "payroll.exe"

[Setup]
AppId={{B7F4E3D2-9A1C-4E5B-8D6F-A2C3E4F5A6B7}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}
DefaultDirName={pf}\{#MyAppName}
DefaultGroupName={#MyAppName}
AllowNoIcons=yes
; Output directory relative to this .iss file
OutputDir=installer_output
OutputBaseFilename=PayrollSetup_{#MyAppVersion}
SetupIconFile=app.ico
Compression=lzma
SolidCompression=yes
WizardStyle=modern
DisableProgramGroupPage=yes
PrivilegesRequired=admin
LicenseFile=
; Minimum Windows version
MinVersion=6.1

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
Name: "quicklaunchicon"; Description: "{cm:CreateQuickLaunchIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked; OnlyBelowVersion: 6.1; Check: not IsAdminInstallMode

[Files]
; Main application
Source: "bin\Release\payroll.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "bin\Release\payroll.pdb"; DestDir: "{app}"; Flags: ignoreversion

; SQLite DLL
Source: "bin\Release\System.Data.SQLite.dll"; DestDir: "{app}"; Flags: ignoreversion

; SQLite native interop DLLs (x86 and x64)
Source: "bin\Release\x86\SQLite.Interop.dll"; DestDir: "{app}\x86"; Flags: ignoreversion
Source: "bin\Release\x64\SQLite.Interop.dll"; DestDir: "{app}\x64"; Flags: ignoreversion

; NOTE: Don't include payroll.db — it will be auto-created on first run

; Branding image (used at runtime for header logo + app icon)
Source: "salary.png"; DestDir: "{app}"; Flags: ignoreversion

; Application icon
Source: "app.ico"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\{#MyAppExeName}"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{commondesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
; Clean up the database on uninstall (optional — user may want to keep it)
; Type: files; Name: "{app}\payroll.db"

