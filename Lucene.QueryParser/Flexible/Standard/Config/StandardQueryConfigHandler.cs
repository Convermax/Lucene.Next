using Lucene.Analysis;
using Lucene.Documents;
using static Lucene.Documents.DateTools;
using Lucene.QueryParsers.Flexible.Core.Config;
using Lucene.QueryParsers.Flexible.Standard;
using Lucene.QueryParsers.Flexible.Standard.Processors;
using Lucene.Search;
using static Lucene.Search.MultiTermQuery;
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

namespace Lucene.QueryParsers.Flexible.Standard.Config;

/// <summary>
/// This query configuration handler is used for almost every processor defined in the <see cref="StandardQueryNodeProcessorPipeline"/> processor pipeline. It holds configuration methods that
/// reproduce the configuration methods that could be set on the old lucene 2.4 QueryParser class.
/// </summary>
/// <seealso cref="StandardQueryNodeProcessorPipeline"/>
public class StandardQueryConfigHandler : QueryConfigHandler
{
    /// <summary>
    /// Class holding keys for StandardQueryNodeProcessorPipeline options.
    /// </summary>
    public sealed class ConfigurationKeys
    {
        /// <summary>
        /// Key used to set whether position increments is enabled
        /// </summary>
        /// <remarks>
        /// <para>See <c>StandardQueryParser.SetEnablePositionIncrements(bool)</c></para>
        /// <para>See <c>StandardQueryParser.GetEnablePositionIncrements()</c></para>
        /// </remarks>
        public static readonly ConfigurationKey<bool> ENABLE_POSITION_INCREMENTS = ConfigurationKey.NewInstance();
        /// <summary>
        /// Key used to set whether leading wildcards are supported
        /// </summary>
        /// <remarks>
        /// <para>See <c>StandardQueryParser.SetAllowLeadingWildcard(bool)</c></para>
        /// <para>See <c>StandardQueryParser.GetAllowLeadingWildcard()</c></para>
        /// </remarks>
        public static readonly ConfigurationKey<bool> ALLOW_LEADING_WILDCARD = ConfigurationKey.NewInstance();
        /// <summary>
        /// Key used to set the <see cref="Analyzer"/> used for terms found in the query
        /// </summary>
        /// <remarks>
        /// <para>See <c>StandardQueryParser.SetAnalyzer(Analyzer)</c></para>
        /// <para>See <c>StandardQueryParser.GetAnalyzer()</c></para>
        /// </remarks>
        public static readonly ConfigurationKey<Analyzer> ANALYZER = ConfigurationKey.NewInstance();
        /// <summary>
        /// Key used to set the default boolean operator
        /// </summary>
        /// <remarks>
        /// <para>See <c>StandardQueryParser.SetDefaultOperator(Lucene.QueryParsers.Flexible.Standard.Config.StandardQueryConfigHandler.Operator)</c></para>
        /// <para>See <c>StandardQueryParser.GetDefaultOperator()</c></para>
        /// </remarks>
        public static readonly ConfigurationKey<Operator> DEFAULT_OPERATOR = ConfigurationKey.NewInstance();
        /// <summary>
        /// Key used to set the default phrase slop
        /// </summary>
        /// <remarks>
        /// <para>See <c>StandardQueryParser.SetPhraseSlop(int)</c></para>
        /// <para>See <c>StandardQueryParser.GetPhraseSlop()</c></para>
        /// </remarks>
        public static readonly ConfigurationKey<int> PHRASE_SLOP = ConfigurationKey.NewInstance();
        /// <summary>
        /// Key used to set the <see cref="Locale"/> used when parsing the query
        /// </summary>
        /// <remarks>
        /// <para>See <c>StandardQueryParser.SetLocale(Locale)</c></para>
        /// <para>See <c>StandardQueryParser.GetLocale()</c></para>
        /// </remarks>
        public static readonly ConfigurationKey<Locale> LOCALE = ConfigurationKey.NewInstance();
        public static readonly ConfigurationKey<TimeZone> TIMEZONE = ConfigurationKey.NewInstance();
        /// <summary>
        /// Key used to set the <see cref="RewriteMethod"/> used when creating queries
        /// </summary>
        /// <remarks>
        /// <para>See <c>StandardQueryParser.SetMultiTermRewriteMethod(Lucene.Search.MultiTermQuery.RewriteMethod)</c></para>
        /// <para>See <c>StandardQueryParser.GetMultiTermRewriteMethod()</c></para>
        /// </remarks>
        public static readonly ConfigurationKey<MultiTermQuery.RewriteMethod> MULTI_TERM_REWRITE_METHOD = ConfigurationKey.NewInstance();
        /// <summary>
        /// Key used to set the fields a query should be expanded to when the field is <c>null</c>
        /// </summary>
        /// <remarks>
        /// <para>See <c>StandardQueryParser.SetMultiFields(ICharSequence[])</c></para>
        /// <para>See <c>StandardQueryParser.GetMultiFields()</c></para>
        /// </remarks>
        public static readonly ConfigurationKey<ICharSequence[]> MULTI_FIELDS = ConfigurationKey.NewInstance();
        /// <summary>
        /// Key used to set a field to boost map that is used to set the boost for each field
        /// </summary>
        /// <remarks>
        /// <para>See <c>StandardQueryParser.SetFieldsBoost(Dictionary)</c></para>
        /// <para>See <c>StandardQueryParser.GetFieldsBoost()</c></para>
        /// </remarks>
        public static readonly ConfigurationKey<Dictionary<string, float>> FIELD_BOOST_MAP = ConfigurationKey.NewInstance();
        /// <summary>
        /// Key used to set a field to <see cref="Resolution"/> map that is used to normalize each date field
        /// value.
        /// </summary>
        /// <remarks>
        /// <para>See <c>StandardQueryParser.SetDateResolutionMap(Dictionary)</c></para>
        /// <para>See <c>StandardQueryParser.GetDateResolutionMap()</c></para>
        /// </remarks>
        public static readonly ConfigurationKey<Dictionary<ICharSequence, DateTools.Resolution>> FIELD_DATE_RESOLUTION_MAP = ConfigurationKey.NewInstance();
        /// <summary>
        /// Key used to set the <see cref="FuzzyConfig"/> used to create fuzzy queries.
        /// </summary>
        /// <remarks>
        /// <para>See <c>StandardQueryParser.SetFuzzyMinSim(float)</c></para>
        /// <para>See <c>StandardQueryParser.SetFuzzyPrefixLength(int)</c></para>
        /// <para>See <c>StandardQueryParser.GetFuzzyMinSim()</c></para>
        /// <para>See <c>StandardQueryParser.GetFuzzyPrefixLength()</c></para>
        /// </remarks>
        public static readonly ConfigurationKey<FuzzyConfig> FUZZY_CONFIG = ConfigurationKey.NewInstance();
        /// <summary>
        /// Key used to set default <see cref="Resolution"/>.
        /// </summary>
        /// <remarks>
        /// <para>See <c>StandardQueryParser.SetDateResolution(Lucene.Documents.DateTools.Resolution)</c></para>
        /// <para>See <c>StandardQueryParser.GetDateResolution()</c></para>
        /// </remarks>
        public static readonly ConfigurationKey<DateTools.Resolution> DATE_RESOLUTION = ConfigurationKey.NewInstance();
        /// <summary>
        /// Key used to set the boost value in <see cref="FieldConfig"/> objects.
        /// </summary>
        /// <remarks>
        /// <para>See <c>StandardQueryParser.SetFieldsBoost(Dictionary)</c></para>
        /// <para>See <c>StandardQueryParser.GetFieldsBoost()</c></para>
        /// </remarks>
        public static readonly ConfigurationKey<float> BOOST = ConfigurationKey.NewInstance();
        /// <summary>
        /// Key used to set a field to its <see cref="PointsConfig"/>.
        /// </summary>
        /// <remarks>
        /// <para>See <c>StandardQueryParser.SetPointsConfigMap(Dictionary)</c></para>
        /// <para>See <c>StandardQueryParser.GetPointsConfigMap()</c></para>
        /// </remarks>
        public static readonly ConfigurationKey<PointsConfig> POINTS_CONFIG = ConfigurationKey.NewInstance();
        /// <summary>
        /// Key used to set the <see cref="PointsConfig"/> in <see cref="FieldConfig"/> for point fields.
        /// </summary>
        /// <remarks>
        /// <para>See <c>StandardQueryParser.SetPointsConfigMap(Dictionary)</c></para>
        /// <para>See <c>StandardQueryParser.GetPointsConfigMap()</c></para>
        /// </remarks>
        public static readonly ConfigurationKey<Dictionary<string, PointsConfig>> POINTS_CONFIG_MAP = ConfigurationKey.NewInstance();
    }

    /// <summary>
    /// Boolean Operator: AND or OR
    /// </summary>
    public enum Operator
    {
        AND,
        OR
    }

    public StandardQueryConfigHandler()
    {
        // Add listener that will build the FieldConfig.
        AddFieldConfigListener(new FieldBoostMapFCListener(this));
        AddFieldConfigListener(new FieldDateResolutionFCListener(this));
        AddFieldConfigListener(new PointsConfigListener(this));
        // Default Values
        // default in 2.9
        Set(ConfigurationKeys.ALLOW_LEADING_WILDCARD, false);
        // default value 2.4
        Set(ConfigurationKeys.ANALYZER, null);
        Set(ConfigurationKeys.DEFAULT_OPERATOR, Operator.OR);
        // default value 2.4
        Set(ConfigurationKeys.PHRASE_SLOP, 0);
        // default value 2.4
        Set(ConfigurationKeys.ENABLE_POSITION_INCREMENTS, false);
        Set(ConfigurationKeys.FIELD_BOOST_MAP, new LinkedHashMap<string, float>());
        Set(ConfigurationKeys.FUZZY_CONFIG, new FuzzyConfig());
        Set(ConfigurationKeys.LOCALE, Locale.GetDefault());
        Set(ConfigurationKeys.MULTI_TERM_REWRITE_METHOD, MultiTermQuery.CONSTANT_SCORE_BLENDED_REWRITE);
        Set(ConfigurationKeys.FIELD_DATE_RESOLUTION_MAP, new Dictionary<ICharSequence, DateTools.Resolution>());
    }
}
