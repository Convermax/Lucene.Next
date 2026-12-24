using System.Globalization;
using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Search;

namespace Lucene.QueryParsers.Flexible.Standard;

/// <summary>
/// Configuration options common across queryparser implementations.
/// </summary>
public interface CommonQueryParserConfiguration
{
    /// <summary>
    /// <para>
    /// Set to <c>true</c> to allow leading wildcard characters.
    /// </para>
    /// <para>
    /// When set, <c>*</c> or <c>?</c> are allowed as the first character of a
    /// PrefixQuery and WildcardQuery. Note that this can produce very slow queries on big indexes.
    /// </para>
    /// <para>
    /// Default: false.
    /// </para>
    /// </summary>
    void SetAllowLeadingWildcard(bool allowLeadingWildcard);
    /// <summary>
    /// <para>
    /// Set to <c>true</c> to enable position increments in result query.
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
    void SetEnablePositionIncrements(bool enabled);
    /// <remarks>See <c>SetEnablePositionIncrements(bool)</c></remarks>
    bool GetEnablePositionIncrements();
    /// <summary>
    /// By default QueryParser uses <c>Lucene.Search.MultiTermQuery.CONSTANT_SCORE_BLENDED_REWRITE</c> when creating a <see cref="PrefixQuery"/>, <see cref="WildcardQuery"/> or <see cref="TermRangeQuery"/>. This implementation is generally
    /// preferable because it a) Runs faster b) Does not have the scarcity of terms unduly influence
    /// score c) avoids any <c>Lucene.Search.IndexSearcher.TooManyClauses</c> exception.
    /// However, if your application really needs to use the old-fashioned <see cref="BooleanQuery"/>
    /// expansion rewriting and the above points are not relevant then use this to change the rewrite
    /// method. As another alternative, if you prefer all terms to be rewritten as a filter up-front,
    /// you can use <c>Lucene.Search.MultiTermQuery.CONSTANT_SCORE_REWRITE</c>. For more
    /// information on the different rewrite methods available, see <c>Lucene.Search.MultiTermQuery</c> documentation.
    /// </summary>
    void SetMultiTermRewriteMethod(MultiTermQuery.RewriteMethod method);
    /// <remarks>See <c>SetMultiTermRewriteMethod(Lucene.Search.MultiTermQuery.RewriteMethod)</c></remarks>
    MultiTermQuery.RewriteMethod GetMultiTermRewriteMethod();
    /// <summary>
    /// Set the prefix length for fuzzy queries. Default is 0.
    /// </summary>
    /// <param name = "fuzzyPrefixLength">The fuzzyPrefixLength to set.</param>
    void SetFuzzyPrefixLength(int fuzzyPrefixLength);
    /// <summary>
    /// Set locale used by date range parsing.
    /// </summary>
    void SetLocale(CultureInfo locale);
    /// <summary>
    /// Returns current locale, allowing access by subclasses.
    /// </summary>
    CultureInfo GetLocale();
    void SetTimeZone(TimeZoneInfo timeZone);
    TimeZoneInfo GetTimeZone();
    /// <summary>
    /// Sets the default slop for phrases. If zero, then exact phrase matches are required. Default
    /// value is zero.
    /// </summary>
    void SetPhraseSlop(int defaultPhraseSlop);
    Analyzer GetAnalyzer();
    /// <remarks>See <c>SetAllowLeadingWildcard(bool)</c></remarks>
    bool GetAllowLeadingWildcard();
    /// <summary>
    /// Get the minimal similarity for fuzzy queries.
    /// </summary>
    float GetFuzzyMinSim();
    /// <summary>
    /// Get the prefix length for fuzzy queries.
    /// </summary>
    /// <returns>Returns the fuzzyPrefixLength.</returns>
    int GetFuzzyPrefixLength();
    /// <summary>
    /// Gets the default slop for phrases.
    /// </summary>
    int GetPhraseSlop();
    /// <summary>
    /// Set the minimum similarity for fuzzy queries. Default is defined on <c>FuzzyQuery.DefaultMaxEdits</c>.
    /// </summary>
    void SetFuzzyMinSim(float fuzzyMinSim);
    /// <summary>
    /// Sets the default <see cref="Lucene.Documents.DateTools.Resolution"/> used for certain field when no <see cref="Lucene.Documents.DateTools.Resolution"/> is
    /// defined for this field.
    /// </summary>
    /// <param name="dateResolution">the default <see cref="Lucene.Documents.DateTools.Resolution"/></param>
    void SetDateResolution(DateTools.Resolution dateResolution);
}
