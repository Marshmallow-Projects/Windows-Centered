# Contributing to Windows-Centered

Thanks for helping! Bug reports, ideas, documentation fixes and code are all welcome.

By taking part you agree to follow the [Code of Conduct](CODE_OF_CONDUCT.md).

## Reporting bugs and suggesting features

- **Bugs:** [open a bug report](https://github.com/Marshmallow-Projects/Windows-Centered/issues/new?template=bug_report.yml). Include your Windows version, the app version, and your monitor setup. Many window problems only happen with several monitors or with display scaling.
- **Ideas:** [suggest a feature](https://github.com/Marshmallow-Projects/Windows-Centered/issues/new?template=feature_request.yml). You can also use **Suggest a feature…** in the app's tray menu, which needs no GitHub account.
- **Security problems:** don't open a public issue. See [SECURITY.md](SECURITY.md).

Check the [existing issues](https://github.com/Marshmallow-Projects/Windows-Centered/issues) first. A thumbs-up on an existing issue helps us prioritize.

## Making a change

1. For anything bigger than a small fix, **open or comment on an issue first**, so we can agree on the approach before you spend time on it.
2. **Fork** the repository and create a branch from `main`.
3. Make your change. Keep each pull request to one fix or feature.
4. **Build and test** (see below), and try the change in the real app.
5. **Open a pull request** against `main` and fill in the template. CI builds and tests every pull request. A maintainer reviews and merges it.

You don't need to bump the version or edit release notes; maintainers do that when releasing.

## Building and testing

You need Windows 10 or 11. Nothing else is required: the build uses the C# compiler that's part of the .NET Framework included with Windows.

```bat
scripts\build.cmd   :: builds bin\Windows-Centered.exe
scripts\test.cmd    :: builds and runs the unit tests
```

The app asks for administrator rights when it starts. That lets it move windows of apps running as administrator.

The first run of a build turns on **Run at startup**. If you're only testing, untick it in the tray menu afterwards.

Before opening a pull request, check by hand:

- Centering a normal window, a maximized window, and (if you can) one on a second monitor.
- Your change with **Animation effects** turned off in Windows (Settings › Accessibility › Visual effects), if it touches the animation.

The feedback relay in `relay/` is a separate Node.js project. Run `npm test` there (Node 20 or later; no install step needed).

## Code guidelines

- **C# 5 only.** The built-in compiler doesn't understand newer syntax. Avoid:
  - `$"..."` strings, `?.`, `=>` members, `nameof`, `out var` and pattern matching.
  - If the build fails with an error about a language feature, that's why.
- **Follow the existing style:** 4-space indentation, braces on their own lines, `private` fields in `camelCase`. Keep each file focused and under about 500 lines.
- **Keep the app small and idle-friendly.**
  - It waits in the tray almost all the time.
  - Avoid timers that keep firing, background threads that stay alive, and new dependencies.
  - Load things only when they're needed.
- **Put new Win32 declarations in `src/NativeMethods.cs`.** Keep pure logic (geometry, parsing) free of Win32 calls so it can be unit-tested, as `CenterMath` and `Hotkey` are.
- **Add or update tests** in `tests/Tests.cs` for logic changes.
- **Never commit build output, keys or certificates.** `.gitignore` covers `bin/`, `*.pem` and `*.pfx`.

## License

Windows-Centered is [MIT licensed](LICENSE). By contributing, you agree that your contributions are released under the same license.
