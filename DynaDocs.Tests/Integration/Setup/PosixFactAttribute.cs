namespace DynaDocs.Tests.Integration.Setup;

/// <summary>
/// A fact that runs off Windows only. Its fixture swaps HOME, which is the user's home only off
/// Windows: on Windows the profile is a known folder no case can redirect, so the row is skipped
/// there, visibly, rather than writing into the real profile.
/// </summary>
public sealed class PosixFactAttribute : FactAttribute
{
    public PosixFactAttribute()
    {
        if (OperatingSystem.IsWindows())
            Skip = "HOME is not the user's profile on Windows; the fixture cannot keep the write in its sandbox";
    }
}
