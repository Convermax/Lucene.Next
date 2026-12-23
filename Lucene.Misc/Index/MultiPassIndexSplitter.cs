using Lucene.Index;
using static Lucene.Index.IndexWriterConfig;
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
using System.Globalization;

namespace Lucene.Misc.Index;
[SuppressForbidden(reason: "System.out required: command line tool")]
public class MultiPassIndexSplitter
{
    /// <summary>
    /// Split source index into multiple parts.
    /// </summary>
    /// <param name = "in">source index, can have deletions, can have multiple segments (or multiple readers).</param>
    /// <param name = "outputs">list of directories where the output parts will be stored.</param>
    /// <param name = "seq">if true, then the source index will be split into equal increasing ranges of
    ///     document id-s. If false, source document id-s will be assigned in a deterministic
    ///     round-robin fashion to one of the output splits.</param>
    /// <exception cref = "IOException">If there is a low-level I/O error</exception>
    public virtual void Split(IndexReader @in, Lucene.Store.Directory[] outputs, bool seq)
    {
        if (outputs == null || outputs.Length < 2)
        {
            throw new System.IO.IOException("Invalid number of outputs.");
        }

        if (@in == null || @in.NumDocs() < 2)
        {
            throw new System.IO.IOException("Not enough documents for splitting");
        }

        int numParts = outputs.Length;
        // wrap a potentially read-only input
        // this way we don't have to preserve original deletions because neither
        // deleteDocument(int) or undeleteAll() is applied to the wrapped input index.
        FakeDeleteIndexReader input = new FakeDeleteIndexReader(@in);
        int maxDoc = input.MaxDoc();
        int partLen = maxDoc / numParts;
        for (int i = 0; i < numParts; i++)
        {
            input.UndeleteAll();
            if (seq)
            {
                // sequential range
                int lo = partLen * i;
                int hi = lo + partLen;
                // below range
                for (int j = 0; j < lo; j++)
                {
                    input.DeleteDocument(j);
                }

                // above range - last part collects all id-s that remained due to
                // integer rounding errors
                if (i < numParts - 1)
                {
                    for (int j = hi; j < maxDoc; j++)
                    {
                        input.DeleteDocument(j);
                    }
                }
            }
            else
            {
                // round-robin
                for (int j = 0; j < maxDoc; j++)
                {
                    if ((j + numParts - i) % numParts != 0)
                    {
                        input.DeleteDocument(j);
                    }
                }
            }

            Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(outputs[i], new Lucene.Index.IndexWriterConfig(null).SetOpenMode(OpenMode.CREATE));
            DummySystem.err.Println("Writing part " + (i + 1) + " ...");
            // pass the subreaders directly, as our wrapper's numDocs/hasDeletetions are not up-to-date
            IReadOnlyList<FakeDeleteLeafIndexReader> sr = input.GetSequentialSubReadersWrapper();
            // TODO: maybe take List<IR> here?
            w.AddIndexes(sr.ToArray());
            w.Dispose();
        }

        DummySystem.err.Println("Done.");
    }

    public static void Main(string[] args)
    {
        if (args.Length < 5)
        {
            DummySystem.err.Println("Usage: MultiPassIndexSplitter -out <outputDir> -num <numParts> [-seq] <inputIndex1> [<inputIndex2 ...]");
            DummySystem.err.Println("\tinputIndex\tpath to input index, multiple values are ok");
            DummySystem.err.Println("\t-out outputDir\tpath to output directory to contain partial indexes");
            DummySystem.err.Println("\t-num numParts\tnumber of parts to produce");
            DummySystem.err.Println("\t-seq\tsequential docid-range split (default is round-robin)");
            DummySystem.Exit(-1);
        }

        List<IndexReader> indexes = new List<IndexReader>();
        string outDir = null;
        int numParts = -1;
        bool seq = false;
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i].Equals("-out"))
            {
                outDir = args[++i];
            }
            else if (args[i].Equals("-num"))
            {
                numParts = int.Parse(args[++i], CultureInfo.InvariantCulture);
            }
            else if (args[i].Equals("-seq"))
            {
                seq = true;
            }
            else
            {
                System.IO.DirectoryInfo file = new DirectoryInfo(args[i]);
                if (!Files.IsDirectory(file))
                {
                    DummySystem.err.Println("Invalid input path - skipping: " + file);
                    continue;
                }

                Lucene.Store.Directory dir = FSDirectory.Open(file);
                try
                {
                    if (!DirectoryReader.IndexExists(dir))
                    {
                        DummySystem.err.Println("Invalid input index - skipping: " + file);
                        continue;
                    }
                }
                catch (Exception _)
                {
                    DummySystem.err.Println("Invalid input index - skipping: " + file);
                    continue;
                }

                indexes.Add(DirectoryReader.Open(dir));
            }
        }

        if (outDir == null)
        {
            throw new Exception("Required argument missing: -out outputDir");
        }

        if (numParts < 2)
        {
            throw new Exception("Invalid value of required argument: -num numParts");
        }

        if (indexes.Count == 0)
        {
            throw new Exception("No input indexes to process");
        }

        System.IO.DirectoryInfo @out = new DirectoryInfo(outDir);
        Files.CreateDirectories(@out);
        Lucene.Store.Directory[] dirs = new Lucene.Store.Directory[numParts];
        for (int i = 0; i < numParts; i++)
        {
            dirs[i] = FSDirectory.Open(@out.Resolve("part-" + i));
        }

        MultiPassIndexSplitter splitter = new MultiPassIndexSplitter();
        IndexReader input;
        if (indexes.Count == 1)
        {
            input = indexes[0];
        }
        else
        {
            input = new MultiReader(indexes.ToArray());
        }

        splitter.Split(input, dirs, seq);
    }

    /// <summary>
    /// This class emulates deletions on the underlying index.
    /// </summary>
    private sealed class FakeDeleteIndexReader : BaseCompositeReader<FakeDeleteLeafIndexReader>
    {
        public FakeDeleteIndexReader(IndexReader reader) : base(InitSubReaders(reader), null)
        {
        }

        private static FakeDeleteLeafIndexReader[] InitSubReaders(IndexReader reader)
        {
            IList<LeafReaderContext> leaves = reader.Leaves();
            FakeDeleteLeafIndexReader[] subs = new FakeDeleteLeafIndexReader[leaves.Count];
            int i = 0;
            foreach (LeafReaderContext ctx in leaves)
            {
                subs[i++] = new FakeDeleteLeafIndexReader(SlowCodecReaderWrapper.Wrap(ctx.Reader()));
            }

            return subs;
        }

        public void DeleteDocument(int docID)
        {
            int i = ReaderIndex(docID);
            GetSequentialSubReaders()[i].DeleteDocument(docID - ReaderBase(i));
        }

        public void UndeleteAll()
        {
            foreach (FakeDeleteLeafIndexReader r in GetSequentialSubReaders())
            {
                r.UndeleteAll();
            }
        }

        public override void DoClose()
        {
        }

        public override CacheHelper GetReaderCacheHelper()
        {
            return null;
        }

        internal IReadOnlyList<FakeDeleteLeafIndexReader> GetSequentialSubReadersWrapper()
        {
            return GetSequentialSubReaders();
        } // no need to override numDocs/hasDeletions,
    // as we pass the subreaders directly to IW.addIndexes().
    }

    private sealed class FakeDeleteLeafIndexReader : FilterCodecReader
    {
        internal FixedBitSet liveDocs;
        public FakeDeleteLeafIndexReader(CodecReader reader) : base(reader)
        {
            // initialize main bitset
            UndeleteAll();
        }

        public override int NumDocs()
        {
            return liveDocs.Cardinality();
        }

        public void UndeleteAll()
        {
            int maxDoc = @in.MaxDoc();
            liveDocs = new FixedBitSet(@in.MaxDoc());
            if (@in.HasDeletions())
            {
                Bits oldLiveDocs = @in.GetLiveDocs();
                if (Asserts.Enabled && !(oldLiveDocs != null))
                    throw new InvalidOperationException("oldLiveDocs!=null");
                // this loop is a little bit ineffective, as Bits has no nextSetBit():
                for (int i = 0; i < maxDoc; i++)
                {
                    if (oldLiveDocs[i])
                        liveDocs.Set(i);
                }
            }
            else
            {
                // mark all docs as valid
                liveDocs.Set(0, maxDoc);
            }
        }

        public void DeleteDocument(int n)
        {
            liveDocs.Clear(n);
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