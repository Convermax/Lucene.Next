using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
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

namespace Org.Apache.Lucene.Codecs.Simpletext;
public class TestSimpleTextDocValuesFormat : BaseDocValuesFormatTestCase
{
    private readonly Codec codec = new SimpleTextCodec();
    protected override bool SkipperHasAccurateDocBounds()
    {
        // This format always returns minDocID = 0 and maxDocID = maxDoc - 1
        return false;
    }

    protected override Codec GetCodec()
    {
        return codec;
    }

    public virtual void TestFileIsUTF8()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
            using (RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, conf))
            {
                for (int i = 0; i < 100; i++)
                {
                    writer.AddDocument(List.Of(new SortedDocValuesField("sortedVal", NewBytesRef(TestUtil.RandomSimpleString(Random()))), new SortedSetDocValuesField("sortedSetVal", NewBytesRef(TestUtil.RandomSimpleString(Random()))), new NumericDocValuesField("numberVal", Random().NextLong()), new BinaryDocValuesField("binaryVal", TestUtil.RandomBinaryTerm(Random()))));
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