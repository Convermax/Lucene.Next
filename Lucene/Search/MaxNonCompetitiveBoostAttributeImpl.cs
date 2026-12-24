using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// Implementation class for <see cref="MaxNonCompetitiveBoostAttribute"/>.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class MaxNonCompetitiveBoostAttributeImpl : AttributeImpl, MaxNonCompetitiveBoostAttribute
{
    private float maxNonCompetitiveBoost = float.NegativeInfinity;
    private BytesRef competitiveTerm = null;
    public void SetMaxNonCompetitiveBoost(float maxNonCompetitiveBoost)
    {
        this.maxNonCompetitiveBoost = maxNonCompetitiveBoost;
    }

    public float GetMaxNonCompetitiveBoost()
    {
        return maxNonCompetitiveBoost;
    }

    public void SetCompetitiveTerm(BytesRef competitiveTerm)
    {
        this.competitiveTerm = competitiveTerm;
    }

    public BytesRef GetCompetitiveTerm()
    {
        return competitiveTerm;
    }

    public override void Clear()
    {
        maxNonCompetitiveBoost = float.NegativeInfinity;
        competitiveTerm = null;
    }

    public override void CopyTo(AttributeImpl target)
    {
        MaxNonCompetitiveBoostAttributeImpl t = (MaxNonCompetitiveBoostAttributeImpl)target;
        t.SetMaxNonCompetitiveBoost(maxNonCompetitiveBoost);
        t.SetCompetitiveTerm(competitiveTerm);
    }

    public override void ReflectWith(AttributeReflector reflector)
    {
        reflector(typeof(MaxNonCompetitiveBoostAttribute), "maxNonCompetitiveBoost", maxNonCompetitiveBoost);
        reflector(typeof(MaxNonCompetitiveBoostAttribute), "competitiveTerm", competitiveTerm);
    }
}
