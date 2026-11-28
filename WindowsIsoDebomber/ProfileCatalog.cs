namespace WindowsIsoDebomber;

public static class ProfileCatalog
{
    // A profile is only "verified" when all listed hashes match source binaries obtained from that exact build.
    // No Build 10074 binary hashes are bundled because they have not been independently validated.
    public static BuildProfileMatch Match(IEnumerable<FileFingerprint> targets) =>
        new("No verified patch profile", "unverified", "Build 10074 signatures and boot behavior have not been validated. The tool will not patch binaries.");
}

