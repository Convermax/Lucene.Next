using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// <para>
/// Add this <see cref="IAttribute"/> to a fresh <see cref="AttributeSource"/> before calling <c>MultiTermQuery.GetTermsEnum(Terms, AttributeSource)</c>. <see cref="FuzzyQuery"/> is using this to control
/// its internal behaviour to only return competitive terms.
/// </para>
/// <para>
/// <b>Please note:</b> This attribute is intended to be added by the <see cref="Lucene.Search.RewriteMethod"/> to an empty <see cref="AttributeSource"/> that is shared for all segments
/// during query rewrite. This attribute source is passed to all segment enums on <c>MultiTermQuery.GetTermsEnum(Terms, AttributeSource)</c>. <c>TopTermsRewrite</c> uses this attribute
/// to inform all enums about the current boost, that is not competitive.
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public interface IMaxNonCompetitiveBoostAttribute : Lucene.Util.IAttribute
{
    /// <summary>
    /// This is the maximum boost that would not be competitive. Default is negative infinity, which
    /// means every term is competitive.
    /// <para>This is the maximum boost that would not be competitive.</para>
    /// </summary>
    float MaxNonCompetitiveBoost { get; set; }
    /// <summary>
    /// This is the term or <c>null</c> of the term that triggered the boost change. Default is
    /// <c>null</c>, which means every term is competitoive.
    /// <para>This is the term or <c>null</c> of the term that triggered the boost change.</para>
    /// </summary>
    BytesRef CompetitiveTerm { get; set; }
}
