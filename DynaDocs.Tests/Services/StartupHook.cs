using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using DynaDocs.Services;

// DOTNET_STARTUP_HOOKS runs this before Main of a child dydo process (DenylistProcessTests). The
// runtime finds the hook by this type name, outside any namespace. Each variable it reads arms one
// change, and an armed change that cannot be made fails the start rather than run without it:
// - DYDO_TEST_STARTUP_CULTURE sets the process culture, which must have its ICU casing data.
// - DYDO_TEST_RULE_TIMEOUT=first or last times out that rule. second-pass waits until file analysis
//   checks the last rule again. The test writes a marker and throws RegexMatchTimeoutException.
//   The faulted rule needs no text, so it always runs.
// - DYDO_TEST_NETWORK_DOORS tries every door of NetworkGate instead of running dydo, and prints what each did.
internal static class StartupHook
{
    public const string CultureVariable = "DYDO_TEST_STARTUP_CULTURE";
    public const string CultureMarker = "dydo test startup culture: ";
    public const string TimeoutVariable = "DYDO_TEST_RULE_TIMEOUT";
    public const string FiredMarker = "dydo test rule timeout fired: rule ";
    public const string FiredLogVariable = "DYDO_TEST_RULE_FIRED_LOG";
    public const string DoorsVariable = "DYDO_TEST_NETWORK_DOORS";

    public static void Initialize()
    {
        if (Environment.GetEnvironmentVariable(DoorsVariable) != null)
            TryDoors();
        var culture = Environment.GetEnvironmentVariable(CultureVariable);
        var timeout = Environment.GetEnvironmentVariable(TimeoutVariable);
        if (culture == null && timeout == null)
            throw new InvalidOperationException("startup hook loaded with nothing to arm");
        if (culture != null) SetCulture(culture);
        if (timeout != null) ArmRules(timeout);
    }

    // NetworkGateTests holds that every use of a network type in the gate is in a public method, so these are all the doors.
    private static void TryDoors()
    {
        foreach (var door in typeof(NetworkGate).GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)
                     .Where(method => !method.IsSpecialName && method.Name is not (nameof(NetworkGate.Refuses) or nameof(NetworkGate.WarnOnOldRuntime))))
            Console.WriteLine($"{door.Name} {Try(door)}");
        Environment.Exit(0);
    }

    private static string Try(MethodInfo door)
    {
        try
        {
            door.Invoke(null, [.. door.GetParameters().Select(parameter => parameter.HasDefaultValue ? parameter.DefaultValue : null)]);
            return "opened";
        }
        catch (TargetInvocationException error) when (error.InnerException is PlatformNotSupportedException refusal)
        {
            return $"refused: {refusal.Message}";
        }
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
        if (mode is not ("first" or "last" or "second-pass"))
            throw new InvalidOperationException($"unknown {TimeoutVariable} value {mode}");
        // The guard reports its own stderr as the refusal reason, so a marker the case reads after a
        // refusal goes to the file the case names instead.
        var firedLog = Environment.GetEnvironmentVariable(FiredLogVariable)
            ?? throw new InvalidOperationException($"{FiredLogVariable} names no file for the rule markers");
        var rules = BashCommandAnalyzer.DangerousRules;
        var index = mode == "first" ? 0 : rules.Length - 1;
        var label = $"{index} of {rules.Length}";
        var original = rules[index];
        var calls = 0;
        rules[index] = new(command =>
        {
            if (mode == "second-pass" && ++calls == 1)
                return original.IsMatch(command);
            File.AppendAllText(firedLog, FiredMarker + label + "\n");
            throw new RegexMatchTimeoutException("planted", "planted", TimeSpan.FromMilliseconds(1));
        }, rules[index].Reason, null, []);
    }
}
