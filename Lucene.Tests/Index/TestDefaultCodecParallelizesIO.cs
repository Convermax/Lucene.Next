using Lucene.Document;
using Lucene.Store;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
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

using static System.MatcherAssert.Matchers;
namespace Lucene.Index;
public class TestDefaultCodecParallelizesIO : LuceneTestCase, IDisposable
{
    private static SerialIOCountingDirectory dir;
    private static IndexReader reader;
    public TestDefaultCodecParallelizesIO()
    {
        Lucene.Store.Directory bbDir = new ByteBuffersDirectory();
        using (LineFileDocs docs = new LineFileDocs(Random()))
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(bbDir, new Lucene.Index.IndexWriterConfig().SetUseCompoundFile(false).SetMergePolicy(NewLogMergePolicy()).SetCodec(TestUtil.GetDefaultCodec())))
        {
            w.GetConfig().GetCodec().CompoundFormat().SetShouldUseCompoundFile(false);
            int numDocs = AtLeast(10000);
            for (int d = 0; d < numDocs; ++d)
            {
                Lucene.Document.Document doc = docs.NextDoc();
                w.AddDocument(doc);
            }

            w.ForceMerge(1);
        }

        dir = new SerialIOCountingDirectory(bbDir);
        reader = DirectoryReader.Open(dir);
    }

    public override void Dispose()
    {
        base.Dispose();
        IOUtils.Dispose(reader, dir);
    }

    /// <summary>
    /// Simulate term lookup in a BooleanQuery.
    /// </summary>
    public virtual void TestTermsSeekExact()
    {
        long prevCount = dir.Count();
        Terms terms = GetOnlyLeafReader(reader).Terms("body");
        string[] termValues = new string[]
        {
            "a",
            "which",
            "the",
            "for",
            "he"
        };
        IOBooleanSupplier[] suppliers = new IOBooleanSupplier[termValues.Length];
        for (int i = 0; i < termValues.Length; ++i)
        {
            Lucene.Index.TermsEnum te = terms.GetEnumerator();
            suppliers[i] = te.PrepareSeekExact(new BytesRef(termValues[i]));
        }

        int nonNullIOSuppliers = 0;
        foreach (IOBooleanSupplier supplier in suppliers)
        {
            if (supplier != null)
            {
                nonNullIOSuppliers++;
                supplier.Get();
            }
        }

        AssertThat(nonNullIOSuppliers, GreaterThan(0));
        long newCount = dir.Count();
        AssertThat(newCount, GreaterThan(prevCount));
        AssertThat(newCount, LessThan(prevCount + nonNullIOSuppliers));
    }

    /// <summary>
    /// Simulate stored fields retrieval.
    /// </summary>
    public virtual void TestStoredFields()
    {
        long prevCount = dir.Count();
        LeafReader leafReader = GetOnlyLeafReader(reader);
        StoredFields storedFields = leafReader.StoredFields();
        int[] docs = new int[20];
        for (int i = 0; i < docs.Length; ++i)
        {
            docs[i] = Random().NextInt(leafReader.MaxDoc());
            storedFields.Prefetch(docs[i]);
        }

        foreach (int doc in docs)
        {
            storedFields.Document(doc);
        }

        long newCount = dir.Count();
        AssertThat(newCount, GreaterThan(prevCount));
        AssertThat(newCount, LessThan(prevCount + docs.Length));
    }
}