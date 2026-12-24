namespace Lucene.Util;

/// <summary>
/// A convenient class which offers a semi-immutable object wrapper implementation which allows one
/// to set the value of an object exactly once, and retrieve it many times. If <c>Set(object)</c>
/// is called more than once, <see cref="InvalidOperationException"/> is thrown and the operation will fail.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class SetOnce
{
    /// <summary>
    /// Thrown when <c>SetOnce.Set(object)</c> is called more than once.
    /// </summary>
    public sealed class AlreadySetException : InvalidOperationException
    {
        public AlreadySetException() : base("The object cannot be set twice!")
        {
        }
    }
}

/// <summary>
/// A convenient class which offers a semi-immutable object wrapper implementation which allows one
/// to set the value of an object exactly once, and retrieve it many times. If <see cref="Set(T)"/>
/// is called more than once, <see cref="InvalidOperationException"/> is thrown and the operation will fail.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class SetOnce<T> : ICloneable
    where T : notnull
{
    /// <summary>
    /// Holding object and marking that it was already set
    /// </summary>
    private sealed class Wrapper<T>
    {
        internal T @object;
        internal Wrapper(T @object)
        {
            this.@object = @object;
        }
    }

    private readonly AtomicReference<Wrapper<T>> set;
    /// <summary>
    /// A default constructor which does not set the internal object, and allows setting it by calling
    /// <see cref="Set(T)"/>.
    /// </summary>
    public SetOnce()
    {
        set = new AtomicReference<Wrapper<T>>();
    }

    /// <summary>
    /// Creates a new instance with the internal object set to the given object. Note that any calls to
    /// <see cref="Set(T)"/> afterwards will result in <c>AlreadySetException</c>
    /// </summary>
    /// <exception cref="InvalidOperationException">if called more than once</exception>
    /// <seealso cref="Set(T)"/>
    public SetOnce(T obj)
    {
        set = new AtomicReference<Wrapper<T>>(new Wrapper<T>(obj));
    }

    /// <summary>
    /// Sets the given object. If the object has already been set, an exception is thrown.
    /// </summary>
    public void Set(T obj)
    {
        if (!TrySet(obj))
        {
            throw new SetOnce.AlreadySetException();
        }
    }

    /// <summary>
    /// Sets the given object if none was set before.
    /// </summary>
    /// <returns>true if object was set successfully, false otherwise</returns>
    public bool TrySet(T obj)
    {
        return set.CompareAndSet(null, new Wrapper<T>(obj));
    }

    /// <summary>
    /// Returns the object set by <see cref="Set(T)"/>.
    /// </summary>
    public K? TryGet<K>(out K? val)
        where K : struct, T
    {
        val = set.Get() is null
            ? null
            : (K)set.Get().@object;
        return val;
    }

    public K? TryGet<K>(out K? val)
        where K : class, T
    {
        val = set.Get() is null
            ? null
            : (K)set.Get().@object;
        return val;
    }

    public object Clone()
    {
        return MemberwiseClone();
    }
}
