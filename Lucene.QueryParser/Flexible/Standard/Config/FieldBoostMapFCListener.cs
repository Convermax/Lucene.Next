using Lucene.QueryParsers.Flexible.Core.Config;
using static Lucene.QueryParsers.Flexible.Standard.Config.StandardQueryConfigHandler;

namespace Lucene.QueryParsers.Flexible.Standard.Config;

public class FieldBoostMapFCListener : IFieldConfigListener
{
    private readonly QueryConfigHandler config;

    public FieldBoostMapFCListener(QueryConfigHandler config)
    {
        this.config = config;
    }

    public virtual void BuildFieldConfig(FieldConfig fieldConfig)
    {
        IDictionary<string, float> fieldBoostMap = this.config.Get(ConfigurationKeys.FieldBoostMap);
        if (fieldBoostMap != null && fieldBoostMap.TryGetValue(fieldConfig.Field, out float boost))
        {
            fieldConfig.Set(ConfigurationKeys.Boost, boost);
        }
    }
}
