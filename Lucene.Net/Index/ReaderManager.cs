using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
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

namespace Org.Apache.Lucene.Index;
public sealed class ReaderManager : ReferenceManager<Org.Apache.Lucene.Index.DirectoryReader>
{
    /// <summary>
    /// Creates and returns a new ReaderManager from the given {@link IndexWriter}.
    /// </summary>
    /// <param name = "writer">the IndexWriter to open the IndexReader from.</param>
    /// <exception cref = "IOException">If there is a low-level I/O error</exception>
    public ReaderManager(Org.Apache.Lucene.Index.IndexWriter writer) : this(writer, true, false)
    {
    }

    /// <summary>
    /// Expert: creates and returns a new ReaderManager from the given {@link IndexWriter}, controlling
    /// whether past deletions should be applied.
    /// </summary>
    /// <param name = "writer">the IndexWriter to open the IndexReader from.</param>
    /// <param name = "applyAllDeletes">If <code>true</code>, all buffered deletes will be applied (made
    ///     visible) in the {@link IndexSearcher} / {@link DirectoryReader}. If <code>false</code>, the
    ///     deletes may or may not be applied, but remain buffered (in IndexWriter) so that they will
    ///     be applied in the future. Applying deletes can be costly, so if your app can tolerate
    ///     deleted documents being returned you might gain some performance by passing <code>false
    ///     </code>. See {@link DirectoryReader#openIfChanged(DirectoryReader, IndexWriter, boolean)}.</param>
    /// <param name = "writeAllDeletes">If <code>true</code>, new deletes will be forcefully written to index
    ///     files.</param>
    /// <exception cref = "IOException">If there is a low-level I/O error</exception>
    public ReaderManager(Org.Apache.Lucene.Index.IndexWriter writer, bool applyAllDeletes, bool writeAllDeletes)
    {
        current = DirectoryReader.Open(writer, applyAllDeletes, writeAllDeletes);
    }

    /// <summary>
    /// Creates and returns a new ReaderManager from the given {@link Directory}.
    /// </summary>
    /// <param name = "dir">the directory to open the DirectoryReader on.</param>
    /// <exception cref = "IOException">If there is a low-level I/O error</exception>
    public ReaderManager(Org.Apache.Lucene.Store.Directory dir)
    {
        current = DirectoryReader.Open(dir);
    }

    /// <summary>
    /// Creates and returns a new ReaderManager from the given already-opened {@link DirectoryReader},
    /// stealing the incoming reference.
    /// </summary>
    /// <param name = "reader">the directoryReader to use for future reopens</param>
    /// <exception cref = "IOException">If there is a low-level I/O error</exception>
    public ReaderManager(Org.Apache.Lucene.Index.DirectoryReader reader)
    {
        current = reader;
    }

    protected override void DecRef(Org.Apache.Lucene.Index.DirectoryReader reference)
    {
        reference.DecRef();
    }

    protected override Org.Apache.Lucene.Index.DirectoryReader RefreshIfNeeded(Org.Apache.Lucene.Index.DirectoryReader referenceToRefresh)
    {
        return DirectoryReader.OpenIfChanged(referenceToRefresh);
    }

    protected override bool TryIncRef(Org.Apache.Lucene.Index.DirectoryReader reference)
    {
        return reference.TryIncRef();
    }

    protected override int GetRefCount(Org.Apache.Lucene.Index.DirectoryReader reference)
    {
        return reference.GetRefCount();
    }
}