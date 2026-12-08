# Control de Horas — Work Time Tracker

[English](README.md) · [Español](README.es.md)

A small, good-looking **work time tracker for Windows**: a compact always-on-top bar with **Start / Pause / Stop**, your **hourly rate** next to the counter, hours **today / this week / total**, a **task list with links and photos**, and **hour reports**. Everything is local — no account, no cloud.

![Bar while working](docs/screenshots/01-bar-running.png)

## Features

- **Timer** with Start, Pause/Resume and Stop. If you close the app while it runs, it keeps counting.
- **Hourly rate and currency** right next to the timer, editable any time. The live earnings are shown under the counter. Each session stores the rate you had when you stopped it, so changing the rate later never alters past work.
- **Hours**: today, this week and total, each with the money earned.
- **Current task** field. Press **Enter** (or the **+** button) to add it to your task list.
- **Time log**: browse current and past sessions, rename tasks, delete entries, and **add past hours** by date and duration (`1:30`, `1.5` or `90m`).
- **Task list** with checkboxes, tracked time per task, **several links**, written **notes / report** and **several photos** per task (add files, paste with `Ctrl+V` or drag images in).
- **Reports** by date range (Today / Week / Month / All): totals, hours and money **per task** and **per day**, with **export to PDF, Word (.docx) and CSV**. The **Invoice / full report** window builds a finished document right inside the app (invoice with prices, or a work report without them) with the tasks done, notes, links and **photos**, a live preview, and Save PDF / Save Word / Print, so you never need to open Word. A **Translate** button converts the whole report (labels, task names and notes) into any language you type or pick (it uses the Google Translate web service and asks first).
- **Small bar**: dock it to the **top or bottom** of the screen, pin it above other windows, make the counter bigger or smaller (`A−` / `A+`), zoom the whole UI with `Ctrl + mouse wheel`, minimize it to the **system tray icon** (click the icon to show/hide, right-click for Start/Pause/Stop/Exit). Task note windows stay open on their own, so you can keep writing.
- Dark, modern look with a clock icon, a graphical **setup wizard** and an uninstaller.

> The app interface is available in **English and Spanish**: click the `ES`/`EN` button in the bar to switch (it starts in your Windows language and remembers your choice). The setup wizard is in English (with an ES/EN button for Spanish).

## Screenshots

| Paused | Time log |
|---|---|
| ![Paused](docs/screenshots/02-bar-paused.png) | ![Time log](docs/screenshots/03-panel-log.png) |
| **Tasks** | **Report** |
| ![Tasks](docs/screenshots/04-panel-tasks.png) | ![Report](docs/screenshots/05-panel-report.png) |

![Task details: link and photos](docs/screenshots/06-task-detail.png)

*Screenshots use demo data (sample tasks and generated placeholder images).*

## Install

Download `Control-de-Horas-Setup.exe` from the [latest release](../../releases/latest) and run the wizard. It installs **per user** (no administrator rights needed), creates Desktop / Start Menu shortcuts if you want them, and registers an uninstaller in *Settings → Apps*. A portable `ControlDeHoras.exe` is also attached.

Self-contained: no .NET installation required.

## Build from source

Requirements: Windows 10/11 and the [.NET 9 SDK](https://dotnet.microsoft.com/download).

```powershell
./build.ps1
```

This produces the portable app (`app/publish/ControlDeHoras.exe`) and the setup wizard (`installer/publish/Control-de-Horas-Setup.exe`, which embeds the app).

Project layout:

| Path | What |
|---|---|
| `app/` | The WPF application (.NET 9) |
| `installer/` | The setup / uninstall wizard (embeds the app) |
| `docs/screenshots/` | Images used in this README |

## Your data

Stored locally in `%APPDATA%\ControlDeHoras\`: `datos.json` (sessions, tasks, settings) and `fotos\` (task photos). Set the `CONTROL_DE_HORAS_DATA` environment variable to use another folder. Uninstalling keeps your data unless you ask to delete it.

## License

[MIT](LICENSE)
