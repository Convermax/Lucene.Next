namespace Lucene.Facet.Taxonomy;

/// <summary>
/// <para>
/// Returns 3 arrays for traversing the taxonomy:
/// </para>
/// <list type="bullet">
/// <item><description><c>parents</c>: <c>parents[i]</c> denotes the parent of category ordinal <c>i</c>.</description></item>
/// <item><description><c>children</c>: <c>children[i]</c> denotes a child of category ordinal <c>i</c>.</description></item>
/// <item><description><c>siblings</c>: <c>siblings[i]</c> denotes the sibling of category ordinal <c>i</c>.</description></item>
/// </list>
/// <para>
/// To traverse the taxonomy tree, you typically start with <c>children[0]</c> (ordinal 0 is
/// reserved for ROOT), and then depends if you want to do DFS or BFS, you call <c>children[children[0]]</c> or <c>siblings[children[0]]</c> and so forth, respectively.
/// </para>
/// <para>
/// <b>NOTE:</b> you are not expected to modify the values of the arrays, since the arrays are
/// shared with other threads.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class ParallelTaxonomyArrays
{
    /// <summary>
    /// Abstraction that looks like an int[], but read-only.
    /// </summary>
    public abstract class IntArray
    {
        /// <summary>
        /// Sole constructor *
        /// </summary>
        public IntArray()
        {
        }

        /// <summary>
        /// Equivalent to array[i].
        /// </summary>
        /// <param name="i">the index of the value to retrieve</param>
        /// <returns>the value at position i</returns>
        public abstract int Get(int i);

        /// <summary>
        /// Equivalent to array.length.
        /// </summary>
        /// <returns>the allocated size of the array</returns>
        public abstract int Length();
    }

    /// <summary>
    /// Sole constructor.
    /// </summary>
    public ParallelTaxonomyArrays()
    {
    }

    /// <summary>
    /// Returns the parents array, where <c>parents[i]</c> denotes the parent of category ordinal
    /// <c>i</c>.
    /// </summary>
    public abstract IntArray Parents();

    /// <summary>
    /// Returns the children array, where <c>children[i]</c> denotes a child of category ordinal
    /// <c>i</c>.
    /// </summary>
    public abstract IntArray Children();

    /// <summary>
    /// Returns the siblings array, where <c>siblings[i]</c> denotes the sibling of category ordinal
    /// <c>i</c>.
    /// </summary>
    public abstract IntArray Siblings();
}
