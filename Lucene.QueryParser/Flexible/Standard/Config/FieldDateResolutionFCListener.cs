using Lucene.Documents;
using Lucene.QueryParsers.Flexible.Core.Config;
using static Lucene.QueryParsers.Flexible.Standard.Config.StandardQueryConfigHandler;

namespace Lucene.QueryParsers.Flexible.Standard.Config;

public class FieldDateResolutionFCListener : IFieldConfigListener
{
    private readonly QueryConfigHandler config;

    public FieldDateResolutionFCListener(QueryConfigHandler config)
    {
        this.config = config;
    }

    public virtual void BuildFieldConfig(FieldConfig fieldConfig)
    {
        DateTools.Resolution? dateRes = null;
        IDictionary<string, DateTools.Resolution> dateResMap = this.config.Get(ConfigurationKeys.FieldDateResolutionMap);
        if (dateResMap != null && dateResMap.TryGetValue(fieldConfig.Field, out DateTools.Resolution fieldRes))
        {
            dateRes = fieldRes;
        }

        if (dateRes == null)
        {
            dateRes = this.config.Get(ConfigurationKeys.DateResolution);
        }

        if (dateRes != null)
        {
            fieldConfig.Set(ConfigurationKeys.DateResolution, dateRes);
        }
    }
}
