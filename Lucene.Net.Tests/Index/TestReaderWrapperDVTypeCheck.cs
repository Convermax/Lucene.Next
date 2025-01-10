using Lucene.Document;
using static Lucene.Document.Field;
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

namespace Lucene.Index;
public class TestReaderWrapperDVTypeCheck : LuceneTestCase
{
    public virtual void TestNoDVFieldOnSegment()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig cfg = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetCodec(TestUtil.AlwaysDocValuesFormat(TestUtil.GetDefaultDocValuesFormat()));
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
                Lucene.Document.Document d = new Lucene.Document.Document();
                d.Add(NewStringField("id", "" + i, Field.Store.NO));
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
        Lucene.Index.DirectoryReader reader = iw.GetReader();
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