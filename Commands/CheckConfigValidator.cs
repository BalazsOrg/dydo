namespace DynaDocs.Commands;

using DynaDocs.Models;
using DynaDocs.Services;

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
