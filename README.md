# Windows ISO Debomber

A Windows desktop application for inspecting mounted or extracted Windows installation media and creating verified file backups.

**Current status:** inspection and backup foundation. It does not patch Windows binaries or rebuild ISOs. Build 10074 compatibility and expiration removal remain unverified.

## Using the app

1. Mount or extract your ISO, then choose its folder with **Browse**.
2. Select **Inspect media** to view file fingerprints and the profile status.
3. Use **Save report** to save the inspection as JSON, or **Back up a file** to create a hash-verified copy.

## Building

Install the .NET 8 SDK on Windows, then run:

```powershell
dotnet build WindowsIsoDebomber/WindowsIsoDebomber.csproj
dotnet run --project WindowsIsoDebomber
```

The existing command-line arguments remain available for automation and the self-test, although the application is built as a Windows GUI executable.

No license has been selected yet. Do not redistribute Windows binaries or ISO content in releases.
