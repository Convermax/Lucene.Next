namespace Lucene.Util;

public interface Unwrappable<T>
{
    /// <summary>
    /// Unwraps this instance
    /// </summary>
    T Unwrap();
    /// <summary>
    /// Unwraps all {@code Unwrappable}s around the given object.
    /// </summary>
    static T UnwrapAll<T>(T o)
    {
        while (o is Unwrappable<T>)
        {
            o = ((Unwrappable<T>)(o)).Unwrap();
        }

        return o;
    }
}
