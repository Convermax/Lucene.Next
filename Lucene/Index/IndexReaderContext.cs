namespace Lucene.Index;

public abstract class IndexReaderContext
{
    /// <summary>
    /// The reader context for this reader's immediate parent, or null if none
    /// </summary>
    public readonly CompositeReaderContext parent;
    /// <summary>
    /// {@code true} if this context struct represents the top level reader within the hierarchical
    /// context
    /// </summary>
    public readonly bool isTopLevel;
    /// <summary>
    /// the doc base for this reader in the parent, {@code 0} if parent is null
    /// </summary>
    public readonly int docBaseInParent;
    /// <summary>
    /// the ord for this reader in the parent, {@code 0} if parent is null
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
    /// Expert: Return an {@link Object} that uniquely identifies this context. The returned object
    /// does neither reference this {@link IndexReaderContext} nor the wrapped {@link IndexReader}.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public virtual object Id()
    {
        return identity;
    }

    /// <summary>
    /// Returns the {@link IndexReader}, this context represents.
    /// </summary>
    public abstract IndexReader Reader();
    /// <summary>
    /// Returns the context's leaves if this context is a top-level context. For convenience, if this
    /// is an {@link LeafReaderContext} this returns itself as the only leaf, and it will never return
    /// a null value.
    ///
    /// <p>Note: this is convenience method since leaves can always be obtained by walking the context
    /// tree using {@link #children()}.
    /// </summary>
    /// <exception cref = "UnsupportedOperationException">if this is not a top-level context.</exception>
    /// <remarks>@see#children()</remarks>
    public abstract IList<LeafReaderContext> Leaves();
    /// <summary>
    /// Returns the context's children iff this context is a composite context otherwise <code>null
    /// </code>.
    /// </summary>
    public abstract IList<IndexReaderContext> Children();
}
