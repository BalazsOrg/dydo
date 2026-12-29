namespace DynaDocs.Commands;

using DynaDocs.Models;
using DynaDocs.Services;

/// <summary>
/// Every entry in <see cref="ConfigFactory.DydoInternalScanExclude"/> must be present in
/// <c>config.ScanExclude</c>.
/// </summary>
internal static class CheckConfigValidator
{
    public static List<string> Validate(DydoConfig config)
    {
        var errors = new List<string>();

        var missing = ConfigFactory.FindMissingScanExcludeInvariants(config);
        foreach (var entry in missing)
        {
            errors.Add(
                $"Ask the owner to add '{entry}' to scanExclude in dydo.json.");
        }

        return errors;
    }
}
