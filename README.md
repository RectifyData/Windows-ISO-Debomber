# Windows ISO Debomber

> **Current status: inspection and backup foundation only. It does not patch Windows binaries.**

This Windows .NET tool inspects mounted or extracted Windows installation media, fingerprints relevant boot/install payloads, records the result as JSON, and makes verified file backups. It supports a small Windows GUI plus CLI commands.

## Safety and Build 10074 status

Windows 10 build 10074 compatibility is **unverified**. This project contains no byte patches, no replacement loader, and no claim that an expiration bypass works. A patch profile can only be marked verified after exact original hashes, a documented reversible transform, signature/boot-policy analysis, and successful boot testing on the target build. Until then the program intentionally refuses to modify binaries.

Work only on copies of media you are licensed to use. Mount or extract the ISO first; ISO authoring/rebuilding is intentionally out of scope for this initial safe release.

## Build

Install the .NET 8 SDK on Windows, then:

```powershell
dotnet build WindowsIsoDebomber/WindowsIsoDebomber.csproj
dotnet run --project WindowsIsoDebomber -- --self-test
dotnet run --project WindowsIsoDebomber -- inspect E:\\ --out inspection.json
dotnet run --project WindowsIsoDebomber -- backup E:\\sources\\boot.wim .\\backups
```

Running without arguments opens the GUI.

## Release checklist

1. Build and run `--self-test` with the .NET SDK.
2. Inspect a mounted Windows ISO (not a production-only copy).
3. Confirm generated hashes and the backup hash check.
4. Publish only after these checks; do not label a Build 10074 patch as working without controlled boot tests.

## License

No license has been selected yet. Do not redistribute Windows binaries or ISO content in releases.
