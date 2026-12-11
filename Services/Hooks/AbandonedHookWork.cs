namespace DynaDocs.Services.Hooks;

/// <summary>
/// Work a hook left running when the guard stopped waiting for it: an in-process hook past its budget,
/// which nothing can stop, or a killed process hook's pipe that a process outside its tree still holds.
/// A fresh process ends it by exiting; the guard daemon retires rather than serve the next call beside it.
/// </summary>
public static class AbandonedHookWork
{
    private static Task? _work;

    public static bool Running => Volatile.Read(ref _work) is { IsCompleted: false };

    public static void Add(Task work)
    {
        var earlier = Volatile.Read(ref _work);
        Volatile.Write(ref _work, earlier is { IsCompleted: false } ? Task.WhenAll(earlier, work) : work);
    }
}
