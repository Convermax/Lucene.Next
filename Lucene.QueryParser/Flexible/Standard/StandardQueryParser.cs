using Lucene.Analysis;
using Lucene.Documents;
using static Lucene.Documents.DateTools;
using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Config;
using Lucene.QueryParsers.Flexible.Standard.Builders;
using Lucene.QueryParsers.Flexible.Standard.Config;
using static Lucene.QueryParsers.Flexible.Standard.Config.StandardQueryConfigHandler;
using Lucene.QueryParsers.Flexible.Standard.Parser;
using Lucene.QueryParsers.Flexible.Standard.Processors;
using Lucene.Search;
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

namespace Lucene.QueryParsers.Flexible.Standard;

/// <summary>
/// <para>
/// The <see cref="StandardQueryParser"/> is a pre-assembled query parser that supports most features of
/// the classic Lucene query parser,
/// allows dynamic configuration of some of its features (like multi-field expansion or wildcard
/// query restrictions) and adds support for new query types and expressions.
/// </para>
/// <para>
/// The <see cref="StandardSyntaxParser"/> is an extension of the <see cref="QueryParserHelper"/> with
/// reasonable defaults for syntax tree parsing (<see cref="StandardSyntaxParser"/>, node processor
/// pipeline (<see cref="StandardQueryNodeProcessorPipeline"/> and node tree to <see cref="Query"/> builder
/// (<see cref="StandardQueryTreeBuilder"/>).
/// </para>
/// <para>
/// Typical usage, including configuration tweaks:
/// </para>
/// <code>
/// StandardQueryParser qpHelper = new StandardQueryParser();
/// StandardQueryConfigHandler config =  qpHelper.QueryConfigHandler;
/// config.setAllowLeadingWildcard(true);
/// config.setAnalyzer(new WhitespaceAnalyzer());
/// Query query = qpHelper.parse("apache AND lucene", "defaultField");
/// </code>
/// <para>
/// <para><b>Supported query syntax</b></para>
/// </para>
/// <para>
/// Standard query parser borrows most of its syntax from the classic query parser but adds more features and
/// expressions on top of that syntax.
/// </para>
/// <para>
/// A <i>query</i> consists of clauses, field specifications, grouping and Boolean operators and
/// interval functions. We will discuss them in order.
///
/// <para><b>Basic clauses</b></para>
/// </para>
/// <para>
/// A query must contain one or more clauses. A clause can be a literal term, a phrase, a wildcard
/// expression or other expression that
/// </para>
/// <para>
/// The following are some examples of simple one-clause queries:
/// </para>
/// <list type="bullet">
/// <item><description><c>test</c>
///        selects documents containing the word <i>test</i> (term clause).</description></item>
/// <item><description><c>"test equipment"</c>
///        phrase search; selects documents containing the phrase <i>test equipment</i> (phrase
///       clause).</description></item>
/// <item><description><c>"test failure"~4</c>
///        proximity search; selects documents containing the words <i>test</i> and
///       <i>failure</i> within 4 words (positions) from each other. The provided "proximity" is
///       technically translated into "edit distance" (maximum number of atomic word-moving
///       operations required to transform the document's phrase into the query phrase).</description></item>
/// <item><description><c>tes*</c>
///        prefix wildcard matching; selects documents containing words starting with <i>tes</i>,
///       such as: <i>test</i>, <i>testing</i> or <i>testable</i>.</description></item>
/// <item><description><c>/.est(s|ing)/</c>
///        documents containing words matching the provided regular expression, such as
///       <i>resting</i> or <i>nests</i>.</description></item>
/// <item><description><c>nest~2</c>
///        fuzzy term matching; documents containing words within 2-edits distance (2 additions,
///       removals or replacements of a letter) from <i>nest</i>, such as <i>test</i>,
///       <i>net</i> or <i>rests</i>.</description></item>
/// </list>
/// <para>
/// <para><b>Field specifications</b></para>
/// </para>
/// <para>
/// Most clauses can be prefixed by a field name and a colon: the clause will then apply to that
/// field only. If the field specification is omitted, the query parser will expand the clause over
/// all fields specified by a call to <see cref="StandardQueryParser.MultiFields"/> or
/// will use the default field provided in the call to <c>Parse(string, string)</c>.
/// </para>
/// <para>
/// The following are some examples of field-prefixed clauses:
/// </para>
/// <list type="bullet">
/// <item><description><c>title:test</c>
///        documents containing <i>test</i> in the <c>title</c> field.</description></item>
/// <item><description><c>title:(die OR hard)</c>
///        documents containing <i>die</i> or <i>hard</i> in the <c>title</c> field.</description></item>
/// </list>
/// <para>
/// <para><b>Boolean operators and grouping</b></para>
/// </para>
/// <para>
/// You can combine clauses using Boolean AND, OR and NOT operators to form more complex
/// expressions, for example:
/// </para>
/// <list type="bullet">
/// <item><description><c>test AND results</c>
///        selects documents containing both the word <i>test</i> and the word <i>results</i>.</description></item>
/// <item><description><c>test OR suite OR results</c>
///        selects documents with at least one of <i>test</i>, <i>suite</i> or
///       <i>results</i>.</description></item>
/// <item><description><c>title:test AND NOT title:complete</c>
///        selects documents containing <i>test</i> and not containing <i>complete</i> in the
///       <c>title</c> field.</description></item>
/// <item><description><c>title:test AND (pass* OR fail*)</c>
///        grouping; use parentheses to specify the precedence of terms in a Boolean clause. Query
///       will match documents containing <i>test</i> in the <c>title</c> field and a word
///       starting with <i>pass</i> or <i>fail</i> in the default search fields.</description></item>
/// <item><description><c>title:(pass fail skip)</c>
///        shorthand notation; documents containing at least one of <i>pass</i>, <i>fail</i> or
///       <i>skip</i> in the <c>title</c> field.</description></item>
/// <item><description><c>title:(+test +"result unknown")</c>
///        shorthand notation; documents containing both <i>pass</i> and <i>result unknown</i>
///       in the <c>title</c> field.</description></item>
/// </list>
/// <para>
/// Note the Boolean operators must be written in all caps, otherwise they are parsed as regular
/// terms.
///
/// <para><b>Range operators</b></para>
/// </para>
/// <para>
/// To search for ranges of textual or numeric values, use square or curly brackets, for example:
/// </para>
/// <list type="bullet">
/// <item><description><c>name:[Jones TO Smith]</c>
///        inclusive range; selects documents whose <c>name</c> field has any value between <i>Jones</i> and <i>Smith</i>, including
///       boundaries.</description></item>
/// <item><description><c>score:{2.5 TO 7.3}</c>
///        exclusive range; selects documents whose <c>score</c> field is between 2.5 and
///       7.3, excluding boundaries.</description></item>
/// <item><description><c>score:{2.5 TO *]</c>
///        one-sided range; selects documents whose <c>score</c> field is larger than 2.5.</description></item>
/// </list>
/// <para>
/// <para><b>Term boosting</b></para>
/// </para>
/// <para>
/// Terms, quoted terms, term range expressions and grouped clauses can have a floating-point
/// weight <i>boost</i> applied to them to increase their score relative to other clauses. For
/// example:
/// </para>
/// <list type="bullet">
/// <item><description><c>jones^2 OR smith^0.5</c>
///        prioritize documents with <c>jones</c> term over matches on the <c>smith</c>
///       term.</description></item>
/// <item><description><c>field:(a OR b NOT c)^2.5 OR field:d</c>
///        apply the boost to a sub-query.</description></item>
/// </list>
/// <para>
/// <para><b>Special character escaping</b></para>
/// </para>
/// <para>
/// Most search terms can be put in double quotes making special-character escaping not necessary.
/// If the search term contains the quote character (or cannot be quoted for some reason), any
/// character can be quoted with a backslash. For example:
/// </para>
/// <list type="bullet">
/// <item><description><c>\:\(quoted\+term\)\:</c>
///        a single search term <c>(quoted+term):</c> with escape sequences. An alternative
///       quoted form would be simpler: <c>":(quoted+term):"</c>.</description></item>
/// </list>
/// <para>
/// <para><b>Minimum-should-match constraint for Boolean disjunction groups</b></para>
/// </para>
/// <para>
/// A minimum-should-match operator can be applied to a disjunction Boolean query (a query with
/// only "OR"-subclauses) and forces the query to match documents with at least the provided number
/// of these subclauses. For example:
/// </para>
/// <list type="bullet">
/// <item><description><c>(blue crab fish)@2</c>
///        matches all documents with at least two terms from the set [blue, crab, fish] (in any
///       order).</description></item>
/// <item><description><c>((yellow OR blue) crab fish)@2</c>
///        sub-clauses of a Boolean query can themselves be complex queries; here the
///       min-should-match selects documents that match at least two of the provided three
///       sub-clauses.</description></item>
/// </list>
/// <para>
/// <para><b>Interval function clauses</b></para>
/// </para>
/// <para>
/// Interval functions are a powerful tool to express search needs in terms of one or more *
/// contiguous fragments of text and their relationship to one another. All interval clauses start
/// with the <c>fn:</c> prefix (possibly prefixed by a field specification). For example:
/// </para>
/// <list type="bullet">
/// <item><description><c>fn:ordered(quick brown fox)</c>
///        matches all documents (in the default field or in multi-field expansion) with at least
///       one ordered sequence of <c>quick</c>, <c>brown</c> and <c>fox</c> terms.</description></item>
/// <item><description><c>title:fn:maxwidth(5 fn:atLeast(2 quick brown fox))</c>
///        matches all documents in the <c>title</c> field where at least two of the three terms (<c>quick</c>, <c>brown</c> and <c>fox</c>) occur within five positions of each other.</description></item>
/// </list>
/// <para>
/// Please refer to the interval functions package for more information on which functions are available and how they
/// work.
/// </para>
/// </summary>
/// <seealso cref="StandardQueryParser"/>
/// <seealso cref="StandardQueryConfigHandler"/>
/// <seealso cref="StandardSyntaxParser"/>
/// <seealso cref="StandardQueryNodeProcessorPipeline"/>
/// <seealso cref="StandardQueryTreeBuilder"/>
public class StandardQueryParser : QueryParserHelper, ICommonQueryParserConfiguration
{
    /// <summary>
    /// Constructs a <see cref="Lucene.QueryParsers.Flexible.Standard.StandardQueryParser"/> object.
    /// </summary>
    public StandardQueryParser() : base(new StandardQueryConfigHandler(), new StandardSyntaxParser(), new StandardQueryNodeProcessorPipeline(null), new StandardQueryTreeBuilder())
    {
        EnablePositionIncrements = true;
    }

    /// <summary>
    /// Constructs a <see cref="Lucene.QueryParsers.Flexible.Standard.StandardQueryParser"/> object and sets an <see cref="Analyzer"/> to it. The same
    /// as:
    ///
    /// <code>
    /// StandardQueryParser qp = new StandardQueryParser();
    /// qp.QueryConfigHandler.setAnalyzer(analyzer);
    /// </code>
    /// </summary>
    /// <param name="analyzer">the analyzer to be used by this query parser helper</param>
    public StandardQueryParser(Analyzer analyzer) : this()
    {
        this.Analyzer = analyzer;
    }

    public override string ToString()
    {
        return "<StandardQueryParser config=\"" + this.QueryConfigHandler + "\"/>";
    }

    /// <summary>
    /// Overrides <c>QueryParserHelper.Parse(string, string)</c> so it casts the return object to
    /// <see cref="Query"/>. For more reference about this method, check <c>QueryParserHelper.Parse(string, string)</c>.
    /// </summary>
    /// <param name="query">the query string</param>
    /// <param name="defaultField">the default field used by the text parser</param>
    /// <returns>the object built from the query</returns>
    /// <exception cref="QueryNodeException">if something wrong happens along the three phases</exception>
    public override Query Parse(string query, string defaultField)
    {
        return (Query)(base.Parse(query, defaultField));
    }

    /// <summary>
    /// Gets or sets the boolean operator of the QueryParser. In default mode ( <c>Operator.OR</c>) terms
    /// without any modifiers are considered optional: for example <c>capital of Hungary</c> is
    /// equal to <c>capital OR of OR Hungary</c>.<br/>
    /// In <c>Operator.AND</c> mode terms are considered to be in conjunction: the above mentioned
    /// query is parsed as <c>capital AND of AND Hungary</c>
    /// </summary>
    public virtual StandardQueryConfigHandler.Operator DefaultOperator
    {
        get => QueryConfigHandler[ConfigurationKeys.DefaultOperator];
        set => QueryConfigHandler[ConfigurationKeys.DefaultOperator] = value;
    }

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
    public virtual bool EnablePositionIncrements
    {
        get
        {
            bool enablePositionsIncrements = QueryConfigHandler[ConfigurationKeys.EnablePositionIncrements];
            if (enablePositionsIncrements == null)
            {
                return false;
            }
            else
            {
                return enablePositionsIncrements;
            }
        }
        set => QueryConfigHandler[ConfigurationKeys.EnablePositionIncrements] = value;
    }

    /// <seealso cref="MultiTermRewriteMethod"/>
    public virtual RewriteMethod MultiTermRewriteMethod
    {
        get => QueryConfigHandler[ConfigurationKeys.MultiTermRewriteMethod];
        set => QueryConfigHandler[ConfigurationKeys.MultiTermRewriteMethod] = value;
    }

    /// <summary>
    /// Gets or sets the fields a query should be expanded to when the field is <c>null</c>
    /// </summary>
    /// <value>The fields used to expand the query</value>
    public virtual ICharSequence[] MultiFields
    {
        get => QueryConfigHandler[ConfigurationKeys.MultiFields];
        set
        {
            if (value == null)
            {
                value = new ICharSequence[0];
            }

            QueryConfigHandler[ConfigurationKeys.MultiFields] = value;
        }
    }

    public virtual Dictionary<string, PointsConfig> PointsConfigMap
    {
        get => QueryConfigHandler[ConfigurationKeys.PointsConfigMap];
        set => QueryConfigHandler[ConfigurationKeys.PointsConfigMap] = value;
    }

    /// <summary>
    /// Gets or sets locale used by date range parsing.
    /// </summary>
    public virtual Locale Locale
    {
        get => QueryConfigHandler[ConfigurationKeys.Locale];
        set => QueryConfigHandler[ConfigurationKeys.Locale] = value;
    }

    public virtual TimeZone TimeZone
    {
        get => QueryConfigHandler[ConfigurationKeys.Timezone];
        set => QueryConfigHandler[ConfigurationKeys.Timezone] = value;
    }

    public virtual Analyzer Analyzer
    {
        get => QueryConfigHandler[ConfigurationKeys.Analyzer];
        set => QueryConfigHandler[ConfigurationKeys.Analyzer] = value;
    }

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
    public virtual bool AllowLeadingWildcard
    {
        get
        {
            bool allowLeadingWildcard = QueryConfigHandler[ConfigurationKeys.AllowLeadingWildcard];
            if (allowLeadingWildcard == null)
            {
                return false;
            }
            else
            {
                return allowLeadingWildcard;
            }
        }
        set => QueryConfigHandler[ConfigurationKeys.AllowLeadingWildcard] = value;
    }

    /// <summary>
    /// Gets or sets the minimum similarity for fuzzy queries. Default is defined on <c>FuzzyQuery.DefaultMaxEdits</c>.
    /// </summary>
    public virtual float FuzzyMinSim
    {
        get
        {
            FuzzyConfig fuzzyConfig = QueryConfigHandler[ConfigurationKeys.FuzzyConfig];
            if (fuzzyConfig == null)
            {
                return FuzzyQuery.DefaultMaxEdits;
            }
            else
            {
                return fuzzyConfig.MinSimilarity;
            }
        }
        set
        {
            QueryConfigHandler config = QueryConfigHandler;
            FuzzyConfig fuzzyConfig = config[ConfigurationKeys.FuzzyConfig];
            if (fuzzyConfig == null)
            {
                fuzzyConfig = new FuzzyConfig();
                config[ConfigurationKeys.FuzzyConfig] = fuzzyConfig;
            }

            fuzzyConfig.MinSimilarity = value;
        }
    }

    /// <summary>
    /// Gets or sets the prefix length for fuzzy queries. Default is 0.
    /// </summary>
    /// <param name = "fuzzyPrefixLength">The fuzzyPrefixLength to set.</param>
    public virtual int FuzzyPrefixLength
    {
        get
        {
            FuzzyConfig fuzzyConfig = QueryConfigHandler[ConfigurationKeys.FuzzyConfig];
            if (fuzzyConfig == null)
            {
                return FuzzyQuery.DefaultPrefixLength;
            }
            else
            {
                return fuzzyConfig.PrefixLength;
            }
        }
        set
        {
            QueryConfigHandler config = QueryConfigHandler;
            FuzzyConfig fuzzyConfig = config[ConfigurationKeys.FuzzyConfig];
            if (fuzzyConfig == null)
            {
                fuzzyConfig = new FuzzyConfig();
                config[ConfigurationKeys.FuzzyConfig] = fuzzyConfig;
            }

            fuzzyConfig.PrefixLength = value;
        }
    }

    /// <summary>
    /// Gets or sets the default slop for phrases. If zero, then exact phrase matches are required. Default
    /// value is zero.
    /// </summary>
    public virtual int PhraseSlop
    {
        get
        {
            int phraseSlop = QueryConfigHandler[ConfigurationKeys.PhraseSlop];
            if (phraseSlop == null)
            {
                return 0;
            }
            else
            {
                return phraseSlop;
            }
        }
        set => QueryConfigHandler[ConfigurationKeys.PhraseSlop] = value;
    }

    /// <summary>
    /// Gets or sets the boost used for each field.
    /// </summary>
    /// <param name = "boosts">a collection that maps a field to its boost</param>
    public virtual Dictionary<string, float> FieldsBoost
    {
        get => QueryConfigHandler[ConfigurationKeys.FieldBoostMap];
        set => QueryConfigHandler[ConfigurationKeys.FieldBoostMap] = value;
    }

    /// <summary>
    /// Sets the default <see cref="Resolution"/> used for certain field when no <see cref="Resolution"/> is
    /// defined for this field.
    /// </summary>
    /// <param name="dateResolution">the default <see cref="Resolution"/></param>
    public virtual void SetDateResolution(DateTools.Resolution dateResolution)
    {
        QueryConfigHandler[ConfigurationKeys.DateResolution] = dateResolution;
    }

    /// <summary>
    /// Returns the default <see cref="Resolution"/> used for certain field when no <see cref="Resolution"/> is
    /// defined for this field.
    /// </summary>
    /// <returns>the default <see cref="Resolution"/></returns>
    public virtual DateTools.Resolution DateResolution => QueryConfigHandler[ConfigurationKeys.DateResolution];

    /// <summary>
    /// Gets or sets the <see cref="Resolution"/> used for each field
    /// </summary>
    /// <value>A collection that maps a field to its <see cref="Resolution"/></value>
    public virtual Dictionary<ICharSequence, DateTools.Resolution> DateResolutionMap
    {
        get => QueryConfigHandler[ConfigurationKeys.FieldDateResolutionMap];
        set => QueryConfigHandler[ConfigurationKeys.FieldDateResolutionMap] = value;
    }
}
