using Lucene.Analysis;
using Lucene.Document;
using static Lucene.Document.DateTools;
using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Core.Config;
using Lucene.Queryparser.Flexible.Standard.Builders;
using Lucene.Queryparser.Flexible.Standard.Config;
using static Lucene.Queryparser.Flexible.Standard.Config.StandardQueryConfigHandler;
using Lucene.Queryparser.Flexible.Standard.Parser;
using Lucene.Queryparser.Flexible.Standard.Processors;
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
public class StandardQueryParser : QueryParserHelper, CommonQueryParserConfiguration
{
    /// <summary>
    /// Constructs a {@link StandardQueryParser} object.
    /// </summary>
    public StandardQueryParser() : base(new StandardQueryConfigHandler(), new StandardSyntaxParser(), new StandardQueryNodeProcessorPipeline(null), new StandardQueryTreeBuilder())
    {
        SetEnablePositionIncrements(true);
    }

    /// <summary>
    /// Constructs a {@link StandardQueryParser} object and sets an {@link Analyzer} to it. The same
    /// as:
    /// 
    /// <pre><code class="language-java">
    /// StandardQueryParser qp = new StandardQueryParser();
    /// qp.getQueryConfigHandler().setAnalyzer(analyzer);
    /// </code></pre>
    /// </summary>
    /// <param name = "analyzer">the analyzer to be used by this query parser helper</param>
    public StandardQueryParser(Analyzer analyzer) : this()
    {
        this.SetAnalyzer(analyzer);
    }

    public override string ToString()
    {
        return "<StandardQueryParser config=\"" + this.GetQueryConfigHandler() + "\"/>";
    }

    /// <summary>
    /// Overrides {@link QueryParserHelper#parse(String, String)} so it casts the return object to
    /// {@link Query}. For more reference about this method, check {@link
    /// QueryParserHelper#parse(String, String)}.
    /// </summary>
    /// <param name = "query">the query string</param>
    /// <param name = "defaultField">the default field used by the text parser</param>
    /// <returns>the object built from the query</returns>
    /// <exception cref = "QueryNodeException">if something wrong happens along the three phases</exception>
    public override Query Parse(string query, string defaultField)
    {
        return (Query)(base.Parse(query, defaultField));
    }

    /// <summary>
    /// Gets implicit operator setting, which will be either {@link Operator#AND} or {@link
    /// Operator#OR}.
    /// </summary>
    public virtual StandardQueryConfigHandler.Operator GetDefaultOperator()
    {
        return GetQueryConfigHandler()[ConfigurationKeys.DEFAULT_OPERATOR];
    }

    /// <summary>
    /// Sets the boolean operator of the QueryParser. In default mode ( {@link Operator#OR}) terms
    /// without any modifiers are considered optional: for example <code>capital of Hungary</code> is
    /// equal to <code>capital OR of OR Hungary</code>.<br>
    /// In {@link Operator#AND} mode terms are considered to be in conjunction: the above mentioned
    /// query is parsed as <code>capital AND of AND Hungary</code>
    /// </summary>
    public virtual void SetDefaultOperator(StandardQueryConfigHandler.Operator @operator)
    {
        GetQueryConfigHandler()[ConfigurationKeys.DEFAULT_OPERATOR] = @operator;
    }

    /// <summary>
    /// Set to <code>true</code> to allow leading wildcard characters.
    /// 
    /// <p>When set, <code>*</code> or <code>?</code> are allowed as the first character of a
    /// PrefixQuery and WildcardQuery. Note that this can produce very slow queries on big indexes.
    /// 
    /// <p>Default: false.
    /// </summary>
    public virtual void SetAllowLeadingWildcard(bool allowLeadingWildcard)
    {
        GetQueryConfigHandler()[ConfigurationKeys.ALLOW_LEADING_WILDCARD] = allowLeadingWildcard;
    }

    /// <summary>
    /// Set to <code>true</code> to enable position increments in result query.
    /// 
    /// <p>When set, result phrase and multi-phrase queries will be aware of position increments.
    /// Useful when e.g. a StopFilter increases the position increment of the token that follows an
    /// omitted token.
    /// 
    /// <p>Default: false.
    /// </summary>
    public virtual void SetEnablePositionIncrements(bool enabled)
    {
        GetQueryConfigHandler()[ConfigurationKeys.ENABLE_POSITION_INCREMENTS] = enabled;
    }

    /// <summary>
    /// </summary>
    /// <remarks>@see#setEnablePositionIncrements(boolean)</remarks>
    public virtual bool GetEnablePositionIncrements()
    {
        bool enablePositionsIncrements = GetQueryConfigHandler()[ConfigurationKeys.ENABLE_POSITION_INCREMENTS];
        if (enablePositionsIncrements == null)
        {
            return false;
        }
        else
        {
            return enablePositionsIncrements;
        }
    }

    public virtual void SetMultiTermRewriteMethod(MultiTermQuery.RewriteMethod method)
    {
        GetQueryConfigHandler()[ConfigurationKeys.MULTI_TERM_REWRITE_METHOD] = method;
    }

    /// <summary>
    /// </summary>
    /// <remarks>@see#setMultiTermRewriteMethod(org.apache.lucene.search.MultiTermQuery.RewriteMethod)</remarks>
    public virtual MultiTermQuery.RewriteMethod GetMultiTermRewriteMethod()
    {
        return GetQueryConfigHandler()[ConfigurationKeys.MULTI_TERM_REWRITE_METHOD];
    }

    /// <summary>
    /// Set the fields a query should be expanded to when the field is <code>null</code>
    /// </summary>
    /// <param name = "fields">the fields used to expand the query</param>
    public virtual void SetMultiFields(ICharSequence[] fields)
    {
        if (fields == null)
        {
            fields = new ICharSequence[0];
        }

        GetQueryConfigHandler()[ConfigurationKeys.MULTI_FIELDS] = fields;
    }

    /// <summary>
    /// Returns the fields used to expand the query when the field for a certain query is <code>null
    /// </code>
    /// </summary>
    /// <returns>the fields used to expand the query</returns>
    public virtual ICharSequence[] GetMultiFields()
    {
        return GetQueryConfigHandler()[ConfigurationKeys.MULTI_FIELDS];
    }

    /// <summary>
    /// Set the prefix length for fuzzy queries. Default is 0.
    /// </summary>
    /// <param name = "fuzzyPrefixLength">The fuzzyPrefixLength to set.</param>
    public virtual void SetFuzzyPrefixLength(int fuzzyPrefixLength)
    {
        QueryConfigHandler config = GetQueryConfigHandler();
        FuzzyConfig fuzzyConfig = config[ConfigurationKeys.FUZZY_CONFIG];
        if (fuzzyConfig == null)
        {
            fuzzyConfig = new FuzzyConfig();
            config[ConfigurationKeys.FUZZY_CONFIG] = fuzzyConfig;
        }

        fuzzyConfig.SetPrefixLength(fuzzyPrefixLength);
    }

    public virtual void SetPointsConfigMap(Dictionary<string, PointsConfig> pointsConfigMap)
    {
        GetQueryConfigHandler()[ConfigurationKeys.POINTS_CONFIG_MAP] = pointsConfigMap;
    }

    public virtual Dictionary<string, PointsConfig> GetPointsConfigMap()
    {
        return GetQueryConfigHandler()[ConfigurationKeys.POINTS_CONFIG_MAP];
    }

    /// <summary>
    /// Set locale used by date range parsing.
    /// </summary>
    public virtual void SetLocale(Locale locale)
    {
        GetQueryConfigHandler()[ConfigurationKeys.LOCALE] = locale;
    }

    /// <summary>
    /// Returns current locale, allowing access by subclasses.
    /// </summary>
    public virtual Locale GetLocale()
    {
        return GetQueryConfigHandler()[ConfigurationKeys.LOCALE];
    }

    public virtual void SetTimeZone(TimeZone timeZone)
    {
        GetQueryConfigHandler()[ConfigurationKeys.TIMEZONE] = timeZone;
    }

    public virtual TimeZone GetTimeZone()
    {
        return GetQueryConfigHandler()[ConfigurationKeys.TIMEZONE];
    }

    /// <summary>
    /// Sets the default slop for phrases. If zero, then exact phrase matches are required. Default
    /// value is zero.
    /// </summary>
    public virtual void SetPhraseSlop(int defaultPhraseSlop)
    {
        GetQueryConfigHandler()[ConfigurationKeys.PHRASE_SLOP] = defaultPhraseSlop;
    }

    public virtual void SetAnalyzer(Analyzer analyzer)
    {
        GetQueryConfigHandler()[ConfigurationKeys.ANALYZER] = analyzer;
    }

    public virtual Analyzer GetAnalyzer()
    {
        return GetQueryConfigHandler()[ConfigurationKeys.ANALYZER];
    }

    /// <summary>
    /// </summary>
    /// <remarks>@see#setAllowLeadingWildcard(boolean)</remarks>
    public virtual bool GetAllowLeadingWildcard()
    {
        bool allowLeadingWildcard = GetQueryConfigHandler()[ConfigurationKeys.ALLOW_LEADING_WILDCARD];
        if (allowLeadingWildcard == null)
        {
            return false;
        }
        else
        {
            return allowLeadingWildcard;
        }
    }

    /// <summary>
    /// Get the minimal similarity for fuzzy queries.
    /// </summary>
    public virtual float GetFuzzyMinSim()
    {
        FuzzyConfig fuzzyConfig = GetQueryConfigHandler()[ConfigurationKeys.FUZZY_CONFIG];
        if (fuzzyConfig == null)
        {
            return FuzzyQuery.defaultMaxEdits;
        }
        else
        {
            return fuzzyConfig.GetMinSimilarity();
        }
    }

    /// <summary>
    /// Get the prefix length for fuzzy queries.
    /// </summary>
    /// <returns>Returns the fuzzyPrefixLength.</returns>
    public virtual int GetFuzzyPrefixLength()
    {
        FuzzyConfig fuzzyConfig = GetQueryConfigHandler()[ConfigurationKeys.FUZZY_CONFIG];
        if (fuzzyConfig == null)
        {
            return FuzzyQuery.defaultPrefixLength;
        }
        else
        {
            return fuzzyConfig.GetPrefixLength();
        }
    }

    /// <summary>
    /// Gets the default slop for phrases.
    /// </summary>
    public virtual int GetPhraseSlop()
    {
        int phraseSlop = GetQueryConfigHandler()[ConfigurationKeys.PHRASE_SLOP];
        if (phraseSlop == null)
        {
            return 0;
        }
        else
        {
            return phraseSlop;
        }
    }

    /// <summary>
    /// Set the minimum similarity for fuzzy queries. Default is defined on {@link
    /// FuzzyQuery#defaultMaxEdits}.
    /// </summary>
    public virtual void SetFuzzyMinSim(float fuzzyMinSim)
    {
        QueryConfigHandler config = GetQueryConfigHandler();
        FuzzyConfig fuzzyConfig = config[ConfigurationKeys.FUZZY_CONFIG];
        if (fuzzyConfig == null)
        {
            fuzzyConfig = new FuzzyConfig();
            config[ConfigurationKeys.FUZZY_CONFIG] = fuzzyConfig;
        }

        fuzzyConfig.SetMinSimilarity(fuzzyMinSim);
    }

    /// <summary>
    /// Sets the boost used for each field.
    /// </summary>
    /// <param name = "boosts">a collection that maps a field to its boost</param>
    public virtual void SetFieldsBoost(Dictionary<string, float> boosts)
    {
        GetQueryConfigHandler()[ConfigurationKeys.FIELD_BOOST_MAP] = boosts;
    }

    /// <summary>
    /// Returns the field to boost map used to set boost for each field.
    /// </summary>
    /// <returns>the field to boost map</returns>
    public virtual Dictionary<string, float> GetFieldsBoost()
    {
        return GetQueryConfigHandler()[ConfigurationKeys.FIELD_BOOST_MAP];
    }

    /// <summary>
    /// Sets the default {@link Resolution} used for certain field when no {@link Resolution} is
    /// defined for this field.
    /// </summary>
    /// <param name = "dateResolution">the default {@link Resolution}</param>
    public virtual void SetDateResolution(DateTools.Resolution dateResolution)
    {
        GetQueryConfigHandler()[ConfigurationKeys.DATE_RESOLUTION] = dateResolution;
    }

    /// <summary>
    /// Returns the default {@link Resolution} used for certain field when no {@link Resolution} is
    /// defined for this field.
    /// </summary>
    /// <returns>the default {@link Resolution}</returns>
    public virtual DateTools.Resolution GetDateResolution()
    {
        return GetQueryConfigHandler()[ConfigurationKeys.DATE_RESOLUTION];
    }

    /// <summary>
    /// Returns the field to {@link Resolution} map used to normalize each date field.
    /// </summary>
    /// <returns>the field to {@link Resolution} map</returns>
    public virtual Dictionary<ICharSequence, DateTools.Resolution> GetDateResolutionMap()
    {
        return GetQueryConfigHandler()[ConfigurationKeys.FIELD_DATE_RESOLUTION_MAP];
    }

    /// <summary>
    /// Sets the {@link Resolution} used for each field
    /// </summary>
    /// <param name = "dateRes">a collection that maps a field to its {@link Resolution}</param>
    public virtual void SetDateResolutionMap(Dictionary<ICharSequence, DateTools.Resolution> dateRes)
    {
        GetQueryConfigHandler()[ConfigurationKeys.FIELD_DATE_RESOLUTION_MAP] = dateRes;
    }
}