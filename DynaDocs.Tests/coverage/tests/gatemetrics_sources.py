"""The C# sources of the one compiled fixture project (DYD-3403).

Each file carries a case the old `test_csharp_metrics.py` held as a trap, or an origin case of the spec:
- `Partial*.cs`: one partial class over two files, with field initializers and delegating constructors;
- `Records.cs`: a primary record with base arguments, and nested generics;
- `Operators.cs`: conversion operators that differ only by return type;
- `Dynamic.cs`: a `dynamic` parameter;
- `Async.cs`: an async method and two lambdas declared side by side;
- `objective/Named.g.cs`: a maintained file whose folder starts with `obj` and whose name looks generated;
- `obj/Gen.cs`: a compiled file under an `obj` segment."""

SOURCES = {
    'PartialB.cs': ('public partial class Shared { int b = System.Environment.TickCount > 0 ? 1 : 2; '
                    'public Shared(bool flag) : base() { if (flag) b++; } public Shared(int value) { b += value; } '
                    'public Shared() : this(true) { } }'),
    'PartialA.cs': ('public partial class Shared { int a = System.Environment.TickCount > 0 ? 3 : 4; '
                    'public int Auto { get; set; } public int Explicit { get { return a; } } }'),
    'Records.cs': ('public record Base(int N); public record Derived(bool flag) : Base(flag ? 1 : 2) '
                   '{ int x = System.Environment.TickCount > 0 ? 3 : 4; } '
                   'public class Outer<T> { public class Inner<U> { public V M<V>(ref T t, U[,] values, V v) => v; } }'),
    'Operators.cs': ('public class Conv { public static explicit operator int(Conv value) => 1; '
                     'public static explicit operator long(Conv value) => 2L; '
                     'public static implicit operator string(Conv value) => "value"; }'),
    'Dynamic.cs': 'public class Dyn { public dynamic Echo(dynamic value) => value; }',
    'Async.cs': ('using System; using System.Threading.Tasks; public class Later { int x = Environment.TickCount; '
                 'public async Task<int> A() { await Task.Yield(); return x; } '
                 'public int L() { Func<int> a = () => 1, b = () => 2; return a() + b(); } }'),
    'objective/Named.g.cs': 'public sealed class Named { public int Value() => 1; }',
    'obj/Gen.cs': 'public sealed class Generated { public int Value() => 1; }',
}
