# Isolated native UX fixtures

Generate fresh SQLite books through the production creator/store using the existing Bogus/AutoFixture customizations:

```powershell
dotnet run --project tools/Gamebook.UxFixtures -- D:/dev/gamebook/.superpowers/ux-books-unique
```

The output directory must not already exist. Its manifest identifies valid books with distinct palettes for the same names, long passages, twenty choices, cycles, endings and empty passages, plus deliberately missing-target, empty-book and invalid-file cases. Only generated data is written.

After building both apps, run the Windows UI Automation probe through its watchdog from a PowerShell 7 session:

```powershell
$probeArgs = @('-NoProfile', '-STA', '-ExecutionPolicy', 'Bypass', '-File', 'tools/Invoke-ReaderUxProbe.ps1', '-ManifestPath', '.superpowers/ux-books-unique/manifest.json', '-ArtifactsPath', '.superpowers/ux-native-unique')
& ./tools/Invoke-BoundedCommand.ps1 -FilePath powershell.exe -Arguments $probeArgs
```

Use a new artifact directory. The probe copies application output while excluding its `data` directory, then uses only generated books. It records screenshots, actual DPI, saved-colour pixel checks and journey results. It leaves the clipboard and OS theme/scaling untouched and closes only its own app processes. It temporarily activates these app windows for native input; other foreground ownership causes keyboard input to be refused.

Run `pwsh -NoProfile -File tools/Test-ProcessOwnership.ps1` to verify watchdog identity rules, including parent PID reuse. Native checks complement the solution suite; they do not certify screen-reader speech, other DPI settings, IME behavior or representative-reader usability.
