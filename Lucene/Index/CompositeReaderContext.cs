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
public sealed class CompositeReaderContext : IndexReaderContext
{
    private readonly IList<IndexReaderContext> children;
    private readonly IList<LeafReaderContext> leaves;
    private readonly CompositeReader reader;
    internal static CompositeReaderContext Create(CompositeReader reader)
    {
        return new Builder(reader).Build();
    }

    /// <summary>
    /// Creates a {@link CompositeReaderContext} for intermediate readers that aren't top-level readers
    /// in the current context
    /// </summary>
    internal CompositeReaderContext(CompositeReaderContext parent, CompositeReader reader, int ordInParent, int docbaseInParent, List<IndexReaderContext> children) : this(parent, reader, ordInParent, docbaseInParent, children, null)
    {
    }

    /// <summary>
    /// Creates a {@link CompositeReaderContext} for top-level readers with parent set to <code>null
    /// </code>
    /// </summary>
    internal CompositeReaderContext(CompositeReader reader, List<IndexReaderContext> children, List<LeafReaderContext> leaves) : this(null, reader, 0, 0, children, leaves)
    {
    }

    private CompositeReaderContext(CompositeReaderContext parent, CompositeReader reader, int ordInParent, int docbaseInParent, List<IndexReaderContext> children, List<LeafReaderContext> leaves) : base(parent, ordInParent, docbaseInParent)
    {
        this.children = Collections.UnmodifiableList(children);
        this.leaves = leaves == null ? null : Collections.UnmodifiableList(leaves);
        this.reader = reader;
    }

    public override IList<LeafReaderContext> Leaves()
    {
        if (!isTopLevel)
            throw new NotSupportedException("This is not a top-level context.");
        if (Asserts.Enabled && !(leaves != null))
            throw new InvalidOperationException("leaves!=null");
        return leaves;
    }

    public override IList<IndexReaderContext> Children()
    {
        return children;
    }

    public override CompositeReader Reader()
    {
        return reader;
    }

    private sealed class Builder
    {
        private readonly CompositeReader reader;
        private readonly List<LeafReaderContext> leaves = new List<LeafReaderContext>();
        private int leafDocBase = 0;
        public Builder(CompositeReader reader)
        {
            this.reader = reader;
        }

        public CompositeReaderContext Build()
        {
            return (CompositeReaderContext)(Build(null, reader, 0, 0));
        }

        private IndexReaderContext Build(CompositeReaderContext parent, IndexReader reader, int ord, int docBase)
        {
            if (reader is LeafReader ar)
            {
                LeafReaderContext atomic = new LeafReaderContext(parent, ar, ord, docBase, leaves.Count, leafDocBase);
                leaves.Add(atomic);
                leafDocBase += reader.MaxDoc();
                return atomic;
            }
            else
            {
                CompositeReader cr = (CompositeReader)(reader);
                IReadOnlyList<IndexReader> sequentialSubReaders = cr.GetSequentialSubReaders();
                List<IndexReaderContext> children = DummyArrays.AsList(new IndexReaderContext[sequentialSubReaders.Count]);
                CompositeReaderContext newParent;
                if (parent == null)
                {
                    newParent = new CompositeReaderContext(cr, children, leaves);
                }
                else
                {
                    newParent = new CompositeReaderContext(parent, cr, ord, docBase, children);
                }

                int newDocBase = 0;
                for (int i = 0, c = sequentialSubReaders.Count; i < c; i++)
                {
                    IndexReader r = sequentialSubReaders[i];
                    children[i] = Build(newParent, r, i, newDocBase);
                    newDocBase += r.MaxDoc();
                }

                if (Asserts.Enabled && !(newDocBase == cr.MaxDoc()))
                    throw new InvalidOperationException("newDocBase==cr.MaxDoc()");
                return newParent;
            }
        }
    }
}