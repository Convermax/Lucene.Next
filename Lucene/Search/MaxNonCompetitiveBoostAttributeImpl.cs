using Lucene.Util;

namespace Lucene.Search;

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
        MaxNonCompetitiveBoostAttributeImpl t = (MaxNonCompetitiveBoostAttributeImpl)(target);
        t.SetMaxNonCompetitiveBoost(maxNonCompetitiveBoost);
        t.SetCompetitiveTerm(competitiveTerm);
    }

    public override void ReflectWith(AttributeReflector reflector)
    {
        reflector(typeof(MaxNonCompetitiveBoostAttribute), "maxNonCompetitiveBoost", maxNonCompetitiveBoost);
        reflector(typeof(MaxNonCompetitiveBoostAttribute), "competitiveTerm", competitiveTerm);
    }
}
