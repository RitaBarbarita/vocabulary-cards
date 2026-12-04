# Vocabulary Database 1.4.0 — source

C# / WPF, .NET Framework 4.8. See the [changelog](./CHANGELOG.md).

## Build (Windows)

Requires the .NET SDK 8+ or Visual Studio 2022.

```
dotnet build Installer\Installer.csproj -c Release
```

The installer is written to `Installer\bin\Release\net48\`.

## Tests

```
dotnet build VocabularyDatabase.csproj -c Release -p:SelfTests=true
```

Run the built `VocabularyDatabase.exe` with `--self-test <folder>`.

## Layout

| Folder | Contents |
| --- | --- |
| `Vocab/` | Application |
| `Installer/` | Installer |
| `Resources/` | Icons and theme |
| `art/` | Sources of the pixel icons |
| `Tests/` | Test suites, excluded from release builds |
