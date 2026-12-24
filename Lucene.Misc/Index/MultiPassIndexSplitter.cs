using System.Globalization;
using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using static Lucene.Index.IndexWriterConfig;

namespace Lucene.Misc.Index;

/// <summary>
/// <para>
/// This tool splits input index into multiple equal parts. The method employed here uses <c>IndexWriter.AddIndexes(CodecReader[])</c> where the input data comes from the input index with
/// artificially applied deletes to the document id-s that fall outside the selected partition.
/// </para>
/// <para>
/// Note 1: Deletes are only applied to a buffered list of deleted docs and don't affect the
/// source index - this tool works also with read-only indexes.
/// </para>
/// <para>
/// Note 2: the disadvantage of this tool is that source index needs to be read as many times as
/// there are parts to be created, hence the name of this tool.
/// </para>
/// <para>
/// <b>NOTE</b>: this tool is unaware of documents added atomically via <c>IndexWriter.AddDocuments</c> or <c>IndexWriter.UpdateDocuments</c>, which means it can easily break
/// up such document groups.
/// </para>
/// </summary>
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
    public virtual void Split(IndexReader @in, Directory[] outputs, bool seq)
    {
        if (outputs == null || outputs.Length < 2)
        {
            throw new IOException("Invalid number of outputs.");
        }

        if (@in == null || @in.NumDocs() < 2)
        {
            throw new IOException("Not enough documents for splitting");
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

            IndexWriter w = new IndexWriter(outputs[i], new IndexWriterConfig(null).SetOpenMode(OpenMode.CREATE));
            JavaSystem.Err.Println("Writing part " + (i + 1) + " ...");
            // pass the subreaders directly, as our wrapper's numDocs/hasDeletetions are not up-to-date
            IReadOnlyList<FakeDeleteLeafIndexReader> sr = input.GetSequentialSubReadersWrapper();
            // TODO: maybe take List<IR> here?
            w.AddIndexes(sr.ToArray());
            w.Dispose();
        }

        JavaSystem.Err.Println("Done.");
    }

    public static void Main(string[] args)
    {
        if (args.Length < 5)
        {
            JavaSystem.Err.Println("Usage: MultiPassIndexSplitter -out <outputDir> -num <numParts> [-seq] <inputIndex1> [<inputIndex2 ...]");
            JavaSystem.Err.Println("\tinputIndex\tpath to input index, multiple values are ok");
            JavaSystem.Err.Println("\t-out outputDir\tpath to output directory to contain partial indexes");
            JavaSystem.Err.Println("\t-num numParts\tnumber of parts to produce");
            JavaSystem.Err.Println("\t-seq\tsequential docid-range split (default is round-robin)");
            JavaSystem.Exit(-1);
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
                DirectoryInfo file = new DirectoryInfo(args[i]);
                if (!Files.IsDirectory(file))
                {
                    JavaSystem.Err.Println("Invalid input path - skipping: " + file);
                    continue;
                }

                Directory dir = FSDirectory.Open(file);
                try
                {
                    if (!DirectoryReader.IndexExists(dir))
                    {
                        JavaSystem.Err.Println("Invalid input index - skipping: " + file);
                        continue;
                    }
                }
                catch (Exception)
                {
                    JavaSystem.Err.Println("Invalid input index - skipping: " + file);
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

        DirectoryInfo @out = new DirectoryInfo(outDir);
        Files.CreateDirectories(@out);
        Directory[] dirs = new Directory[numParts];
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

        protected override void DoClose()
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
