using J2N.Threading.Atomic;

namespace Lucene.Util;

public sealed class SetOnce
{
    /// <summary>
    /// Thrown when {@link SetOnce#set(Object)} is called more than once.
    /// </summary>
    public sealed class AlreadySetException : InvalidOperationException
    {
        public AlreadySetException() : base("The object cannot be set twice!")
        {
        }
    }
}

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
    /// {@link #set(Object)}.
    /// </summary>
    public SetOnce()
    {
        set = new AtomicReference<Wrapper<T>>();
    }

    /// <summary>
    /// Creates a new instance with the internal object set to the given object. Note that any calls to
    /// {@link #set(Object)} afterwards will result in {@link AlreadySetException}
    /// </summary>
    /// <exception cref = "AlreadySetException">if called more than once</exception>
    /// <remarks>@see#set(Object)</remarks>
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
    /// Returns the object set by {@link #set(Object)}.
    /// </summary>
    public K? TryGet<K>(out K? val)
        where K : struct, T
    {
        val = set.Value is null
            ? null
            : (K)set.Value.@object;
        return val;
    }

    public K? TryGet<K>(out K? val)
        where K : class, T
    {
        val = set.Value is null
            ? null
            : (K)set.Value.@object;
        return val;
    }

    public object Clone()
    {
        return MemberwiseClone();
    }
}
