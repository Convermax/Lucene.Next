using System.Globalization;
using Lucene.Analysis;
using Lucene.Documents;
using Lucene.QueryParsers.Flexible.Core.Config;
using Lucene.Search;

namespace Lucene.QueryParsers.Flexible.Standard.Config;

public class StandardQueryConfigHandler : QueryConfigHandler
{
    public sealed class ConfigurationKeys
    {
        public static readonly ConfigurationKey<bool?> EnablePositionIncrements = ConfigurationKey.NewInstance<bool?>();
        public static readonly ConfigurationKey<bool?> AllowLeadingWildcard = ConfigurationKey.NewInstance<bool?>();
        public static readonly ConfigurationKey<Analyzer> Analyzer = ConfigurationKey.NewInstance<Analyzer>();
        public static readonly ConfigurationKey<Operator?> DefaultOperator = ConfigurationKey.NewInstance<Operator?>();
        public static readonly ConfigurationKey<int?> PhraseSlop = ConfigurationKey.NewInstance<int?>();
        public static readonly ConfigurationKey<CultureInfo> Locale = ConfigurationKey.NewInstance<CultureInfo>();
        public static readonly ConfigurationKey<TimeZoneInfo> Timezone = ConfigurationKey.NewInstance<TimeZoneInfo>();
        public static readonly ConfigurationKey<RewriteMethod> MultiTermRewriteMethod = ConfigurationKey.NewInstance<RewriteMethod>();
        public static readonly ConfigurationKey<ICharSequence[]> MultiFields = ConfigurationKey.NewInstance<ICharSequence[]>();
        public static readonly ConfigurationKey<IDictionary<string, float>> FieldBoostMap = ConfigurationKey.NewInstance<IDictionary<string, float>>();
        public static readonly ConfigurationKey<IDictionary<ICharSequence, DateTools.Resolution>> FieldDateResolutionMap = ConfigurationKey.NewInstance<IDictionary<ICharSequence, DateTools.Resolution>>();
        public static readonly ConfigurationKey<FuzzyConfig> FuzzyConfig = ConfigurationKey.NewInstance<FuzzyConfig>();
        public static readonly ConfigurationKey<DateTools.Resolution?> DateResolution = ConfigurationKey.NewInstance<DateTools.Resolution?>();
        public static readonly ConfigurationKey<float?> Boost = ConfigurationKey.NewInstance<float?>();
        public static readonly ConfigurationKey<PointsConfig> PointsConfig = ConfigurationKey.NewInstance<PointsConfig>();
        public static readonly ConfigurationKey<IDictionary<string, PointsConfig>> PointsConfigMap = ConfigurationKey.NewInstance<IDictionary<string, PointsConfig>>();
    }

    public enum Operator
    {
        And,
        Or
    }

    public StandardQueryConfigHandler()
    {
        AddFieldConfigListener(new FieldBoostMapFCListener(this));
        AddFieldConfigListener(new FieldDateResolutionFCListener(this));
        AddFieldConfigListener(new PointsConfigListener(this));

        Set(ConfigurationKeys.AllowLeadingWildcard, false);
        Set(ConfigurationKeys.Analyzer, null);
        Set(ConfigurationKeys.DefaultOperator, Operator.Or);
        Set(ConfigurationKeys.PhraseSlop, 0);
        Set(ConfigurationKeys.EnablePositionIncrements, false);
        Set(ConfigurationKeys.FieldBoostMap, new Dictionary<string, float>());
        Set(ConfigurationKeys.FuzzyConfig, new FuzzyConfig());
        Set(ConfigurationKeys.Locale, CultureInfo.CurrentCulture);
        Set(ConfigurationKeys.MultiTermRewriteMethod, MultiTermQuery.ConstantScoreBlendedRewrite);
        Set(ConfigurationKeys.FieldDateResolutionMap, new Dictionary<ICharSequence, DateTools.Resolution>());
    }
}
