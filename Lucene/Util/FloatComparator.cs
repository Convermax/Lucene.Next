using J2N;

namespace Lucene.Util;

public interface FloatComparator
{
    /// <summary>
    /// Represents a function that returns a {@code float} result
    /// </summary>
    public delegate
        float ToFloatFunction<T>(T obj);

    static IComparer<T> Comparing<T>(ToFloatFunction<T> function)
    {
        return WrapperUtils.Create<T>((a, b) => FloatUtils.Compare(function(a), function(b)));
    }

    /// <summary>
    /// Float-specialized {@link Comparator#compare}
    /// </summary>
    /// <remarks>@seejava.util.Comparator#compare</remarks>
    int Compare(float f1, float f2);
}
