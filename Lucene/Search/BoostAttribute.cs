namespace Lucene.Search;

/// <summary>
/// <para>
/// Add this <see cref="Lucene.Util.Attribute"/> to a <see cref="Lucene.Index.TermsEnum"/> returned by <c>MultiTermQuery.GetTermsEnum(Terms, AttributeSource)</c> and update the boost on each returned term.
/// This enables to control the boost factor for each matching term in <see cref="MultiTermQuery.SCORING_BOOLEAN_REWRITE"/> or <c>TopTermsRewrite</c> mode. <see cref="FuzzyQuery"/> is
/// using this to take the edit distance into account.
/// </para>
/// <para>
/// <b>Please note:</b> This attribute is intended to be added only by the TermsEnum to itself in
/// its constructor and consumed by the <see cref="Lucene.Search.MultiTermQuery.RewriteMethod"/>.
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public interface BoostAttribute : Lucene.Util.Attribute
{
    public static float DEFAULT_BOOST = 1.0F;
    /// <summary>
    /// Sets the boost in this attribute
    /// </summary>
    void SetBoost(float boost);
    /// <summary>
    /// Retrieves the boost, default is <c>1.0f</c>.
    /// </summary>
    float GetBoost();
}
