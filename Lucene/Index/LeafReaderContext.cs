using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Index;
public sealed class LeafReaderContext : IndexReaderContext
{
    /// <summary>
    /// The reader's ord in the top-level's leaves array
    /// </summary>
    public readonly int ord;
    /// <summary>
    /// The reader's absolute doc base
    /// </summary>
    public readonly int docBase;
    private readonly LeafReader reader;
    private readonly IList<LeafReaderContext> leaves;
    /// <summary>
    /// Creates a new {@link LeafReaderContext}
    /// </summary>
    internal LeafReaderContext(CompositeReaderContext parent, LeafReader reader, int ord, int docBase, int leafOrd, int leafDocBase) : base(parent, ord, docBase)
    {
        this.ord = leafOrd;
        this.docBase = leafDocBase;
        this.reader = reader;
        this.leaves = isTopLevel ? Collections.SingletonList(this) : null;
    }

    internal LeafReaderContext(LeafReader leafReader) : this(null, leafReader, 0, 0, 0, 0)
    {
    }

    public override IList<LeafReaderContext> Leaves()
    {
        if (!isTopLevel)
        {
            throw new NotSupportedException("This is not a top-level context.");
        }

        if (Asserts.Enabled && !(leaves != null))
            throw new InvalidOperationException("leaves!=null");
        return leaves;
    }

    public override IList<IndexReaderContext> Children()
    {
        return null;
    }

    public override LeafReader Reader()
    {
        return reader;
    }

    public override string ToString()
    {
        return "LeafReaderContext(" + reader + " docBase=" + docBase + " ord=" + ord + ")";
    }
}