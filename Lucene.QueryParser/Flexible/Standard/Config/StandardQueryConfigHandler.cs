using Lucene.Analysis;
using Lucene.Document;
using static Lucene.Document.DateTools;
using Lucene.Queryparser.Flexible.Core.Config;
using Lucene.Queryparser.Flexible.Standard;
using Lucene.Queryparser.Flexible.Standard.Processors;
using Lucene.Search;
using static Lucene.Search.MultiTermQuery;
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

namespace Lucene.Queryparser.Flexible.Standard.Config;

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
        /// @seeStandardQueryParser#setEnablePositionIncrements(boolean)
        /// @seeStandardQueryParser#getEnablePositionIncrements()
        /// </remarks>
        public static readonly ConfigurationKey<bool> ENABLE_POSITION_INCREMENTS = ConfigurationKey.NewInstance();
        /// <summary>
        /// Key used to set whether leading wildcards are supported
        /// </summary>
        /// <remarks>
        /// @seeStandardQueryParser#setAllowLeadingWildcard(boolean)
        /// @seeStandardQueryParser#getAllowLeadingWildcard()
        /// </remarks>
        public static readonly ConfigurationKey<bool> ALLOW_LEADING_WILDCARD = ConfigurationKey.NewInstance();
        /// <summary>
        /// Key used to set the {@link Analyzer} used for terms found in the query
        /// </summary>
        /// <remarks>
        /// @seeStandardQueryParser#setAnalyzer(Analyzer)
        /// @seeStandardQueryParser#getAnalyzer()
        /// </remarks>
        public static readonly ConfigurationKey<Analyzer> ANALYZER = ConfigurationKey.NewInstance();
        /// <summary>
        /// Key used to set the default boolean operator
        /// </summary>
        /// <remarks>
        /// @see
        ///     StandardQueryParser#setDefaultOperator(org.apache.lucene.queryparser.flexible.standard.config.StandardQueryConfigHandler.Operator)
        /// @seeStandardQueryParser#getDefaultOperator()
        /// </remarks>
        public static readonly ConfigurationKey<Operator> DEFAULT_OPERATOR = ConfigurationKey.NewInstance();
        /// <summary>
        /// Key used to set the default phrase slop
        /// </summary>
        /// <remarks>
        /// @seeStandardQueryParser#setPhraseSlop(int)
        /// @seeStandardQueryParser#getPhraseSlop()
        /// </remarks>
        public static readonly ConfigurationKey<int> PHRASE_SLOP = ConfigurationKey.NewInstance();
        /// <summary>
        /// Key used to set the {@link Locale} used when parsing the query
        /// </summary>
        /// <remarks>
        /// @seeStandardQueryParser#setLocale(Locale)
        /// @seeStandardQueryParser#getLocale()
        /// </remarks>
        public static readonly ConfigurationKey<Locale> LOCALE = ConfigurationKey.NewInstance();
        public static readonly ConfigurationKey<TimeZone> TIMEZONE = ConfigurationKey.NewInstance();
        /// <summary>
        /// Key used to set the {@link RewriteMethod} used when creating queries
        /// </summary>
        /// <remarks>
        /// @see
        ///     StandardQueryParser#setMultiTermRewriteMethod(org.apache.lucene.search.MultiTermQuery.RewriteMethod)
        /// @seeStandardQueryParser#getMultiTermRewriteMethod()
        /// </remarks>
        public static readonly ConfigurationKey<MultiTermQuery.RewriteMethod> MULTI_TERM_REWRITE_METHOD = ConfigurationKey.NewInstance();
        /// <summary>
        /// Key used to set the fields a query should be expanded to when the field is <code>null</code>
        /// </summary>
        /// <remarks>
        /// @seeStandardQueryParser#setMultiFields(ICharSequence[])
        /// @seeStandardQueryParser#getMultiFields()
        /// </remarks>
        public static readonly ConfigurationKey<ICharSequence[]> MULTI_FIELDS = ConfigurationKey.NewInstance();
        /// <summary>
        /// Key used to set a field to boost map that is used to set the boost for each field
        /// </summary>
        /// <remarks>
        /// @seeStandardQueryParser#setFieldsBoost(Map)
        /// @seeStandardQueryParser#getFieldsBoost()
        /// </remarks>
        public static readonly ConfigurationKey<Dictionary<string, float>> FIELD_BOOST_MAP = ConfigurationKey.NewInstance();
        /// <summary>
        /// Key used to set a field to {@link Resolution} map that is used to normalize each date field
        /// value.
        /// </summary>
        /// <remarks>
        /// @seeStandardQueryParser#setDateResolutionMap(Map)
        /// @seeStandardQueryParser#getDateResolutionMap()
        /// </remarks>
        public static readonly ConfigurationKey<Dictionary<ICharSequence, DateTools.Resolution>> FIELD_DATE_RESOLUTION_MAP = ConfigurationKey.NewInstance();
        /// <summary>
        /// Key used to set the {@link FuzzyConfig} used to create fuzzy queries.
        /// </summary>
        /// <remarks>
        /// @seeStandardQueryParser#setFuzzyMinSim(float)
        /// @seeStandardQueryParser#setFuzzyPrefixLength(int)
        /// @seeStandardQueryParser#getFuzzyMinSim()
        /// @seeStandardQueryParser#getFuzzyPrefixLength()
        /// </remarks>
        public static readonly ConfigurationKey<FuzzyConfig> FUZZY_CONFIG = ConfigurationKey.NewInstance();
        /// <summary>
        /// Key used to set default {@link Resolution}.
        /// </summary>
        /// <remarks>
        /// @seeStandardQueryParser#setDateResolution(org.apache.lucene.document.DateTools.Resolution)
        /// @seeStandardQueryParser#getDateResolution()
        /// </remarks>
        public static readonly ConfigurationKey<DateTools.Resolution> DATE_RESOLUTION = ConfigurationKey.NewInstance();
        /// <summary>
        /// Key used to set the boost value in {@link FieldConfig} objects.
        /// </summary>
        /// <remarks>
        /// @seeStandardQueryParser#setFieldsBoost(Map)
        /// @seeStandardQueryParser#getFieldsBoost()
        /// </remarks>
        public static readonly ConfigurationKey<float> BOOST = ConfigurationKey.NewInstance();
        /// <summary>
        /// Key used to set a field to its {@link PointsConfig}.
        /// </summary>
        /// <remarks>
        /// @seeStandardQueryParser#setPointsConfigMap(Map)
        /// @seeStandardQueryParser#getPointsConfigMap()
        /// </remarks>
        public static readonly ConfigurationKey<PointsConfig> POINTS_CONFIG = ConfigurationKey.NewInstance();
        /// <summary>
        /// Key used to set the {@link PointsConfig} in {@link FieldConfig} for point fields.
        /// </summary>
        /// <remarks>
        /// @seeStandardQueryParser#setPointsConfigMap(Map)
        /// @seeStandardQueryParser#getPointsConfigMap()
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
