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
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Index;
public sealed class DocsWithFieldSet : DocIdSet
{
    private static long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(DocsWithFieldSet));
    private FixedBitSet set;
    private int cardinality = 0;
    private int lastDocId = -1;
    /// <summary>
    /// Creates an empty DocsWithFieldSet.
    /// </summary>
    public DocsWithFieldSet()
    {
    }

    /// <summary>
    /// Add a document to the set
    /// </summary>
    /// <param name = "docID">– document ID to be added</param>
    public void Add(int docID)
    {
        if (docID <= lastDocId)
        {
            throw new ArgumentException("Out of order doc ids: last=" + lastDocId + ", next=" + docID);
        }

        if (set != null)
        {
            set = FixedBitSet.EnsureCapacity(set, docID);
            set.Set(docID);
        }
        else if (docID != cardinality)
        {
            // migrate to a sparse encoding using a bit set
            set = new FixedBitSet(docID + 1);
            set[0] = cardinality;
            set.Set(docID);
        }

        lastDocId = docID;
        cardinality++;
    }

    public override long RamBytesUsed()
    {
        return BASE_RAM_BYTES_USED + (set == null ? 0 : set.RamBytesUsed());
    }

    public override DocIdSetIterator GetEnumerator()
    {
        return set != null ? new BitSetIterator(set, cardinality) : DocIdSetIterator.All(cardinality);
    }

    /// <summary>
    /// Return the number of documents of this set.
    /// </summary>
    public int Cardinality()
    {
        return cardinality;
    }
}