# Windows ISO Debomber — experimental ISO processor

This .NET 8 Windows app wraps the official TimeDefuser offline patcher for prerelease Windows 10 builds 9926–10239. **Kernel-patched media only; not a verified debomber.** Expired flight signatures, activation, and boot compatibility remain unresolved. Use isolated disposable VMs.

## Requirements

- Administrator privileges for DISM.
- Original ISO with install.wim, boot.wim, BIOS and UEFI boot images. ESD/split WIMs unsupported.
- 7-Zip and Windows ADK Deployment Tools (oscdimg).
- User-supplied official architecture-matching TimeDefuser offline executables: https://github.com/NevermindExpress/TimeDefuser/releases
- Sufficient free temporary and output disk space.

Open the app as administrator and select **Process ISO**. Choose source ISO, output ISO, TimeDefuser folder and tool paths. The processor extracts to temporary storage, services every WIM index, validates kernel version, architecture and hashes, rebuilds the ISO, tests archive readability and records SHA-256 hashes in a sidecar log. It never overwrites the input ISO. Failed active mounts are discarded where possible. No signature enforcement bypass is performed.

CLI: `WindowsIsoDebomber.exe process <source.iso> <output.iso> <timedefuser-dir> <7z.exe> <oscdimg.exe>`. Existing inspection and backup features remain available.

## Build and test

```
dotnet build WindowsIsoDebomber/WindowsIsoDebomber.csproj
dotnet run --project WindowsIsoDebomber -- --self-test
```

CI fixture tests do not demonstrate actual ISO bootability. Build 10074 and other real media remain untested. Windows binaries and third-party executables are not bundled.
