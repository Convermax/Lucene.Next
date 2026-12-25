using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// Implementation class for <see cref="IBoostAttribute"/>.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class BoostAttribute : AttributeImpl, IBoostAttribute
{
    private float boost = 1.0F;

    public float Boost
    {
        get => boost;
        set => this.boost = value;
    }

    public override void Clear()
    {
        boost = 1.0F;
    }

    public override void CopyTo(AttributeImpl target)
    {
        ((IBoostAttribute)target).Boost = boost;
    }

    public override void ReflectWith(AttributeReflector reflector)
    {
        reflector(typeof(IBoostAttribute), "boost", boost);
    }
}
