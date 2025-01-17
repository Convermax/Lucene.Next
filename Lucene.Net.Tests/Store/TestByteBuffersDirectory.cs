using Lucene.Document;
using Lucene.Index;
using static Lucene.Index.IndexWriterConfig;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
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

namespace Lucene.Store;
public class TestByteBuffersDirectory : BaseDirectoryTestCase
{
    private Func<ByteBuffersDirectory> implSupplier;
    public TestByteBuffersDirectory(Func<ByteBuffersDirectory> implSupplier, string name)
    {
        this.implSupplier = implSupplier;
    }

    protected override Lucene.Store.Directory GetDirectory(System.IO.DirectoryInfo path)
    {
        return implSupplier.Get();
    }

    public virtual void TestBuildIndex()
    {
        using (Lucene.Store.Directory dir = GetDirectory(null))
        using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE)))
        {
            int docs = RandomizedTest.RandomIntBetween(0, 10);
            for (int i = docs; i > 0; i--)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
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
        return DummyArrays.AsList(new object[][] { new object[] { (Func<ByteBuffersDirectory>)((() => new ByteBuffersDirectory(new SingleInstanceLockFactory(), () => new ByteBuffersDataOutput(), ByteBuffersDirectory.OUTPUT_AS_MANY_BUFFERS))), "many buffers (heap)" }, new object[] { (Func<ByteBuffersDirectory>)((() => new ByteBuffersDirectory(new SingleInstanceLockFactory(), () =>new ByteBuffersDataOutput(), ByteBuffersDirectory.OUTPUT_AS_ONE_BUFFER))), "one buffer (heap)" }, new object[] { (Func<ByteBuffersDirectory>)((() => new ByteBuffersDirectory(new SingleInstanceLockFactory(), ()=> new ByteBuffersDataOutput(), ByteBuffersDirectory.OUTPUT_AS_BYTE_ARRAY))), "byte array (heap)" } });
    }
}