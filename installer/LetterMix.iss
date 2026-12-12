; Inno Setup script for the Windows installer (LetterMix-Setup.exe).
; Build:  iscc /DAppVersion=1.0.0 /DSourceDir=..\dist\publish installer\LetterMix.iss
; SourceDir is the folder made by:
;   dotnet publish LetterMix.csproj -c Release -r win-x64 --self-contained true
;     -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o dist/publish

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\dist\publish"
#endif

[Setup]
AppId={{4D2C8E71-9A36-4B5F-A1D8-6E03F7B92C15}
AppName=Letter Mix
AppVersion={#AppVersion}
AppVerName=Letter Mix {#AppVersion}
AppPublisher=WilBrown Creative
AppPublisherURL=https://wilbrown.net/lettermix/
AppSupportURL=https://github.com/willowbrown/LetterMix/issues
AppUpdatesURL=https://github.com/willowbrown/LetterMix/releases
VersionInfoVersion={#AppVersion}
DefaultDirName={autopf}\Letter Mix
DefaultGroupName=Letter Mix
DisableProgramGroupPage=yes
; installs for just you without asking for admin rights; the dialog lets people choose "all users" instead
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\dist
OutputBaseFilename=LetterMix-Setup
SetupIconFile=..\LetterMix.ico
UninstallDisplayIcon={app}\LetterMix.exe
UninstallDisplayName=Letter Mix
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a &desktop shortcut"; GroupDescription: "Shortcuts:"; Flags: unchecked

[Files]
Source: "{#SourceDir}\LetterMix.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\Letter Mix"; Filename: "{app}\LetterMix.exe"; IconFilename: "{app}\LetterMix.exe"
Name: "{autodesktop}\Letter Mix"; Filename: "{app}\LetterMix.exe"; IconFilename: "{app}\LetterMix.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\LetterMix.exe"; Description: "Start Letter Mix"; Flags: nowait postinstall skipifsilent
