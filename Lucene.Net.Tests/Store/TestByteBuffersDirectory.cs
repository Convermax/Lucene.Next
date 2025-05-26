using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Index.IndexWriterConfig;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Store;
using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Store;
public class TestByteBuffersDirectory : BaseDirectoryTestCase
{
    private Func<ByteBuffersDirectory> implSupplier;
    public TestByteBuffersDirectory(Func<ByteBuffersDirectory> implSupplier, string name)
    {
        this.implSupplier = implSupplier;
    }

    protected override Org.Apache.Lucene.Store.Directory GetDirectory(System.IO.DirectoryInfo path)
    {
        return implSupplier.Get();
    }

    public virtual void TestBuildIndex()
    {
        using (Org.Apache.Lucene.Store.Directory dir = GetDirectory(null))
        using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE)))
        {
            int docs = RandomizedTest.RandomIntBetween(0, 10);
            for (int i = docs; i > 0; i--)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(NewStringField("content", English.IntToEnglish(i).Trim(), Field.Store.YES));
                writer.AddDocument(doc);
            }

            writer.Commit();
            AssertEquals(docs, writer.GetDocStats().numDocs);
        }
    }

    [ParametersFactory(argumentFormatting: "impl=%2$s")]
    public static IEnumerable<object[]> ParametersWithCustomName()
    {
        return DummyArrays.AsList(new object[][] { new[] { (Func<ByteBuffersDirectory>)((() => new ByteBuffersDirectory(new SingleInstanceLockFactory(), ByteBuffersDataOutput.New(), ByteBuffersDirectory.OUTPUT_AS_MANY_BUFFERS))), "many buffers (heap)" }, new[] { (Func<ByteBuffersDirectory>)((() => new ByteBuffersDirectory(new SingleInstanceLockFactory(), ByteBuffersDataOutput.New(), ByteBuffersDirectory.OUTPUT_AS_ONE_BUFFER))), "one buffer (heap)" }, new[] { (Func<ByteBuffersDirectory>)((() => new ByteBuffersDirectory(new SingleInstanceLockFactory(), ByteBuffersDataOutput.New(), ByteBuffersDirectory.OUTPUT_AS_BYTE_ARRAY))), "byte array (heap)" } });
    }
}