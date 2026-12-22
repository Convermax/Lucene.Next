using static System.MatcherAssert;
using static System.MatcherAssert.Matchers;
using Lucene.Document;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util.Packed;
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

namespace Lucene.Tests.Index;
public abstract class BaseCompressingDocValuesFormatTestCase : BaseDocValuesFormatTestCase
{
    internal static long DirSize(Lucene.Store.Directory d)
    {
        long size = 0;
        foreach (string file in d.ListAll())
        {
            size += d.FileLength(file);
        }

        return size;
    }

    public virtual void TestUniqueValuesCompression()
    {
        using (Lucene.Store.Directory dir = new ByteBuffersDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            iwc.GetCodec().CompoundFormat().SetShouldUseCompoundFile(false);
            Lucene.Index.IndexWriter iwriter = new Lucene.Index.IndexWriter(dir, iwc);
            int uniqueValueCount = TestUtil.NextInt(Random(), 1, 256);
            IList<long> values = new List<long>();
            Lucene.Document.Document doc = new Lucene.Document.Document();
            NumericDocValuesField dvf = new NumericDocValuesField("dv", 0);
            doc.Add(dvf);
            for (int i = 0; i < 300; ++i)
            {
                long value;
                if (values.Count < uniqueValueCount)
                {
                    value = Random().NextLong();
                    values.Add(value);
                }
                else
                {
                    value = RandomPicks.RandomFrom(Random(), values);
                }

                dvf.SetLongValue(value);
                iwriter.AddDocument(doc);
            }

            iwriter.ForceMerge(1);
            long size1 = DirSize(dir);
            for (int i = 0; i < 20; ++i)
            {
                dvf.SetLongValue(RandomPicks.RandomFrom(Random(), values));
                iwriter.AddDocument(doc);
            }

            iwriter.ForceMerge(1);
            long size2 = DirSize(dir);
            // make sure the new longs did not cost 8 bytes each
            AssertThat(size2, LessThan(size1 + 8 * 20));
        }
    }

    public virtual void TestDateCompression()
    {
        using (Lucene.Store.Directory dir = new ByteBuffersDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            iwc.GetCodec().CompoundFormat().SetShouldUseCompoundFile(false);
            Lucene.Index.IndexWriter iwriter = new Lucene.Index.IndexWriter(dir, iwc);
            // prime
            long @base = 13;
            long day = 1000L * 60 * 60 * 24;
            Lucene.Document.Document doc = new Lucene.Document.Document();
            NumericDocValuesField dvf = new NumericDocValuesField("dv", 0);
            doc.Add(dvf);
            for (int i = 0; i < 300; ++i)
            {
                dvf.SetLongValue(@base + Random().NextInt(1000) * day);
                iwriter.AddDocument(doc);
            }

            iwriter.ForceMerge(1);
            long size1 = DirSize(dir);
            for (int i = 0; i < 50; ++i)
            {
                dvf.SetLongValue(@base + Random().NextInt(1000) * day);
                iwriter.AddDocument(doc);
            }

            iwriter.ForceMerge(1);
            long size2 = DirSize(dir);
            // make sure the new longs costed less than if they had only been packed
            AssertThat(size2, LessThan(size1 + (PackedInts.BitsRequired(day) * 50) / 8));
        }
    }

    public virtual void TestSingleBigValueCompression()
    {
        using (Lucene.Store.Directory dir = new ByteBuffersDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            iwc.GetCodec().CompoundFormat().SetShouldUseCompoundFile(false);
            Lucene.Index.IndexWriter iwriter = new Lucene.Index.IndexWriter(dir, iwc);
            Lucene.Document.Document doc = new Lucene.Document.Document();
            NumericDocValuesField dvf = new NumericDocValuesField("dv", 0);
            doc.Add(dvf);
            for (int i = 0; i < 20000; ++i)
            {
                dvf.SetLongValue(i & 1023);
                iwriter.AddDocument(doc);
            }

            iwriter.ForceMerge(1);
            long size1 = DirSize(dir);
            dvf.SetLongValue(long.MaxValue);
            iwriter.AddDocument(doc);
            iwriter.ForceMerge(1);
            long size2 = DirSize(dir);
            // make sure the new value did not grow the bpv for every other value
            AssertThat(size2, LessThan(size1 + (20000 * (63 - 10)) / 8));
        }
    }
}