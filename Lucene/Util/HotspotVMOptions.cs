namespace Lucene.Util;

/// <summary>
/// Accessor to get Hotspot VM Options (if available).
/// </summary>
internal sealed class HotspotVMOptions
{
    // can't construct
    private HotspotVMOptions()
    {
    }

    /// <summary>
    /// True iff the Java VM is based on Hotspot and has the Hotspot MX bean readable by Lucene
    /// </summary>
    public static readonly bool IsHotspotVm;
    /// <summary>
    /// Returns an optional with the value of a Hotspot VM option. If the VM option does not exist or
    /// is not readable, returns an empty optional.
    /// </summary>
    public static Optional<string> Get(string name)
    {
        return Accessor.Apply(Objects.RequireNonNull(name, "name"));
    }

    private static readonly Func<string, Optional<string>> Accessor;
    static HotspotVMOptions()
    {
        // .NET has no such options. Whoever asks for Hotspot asks for a compiler that optimizes
        bool isHotspot = true;
        Func<string, Optional<string>> accessor = (name) => Optional<string>.Empty();

        IsHotspotVm = isHotspot;
        Accessor = accessor;
    }
}
