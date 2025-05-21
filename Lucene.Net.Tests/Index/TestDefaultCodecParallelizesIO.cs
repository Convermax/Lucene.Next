using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Store;
using Org.Apache.Lucene.Tests.Util;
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
public class TestDefaultCodecParallelizesIO : LuceneTestCase
{
    private static SerialIOCountingDirectory dir;
    private static IndexReader reader;
    public static void BeforeClass()
    {
        Org.Apache.Lucene.Store.Directory bbDir = new ByteBuffersDirectory();
        using (LineFileDocs docs = new LineFileDocs(Random()))
        using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(bbDir, new Org.Apache.Lucene.Index.IndexWriterConfig().SetCodec(TestUtil.GetDefaultCodec())))
        {
            int numDocs = AtLeast(10000);
            for (int d = 0; d < numDocs; ++d)
            {
                Org.Apache.Lucene.Document.Document doc = docs.NextDoc();
                w.AddDocument(doc);
            }

            w.ForceMerge(1);
        }

        dir = new SerialIOCountingDirectory(bbDir);
        reader = DirectoryReader.Open(dir);
    }

    public static void AfterClass()
    {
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
            Org.Apache.Lucene.Index.TermsEnum te = terms.GetEnumerator();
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

        AssertTrue(nonNullIOSuppliers > 0);
        long newCount = dir.Count();
        AssertTrue(newCount - prevCount > 0);
        AssertTrue(newCount - prevCount < nonNullIOSuppliers);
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
        AssertTrue(newCount - prevCount > 0);
        AssertTrue(newCount - prevCount < docs.Length);
    }
}