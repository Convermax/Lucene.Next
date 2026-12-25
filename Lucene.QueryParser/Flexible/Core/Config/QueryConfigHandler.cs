using StringUtils = Lucene.QueryParsers.Flexible.Core.Util.StringUtils;

namespace Lucene.QueryParsers.Flexible.Core.Config;

public abstract class QueryConfigHandler : AbstractQueryConfig
{
    private readonly List<IFieldConfigListener> listeners = new();

    public virtual FieldConfig GetFieldConfig(string fieldName)
    {
        FieldConfig fieldConfig = new FieldConfig(StringUtils.ToString(fieldName));
        foreach (IFieldConfigListener listener in this.listeners)
        {
            listener.BuildFieldConfig(fieldConfig);
        }

        return fieldConfig;
    }

    public virtual void AddFieldConfigListener(IFieldConfigListener listener)
    {
        this.listeners.Add(listener);
    }
}
