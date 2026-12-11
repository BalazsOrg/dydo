namespace DynaDocs.Services.Hooks;

using System.Globalization;
using System.Security.Cryptography;
using System.Text;

/// <summary>
/// The hooks' warn register (DR 075 §5): one marker per session, hook and normalized input
/// (<see cref="HookPayload.Identity"/>, the tool input included), in the folder
/// that holds the guard's own warn markers, so the daemon and a plain <c>dydo guard</c> read one register.
/// The folder is asked for only when a warn needs it.
/// </summary>
public sealed class HookWarnRegister(Func<string> folder)
{
    /// <summary>
    /// Whether the call is the identical retry of one its warns refused. When every warning hook's marker
    /// is armed, it spends them all and the call passes; otherwise it arms the rest and the call is refused.
    /// </summary>
    public bool PassesOnRetry(IEnumerable<string> hooks, HookPayload payload)
    {
        var directory = folder();
        var markers = hooks.Select(hook => Path.Combine(directory, MarkerName(hook, payload))).ToList();
        var unarmed = markers.Where(marker => !File.Exists(marker)).ToList();
        if (unarmed.Count == 0)
        {
            foreach (var marker in markers)
                File.Delete(marker);
            return true;
        }

        Directory.CreateDirectory(directory);
        foreach (var marker in unarmed)
            File.WriteAllText(marker, DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture));
        return false;
    }

    private static string MarkerName(string hook, HookPayload payload)
    {
        var key = SHA256.HashData(Encoding.UTF8.GetBytes($"{payload.Session}\n{hook}\n{payload.Identity}"));
        return ".hook-warn-" + Convert.ToHexString(key)[..32].ToLowerInvariant();
    }
}
