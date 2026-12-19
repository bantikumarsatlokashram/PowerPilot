# PowerPilot

**Your PC. Your Schedule.** · Windows 10 & 11 (x64) · English / हिन्दी

PowerPilot lets you schedule when your Windows PC sleeps, wakes, hibernates, restarts or shuts down. Set a routine for the week, skip a holiday, or snooze tonight’s shutdown while you finish your work.

[Releases](https://github.com/bantikumarsatlokashram/PowerPilot/releases) · [Quick start](#quick-start) · [Screenshots](#screenshots) · [Report an issue](https://github.com/bantikumarsatlokashram/PowerPilot/issues)

![PowerPilot for Windows with a countdown, upcoming power actions and a weekly schedule](./01-github-social.png)

**Author** · [Banti Kumar](https://github.com/bantikumarsatlokashram) · **Version** 1.2 · [Apache License 2.0](./LICENSE)

## Quick start

Check [GitHub Releases](https://github.com/bantikumarsatlokashram/PowerPilot/releases) for published builds. Choose the installer for shortcuts and the optional Windows service, or run the standalone app from a folder you plan to keep. Both builds include the .NET runtime.

### Wake at 8 AM and hibernate at 7 PM on weekdays

1. Open **Schedules → Workday pair**.
2. Enter **8:00 AM** for the morning and **7:00 PM** for the evening.
3. Choose **Hibernate** as the evening action, then select **Save both schedules**.
4. Check the two entries in **Schedules**. You can edit either time independently.

For different days, choose **New schedule → Hibernate** and set **Repeat**. Click a time field to open the clock or a date field to open the calendar. Leave **Power ON time** blank if you only want the evening action.

> [!IMPORTANT]
> **Power ON (Wake)** uses a Windows wake timer to resume a supported PC from sleep or hibernation. Starting after a full shutdown requires separate hardware support, such as a BIOS/UEFI alarm or Wake on LAN from another device. A **BIOS reminder** records the time for reference. It does not change firmware settings.

<details>
<summary><strong>हिन्दी में शुरुआत करें</strong></summary>

ऐप की भाषा बदलने के लिए **Settings → Language → हिन्दी** चुनें और **Apply settings** दबाएँ।

सोमवार से शुक्रवार के लिए **शेड्यूल → काम के दिन** खोलें। सुबह **8:00 AM** और शाम **7:00 PM** डालें। शाम के लिए **हाइबरनेट** चुनकर **दोनों सेव करें** दबाएँ। समय पर क्लिक करने से घड़ी और तारीख पर क्लिक करने से कैलेंडर खुलेगा।

**पावर ऑन** के लिए पीसी में वेक टाइमर का सपोर्ट ज़रूरी है। पूरी तरह बंद पीसी को चालू करने के लिए BIOS या Wake on LAN अलग से सेट करें।

</details>

## Screenshots

| Dashboard | Schedule editor | Weekly planner |
| :---: | :---: | :---: |
| [![Dark dashboard showing the next wake and shutdown times](./02-dashboard.png)](./02-dashboard.png) | [![Clock picker with separate hibernate and wake times](./03-schedule-clock.png)](./03-schedule-clock.png) | [![Light theme planner with weekday, Saturday and holiday rules](./04-weekly-planner.png)](./04-weekly-planner.png) |

These examples use demo schedules. Select a screenshot to view it at full size.

## Everyday controls

- **Plan ahead.** Schedule actions once, daily, on working days, on weekends, on selected weekdays, monthly or at hourly intervals. Use the weekly planner to exclude holidays.
- **Change one occurrence.** Skip the next run or use the countdown to cancel or snooze for 5, 15, 30 or 60 minutes.
- **Wait for work to finish.** Trigger an action after inactivity, when an app exits, or when CPU and network activity stay low. Protect selected running apps in Settings.
- **Keep schedules running.** Closing the main window leaves PowerPilot in the system tray. Enable **Start PowerPilot when I sign in** to resume after login. The optional service supports a limited set of timed actions while everyone is signed out.
- **Back up your schedules.** Export schedules and preferences as JSON in **Settings**. Restored rules start disabled so you can review them first.

## Protect your work

Auto save is optional. It runs before shutdown or restart requests made through PowerPilot. Try **Auto save → Save now** with a test document before relying on it.

| Application | What PowerPilot can save |
| --- | --- |
| Word, Excel and PowerPoint | Supported local documents in place, with optional backups and recovery files for new documents |
| Notepad | A text recovery copy from the accessible editor. Check other tabs manually. |
| VS Code | Supported local text files in trusted workspaces and recovery copies of untitled text, using the optional PowerPilot VSIX extension |

The default recovery folder is `Documents\PowerPilot\AutoSaved`. Select **Auto save → Open folder** to find your copies.

> [!WARNING]
> **Safe** is the default. It cancels the action when PowerPilot detects a failed save or an unverified window. **Smart** asks you to review unresolved work. **Force** can discard unsaved changes, including files PowerPilot cannot detect.

## Build from source

From the directory containing `PowerPilot.csproj`, use the .NET 10 SDK on Windows to publish a standalone x64 build.

```powershell
dotnet publish PowerPilot.csproj -c Release -r win-x64 --self-contained true -o dist
```

To build the installer and VS Code extension, run the included script with PowerShell 7 and Inno Setup 6.

```powershell
.\Build.ps1 -ISCC 'C:\Program Files (x86)\Inno Setup 6\ISCC.exe'
```

Run the built-in checks from a writable folder. Test mode uses an isolated database and intercepts power commands. Real wake behavior still depends on your PC and power settings.

```powershell
Start-Process .\dist\PowerPilot.exe -ArgumentList '--test' -Wait
```

## Author and license

Created by **[Banti Kumar](https://github.com/bantikumarsatlokashram)**. PowerPilot is licensed under the [Apache License 2.0](./LICENSE).

For a bug report, [open an issue](https://github.com/bantikumarsatlokashram/PowerPilot/issues) with your Windows version, the action you scheduled and what happened. Remove personal file paths and device identifiers from screenshots.
