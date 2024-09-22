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
public class ParallelCompositeReader : BaseCompositeReader<LeafReader>
{
    private readonly bool closeSubReaders;
    private readonly HashSet<IndexReader> completeReaderSet = Collections.NewSetFromMap<IndexReader, bool>(new IdentityHashMap<IndexReader, bool>());
    private readonly CacheHelper cacheHelper;
    /// <summary>
    /// Create a ParallelCompositeReader based on the provided readers; auto-closes the given readers
    /// on {@link #close()}.
    /// </summary>
    public ParallelCompositeReader(params CompositeReader[] readers) : this(true, readers)
    {
    }

    /// <summary>
    /// Create a ParallelCompositeReader based on the provided readers.
    /// </summary>
    public ParallelCompositeReader(bool closeSubReaders, params CompositeReader[] readers) : this(closeSubReaders, readers, readers)
    {
    }

    /// <summary>
    /// Expert: create a ParallelCompositeReader based on the provided readers and storedFieldReaders;
    /// when a document is loaded, only storedFieldsReaders will be used.
    /// </summary>
    public ParallelCompositeReader(bool closeSubReaders, CompositeReader[] readers, CompositeReader[] storedFieldReaders) : base(PrepareLeafReaders(readers, storedFieldReaders), null)
    {
        this.closeSubReaders = closeSubReaders;
        Collections.AddAll(completeReaderSet, readers);
        Collections.AddAll(completeReaderSet, storedFieldReaders);
        // update ref-counts (like MultiReader):
        if (!closeSubReaders)
        {
            foreach (IndexReader reader in completeReaderSet)
            {
                reader.IncRef();
            }
        }

        // finally add our own synthetic readers, so we close or decRef them, too (it does not matter
        // what we do)
        completeReaderSet.AddAll(GetSequentialSubReaders());
        // ParallelReader instances can be short-lived, which would make caching trappy
        // so we do not cache on them, unless they wrap a single reader in which
        // case we delegate
        if (readers.Length == 1 && storedFieldReaders.Length == 1 && readers[0] == storedFieldReaders[0])
        {
            cacheHelper = readers[0].GetReaderCacheHelper();
        }
        else
        {
            cacheHelper = null;
        }
    }

    private static LeafReader[] PrepareLeafReaders(CompositeReader[] readers, CompositeReader[] storedFieldsReaders)
    {
        if (readers.Length == 0)
        {
            if (storedFieldsReaders.Length > 0)
                throw new ArgumentException("There must be at least one main reader if storedFieldsReaders are used.");
            return new LeafReader[0];
        }
        else
        {
            IList<LeafReaderContext> firstLeaves = readers[0].Leaves();
            // check compatibility:
            int maxDoc = readers[0].MaxDoc(), noLeaves = firstLeaves.Count;
            int[] leafMaxDoc = new int[noLeaves];
            for (int i = 0; i < noLeaves; i++)
            {
                LeafReader r = firstLeaves[i].Reader();
                leafMaxDoc[i] = r.MaxDoc();
            }

            Validate(readers, maxDoc, leafMaxDoc);
            Validate(storedFieldsReaders, maxDoc, leafMaxDoc);
            // flatten structure of each Composite to just LeafReader[]
            // and combine parallel structure with ParallelLeafReaders:
            LeafReader[] wrappedLeaves = new LeafReader[noLeaves];
            for (int i = 0; i < wrappedLeaves.Length; i++)
            {
                LeafReader[] subs = new LeafReader[readers.Length];
                for (int j = 0; j < readers.Length; j++)
                {
                    subs[j] = readers[j].Leaves()[i].Reader();
                }

                LeafReader[] storedSubs = new LeafReader[storedFieldsReaders.Length];
                for (int j = 0; j < storedFieldsReaders.Length; j++)
                {
                    storedSubs[j] = storedFieldsReaders[j].Leaves()[i].Reader();
                }

                // We pass true for closeSubs and we prevent touching of subreaders in doClose():
                // By this the synthetic throw-away readers used here are completely invisible to
                // ref-counting
                wrappedLeaves[i] = new AnonymousParallelLeafReader(true, subs, storedSubs);
            }

            return wrappedLeaves;
        }
    }

    private sealed class AnonymousParallelLeafReader : ParallelLeafReader
    {
        public AnonymousParallelLeafReader(bool closeSubReaders, LeafReader[] readers, LeafReader[] storedFieldsReaders) : base(closeSubReaders, readers, storedFieldsReaders)
        {
        }

        internal override void DoClose()
        {
        }
    }

    private static void Validate(CompositeReader[] readers, int maxDoc, int[] leafMaxDoc)
    {
        for (int i = 0; i < readers.Length; i++)
        {
            CompositeReader reader = readers[i];
            IList<LeafReaderContext> subs = reader.Leaves();
            if (reader.MaxDoc() != maxDoc)
            {
                throw new ArgumentException("All readers must have same maxDoc: " + maxDoc + "!=" + reader.MaxDoc());
            }

            int noSubs = subs.Count;
            if (noSubs != leafMaxDoc.Length)
            {
                throw new ArgumentException("All readers must have same number of leaf readers");
            }

            for (int subIDX = 0; subIDX < noSubs; subIDX++)
            {
                LeafReader r = subs[subIDX].Reader();
                if (r.MaxDoc() != leafMaxDoc[subIDX])
                {
                    throw new ArgumentException("All leaf readers must have same corresponding subReader maxDoc");
                }
            }
        }
    }

    public override CacheHelper GetReaderCacheHelper()
    {
        return cacheHelper;
    }

    internal override void DoClose()
    {
        lock (this)
        {
            System.IO.IOException ioe = null;
            foreach (IndexReader reader in completeReaderSet)
            {
                try
                {
                    if (closeSubReaders)
                    {
                        reader.Dispose();
                    }
                    else
                    {
                        reader.DecRef();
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