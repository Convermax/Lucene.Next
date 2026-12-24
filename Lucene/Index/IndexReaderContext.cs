namespace Lucene.Index;

/// <summary>
/// A struct-like class that represents a hierarchical relationship between <see cref="IndexReader"/>
/// instances.
/// </summary>
public abstract class IndexReaderContext
{
    /// <summary>
    /// The reader context for this reader's immediate parent, or null if none
    /// </summary>
    public readonly CompositeReaderContext parent;
    /// <summary>
    /// <c>true</c> if this context struct represents the top level reader within the hierarchical
    /// context
    /// </summary>
    public readonly bool isTopLevel;
    /// <summary>
    /// the doc base for this reader in the parent, <c>0</c> if parent is null
    /// </summary>
    public readonly int docBaseInParent;
    /// <summary>
    /// the ord for this reader in the parent, <c>0</c> if parent is null
    /// </summary>
    public readonly int ordInParent;
    // An object that uniquely identifies this context without referencing
    // segments. The goal is to make it fine to have references to this
    // identity object, even after the index reader has been closed
    internal readonly object identity = new object();
    internal IndexReaderContext(CompositeReaderContext parent, int ordInParent, int docBaseInParent)
    {
        this.parent = parent;
        this.docBaseInParent = docBaseInParent;
        this.ordInParent = ordInParent;
        this.isTopLevel = parent == null;
    }

    /// <summary>
    /// Expert: Return an <see cref="object"/> that uniquely identifies this context. The returned object
    /// does neither reference this <see cref="IndexReaderContext"/> nor the wrapped <see cref="IndexReader"/>.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual object Id()
    {
        return identity;
    }

    /// <summary>
    /// Returns the <see cref="IndexReader"/>, this context represents.
    /// </summary>
    public abstract IndexReader Reader();
    /// <summary>
    /// <para>
    /// Returns the context's leaves if this context is a top-level context. For convenience, if this
    /// is an <see cref="LeafReaderContext"/> this returns itself as the only leaf, and it will never return
    /// a null value.
    /// </para>
    /// <para>
    /// Note: this is convenience method since leaves can always be obtained by walking the context
    /// tree using <see cref="Children()"/>.
    /// </para>
    /// </summary>
    /// <exception cref="NotSupportedException">if this is not a top-level context.</exception>
    /// <seealso cref="Children()"/>
    public abstract IList<LeafReaderContext> Leaves();
    /// <summary>
    /// Returns the context's children iff this context is a composite context otherwise <c>null</c>.
    /// </summary>
    public abstract IList<IndexReaderContext> Children();
}
