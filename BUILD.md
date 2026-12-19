# Building PowerPilot 1.2

Author • [Banti Kumar](https://github.com/bantikumarsatlokashram)

For Windows x64. Open Guide.html for the Hindi and English installation, operation and firmware instructions.

## Build

On a Windows development machine with .NET SDK 10, Inno Setup 6 and PowerShell 7 installed, open PowerShell in this directory and run

    .\Build.ps1 -ISCC 'C:\Program Files (x86)\Inno Setup 6\ISCC.exe'

SDK 10.0.405 and Inno Setup 6.7.3 were used for the packaged build. NuGet restore needs network access on the first build. The output is in dist. To build only the standalone executable run

    dotnet publish PowerPilot.csproj -c Release -r win-x64 --self-contained true -o dist

The .NET runtime and WPF are included. SQLite uses Windows winsqlite3. Pilot.ico and Pilot.png are included. Running logo.py with Python and Pillow is optional.

## Tests

Run the published PowerPilot.exe with --test from a writable test folder. The suite uses an independent test-* folder and opens transient test windows. The call to Windows Task Scheduler uses validation only. OS power commands are intercepted. Inspect tests.txt in that folder. Exit code 1 writes failure.txt in the working directory.
Run node BridgeTest.cjs for isolated simulation of the VS Code protocol. Do not use live power commands for automated tests.

## Source map

- Model.cs contains recurrence, storage, conflicts and settings.
- Agent.cs implements desktop lifecycle, countdown, review and power dispatch.
- Service.cs contains the optional Windows service and local ACL-restricted schedule transport. The elevated installer enrolls its account. The service receives a bounded projection of local timestamps, power actions and AC flags. It never accepts commands, file paths or executable names from the client.
- Power.cs contains power APIs, startup, wake timers and LAN packets.
- Save.cs and bridge.js implement recovery and the optional editor integration.
- UI.cs, Pickers.cs, Dashboard.cs, Rules.cs, Pages.cs and Options.cs implement the WPF screens.
- Setup.iss and Build.ps1 package the app. Keep the service in an administrator-controlled installation directory.

Results are in the separate test report. Future changes to scheduling or saving should be tested first with synthetic documents on a disposable Windows installation.


