namespace Lucene.QueryParsers.Flexible.Core.Config;

/// <summary>
/// This class is the base of <see cref="QueryConfigHandler"/> and <see cref="FieldConfig"/>. It has operations
/// to set, unset and get configuration values.
/// </summary>
public abstract class AbstractQueryConfig
{
    private readonly Dictionary<ConfigurationKey, object> configMap = new();

    internal AbstractQueryConfig()
    {
    }

    public virtual T Get<T>(ConfigurationKey<T> key)
    {
        if (key == null)
        {
            throw new ArgumentException("key must not be null!");
        }

        return this.configMap.TryGetValue(key, out object value) ? (T)value : default;
    }

    public virtual bool Has<T>(ConfigurationKey<T> key)
    {
        if (key == null)
        {
            throw new ArgumentException("key must not be null!");
        }

        return this.configMap.ContainsKey(key);
    }

    public virtual void Set<T>(ConfigurationKey<T> key, T value)
    {
        if (key == null)
        {
            throw new ArgumentException("key must not be null!");
        }

        if (value == null)
        {
            Unset(key);
        }
        else
        {
            this.configMap[key] = value;
        }
    }

    public virtual bool Unset<T>(ConfigurationKey<T> key)
    {
        if (key == null)
        {
            throw new ArgumentException("key must not be null!");
        }

        return this.configMap.Remove(key);
    }
}
