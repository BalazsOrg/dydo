namespace DynaDocs.Services;

internal sealed class ProbeStrandedException(string probe, string reason)
    : IOException($"the busy check renamed it to {probe} and could not move it back ({reason})")
{
    public string Probe => probe;
}
