namespace DynaDocs.Services;

using DynaDocs.Utils;

internal sealed class SafeDeleteDependencies
{
    public Func<DateTimeOffset> Now { get; set; } = UtcNow;
    public Func<SafeDeleteGitHubTarget, string?> CheckGitHub { get; set; } = SafeDeleteGitHub.Check;
    public Func<string, string?> FindUse { get; set; } = WorktreeProcessProbe.FindUse;
    public ISafeDeleteT3Policy T3 { get; set; } = new SafeDeleteT3Policy();
    public Func<string, (long Available, long Total)> Space { get; set; } = DriveSpace;
    public Action<string> Checkpoint { get; set; } = IgnoreCheckpoint;

    private static DateTimeOffset UtcNow() => DateTimeOffset.UtcNow;

    private static (long Available, long Total) DriveSpace(string path)
    {
        var drive = DriveInfo.GetDrives().Where(drive => PathContainment.Within(path, drive.Name))
            .MaxBy(drive => drive.Name.Length) ?? throw new IOException("Cannot identify allocation volume");
        return (drive.AvailableFreeSpace, drive.TotalSize);
    }

    private static void IgnoreCheckpoint(string _) { }
}
