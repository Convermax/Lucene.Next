namespace Lucene.Support;

/// <summary>
/// Java's asserts. They are off, as in a JVM that is started without -ea, unless the program sets the switch Lucene.Asserts.
/// The value never changes while the program runs, so the JIT leaves the checks out altogether when they are off.
/// </summary>
public static class Asserts
{
    public static readonly bool Enabled = AppContext.TryGetSwitch("Lucene.Asserts", out bool enabled) && enabled;
}
