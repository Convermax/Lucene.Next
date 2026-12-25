namespace Lucene.QueryParsers.Flexible.Core.Config;

/// <summary>
/// Non-generic base for <see cref="ConfigurationKey{T}"/> so keys of different value types share one map.
/// </summary>
public abstract class ConfigurationKey
{
    internal ConfigurationKey()
    {
    }

    public static ConfigurationKey<T> NewInstance<T>()
    {
        return new ConfigurationKey<T>();
    }
}

/// <summary>
/// An instance of this class represents a key that is used to retrieve a value from <see cref="AbstractQueryConfig"/>.
/// </summary>
/// <typeparam name="T">holds the value's type, which is defined in the generic argument.</typeparam>
public sealed class ConfigurationKey<T> : ConfigurationKey
{
    internal ConfigurationKey()
    {
    }
}
