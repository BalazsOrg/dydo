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
// - DYDO_TEST_RULE_TIMEOUT=budget writes the match timeout of every Regex each rule runs, read from
//   the rule objects themselves, and which rule matched, to the same file; it changes no verdict.
internal static class StartupHook
{
    public const string CultureVariable = "DYDO_TEST_STARTUP_CULTURE";
    public const string CultureMarker = "dydo test startup culture: ";
    public const string TimeoutVariable = "DYDO_TEST_RULE_TIMEOUT";
    public const string FiredMarker = "dydo test rule timeout fired: rule ";
    public const string FiredLogVariable = "DYDO_TEST_RULE_FIRED_LOG";
    public const string BudgetMarker = "dydo test rule budget ms: rule ";
    public const string MatchedMarker = "dydo test rule matched: rule ";
    public const string RegexKind = "regex";
    public const string MethodKind = "method";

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

        // The guard reports its own stderr as the refusal reason, so a marker the case reads after a
        // refusal goes to the file the case names instead.
        var firedLog = Environment.GetEnvironmentVariable(FiredLogVariable)
            ?? throw new InvalidOperationException($"{FiredLogVariable} names no file for the rule markers");
        foreach (var rules in tables)
        {
            if (mode == "budget")
            {
                ReportBudgets(rules, firedLog);
                continue;
            }
            var index = mode == "first" ? 0 : rules.Length - 1;
            var label = $"{index} of {rules.Length}";
            rules[index] = (_ =>
            {
                File.AppendAllText(firedLog, FiredMarker + label + "\n");
                throw new RegexMatchTimeoutException("planted", "planted", TimeSpan.FromMilliseconds(1));
            }, rules[index].Item2);
        }
    }

    // One line per rule, "rule <index> of <count>: <regex or method>: <ms>,<ms>": the match timeout
    // of each Regex the rule runs. A rule matched by a Regex instance runs that one; a rule matched by a method runs
    // each parameterless static Regex its body calls (the password-store rule's OndrejPassRegex).
    // A rule that matches writes "rule <index> of <count>" with MatchedMarker to the log, and its
    // verdict is unchanged, so a case can read the budget of the rule that refused its command.
    private static void ReportBudgets((Func<string, bool>, string)[] rules, string log)
    {
        for (var index = 0; index < rules.Length; index++)
        {
            var (match, reason) = rules[index];
            var label = $"{index} of {rules.Length}";
            var regexes = match.Target is Regex regex ? [regex] : RegexesCalledBy(match.Method);
            var budgets = regexes.Select(r => r.MatchTimeout.TotalMilliseconds.ToString(CultureInfo.InvariantCulture));
            var kind = match.Target is Regex ? RegexKind : $"{MethodKind} {match.Method.Name}";
            File.AppendAllText(log, BudgetMarker + label + ": " + kind + ": " + string.Join(",", budgets) + "\n");
            rules[index] = (command =>
            {
                var matched = match(command);
                if (matched) File.AppendAllText(log, MatchedMarker + label + "\n");
                return matched;
            }, reason);
        }
    }

    // DYD-3548 proof: the Regexes a rule's method reaches, two calls deep. A call (0x28) or virtual
    // call (0x6F) to a parameterless static Regex factory yields its Regex; one to another method of
    // the same module is followed; a static field load (0x7E) of a Regex yields it. Scanning bytes may
    // meet an opcode inside an operand; such a token resolves to nothing or to something else.
    private static List<Regex> RegexesCalledBy(MethodInfo method)
    {
        var found = new List<Regex>();
        Scan(method, 0, found, []);
        return found;
    }

    private static void Scan(MethodBase method, int depth, List<Regex> found, HashSet<MethodBase> seen)
    {
        if (!seen.Add(method)) return;
        var il = method.GetMethodBody()?.GetILAsByteArray() ?? [];
        for (var at = 0; at + 4 < il.Length; at++)
        {
            var token = BitConverter.ToInt32(il, at + 1);
            if (il[at] == 0x7E)
                Add(found, HeldRegex(method.Module, token));
            else if (il[at] is 0x28 or 0x6F && Resolve(method.Module, token) is { } callee)
                Follow(method, callee, depth, found, seen);
        }
    }

    private static void Follow(MethodBase caller, MethodBase callee, int depth, List<Regex> found, HashSet<MethodBase> seen)
    {
        if (callee is MethodInfo { IsStatic: true } factory && factory.ReturnType == typeof(Regex) && factory.GetParameters().Length == 0)
            Add(found, factory.Invoke(null, null) as Regex);
        else if (callee.Module == caller.Module && depth < 2 && !callee.IsAbstract)
            Scan(callee, depth + 1, found, seen);
    }

    private static void Add(List<Regex> found, Regex? regex)
    {
        if (regex != null && !found.Contains(regex)) found.Add(regex);
    }

    private static Regex? HeldRegex(Module module, int token)
    {
        try { return module.ResolveField(token) is { IsStatic: true } field && field.FieldType == typeof(Regex) ? field.GetValue(null) as Regex : null; }
        catch (Exception e) when (e is ArgumentException or BadImageFormatException) { return null; }
    }

    private static MethodBase? Resolve(Module module, int token)
    {
        try { return module.ResolveMethod(token); }
        catch (Exception e) when (e is ArgumentException or BadImageFormatException) { return null; }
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
