using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

// DOTNET_STARTUP_HOOKS runs this before Main of a child dydo process (DenylistProcessTests). The
// runtime finds the hook by this type name, outside any namespace. Each variable it reads arms one
// change, and an armed change that cannot be made fails the start rather than run without it:
// - DYDO_TEST_STARTUP_CULTURE sets the process culture, which must have its ICU casing data.
// - DYDO_TEST_RULE_TIMEOUT=first or last makes the first or the last dangerous rule time out, as a
//   rule past its budget does: its match throws RegexMatchTimeoutException, the exception a timed-out
//   Regex throws, and prints a marker when it fires. The rules are the dydo assembly's static tables
//   of (match, reason) pairs.
// - DYDO_TEST_RULE_TIMEOUT=budget prints the match timeout of every rule a Regex instance matches,
//   read from the rule objects themselves, and changes nothing.
internal static class StartupHook
{
    public const string CultureVariable = "DYDO_TEST_STARTUP_CULTURE";
    public const string CultureMarker = "dydo test startup culture: ";
    public const string TimeoutVariable = "DYDO_TEST_RULE_TIMEOUT";
    public const string FiredMarker = "dydo test rule timeout fired: rule ";
    public const string FiredLogVariable = "DYDO_TEST_RULE_FIRED_LOG";
    public const string BudgetMarker = "dydo test rule budget ms: ";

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
        if (mode is not ("first" or "last" or "budget"))
            throw new InvalidOperationException($"unknown {TimeoutVariable} value {mode}");
        var tables = RuleTables();
        if (tables.Count == 0)
            throw new InvalidOperationException("no (match, reason) rule table found in the dydo assembly; re-seat the timeout fault");

        foreach (var rules in tables)
        {
            if (mode == "budget")
            {
                var budgets = rules.Select(rule => rule.Item1.Target).OfType<Regex>()
                    .Select(regex => regex.MatchTimeout.TotalMilliseconds.ToString(CultureInfo.InvariantCulture)).ToList();
                if (budgets.Count == 0) throw new InvalidOperationException("no rule is matched by a Regex instance");
                Console.Error.WriteLine(BudgetMarker + string.Join(",", budgets));
                continue;
            }
            var index = mode == "first" ? 0 : rules.Length - 1;
            var label = $"{index} of {rules.Length}";
            // The guard reports its own stderr as the refusal reason, so the fault's marker goes to
            // the file the case names instead.
            var firedLog = Environment.GetEnvironmentVariable(FiredLogVariable)
                ?? throw new InvalidOperationException($"{FiredLogVariable} names no file for the fault's marker");
            rules[index] = (_ =>
            {
                File.AppendAllText(firedLog, FiredMarker + label + "\n");
                throw new RegexMatchTimeoutException("planted", "planted", TimeSpan.FromMilliseconds(1));
            }, rules[index].Item2);
        }
    }

    private static List<(Func<string, bool>, string)[]> RuleTables()
    {
        var dydo = Assembly.GetEntryAssembly() ?? throw new InvalidOperationException("no entry assembly to arm");
        var tables = new List<(Func<string, bool>, string)[]>();
        foreach (var type in dydo.GetTypes())
            foreach (var field in type.GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
            {
                if (field.FieldType != typeof((Func<string, bool>, string)[])) continue;
                RuntimeHelpers.RunClassConstructor(type.TypeHandle);
                tables.Add(((Func<string, bool>, string)[])field.GetValue(null)!);
            }
        return tables;
    }
}
