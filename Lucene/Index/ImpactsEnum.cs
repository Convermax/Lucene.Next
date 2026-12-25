namespace Lucene.Index;

/// <summary>
/// Extension of <see cref="PostingsEnum"/> which also provides information about upcoming impacts.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class ImpactsEnum : PostingsEnum, IImpactsSource
{
    /// <summary>
    /// Sole constructor.
    /// </summary>
    protected ImpactsEnum()
    {
    }

    public abstract void AdvanceShallow(int target);
    public abstract Impacts GetImpacts();
}
