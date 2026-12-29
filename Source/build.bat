@echo off
rem Builds ELK.dll against KSP's own managed assemblies plus the shared
rem ToolbarControl install (no SDK or NuGet package required - uses the C#
rem compiler bundled with the .NET Framework). The DLL is written into this
rem repo's GameData/ELK/Plugins only; copying it into a KSP install is up
rem to you. KSP below is used for the reference assemblies: set it to your
rem own install path if it differs.

set "KSP=E:\SteamBackup\Kerbal Space Program"
set "MANAGED=%KSP%\KSP_x64_Data\Managed"
set "TOOLBAR=%KSP%\GameData\001_ToolbarControl\Plugins"
set "OUT=%~dp0..\GameData\ELK\Plugins"
set "CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"

"%CSC%" /noconfig /nostdlib+ /target:library /optimize+ /nologo ^
 /out:"%OUT%\ELK.dll" ^
 /r:"%MANAGED%\mscorlib.dll" ^
 /r:"%MANAGED%\System.dll" ^
 /r:"%MANAGED%\System.Core.dll" ^
 /r:"%MANAGED%\UnityEngine.dll" ^
 /r:"%MANAGED%\UnityEngine.CoreModule.dll" ^
 /r:"%MANAGED%\UnityEngine.InputLegacyModule.dll" ^
 /r:"%MANAGED%\UnityEngine.IMGUIModule.dll" ^
 /r:"%MANAGED%\UnityEngine.UI.dll" ^
 /r:"%MANAGED%\Assembly-CSharp.dll" ^
 /r:"%TOOLBAR%\ToolbarControl.dll" ^
 "%~dp0ElkBind.cs" ^
 "%~dp0ElkJoysticks.cs" ^
 "%~dp0ElkInputNames.cs" ^
 "%~dp0ElkCapture.cs" ^
 "%~dp0ElkConflicts.cs" ^
 "%~dp0ElkShared.cs" ^
 "%~dp0ElkConfig.cs" ^
 "%~dp0ElkSlots.cs" ^
 "%~dp0ElkNodes.cs" ^
 "%~dp0ElkLog.cs" ^
 "%~dp0ElkGroups.cs" ^
 "%~dp0ElkSets.cs" ^
 "%~dp0ElkVesselModule.cs" ^
 "%~dp0ElkNavball.cs" ^
 "%~dp0Bridges\ElkReflection.cs" ^
 "%~dp0Bridges\ElkNavBridge.cs" ^
 "%~dp0Bridges\ElkScanBridge.cs" ^
 "%~dp0Bridges\ElkAaKeys.cs" ^
 "%~dp0Bridges\ElkAaBridge.cs" ^
 "%~dp0Bridges\ElkMjBridge.cs" ^
 "%~dp0Bridges\ElkKrillBridge.cs" ^
 "%~dp0ElkAddon.cs" ^
 "%~dp0ElkToolbarApp.cs" ^
 "%~dp0ElkWindow.cs" ^
 "%~dp0ElkNamesWindow.cs"

if not %errorlevel%==0 (echo BUILD FAILED & exit /b 1)
echo OK: ELK.dll built into "%OUT%"
