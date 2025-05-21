using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Document.Field;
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

namespace Org.Apache.Lucene.Index;
public class TestReaderWrapperDVTypeCheck : LuceneTestCase
{
    public virtual void TestNoDVFieldOnSegment()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig cfg = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetCodec(TestUtil.AlwaysDocValuesFormat(TestUtil.GetDefaultDocValuesFormat()));
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, cfg);
        bool sdvExist = false;
        bool ssdvExist = false;
        long seed = Random().NextLong();
        {
            Random indexRandom = new Random(seed);
            int docs;
            docs = TestUtil.NextInt(indexRandom, 1, 4);
            for (int i = 0; i < docs; i++)
            {
                Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
                d.Add(NewStringField("id", "" + i, Store.NO));
                if (Rarely(indexRandom))
                {
                    // System.out.println("on:"+i+" rarely: true");
                    d.Add(new SortedDocValuesField("sdv", new BytesRef("" + i)));
                    sdvExist = true;
                }
                else
                {
                }

                int numSortedSet = indexRandom.NextInt(5) - 3;
                for (int j = 0; j < numSortedSet; ++j)
                {
                    // System.out.println("on:"+i+" add ssdv:"+j);
                    d.Add(new SortedSetDocValuesField("ssdv", new BytesRef("" + j)));
                    ssdvExist = true;
                }

                iw.AddDocument(d);
                iw.Commit();
            }
        }

        iw.ForceMerge(1);
        Org.Apache.Lucene.Index.DirectoryReader reader = iw.GetReader();
        iw.Dispose();
        LeafReader wrapper = GetOnlyLeafReader(reader);
        {
            // final Random indexRandom = new Random(seed);
            SortedDocValues sdv = wrapper.GetSortedDocValues("sdv");
            SortedSetDocValues ssdv = wrapper.GetSortedSetDocValues("ssdv");
            AssertNull("confusing DV type", wrapper.GetSortedDocValues("ssdv"));
            AssertNull("confusing DV type", wrapper.GetSortedSetDocValues("sdv"));
            AssertNull("absent field", wrapper.GetSortedDocValues("NOssdv"));
            AssertNull("absent field", wrapper.GetSortedSetDocValues("NOsdv"));
            AssertTrue("optional sdv field", sdvExist == (sdv != null));
            AssertTrue("optional ssdv field", ssdvExist == (ssdv != null));
        }

        reader.Dispose();
        dir.Dispose();
    }
}