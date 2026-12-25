namespace Lucene.Util;

/// <summary>
/// A specialization of <see cref="IComparer{T}"/> that compares <c>float</c> values
/// </summary>
public interface IFloatComparator
{
    /// <summary>
    /// Represents a function that returns a <c>float</c> result
    /// </summary>
    public delegate
        float ToFloatFunction<T>(T obj);

    static IComparer<T> Comparing<T>(ToFloatFunction<T> function)
    {
        return WrapperUtils.Create<T>((a, b) => FloatUtils.Compare(function(a), function(b)));
    }

    /// <summary>
    /// Float-specialized <c>IComparer.Compare</c>
    /// </summary>
    /// <remarks>@seejava.util.Comparator#compare</remarks>
    int Compare(float f1, float f2);
}
