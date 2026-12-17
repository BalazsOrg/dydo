using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

// DOTNET_STARTUP_HOOKS runs this before Main of a child dydo process (DenylistProcessTests). The
// runtime finds the hook by this type name, outside any namespace. Each variable it reads arms one
// change, and an armed change that cannot be made fails the start rather than run without it:
// - DYDO_TEST_STARTUP_CULTURE sets the process culture, which must have its ICU casing data.
// - DYDO_TEST_RULE_TIMEOUT=1 makes every dangerous rule time out, as a rule past its 250 ms budget
//   does. The rules are the dydo assembly's static tables of (match, reason) pairs; each match is
//   replaced by one that throws RegexMatchTimeoutException, the exception a timed-out Regex throws.
internal static class StartupHook
{
    public const string CultureVariable = "DYDO_TEST_STARTUP_CULTURE";
    public const string CultureMarker = "dydo test startup culture: ";
    public const string TimeoutVariable = "DYDO_TEST_RULE_TIMEOUT";
    public const string TimeoutMarker = "dydo test rule timeout armed: ";

    public static void Initialize()
    {
        var culture = Environment.GetEnvironmentVariable(CultureVariable);
        var timeout = Environment.GetEnvironmentVariable(TimeoutVariable) == "1";
        if (culture == null && !timeout)
            throw new InvalidOperationException("startup hook loaded with nothing to arm");
        if (culture != null) SetCulture(culture);
        if (timeout) ArmRuleTimeout();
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

    private static void ArmRuleTimeout()
    {
        var dydo = Assembly.GetEntryAssembly() ?? throw new InvalidOperationException("no entry assembly to arm");
        var replaced = 0;
        foreach (var type in dydo.GetTypes())
            foreach (var field in type.GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
            {
                if (field.FieldType != typeof((Func<string, bool>, string)[])) continue;
                RuntimeHelpers.RunClassConstructor(type.TypeHandle);
                var rules = ((Func<string, bool>, string)[])field.GetValue(null)!;
                for (var i = 0; i < rules.Length; i++)
                    rules[i] = (_ => throw new RegexMatchTimeoutException("planted", "planted", TimeSpan.FromMilliseconds(250)), rules[i].Item2);
                replaced += rules.Length;
            }
        if (replaced == 0)
            throw new InvalidOperationException("no (match, reason) rule table found in the dydo assembly; re-seat the timeout fault");
        Console.Error.WriteLine(TimeoutMarker + replaced);
    }
}
