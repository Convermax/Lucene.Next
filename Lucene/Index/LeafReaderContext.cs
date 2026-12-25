namespace Lucene.Index;

/// <summary>
/// <see cref="IndexReaderContext"/> for <see cref="LeafReader"/> instances.
/// </summary>
public sealed class LeafReaderContext : IndexReaderContext
{
    /// <summary>
    /// The reader's ord in the top-level's leaves array
    /// </summary>
    public readonly int Ord;
    /// <summary>
    /// The reader's absolute doc base
    /// </summary>
    public readonly int DocBase;
    private readonly LeafReader reader;
    private readonly IList<LeafReaderContext> leaves;
    /// <summary>
    /// Creates a new <see cref="Lucene.Index.LeafReaderContext"/>
    /// </summary>
    internal LeafReaderContext(CompositeReaderContext parent, LeafReader reader, int ord, int docBase, int leafOrd, int leafDocBase) : base(parent, ord, docBase)
    {
        this.Ord = leafOrd;
        this.DocBase = leafDocBase;
        this.reader = reader;
        this.leaves = IsTopLevel ? Collections.SingletonList(this) : null;
    }

    internal LeafReaderContext(LeafReader leafReader) : this(null, leafReader, 0, 0, 0, 0)
    {
    }

    public override IList<LeafReaderContext> Leaves
    {
        get
        {
            if (!IsTopLevel)
            {
                throw new NotSupportedException("This is not a top-level context.");
            }

            if (Asserts.Enabled && !(leaves != null))
                throw new InvalidOperationException("leaves!=null");
            return leaves;
        }
    }

    public override IList<IndexReaderContext> Children => null;

    public override LeafReader Reader => reader;

    public override string ToString()
    {
        return "LeafReaderContext(" + reader + " docBase=" + DocBase + " ord=" + Ord + ")";
    }
}
