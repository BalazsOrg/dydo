namespace DynaDocs.Tests.Services;

using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using DynaDocs.Services;
using Dytest.TestTags;

public sealed partial class NetworkGateTests
{
    [Fact]
    [Feature("dydo.cli"), UnitTest(needs: "all call sites in the shipped assemblies", notBuilt: "a command only exercises the calls on its path"), Contract("every network call of dydo passes NetworkGate, new calls included")]
    [Trait("Job", "contract: DYD-4953, every network call of dydo passes NetworkGate, new calls included")]
    public void NoCodeOutsideTheGateCanReachANetwork()
    {
        var found = NetworkUse.Outside(Shipped().SelectMany(assembly => assembly.GetTypes()));

        Assert.True(found.Count == 0, "Open a network through Services/NetworkGate.cs, which refuses on an old .NET. An assembly that is new to dydo "
            + "goes on the list in NetworkUse.cs once nothing in it opens an address:\n" + string.Join("\n", found));
    }

    [Fact]
    [Feature("dydo.cli"), UnitTest(needs: "all call sites in the shipped assemblies", notBuilt: "a command only exercises the calls on its path"), Contract("the gate's network code is behind its public methods, which OldRuntimeProcessTests opens on an old .NET")]
    [Trait("Job", "contract: DYD-4953, the gate's network code is behind its public methods, which OldRuntimeProcessTests opens on an old .NET")]
    public void WhateverOpensANetworkInTheGate_IsOneOfItsDoors()
    {
        var used = NetworkUse.InsideTheGate();

        Assert.NotEmpty(used);
        Assert.All(used, method => Assert.True(method is { IsPublic: true, IsStatic: true } && method.DeclaringType == typeof(NetworkGate), method.ToString()));
    }

    [Fact]
    [Feature("dydo.cli"), UnitTest(needs: "all call sites in the shipped assemblies", notBuilt: "a command only exercises the calls on its path"), Trap("a scan that misses one way to write a network call would let that call around the gate")]
    [Trait("Job", "trap: a scan that misses one way to write a network call would let that call around the gate")]
    public void TheScanFindsEveryWayAroundTheGate()
    {
        var ways = typeof(Around).GetNestedTypes(BindingFlags.NonPublic);

        Assert.All(ways, way => Assert.True(Found(way).Count > 0, way.Name));
        Assert.Empty(Found(typeof(OrdinaryCode)));
    }

    [Theory]
    [Feature("dydo.cli"), IntegrationTest(typeof(NetworkGate)), Edge("a version that is unreadable, unknown or older than the fix counts as old")]
    [Trait("Job", "edge: DYD-4953, a version that is unreadable, unknown or older than the fix counts as old")]
    [InlineData(".NET 10.0.16", true)]
    [InlineData(".NET 10.0.21", true)]
    [InlineData(".NET 10.1.0", true)]
    [InlineData(".NET 11.0.1", true)]
    [InlineData(".NET 10.0.15", false)]
    [InlineData(".NET 10.0.0", false)]
    [InlineData(".NET 11.0.0", false)]
    [InlineData(".NET 10.0.16-servicing.1", false)]
    [InlineData(".NET 11.0.1-rc.1", false)]
    [InlineData(".NET 12.0.0", false)]
    [InlineData(".NET 9.0.99", false)]
    [InlineData(".NET 10.0", false)]
    [InlineData(".NET 10.0.99999999999", false)]
    [InlineData(".NET 10.0.16\n", false)]
    [InlineData("10.0.16", false)]
    [InlineData(".NET Framework 4.8.1", false)]
    [InlineData("", false)]
    public void OnlyAReleaseKnownToHaveTheFixIsCurrent(string runtime, bool current) => Assert.Equal(current, NetworkGate.IsCurrent(runtime));

    private static List<string> Found(Type type) => NetworkUse.Outside([type, .. type.GetNestedTypes(BindingFlags.NonPublic)]);

    private static IEnumerable<Assembly> Shipped()
    {
        var folder = AppContext.BaseDirectory;
        var names = AssemblyName().Matches(File.ReadAllText(Path.Combine(folder, "dydo.deps.json"))).Select(match => match.Groups[1].Value).Distinct().ToList();
        Assert.Contains("dydo", names);
        Assert.Contains("Markdig", names);
        return names.Select(name => Assembly.LoadFrom(Path.Combine(folder, name + ".dll")));
    }

    [GeneratedRegex(@"([^""/]+)(?<!\.resources)\.dll""")]
    private static partial Regex AssemblyName();

    private static class Around
    {
        private static class Client
        {
            public static object Open() => new HttpClient();
        }

        private static class InAnAsyncMethod
        {
            public static async Task<string> Open() => await new HttpClient().GetStringAsync(new Uri("https://example.invalid"));
        }

        private static class ByItsType
        {
            public static object? Open() => Activator.CreateInstance(typeof(HttpClient));
        }

        private static class ByATypeArgument
        {
            public static object Open() => Activator.CreateInstance<HttpClient>();
        }

        private static class Later
        {
            public static object Open() => new Lazy<HttpClient>();
        }

        private static class ByItsName
        {
            public static object? Open() => Type.GetType("System.Net.Http.HttpClient, System.Net.Http");
        }

        private static class PlainSocket
        {
            public static object Open() => new Socket(SocketType.Stream, ProtocolType.Tcp);
        }

        private static class Lookup
        {
            public static object Open() => Dns.GetHostName();
        }

        private static class Xml
        {
            public static object Open() => System.Xml.Linq.XDocument.Load("https://example.invalid");
        }

        private static class ImportedData
        {
            public static string Open(string address)
            {
                using var data = new System.Data.DataSet();
                data.ReadXml(address);
                return data.GetXml();
            }
        }

        private static class XmlReading
        {
            public static object Open(string address) => System.Xml.XmlReader.Create(address);
        }

        private static class WebSocket
        {
            public static object Open() => new System.Net.WebSockets.ClientWebSocket();
        }

        private static class Mail
        {
            public static object Open() => new System.Net.Mail.SmtpClient("example.invalid");
        }

        private static class AnotherMachine
        {
            public static object Open() => System.Diagnostics.Process.GetProcesses("example.invalid");
        }

        private static class CertificateCheck
        {
            public static object Open() => new System.Security.Cryptography.X509Certificates.X509Chain();
        }

        private static class Native
        {
            [DllImport("libc", EntryPoint = "socket")]
            public static extern int Open(int domain, int type, int protocol);
        }

        private static class NativeByHand
        {
            public static object Open() => NativeLibrary.GetExport(NativeLibrary.Load("libc"), "socket");
        }

        private sealed class Derived : HttpClient;
    }

    private static class OrdinaryCode
    {
        public static async Task<List<string>> Read(string path)
        {
            var text = await File.ReadAllTextAsync(path);
            using var json = System.Text.Json.JsonDocument.Parse(text);
            var site = new UriBuilder(new Uri("https://example.invalid/a")) { Path = json.RootElement.ToString() };
            Console.Error.WriteLine($"reading for {site.Uri}");
            return [.. text.Split('\n').Where(line => Regex.IsMatch(line, site.Uri.Host)).Select(line => line.Trim())];
        }
    }
}
