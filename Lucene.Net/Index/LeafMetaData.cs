using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Util;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Index;
public sealed class LeafMetaData
{
    private readonly int createdVersionMajor;
    private readonly Org.Apache.Lucene.Util.Version minVersion;
    private readonly Sort sort;
    private readonly bool hasBlocks;
    /// <summary>
    /// Expert: Sole constructor. Public for use by custom {@link LeafReader} impls.
    /// </summary>
    public LeafMetaData(int createdVersionMajor, Org.Apache.Lucene.Util.Version minVersion, Sort sort, bool hasBlocks)
    {
        this.createdVersionMajor = createdVersionMajor;
        if (createdVersionMajor > Version.LATEST.major)
        {
            throw new ArgumentException("createdVersionMajor is in the future: " + createdVersionMajor);
        }

        if (createdVersionMajor < 6)
        {
            throw new ArgumentException("createdVersionMajor must be >= 6, got: " + createdVersionMajor);
        }

        if (createdVersionMajor >= 7 && minVersion == null)
        {
            throw new ArgumentException("minVersion must be set when createdVersionMajor is >= 7");
        }

        this.minVersion = minVersion;
        this.sort = sort;
        this.hasBlocks = hasBlocks;
    }

    /// <summary>
    /// Get the Lucene version that created this index. This can be used to implement backward
    /// compatibility on top of the codec API. A return value of {@code 6} indicates that the created
    /// version is unknown.
    /// </summary>
    public int GetCreatedVersionMajor()
    {
        return createdVersionMajor;
    }

    /// <summary>
    /// Return the minimum Lucene version that contributed documents to this index, or {@code null} if
    /// this information is not available.
    /// </summary>
    public Org.Apache.Lucene.Util.Version GetMinVersion()
    {
        return minVersion;
    }

    /// <summary>
    /// Return the order in which documents from this index are sorted, or {@code null} if documents
    /// are in no particular order.
    /// </summary>
    public Sort GetSort()
    {
        return sort;
    }

    /// <summary>
    /// Returns <code>true</code> iff this index contains blocks created with {@link
    /// IndexWriter#addDocument(Iterable)} or it's corresponding update methods with at least 2 or more
    /// documents per call. Note: This property was not recorded before {@link Version#LUCENE_9_9_0}
    /// this method will return false for all leaves written before {@link Version#LUCENE_9_9_0}
    /// </summary>
    /// <remarks>
    /// @seeIndexWriter#updateDocuments(Term, Iterable)
    /// @seeIndexWriter#updateDocuments(Query, Iterable)
    /// @seeIndexWriter#softUpdateDocuments(Term, Iterable, Field...)
    /// @seeIndexWriter#addDocuments(Iterable)
    /// </remarks>
    public bool HasBlocks()
    {
        return hasBlocks;
    }
}