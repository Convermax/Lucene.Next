namespace Lucene.Search;

public interface BoostAttribute : Lucene.Util.Attribute
{
    public static float DEFAULT_BOOST = 1.0F;
    /// <summary>
    /// Sets the boost in this attribute
    /// </summary>
    void SetBoost(float boost);
    /// <summary>
    /// Retrieves the boost, default is {@code 1.0f}.
    /// </summary>
    float GetBoost();
}
