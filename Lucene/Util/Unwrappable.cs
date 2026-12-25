namespace Lucene.Util;

/// <summary>
/// An object with this interface is a wrapper around another object (e.g., a filter with a
/// delegate). The method <c>Unwrap()</c> can be called to get the wrapped object
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public interface IUnwrappable<T>
{
    /// <summary>
    /// Unwraps this instance
    /// </summary>
    T Unwrap();
    /// <summary>
    /// Unwraps all <c>Unwrappable</c>s around the given object.
    /// </summary>
    static T UnwrapAll<T>(T o)
    {
        while (o is IUnwrappable<T>)
        {
            o = ((IUnwrappable<T>)o).Unwrap();
        }

        return o;
    }
}
