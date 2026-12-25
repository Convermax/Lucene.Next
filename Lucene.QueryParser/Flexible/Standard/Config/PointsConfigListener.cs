using Lucene.QueryParsers.Flexible.Core.Config;
using static Lucene.QueryParsers.Flexible.Standard.Config.StandardQueryConfigHandler;

namespace Lucene.QueryParsers.Flexible.Standard.Config;

public class PointsConfigListener : IFieldConfigListener
{
    private readonly QueryConfigHandler config;

    public PointsConfigListener(QueryConfigHandler config)
    {
        if (config == null)
        {
            throw new ArgumentException("config must not be null!");
        }

        this.config = config;
    }

    public virtual void BuildFieldConfig(FieldConfig fieldConfig)
    {
        IDictionary<string, PointsConfig> pointsConfigMap = config.Get(ConfigurationKeys.PointsConfigMap);
        if (pointsConfigMap != null && pointsConfigMap.TryGetValue(fieldConfig.Field, out PointsConfig pointsConfig) && pointsConfig != null)
        {
            fieldConfig.Set(ConfigurationKeys.PointsConfig, pointsConfig);
        }
    }
}
