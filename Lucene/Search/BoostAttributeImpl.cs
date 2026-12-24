using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// Implementation class for <see cref="BoostAttribute"/>.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class BoostAttributeImpl : AttributeImpl, BoostAttribute
{
    private float boost = 1.0F;
    public void SetBoost(float boost)
    {
        this.boost = boost;
    }

    public float GetBoost()
    {
        return boost;
    }

    public override void Clear()
    {
        boost = 1.0F;
    }

    public override void CopyTo(AttributeImpl target)
    {
        ((BoostAttribute)target).SetBoost(boost);
    }

    public override void ReflectWith(AttributeReflector reflector)
    {
        reflector(typeof(BoostAttribute), "boost", boost);
    }
}
