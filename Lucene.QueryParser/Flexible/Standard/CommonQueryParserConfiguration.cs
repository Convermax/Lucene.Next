using Lucene.Analysis;
using Lucene.Document;
using static Lucene.Document.DateTools;
using Lucene.Search;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Queryparser.Flexible.Standard;
public interface CommonQueryParserConfiguration
{
    /// <summary>
    /// Set to <code>true</code> to allow leading wildcard characters.
    /// 
    /// <p>When set, <code>*</code> or <code>?</code> are allowed as the first character of a
    /// PrefixQuery and WildcardQuery. Note that this can produce very slow queries on big indexes.
    /// 
    /// <p>Default: false.
    /// </summary>
    void SetAllowLeadingWildcard(bool allowLeadingWildcard);
    /// <summary>
    /// Set to <code>true</code> to enable position increments in result query.
    /// 
    /// <p>When set, result phrase and multi-phrase queries will be aware of position increments.
    /// Useful when e.g. a StopFilter increases the position increment of the token that follows an
    /// omitted token.
    /// 
    /// <p>Default: false.
    /// </summary>
    void SetEnablePositionIncrements(bool enabled);
    /// <summary>
    /// </summary>
    /// <remarks>@see#setEnablePositionIncrements(boolean)</remarks>
    bool GetEnablePositionIncrements();
    /// <summary>
    /// By default QueryParser uses {@link
    /// org.apache.lucene.search.MultiTermQuery#CONSTANT_SCORE_BLENDED_REWRITE} when creating a {@link
    /// PrefixQuery}, {@link WildcardQuery} or {@link TermRangeQuery}. This implementation is generally
    /// preferable because it a) Runs faster b) Does not have the scarcity of terms unduly influence
    /// score c) avoids any {@link org.apache.lucene.search.IndexSearcher.TooManyClauses} exception.
    /// However, if your application really needs to use the old-fashioned {@link BooleanQuery}
    /// expansion rewriting and the above points are not relevant then use this to change the rewrite
    /// method. As another alternative, if you prefer all terms to be rewritten as a filter up-front,
    /// you can use {@link org.apache.lucene.search.MultiTermQuery#CONSTANT_SCORE_REWRITE}. For more
    /// information on the different rewrite methods available, see {@link
    /// org.apache.lucene.search.MultiTermQuery} documentation.
    /// </summary>
    void SetMultiTermRewriteMethod(MultiTermQuery.RewriteMethod method);
    /// <summary>
    /// </summary>
    /// <remarks>@see#setMultiTermRewriteMethod(org.apache.lucene.search.MultiTermQuery.RewriteMethod)</remarks>
    MultiTermQuery.RewriteMethod GetMultiTermRewriteMethod();
    /// <summary>
    /// Set the prefix length for fuzzy queries. Default is 0.
    /// </summary>
    /// <param name = "fuzzyPrefixLength">The fuzzyPrefixLength to set.</param>
    void SetFuzzyPrefixLength(int fuzzyPrefixLength);
    /// <summary>
    /// Set locale used by date range parsing.
    /// </summary>
    void SetLocale(System.Globalization.CultureInfo locale);
    /// <summary>
    /// Returns current locale, allowing access by subclasses.
    /// </summary>
    System.Globalization.CultureInfo GetLocale();
    void SetTimeZone(TimeZoneInfo timeZone);
    TimeZoneInfo GetTimeZone();
    /// <summary>
    /// Sets the default slop for phrases. If zero, then exact phrase matches are required. Default
    /// value is zero.
    /// </summary>
    void SetPhraseSlop(int defaultPhraseSlop);
    Analyzer GetAnalyzer();
    /// <summary>
    /// </summary>
    /// <remarks>@see#setAllowLeadingWildcard(boolean)</remarks>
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
    /// Set the minimum similarity for fuzzy queries. Default is defined on {@link
    /// FuzzyQuery#defaultMaxEdits}.
    /// </summary>
    void SetFuzzyMinSim(float fuzzyMinSim);
    /// <summary>
    /// Sets the default {@link Resolution} used for certain field when no {@link Resolution} is
    /// defined for this field.
    /// </summary>
    /// <param name = "dateResolution">the default {@link Resolution}</param>
    void SetDateResolution(DateTools.Resolution dateResolution);
}