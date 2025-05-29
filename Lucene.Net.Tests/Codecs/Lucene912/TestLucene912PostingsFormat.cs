using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Lucene90.Blocktree;
using static Org.Apache.Lucene.Codecs.Lucene912.Lucene912PostingsReader;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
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

namespace Org.Apache.Lucene.Codecs.Lucene912;
public class TestLucene912PostingsFormat : BasePostingsFormatTestCase
{
    protected override Codec GetCodec()
    {
        return TestUtil.AlwaysPostingsFormat(new Lucene912PostingsFormat());
    }

    public virtual void TestVInt15()
    {
        byte[] bytes = new byte[5];
        ByteArrayDataOutput @out = new ByteArrayDataOutput(bytes);
        ByteArrayDataInput @in = new ByteArrayDataInput();
        foreach (int i in new int[]
        {
            0,
            1,
            127,
            128,
            32767,
            32768,
            int.MaxValue
        }

        )
        {
            @out.Reset(bytes);
            Lucene912PostingsWriter.WriteVInt15(@out, i);
            @in.Reset(bytes, 0, @out.GetPosition());
            AssertEquals(i, Lucene912PostingsReader.ReadVInt15(@in));
            AssertEquals(@out.GetPosition(), @in.GetPosition());
        }
    }

    public virtual void TestVLong15()
    {
        byte[] bytes = new byte[9];
        ByteArrayDataOutput @out = new ByteArrayDataOutput(bytes);
        ByteArrayDataInput @in = new ByteArrayDataInput();
        foreach (long i in new long[]
        {
            0,
            1,
            127,
            128,
            32767,
            32768,
            int.MaxValue,
            long.MaxValue
        }

        )
        {
            @out.Reset(bytes);
            Lucene912PostingsWriter.WriteVLong15(@out, i);
            @in.Reset(bytes, 0, @out.GetPosition());
            AssertEquals(i, Lucene912PostingsReader.ReadVLong15(@in));
            AssertEquals(@out.GetPosition(), @in.GetPosition());
        }
    }

    /// <summary>
    /// Make sure the final sub-block(s) are not skipped.
    /// </summary>
    public virtual void TestFinalBlock()
    {
        Org.Apache.Lucene.Store.Directory d = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(d, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        for (int i = 0; i < 25; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewStringField("field", Character.ToString((char)((97 + i))), Field.Store.NO));
            doc.Add(NewStringField("field", "z" + Character.ToString((char)((97 + i))), Field.Store.NO));
            w.AddDocument(doc);
        }

        w.ForceMerge(1);
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        AssertEquals(1, r.Leaves().Count);
        FieldReader field = (FieldReader)(r.Leaves()[0].Reader().Terms("field"));
        // We should see exactly two blocks: one root block (prefix empty string) and one block for z*
        // terms (prefix z):
        Stats stats = field.GetStats();
        AssertEquals(0, stats.floorBlockCount);
        AssertEquals(2, stats.nonFloorBlockCount);
        r.Dispose();
        w.Dispose();
        d.Dispose();
    }

    public virtual void TestImpactSerialization()
    {
        // omit norms and omit freqs
        DoTestImpactSerialization(Collections.SingletonList(new Org.Apache.Lucene.Index.Impact(1, 1L)));
        // omit freqs
        DoTestImpactSerialization(Collections.SingletonList(new Org.Apache.Lucene.Index.Impact(1, 42L)));
        // omit freqs with very large norms
        DoTestImpactSerialization(Collections.SingletonList(new Org.Apache.Lucene.Index.Impact(1, -100L)));
        // omit norms
        DoTestImpactSerialization(Collections.SingletonList(new Org.Apache.Lucene.Index.Impact(30, 1L)));
        // omit norms with large freq
        DoTestImpactSerialization(Collections.SingletonList(new Org.Apache.Lucene.Index.Impact(500, 1L)));
        // freqs and norms, basic
        DoTestImpactSerialization(Arrays.AsList(new Org.Apache.Lucene.Index.Impact(1, 7L), new Org.Apache.Lucene.Index.Impact(3, 9L), new Org.Apache.Lucene.Index.Impact(7, 10L), new Org.Apache.Lucene.Index.Impact(15, 11L), new Org.Apache.Lucene.Index.Impact(20, 13L), new Org.Apache.Lucene.Index.Impact(28, 14L)));
        // freqs and norms, high values
        DoTestImpactSerialization(Arrays.AsList(new Org.Apache.Lucene.Index.Impact(2, 2L), new Org.Apache.Lucene.Index.Impact(10, 10L), new Org.Apache.Lucene.Index.Impact(12, 50L), new Org.Apache.Lucene.Index.Impact(50, -100L), new Org.Apache.Lucene.Index.Impact(1000, -80L), new Org.Apache.Lucene.Index.Impact(1005, -3L)));
    }

    private void DoTestImpactSerialization(IList<Org.Apache.Lucene.Index.Impact> impacts)
    {
        CompetitiveImpactAccumulator acc = new CompetitiveImpactAccumulator();
        foreach (Org.Apache.Lucene.Index.Impact impact in impacts)
        {
            acc.Add(impact.freq, impact.norm);
        }

        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            using (Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput("foo", IOContext.DEFAULT))
            {
                Lucene912PostingsWriter.WriteImpacts(acc.GetCompetitiveFreqNormPairs(), @out);
            }

            using (IndexInput @in = dir.OpenInput("foo", IOContext.DEFAULT))
            {
                byte[] b = new byte[Math.ToIntExact(@in.Length())];
                @in.ReadBytes(b, 0, b.Length);
                IList<Org.Apache.Lucene.Index.Impact> impacts2 = Lucene912PostingsReader.ReadImpacts(new ByteArrayDataInput(b), new MutableImpactList(impacts.Count + Random().NextInt(3)));
                AssertEquals(impacts, impacts2);
            }
        }
    }
}