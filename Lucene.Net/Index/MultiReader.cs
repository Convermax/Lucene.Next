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
public class MultiReader : BaseCompositeReader<IndexReader>
{
    private readonly bool closeSubReaders;
    /// <summary>
    /// Construct a MultiReader aggregating the named set of (sub)readers.
    /// 
    /// <p>Note that all subreaders are closed if this Multireader is closed.
    /// </summary>
    /// <param name = "subReaders">set of (sub)readers</param>
    public MultiReader(params IndexReader[] subReaders) : this(subReaders, null, true)
    {
    }

    /// <summary>
    /// Construct a MultiReader aggregating the named set of (sub)readers.
    /// </summary>
    /// <param name = "subReaders">set of (sub)readers; this array will be cloned.</param>
    /// <param name = "closeSubReaders">indicates whether the subreaders should be closed when this MultiReader
    ///     is closed</param>
    public MultiReader(IndexReader[] subReaders, bool closeSubReaders) : this(subReaders, null, closeSubReaders)
    {
    }

    /// <summary>
    /// Construct a MultiReader aggregating the named set of (sub)readers.
    /// </summary>
    /// <param name = "subReaders">set of (sub)readers; this array will be cloned.</param>
    /// <param name = "subReadersSorter">– a comparator, that if not {@code null} is used for sorting sub
    ///     readers.</param>
    /// <param name = "closeSubReaders">indicates whether the subreaders should be closed when this MultiReader
    ///     is closed</param>
    public MultiReader(IndexReader[] subReaders, IComparer<IndexReader> subReadersSorter, bool closeSubReaders) : base((IndexReader[])subReaders.Clone(), subReadersSorter)
    {
        this.closeSubReaders = closeSubReaders;
        if (!closeSubReaders)
        {
            for (int i = 0; i < subReaders.Length; i++)
            {
                subReaders[i].IncRef();
            }
        }
    }

    public override CacheHelper GetReaderCacheHelper()
    {
        // MultiReader instances can be short-lived, which would make caching trappy
        // so we do not cache on them, unless they wrap a single reader in which
        // case we delegate
        if (GetSequentialSubReaders().Count == 1)
        {
            return GetSequentialSubReaders()[0].GetReaderCacheHelper();
        }

        return null;
    }

    internal override void DoClose()
    {
        lock (this)
        {
            System.IO.IOException ioe = null;
            foreach (IndexReader r in GetSequentialSubReaders())
            {
                try
                {
                    if (closeSubReaders)
                    {
                        r.Dispose();
                    }
                    else
                    {
                        r.DecRef();
                    }
                }
                catch (System.IO.IOException e)
                {
                    if (ioe == null)
                        ioe = e;
                }
            }

            // throw the first exception
            if (ioe != null)
                throw ioe;
        }
    }
}