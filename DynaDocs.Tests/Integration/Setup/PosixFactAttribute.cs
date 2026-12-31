namespace DynaDocs.Tests.Integration.Setup;

public sealed class PosixFactAttribute : FactAttribute
{
    public PosixFactAttribute()
    {
        if (OperatingSystem.IsWindows())
            Skip = "HOME is not the user's profile on Windows; the fixture cannot keep the write in its sandbox";
    }
}
