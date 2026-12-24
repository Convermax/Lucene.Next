namespace Lucene.Index;

public abstract class ImpactsEnum : PostingsEnum, ImpactsSource
{
    /// <summary>
    /// Sole constructor.
    /// </summary>
    protected ImpactsEnum()
    {
    }

    public abstract void AdvanceShallow(int target);
    public abstract Lucene.Index.Impacts GetImpacts();
}
