using Lucene.Index;
using static Lucene.Index.IndexWriterConfig;
using Lucene.Search;
using Lucene.Store;
using Lucene.Util;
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

namespace Lucene.Misc.Index;
public class PKIndexSplitter
{
    private readonly Query docsInFirstIndex;
    private readonly Lucene.Store.Directory input;
    private readonly Lucene.Store.Directory dir1;
    private readonly Lucene.Store.Directory dir2;
    private readonly Lucene.Index.IndexWriterConfig config1;
    private readonly Lucene.Index.IndexWriterConfig config2;
    /// <summary>
    /// Split an index based on a {@link Query}. All documents that match the query are sent to dir1,
    /// remaining ones to dir2.
    /// </summary>
    public PKIndexSplitter(Lucene.Store.Directory input, Lucene.Store.Directory dir1, Lucene.Store.Directory dir2, Query docsInFirstIndex) : this(input, dir1, dir2, docsInFirstIndex, NewDefaultConfig(), NewDefaultConfig())
    {
    }

    private static Lucene.Index.IndexWriterConfig NewDefaultConfig()
    {
        return new Lucene.Index.IndexWriterConfig(null).SetOpenMode(OpenMode.CREATE);
    }

    public PKIndexSplitter(Lucene.Store.Directory input, Lucene.Store.Directory dir1, Lucene.Store.Directory dir2, Query docsInFirstIndex, Lucene.Index.IndexWriterConfig config1, Lucene.Index.IndexWriterConfig config2)
    {
        this.input = input;
        this.dir1 = dir1;
        this.dir2 = dir2;
        this.docsInFirstIndex = docsInFirstIndex;
        this.config1 = config1;
        this.config2 = config2;
    }

    /// <summary>
    /// Split an index based on a given primary key term and a 'middle' term. If the middle term is
    /// present, it's sent to dir2.
    /// </summary>
    public PKIndexSplitter(Lucene.Store.Directory input, Lucene.Store.Directory dir1, Lucene.Store.Directory dir2, Term midTerm) : this(input, dir1, dir2, new TermRangeQuery(midTerm.Field(), null, midTerm.Bytes(), true, false))
    {
    }

    public PKIndexSplitter(Lucene.Store.Directory input, Lucene.Store.Directory dir1, Lucene.Store.Directory dir2, Term midTerm, Lucene.Index.IndexWriterConfig config1, Lucene.Index.IndexWriterConfig config2) : this(input, dir1, dir2, new TermRangeQuery(midTerm.Field(), null, midTerm.Bytes(), true, false), config1, config2)
    {
    }

    public virtual void Split()
    {
        bool success = false;
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(input);
        try
        {
            // pass an individual config in here since one config can not be reused!
            CreateIndex(config1, dir1, reader, docsInFirstIndex, false);
            CreateIndex(config2, dir2, reader, docsInFirstIndex, true);
            success = true;
        }
        finally
        {
            if (success)
            {
                IOUtils.Dispose(reader);
            }
            else
            {
                IOUtils.CloseWhileHandlingException(reader);
            }
        }
    }

    private void CreateIndex(Lucene.Index.IndexWriterConfig config, Lucene.Store.Directory target, Lucene.Index.DirectoryReader reader, Query preserveFilter, bool negateFilter)
    {
        bool success = false;
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(target, config);
        try
        {
            IndexSearcher searcher = new IndexSearcher(reader);
            searcher.SetQueryCache(null);
            preserveFilter = searcher.Rewrite(preserveFilter);
            Weight preserveWeight = searcher.CreateWeight(preserveFilter, ScoreMode.COMPLETE_NO_SCORES, 1);
            IList<LeafReaderContext> leaves = reader.Leaves();
            CodecReader[] subReaders = new CodecReader[leaves.Count];
            int i = 0;
            foreach (LeafReaderContext ctx in leaves)
            {
                subReaders[i++] = new DocumentFilteredLeafIndexReader(ctx, preserveWeight, negateFilter);
            }

            w.AddIndexes(subReaders);
            success = true;
        }
        finally
        {
            if (success)
            {
                w.Dispose();
            }
            else
            {
                IOUtils.CloseWhileHandlingException(w);
            }
        }
    }

    private class DocumentFilteredLeafIndexReader : FilterCodecReader
    {
        internal readonly Bits liveDocs;
        internal readonly int numDocs;
        public DocumentFilteredLeafIndexReader(LeafReaderContext context, Weight preserveWeight, bool negateFilter) : base((CodecReader)(context.Reader()))
        {
            int maxDoc = @in.MaxDoc();
            FixedBitSet bits = new FixedBitSet(maxDoc);
            // ignore livedocs here, as we filter them later:
            Scorer preverveScorer = preserveWeight.Scorer(context);
            if (preverveScorer != null)
            {
                bits.Or(preverveScorer.GetEnumerator());
            }

            if (negateFilter)
            {
                bits.Flip(0, maxDoc);
            }

            if (@in.HasDeletions())
            {
                Bits oldLiveDocs = @in.GetLiveDocs();
                if (!(oldLiveDocs != null))
                    Debug.Fail("oldLiveDocs!=null");
                // the cost is not useful here
                DocIdSetIterator it = new BitSetIterator(bits, 0L);
                for (int i = it.NextDoc(); i != DocIdSetIterator.NO_MORE_DOCS; i = it.NextDoc())
                {
                    if (!oldLiveDocs[i])
                    {
                        // we can safely modify the current bit, as the iterator already stepped over it:
                        bits.Clear(i);
                    }
                }
            }

            this.liveDocs = bits;
            this.numDocs = bits.Cardinality();
        }

        public override int NumDocs()
        {
            return numDocs;
        }

        public override Bits GetLiveDocs()
        {
            return liveDocs;
        }

        public override CacheHelper GetCoreCacheHelper()
        {
            return @in.GetCoreCacheHelper();
        }

        public override CacheHelper GetReaderCacheHelper()
        {
            return null;
        }
    }
}