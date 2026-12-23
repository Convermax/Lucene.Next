using Lucene.Codecs;
using Lucene.Document;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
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

namespace Lucene.Codecs.Simpletext;
public class TestSimpleTextDocValuesFormat : BaseDocValuesFormatTestCase
{
    private readonly Codec codec = new SimpleTextCodec();
    protected override Codec GetCodec()
    {
        return codec;
    }

    public override void TestRandomBinaryBulkFuzz()
    {
        AssumeFalse("SimpleText runs out of heap at nightly sizes", TEST_NIGHTLY);
        base.TestRandomBinaryBulkFuzz();
    }

    public override void TestRandomNumericBulkFuzz()
    {
        AssumeFalse("SimpleText is too slow at nightly sizes", TEST_NIGHTLY);
        base.TestRandomNumericBulkFuzz();
    }

    public override void TestRandomSortedNumericBulkFuzz()
    {
        AssumeFalse("SimpleText is too slow at nightly sizes", TEST_NIGHTLY);
        base.TestRandomSortedNumericBulkFuzz();
    }

    public override void TestRandomSortedBulkFuzz()
    {
        AssumeFalse("SimpleText is too slow at nightly sizes", TEST_NIGHTLY);
        base.TestRandomSortedBulkFuzz();
    }

    public override void TestRandomSortedSetBulkFuzz()
    {
        AssumeFalse("SimpleText is too slow at nightly sizes", TEST_NIGHTLY);
        base.TestRandomSortedSetBulkFuzz();
    }

    public virtual void TestFileIsUTF8()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
            using (RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, conf))
            {
                for (int i = 0; i < 100; i++)
                {
                    writer.AddDocument(new List<IndexableField> { new SortedDocValuesField("sortedVal", NewBytesRef(TestUtil.RandomSimpleString(Random()))), new SortedSetDocValuesField("sortedSetVal", NewBytesRef(TestUtil.RandomSimpleString(Random()))), new NumericDocValuesField("numberVal", Random().NextLong()), new BinaryDocValuesField("binaryVal", TestUtil.RandomBinaryTerm(Random())) });
                }
            }

            foreach (string file in dir.ListAll())
            {
                if (file.EndsWith("dat"))
                {
                    using (IndexInput input = dir.OpenChecksumInput(file))
                    {
                        long length = input.Length();
                        if (length > 20000)
                        {
                            // Avoid allocating a huge array if the length is wrong
                            Fail("Doc values should not be this large");
                        }

                        byte[] bytes = new byte[(int)(length)];
                        input.ReadBytes(bytes, 0, bytes.Length);
                        BytesRef bytesRef = new BytesRef(bytes);
                        AssertNotEquals(bytesRef.ToString(), Term.ToString(bytesRef));
                    }
                }
            }
        }
    }
}