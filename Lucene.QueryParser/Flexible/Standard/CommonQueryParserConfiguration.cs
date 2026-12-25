using System.Globalization;
using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Search;

namespace Lucene.QueryParsers.Flexible.Standard;

/// <summary>
/// Configuration options common across queryparser implementations.
/// </summary>
public interface ICommonQueryParserConfiguration
{
    /// <summary>
    /// <para>
    /// Gets or sets whether to enable position increments in result query.
    /// </para>
    /// <para>
    /// When set, result phrase and multi-phrase queries will be aware of position increments.
    /// Useful when e.g. a StopFilter increases the position increment of the token that follows an
    /// omitted token.
    /// </para>
    /// <para>
    /// Default: false.
    /// </para>
    /// </summary>
    bool EnablePositionIncrements { get; set; }
    /// <summary>
    /// By default QueryParser uses <c>Lucene.Search.MultiTermQuery.ConstantScoreBlendedRewrite</c> when creating a <see cref="PrefixQuery"/>, <see cref="WildcardQuery"/> or <see cref="TermRangeQuery"/>. This implementation is generally
    /// preferable because it a) Runs faster b) Does not have the scarcity of terms unduly influence
    /// score c) avoids any <c>Lucene.Search.IndexSearcher.TooManyClauses</c> exception.
    /// However, if your application really needs to use the old-fashioned <see cref="BooleanQuery"/>
    /// expansion rewriting and the above points are not relevant then use this to change the rewrite
    /// method. As another alternative, if you prefer all terms to be rewritten as a filter up-front,
    /// you can use <c>Lucene.Search.MultiTermQuery.ConstantScoreRewrite</c>. For more
    /// information on the different rewrite methods available, see <c>Lucene.Search.MultiTermQuery</c> documentation.
    /// </summary>
    RewriteMethod MultiTermRewriteMethod { get; set; }
    /// <summary>
    /// Gets or sets locale used by date range parsing.
    /// </summary>
    CultureInfo Locale { get; set; }
    TimeZoneInfo TimeZone { get; set; }
    Analyzer Analyzer { get; }
    /// <summary>
    /// <para>
    /// Gets or sets whether to allow leading wildcard characters.
    /// </para>
    /// <para>
    /// When set, <c>*</c> or <c>?</c> are allowed as the first character of a
    /// PrefixQuery and WildcardQuery. Note that this can produce very slow queries on big indexes.
    /// </para>
    /// <para>
    /// Default: false.
    /// </para>
    /// </summary>
    bool AllowLeadingWildcard { get; set; }
    /// <summary>
    /// Gets or sets the minimum similarity for fuzzy queries. Default is defined on <c>FuzzyQuery.DefaultMaxEdits</c>.
    /// </summary>
    float FuzzyMinSim { get; set; }
    /// <summary>
    /// Gets or sets the prefix length for fuzzy queries. Default is 0.
    /// </summary>
    /// <param name = "fuzzyPrefixLength">The fuzzyPrefixLength to set.</param>
    int FuzzyPrefixLength { get; set; }
    /// <summary>
    /// Gets or sets the default slop for phrases. If zero, then exact phrase matches are required. Default
    /// value is zero.
    /// </summary>
    int PhraseSlop { get; set; }
    /// <summary>
    /// Sets the default <see cref="Lucene.Documents.DateTools.Resolution"/> used for certain field when no <see cref="Lucene.Documents.DateTools.Resolution"/> is
    /// defined for this field.
    /// </summary>
    /// <param name="dateResolution">the default <see cref="Lucene.Documents.DateTools.Resolution"/></param>
    void SetDateResolution(DateTools.Resolution dateResolution);
}
