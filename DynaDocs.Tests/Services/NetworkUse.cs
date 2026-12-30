namespace DynaDocs.Tests.Services;

using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.InteropServices;
using DynaDocs.Services;
using DynaDocs.Services.Statechart;

internal static class NetworkUse
{
    private const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;

    private static readonly HashSet<string> Assemblies =
    [
        "dydo", "CsToml", "Markdig", "System.CommandLine", "System.IO.Hashing", typeof(NetworkUse).Assembly.GetName().Name!,
        "System.Private.CoreLib", "System.Private.Uri", "System.Collections", "System.Collections.Concurrent", "System.Collections.Immutable",
        "System.Collections.Specialized", "System.ComponentModel.Primitives", "System.Console", "System.Diagnostics.Process",
        "System.Formats.Tar", "System.IO.Compression", "System.IO.Compression.ZipFile", "System.IO.FileSystem.AccessControl",
        "System.IO.FileSystem.DriveInfo", "System.Linq", "System.Memory", "System.Runtime.Numerics", "System.Runtime.Serialization.Primitives",
        "System.Security.AccessControl", "System.Security.Cryptography", "System.Security.Principal.Windows", "System.Text.Encodings.Web",
        "System.Text.Json", "System.Text.RegularExpressions",
    ];

    private static readonly string[] Refused = ["System.Net", "System.Security.Cryptography.X509Certificates"];

    private static readonly HashSet<string> Inert =
    [
        "System.Net.HttpStatusCode", "System.Net.WebUtility", "System.Net.HttpListenerContext", "System.Net.HttpListenerRequest",
        "System.Net.HttpListenerResponse", "System.Net.HttpListenerException", "System.Net.HttpListenerPrefixCollection",
        "System.Net.Http.HttpRequestMessage", "System.Net.Http.HttpResponseMessage", "System.Net.Http.HttpMethod", "System.Net.Http.HttpContent",
        "System.Net.Http.ByteArrayContent", "System.Net.Http.HttpCompletionOption", "System.Net.Http.HttpRequestException",
        "System.Net.Http.SocketsHttpHandler", "System.Net.Sockets.SocketException",
    ];

    private static readonly HashSet<string> Handed = ["System.Net.Http.HttpClient", "System.Net.Http.HttpMessageInvoker", "System.Net.HttpListener"];

    private static readonly (Type User, string Use)[] Local =
    [
        (typeof(PosixStatechartChannel), "System.IO.Pipes."),
        (typeof(StatechartRuntime), "System.Runtime.InteropServices.NativeLibrary.Try"),
    ];

    private static readonly HashSet<string> NativeLibraries = ["libc", "kernel32.dll", "advapi32.dll"];

    private static readonly HashSet<string> NativeNetwork =
        ["socket", "socketpair", "connect", "bind", "listen", "accept", "accept4", "send", "sendto", "sendmsg", "getaddrinfo", "syscall", "dlopen", "dlsym",
            "LoadLibraryW", "LoadLibraryExW", "GetProcAddress"];

    private static readonly Dictionary<short, OpCode> OpCodesByValue = typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(field => (OpCode)field.GetValue(null)!).ToDictionary(code => code.Value);

    public static List<string> Outside(IEnumerable<Type> types) =>
        [.. types.Where(type => Outermost(type) != typeof(NetworkGate)).SelectMany(Findings).Distinct().Order(StringComparer.Ordinal)];

    public static List<MethodBase> InsideTheGate() =>
        [.. typeof(NetworkGate).GetNestedTypes(Declared).Append(typeof(NetworkGate)).SelectMany(Methods).Where(method => Uses(method).Any())];

    private static IEnumerable<string> Findings(Type type)
    {
        var user = Outermost(type);
        var parents = type.GetInterfaces().Append(type.BaseType).OfType<Type>().SelectMany(Parts).Where(Opens).Select(parent => $"{type}: is a {parent}");
        var uses = Methods(type).SelectMany(method => Uses(method).Where(use => !Local.Any(local => local.User == user && use.StartsWith(local.Use, StringComparison.Ordinal)))
            .Select(use => $"{type}.{method.Name}: {use}"));
        return parents.Concat(uses);
    }

    private static IEnumerable<MethodBase> Methods(Type type) =>
        type.GetMethods(Declared).Concat<MethodBase>(type.GetConstructors(Declared));

    private static IEnumerable<string> Uses(MethodBase method)
    {
        if (method.GetCustomAttribute<DllImportAttribute>() is { } import)
            return NativeLibraries.Contains(import.Value) && !NativeNetwork.Contains(import.EntryPoint ?? method.Name)
                ? [] : [$"native {import.Value} {import.EntryPoint}"];
        return Operands(method).Select(Use).OfType<string>();
    }

    private static string? Use((OpCode Code, object Operand) instruction) => instruction.Operand switch
    {
        string text => text.Contains("System.Net.", StringComparison.Ordinal) ? $"the name \"{text}\"" : null,
        MethodBase called when called.DeclaringType == typeof(NativeLibrary) => $"{called.DeclaringType}.{called.Name}",
        MethodBase called when IsHanded(called) => null,
        MethodBase called when TakesAnAddress(called) => $"{called.DeclaringType}.{called.Name} with an address",
        MethodBase called => Opening([called.DeclaringType, .. called.IsGenericMethod ? called.GetGenericArguments() : []], "." + called.Name),
        FieldInfo field => Opening([field.DeclaringType], "." + field.Name),
        Type type when instruction.Code != OpCodes.Ldtoken && Handed.Contains(type.FullName ?? "") => null,
        Type type => Opening([type], ""),
        _ => null,
    };

    private static bool IsHanded(MethodBase called) =>
        called is { IsStatic: false, IsConstructor: false, IsGenericMethod: false } && Handed.Contains(called.DeclaringType?.FullName ?? "");

    private static bool TakesAnAddress(MethodBase called) =>
        called.DeclaringType is { IsConstructedGenericType: false } type && type != typeof(UriBuilder) && type != typeof(Uri) && !Inert.Contains(type.FullName ?? "")
        && type.Assembly.GetName().Name!.StartsWith("System.", StringComparison.Ordinal)
        && Declaration(called).GetParameters().Any(parameter => parameter.ParameterType == typeof(Uri) || parameter.Name == "machineName");

    private static MethodBase Declaration(MethodBase called) =>
        called is MethodInfo { IsGenericMethod: true } method ? method.GetGenericMethodDefinition() : called;

    private static string? Opening(IEnumerable<Type?> types, string member) =>
        types.OfType<Type>().SelectMany(Parts).FirstOrDefault(Opens) is { } type ? $"{type}{member}, of {type.Assembly.GetName().Name}" : null;

    private static bool Opens(Type type) =>
        type.FullName is { } name && !Inert.Contains(name) && type.Namespace != "System.Net.Http.Headers"
        && (!Assemblies.Contains(type.Assembly.GetName().Name!) || Refused.Any(space => type.Namespace == space || type.Namespace?.StartsWith(space + ".", StringComparison.Ordinal) == true));

    private static IEnumerable<Type> Parts(Type type)
    {
        if (type.HasElementType)
            return Parts(type.GetElementType()!);
        return type.IsConstructedGenericType ? type.GetGenericArguments().SelectMany(Parts).Append(type.GetGenericTypeDefinition()) : [type];
    }

    private static Type Outermost(Type type) => type.DeclaringType is { } outer ? Outermost(outer) : type;

    private static IEnumerable<(OpCode Code, object Operand)> Operands(MethodBase method)
    {
        var code = method.GetMethodBody()?.GetILAsByteArray() ?? [];
        var typeArguments = method.DeclaringType!.GetGenericArguments();
        var methodArguments = method.IsGenericMethod ? method.GetGenericArguments() : [];
        for (var at = 0; at < code.Length;)
        {
            var value = code[at] == 0xFE ? BitConverter.ToInt16([code[at + 1], code[at]]) : code[at];
            var instruction = OpCodesByValue[value];
            at += instruction.Size;
            switch (instruction.OperandType)
            {
                case OperandType.InlineMethod or OperandType.InlineTok or OperandType.InlineType or OperandType.InlineField:
                    yield return (instruction, method.Module.ResolveMember(BitConverter.ToInt32(code, at), typeArguments, methodArguments)!);
                    break;
                case OperandType.InlineString:
                    yield return (instruction, method.Module.ResolveString(BitConverter.ToInt32(code, at)));
                    break;
            }
            at += instruction.OperandType switch
            {
                OperandType.InlineNone => 0,
                OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
                OperandType.InlineVar => 2,
                OperandType.InlineI8 or OperandType.InlineR => 8,
                OperandType.InlineSwitch => 4 + 4 * BitConverter.ToInt32(code, at),
                _ => 4,
            };
        }
    }
}
