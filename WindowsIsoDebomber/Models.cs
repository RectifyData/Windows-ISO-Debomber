namespace WindowsIsoDebomber;

public sealed record InspectionReport(string Source, DateTimeOffset InspectedUtc, bool IsWindowsMedia, string[] Findings, FileFingerprint[] Targets, BuildProfileMatch Profile);
public sealed record FileFingerprint(string RelativePath, long Length, string Sha256);
public sealed record BuildProfileMatch(string Name, string Status, string Detail);

