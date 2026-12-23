using Lucene.Store;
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
public abstract class CompositeReader : IndexReader
{
    // lazy init
    private volatile CompositeReaderContext readerContext = null;
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected CompositeReader() : base()
    {
    }

    public override string ToString()
    {
        StringBuilder buffer = new StringBuilder();
        // walk up through class hierarchy to get a non-empty simple name (anonymous classes have no
        // name):
        for (Type clazz = GetType(); clazz != null; clazz = clazz.GetSuperclass())
        {
            if (!clazz.IsAnonymousClass())
            {
                buffer.Append(clazz.GetSimpleName());
                break;
            }
        }

        buffer.Append('(');
        IReadOnlyList<IndexReader> subReaders = GetSequentialSubReaders();
        if (Asserts.Enabled && !(subReaders != null))
            throw new InvalidOperationException("subReaders!=null");
        if (!subReaders.IsEmpty())
        {
            buffer.Append(subReaders[0]);
            for (int i = 1, c = subReaders.Count; i < c; ++i)
            {
                buffer.Append(" ").Append(subReaders[i]);
            }
        }

        buffer.Append(')');
        return buffer.ToString();
    }

    /// <summary>
    /// Expert: returns the sequential sub readers that this reader is logically composed of. This
    /// method may not return {@code null}.
    /// 
    /// <p><b>NOTE:</b> In contrast to previous Lucene versions this method is no longer public, code
    /// that wants to get all {@link LeafReader}s this composite is composed of should use {@link
    /// IndexReader#leaves()}.
    /// </summary>
    /// <remarks>@seeIndexReader#leaves()</remarks>
    public abstract IReadOnlyList<IndexReader> GetSequentialSubReaders();
    public override CompositeReaderContext GetContext()
    {
        EnsureOpen();
        // lazy init without thread safety for perf reasons: Building the readerContext twice does not
        // hurt!
        if (readerContext == null)
        {
            if (Asserts.Enabled && !(GetSequentialSubReaders() != null))
                throw new InvalidOperationException("GetSequentialSubReaders()!=null");
            readerContext = CompositeReaderContext.Create(this);
        }

        return readerContext;
    }
}