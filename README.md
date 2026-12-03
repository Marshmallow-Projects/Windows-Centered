# Windows-Centered

[![Build](https://github.com/Marshmallow-Projects/Windows-Centered/actions/workflows/build.yml/badge.svg)](https://github.com/Marshmallow-Projects/Windows-Centered/actions/workflows/build.yml)
[![Latest release](https://img.shields.io/github/v/release/Marshmallow-Projects/Windows-Centered)](https://github.com/Marshmallow-Projects/Windows-Centered/releases/latest)
[![License: MIT](https://img.shields.io/github/license/Marshmallow-Projects/Windows-Centered)](LICENSE)

Center the active window with a keyboard shortcut on Windows 10 and 11. It works like **Window › Center** on macOS.

Press **Win + Alt + C** and the window you're working in glides to the middle of the screen it's on. Its size doesn't change.

## Install

1. **[Download Windows-Centered.exe](https://github.com/Marshmallow-Projects/Windows-Centered/releases/latest/download/Windows-Centered.exe)**. It's also linked from the Marshmallow.Projects website.
2. Double-click it. When Windows asks *"Do you want to allow this app to make changes to your device?"*, click **Yes**.

That's all. From then on Windows-Centered starts automatically when you sign in, with no more prompts. A blue icon sits in the notification area next to the clock. You may need to click the **^** arrow to see it.

> **"Windows protected your PC"?** Windows shows this for new apps that aren't code-signed yet. Click **More info**, then **Run anyway**. You only need to do this once.

## Features

- **One global shortcut.** The default is Win+Alt+C. You can change it from the tray icon.
- **Smooth animation.** Windows glide into place. If you've turned off *Animation effects* in Windows (Settings › Accessibility › Visual effects), they move instantly instead.
- **Works on every window.** It runs as administrator, so it can also move apps that run as administrator, such as Task Manager.
- **Taskbar-aware.** Windows are centered in the space the taskbar leaves free, wherever the taskbar is docked.
- **Multi-monitor.** Each window is centered on the monitor it's already on. Mixed display scaling (DPI) is supported.
- **Pixel-accurate.** Windows 10 and 11 put invisible resize borders around most windows. Windows-Centered ignores them and centers the part you can see.
- **Maximized windows** are restored to their normal size first, then centered.
- **Suggest features from the app.** No GitHub account is needed.
- **Light.** One portable .exe of about 230 KB. It runs on the .NET Framework that's part of Windows. While it waits in the tray it uses well under 1 MB of memory, and it gives back what it used each time it finishes centering a window.

## Usage

Press **Win + Alt + C** to center the active window.

Right-click the tray icon for these options:

| Menu item | What it does |
|---|---|
| Pause | Turns the shortcut off until you resume it. |
| Change shortcut… | Opens a dialog where you press the new key combination. Double-clicking the icon opens it too. |
| Run at startup | Starts Windows-Centered when you sign in. It's on after the first run. |
| Show welcome message | Shows the "Windows-Centered is running" notification when you start the app yourself. Untick it to start silently. |
| Suggest a feature… | Sends your idea to the developers. It's posted publicly as a GitHub issue, and you don't need an account. |
| Exit | Quits the app until you next sign in or run it again. |

A shortcut needs at least one of **Ctrl**, **Alt** or **Win**, plus another key. If Windows or another app already uses the combination, you'll be asked to pick a different one.

If you move the .exe to another folder, run it once from its new location and startup will follow it.

### Windows it leaves alone

- Fullscreen apps and games, and minimized windows.
- The desktop, taskbar, Start menu, Search and Task View.
- On a **standard (non-administrator) Windows account**, Windows-Centered can't run as administrator. It still works, but it can't move apps that run as administrator.

## Settings and uninstalling

- Your settings (the shortcut and the welcome message) are saved in `%APPDATA%\Windows-Centered\settings.ini`.
- **Run at startup** is a Task Scheduler task named `Windows-Centered-` followed by your Windows account ID. A task, unlike the usual startup list, can start an app as administrator without a prompt.

To uninstall:

1. Turn off **Run at startup**. This deletes the task.
2. Choose **Exit**.
3. Delete the .exe and the `%APPDATA%\Windows-Centered` folder.

## Contributing

Contributions are welcome! [CONTRIBUTING.md](CONTRIBUTING.md) covers how to report bugs, suggest features and open a pull request. Everyone taking part follows the [Code of Conduct](CODE_OF_CONDUCT.md). To report a security problem, see [SECURITY.md](SECURITY.md).

Windows-Centered is built with the C# compiler included in the .NET Framework 4.x, which comes with every Windows 10 and 11 PC. You don't need Visual Studio or the .NET SDK.

```bat
scripts\build.cmd   :: builds bin\Windows-Centered.exe
scripts\test.cmd    :: runs the unit tests
```

That compiler only supports **C# 5**, so the code avoids newer syntax such as `$"..."` strings, `?.`, `=>` members, `nameof` and `out var`.

The built app asks for administrator rights when it starts. The first time you run a build, it also turns on Run at startup, just as it does for users. Turn that off from the tray icon if you're only testing.

To rebuild `assets/icon.ico` from new artwork, run `powershell -ExecutionPolicy Bypass -File scripts\make-icon.ps1 path\to\artwork.webp`. The artwork should be a square image of the icon on a plain white background. The script makes the background transparent and writes sizes from 16 to 256 px.

### Releasing

GitHub Actions tests and builds every push and pull request. To publish a release:

1. Update the version in `src/AssemblyInfo.cs` (all three version attributes).
2. Commit, then tag and push, for example `git tag v1.1.0` and `git push origin v1.1.0`.

The workflow checks that the tag matches the app version. It then publishes a GitHub release containing `Windows-Centered.exe` and its SHA-256 checksum. The download link above always serves the newest release, so the website never needs updating for a new version.

### Feedback relay

**Suggest a feature…** sends ideas to a small Cloudflare Worker in [`relay/`](relay/). The Worker files each one as a GitHub issue labelled `feature request`, posted by a GitHub App. The app itself contains no GitHub credentials, because anything in a public .exe can be extracted. The Worker also limits each IP address to 3 suggestions a minute and stops `@mentions` from notifying people.

The menu item stays hidden until the relay is deployed. To set it up, do the following once:

1. **Create the GitHub App.**
   1. On GitHub, open the organization's Settings › Developer settings › GitHub Apps › **New GitHub App**.
   2. Give it a name, such as *Windows-Centered Feedback*, and set the homepage to this repository.
   3. Untick **Webhook › Active**.
   4. Under **Repository permissions**, set **Issues** to *Read and write*.
   5. Create the app and note its **App ID**.
   6. Click **Generate a private key**. A `.pem` file downloads; keep it out of the repository.
   7. Click **Install App** and choose *Only select repositories* › Windows-Centered.
2. **Create the label**:
   ```sh
   gh label create "feature request" --repo Marshmallow-Projects/Windows-Centered --color A2EEEF --description "Suggested from the app"
   ```
3. **Deploy the Worker.** You need a free Cloudflare account and Node.js 20 or later. Run:
   ```powershell
   cd relay
   npx --yes wrangler@4 login
   npm run deploy                                   # prints https://windows-centered-feedback.<you>.workers.dev
   npx --yes wrangler@4 secret put GITHUB_APP_ID    # paste the App ID
   Get-Content path\to\key.pem -Raw | npx --yes wrangler@4 secret put GITHUB_APP_PRIVATE_KEY
   ```
4. **Point the app at it.** Set `DefaultEndpoint` in `src/FeedbackClient.cs` to the Worker's address followed by `/feedback`, then release a new version.

`npm test` in `relay/` runs the relay's tests. To try the app against a local relay, follow these steps:

1. Put the two secrets in `relay/.dev.vars`. That file is ignored by git.
2. Run `npm run dev`.
3. Set the environment variable `WINDOWS_CENTERED_FEEDBACK_URL=http://127.0.0.1:8787/feedback` before starting the app.

### Project layout

| Path | Contents |
|---|---|
| `src/WindowCenterer.cs` | Finds the active window and animates it to the center (Win32). |
| `src/CenterMath.cs` | Centering geometry and easing. Pure functions with no Win32 calls. |
| `src/Hotkey.cs` | Shortcut model, plus parsing and formatting (`Win+Alt+C`). |
| `src/HotkeyWindow.cs` | Registers the global shortcut. |
| `src/TrayApp.cs` | Tray icon, menu, first-run setup and app lifetime. |
| `src/ShortcutForm.cs`, `src/HotkeyBox.cs` | The "Change shortcut" dialog. |
| `src/FeedbackForm.cs`, `src/FeedbackClient.cs` | The "Suggest a feature" window and its connection to the relay. |
| `src/Settings.cs`, `src/Startup.cs` | The settings file and the Run-at-startup task. |
| `src/MemoryTrimmer.cs` | Gives memory back to Windows whenever the app goes idle. |
| `tests/Tests.cs` | Unit tests for `CenterMath` and `Hotkey`. |
| `relay/` | The feedback relay (Cloudflare Worker) and its tests. |
| `.github/workflows/build.yml` | CI build, plus releases when a version tag is pushed. |

## License

[MIT](LICENSE) © Marshmallow.Projects
