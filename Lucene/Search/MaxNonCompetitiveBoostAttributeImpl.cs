using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// Implementation class for <see cref="IMaxNonCompetitiveBoostAttribute"/>.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class MaxNonCompetitiveBoostAttribute : AttributeImpl, IMaxNonCompetitiveBoostAttribute
{
    private float maxNonCompetitiveBoost = float.NegativeInfinity;
    private BytesRef competitiveTerm = null;

    public float MaxNonCompetitiveBoost
    {
        get => maxNonCompetitiveBoost;
        set => this.maxNonCompetitiveBoost = value;
    }

    public BytesRef CompetitiveTerm
    {
        get => competitiveTerm;
        set => this.competitiveTerm = value;
    }

    public override void Clear()
    {
        maxNonCompetitiveBoost = float.NegativeInfinity;
        competitiveTerm = null;
    }

    public override void CopyTo(AttributeImpl target)
    {
        MaxNonCompetitiveBoostAttribute t = (MaxNonCompetitiveBoostAttribute)target;
        t.MaxNonCompetitiveBoost = maxNonCompetitiveBoost;
        t.CompetitiveTerm = competitiveTerm;
    }

    public override void ReflectWith(AttributeReflector reflector)
    {
        reflector(typeof(IMaxNonCompetitiveBoostAttribute), "maxNonCompetitiveBoost", maxNonCompetitiveBoost);
        reflector(typeof(IMaxNonCompetitiveBoostAttribute), "competitiveTerm", competitiveTerm);
    }
}
