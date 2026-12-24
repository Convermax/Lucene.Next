using Lucene.Util;

namespace Lucene.Search;

public interface MaxNonCompetitiveBoostAttribute : Lucene.Util.Attribute
{
    /// <summary>
    /// This is the maximum boost that would not be competitive.
    /// </summary>
    void SetMaxNonCompetitiveBoost(float maxNonCompetitiveBoost);
    /// <summary>
    /// This is the maximum boost that would not be competitive. Default is negative infinity, which
    /// means every term is competitive.
    /// </summary>
    float GetMaxNonCompetitiveBoost();
    /// <summary>
    /// This is the term or <code>null</code> of the term that triggered the boost change.
    /// </summary>
    void SetCompetitiveTerm(BytesRef competitiveTerm);
    /// <summary>
    /// This is the term or <code>null</code> of the term that triggered the boost change. Default is
    /// <code>null</code>, which means every term is competitoive.
    /// </summary>
    BytesRef GetCompetitiveTerm();
}
