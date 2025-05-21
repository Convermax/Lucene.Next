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
public sealed class ReaderUtil
{
    // no instance
    private ReaderUtil()
    {
    }

    /// <summary>
    /// Walks up the reader tree and return the given context's top level reader context, or in other
    /// words the reader tree's root context.
    /// </summary>
    public static IndexReaderContext GetTopLevelContext(IndexReaderContext context)
    {
        while (context.parent != null)
        {
            context = context.parent;
        }

        return context;
    }

    /// <summary>
    /// Returns index of the searcher/reader for document <code>n</code> in the array used to construct
    /// this searcher/reader.
    /// </summary>
    public static int SubIndex(int n, int[] docStarts)
    {
        // find searcher/reader for doc n:
        int size = docStarts.Length;
        // search starts array
        int lo = 0;
        // for first element less than n, return its index
        int hi = size - 1;
        while (hi >= lo)
        {
            int mid = (lo + hi) >>> 1;
            int midValue = docStarts[mid];
            if (n < midValue)
            {
                hi = mid - 1;
            }
            else if (n > midValue)
            {
                lo = mid + 1;
            }
            else
            {
                // found a match
                while (mid + 1 < size && docStarts[mid + 1] == midValue)
                {
                    // scan to last match
                    mid++;
                }

                return mid;
            }
        }

        return hi;
    }

    /// <summary>
    /// Returns index of the searcher/reader for document <code>n</code> in the array used to construct
    /// this searcher/reader.
    /// </summary>
    public static int SubIndex(int n, IList<LeafReaderContext> leaves)
    {
        // find searcher/reader for doc n:
        int size = leaves.Count;
        // search starts array
        int lo = 0;
        // for first element less than n, return its index
        int hi = size - 1;
        while (hi >= lo)
        {
            int mid = (lo + hi) >>> 1;
            int midValue = leaves[mid].docBase;
            if (n < midValue)
            {
                hi = mid - 1;
            }
            else if (n > midValue)
            {
                lo = mid + 1;
            }
            else
            {
                // found a match
                while (mid + 1 < size && leaves[mid + 1].docBase == midValue)
                {
                    // scan to last match
                    mid++;
                }

                return mid;
            }
        }

        return hi;
    }
}