using System.Globalization;
using System.Text.RegularExpressions;
using DynaDocs.Services;

// DOTNET_STARTUP_HOOKS runs this before Main of a child dydo process (DenylistProcessTests). The
// runtime finds the hook by this type name, outside any namespace. Each variable it reads arms one
// change, and an armed change that cannot be made fails the start rather than run without it:
// - DYDO_TEST_STARTUP_CULTURE sets the process culture, which must have its ICU casing data.
// - DYDO_TEST_RULE_TIMEOUT=first or last makes the first or the last dangerous rule time out, as a
//   rule past its budget does: its match throws RegexMatchTimeoutException, the exception a timed-out
//   Regex throws, and prints a marker when it fires. The faulted rule needs no text, so it always runs.
internal static class StartupHook
{
    public const string CultureVariable = "DYDO_TEST_STARTUP_CULTURE";
    public const string CultureMarker = "dydo test startup culture: ";
    public const string TimeoutVariable = "DYDO_TEST_RULE_TIMEOUT";
    public const string FiredMarker = "dydo test rule timeout fired: rule ";
    public const string FiredLogVariable = "DYDO_TEST_RULE_FIRED_LOG";

    public static void Initialize()
    {
        var culture = Environment.GetEnvironmentVariable(CultureVariable);
        var timeout = Environment.GetEnvironmentVariable(TimeoutVariable);
        if (culture == null && timeout == null)
            throw new InvalidOperationException("startup hook loaded with nothing to arm");
        if (culture != null) SetCulture(culture);
        if (timeout != null) ArmRules(timeout);
    }

    private static void SetCulture(string name)
    {
        // Without ICU (invariant globalization) this throws CultureNotFoundException.
        var culture = CultureInfo.GetCultureInfo(name);
        if (culture.TextInfo.ToUpper('i') != 'İ')
            throw new InvalidOperationException($"{name} does not upper-case i to dotted I: its ICU casing data is missing");

        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.CurrentCulture = culture;
        Console.Error.WriteLine(CultureMarker + CultureInfo.CurrentCulture.Name);
    }

    private static void ArmRules(string mode)
    {
        if (mode is not ("first" or "last"))
            throw new InvalidOperationException($"unknown {TimeoutVariable} value {mode}");
        // The guard reports its own stderr as the refusal reason, so a marker the case reads after a
        // refusal goes to the file the case names instead.
        var firedLog = Environment.GetEnvironmentVariable(FiredLogVariable)
            ?? throw new InvalidOperationException($"{FiredLogVariable} names no file for the rule markers");
        var rules = BashCommandAnalyzer.DangerousRules;
        var index = mode == "first" ? 0 : rules.Length - 1;
        var label = $"{index} of {rules.Length}";
        rules[index] = new(_ =>
        {
            File.AppendAllText(firedLog, FiredMarker + label + "\n");
            throw new RegexMatchTimeoutException("planted", "planted", TimeSpan.FromMilliseconds(1));
        }, rules[index].Reason, null, []);
    }
}
