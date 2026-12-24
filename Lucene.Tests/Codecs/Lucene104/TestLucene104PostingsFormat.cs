using Lucene.Codecs.Lucene103.BlockTree;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Codecs.Lucene104;

public class TestLucene104PostingsFormat : BasePostingsFormatTestCase
{
    protected override Codec GetCodec()
    {
        return TestUtil.AlwaysPostingsFormat(new Lucene104PostingsFormat());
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
            Lucene104PostingsWriter.WriteVInt15(@out, i);
            @in.Reset(bytes, 0, @out.GetPosition());
            AssertEquals(i, Lucene104PostingsReader.ReadVInt15(@in));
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
            Lucene104PostingsWriter.WriteVLong15(@out, i);
            @in.Reset(bytes, 0, @out.GetPosition());
            AssertEquals(i, Lucene104PostingsReader.ReadVLong15(@in));
            AssertEquals(@out.GetPosition(), @in.GetPosition());
        }
    }

    /// <summary>
    /// Make sure the final sub-block(s) are not skipped.
    /// </summary>
    public virtual void TestFinalBlock()
    {
        Directory d = NewDirectory();
        IndexWriter w = new IndexWriter(d, new IndexWriterConfig(new MockAnalyzer(Random())));
        for (int i = 0; i < 25; i++)
        {
            Document doc = new Document();
            doc.Add(NewStringField("field", Convert.ToString((char)((97 + i))), Field.Store.NO));
            doc.Add(NewStringField("field", "z" + Convert.ToString((char)((97 + i))), Field.Store.NO));
            w.AddDocument(doc);
        }

        w.ForceMerge(1);
        DirectoryReader r = DirectoryReader.Open(w);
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
        DoTestImpactSerialization(Collections.SingletonList(new Impact(1, 1L)));
        // omit freqs
        DoTestImpactSerialization(Collections.SingletonList(new Impact(1, 42L)));
        // omit freqs with very large norms
        DoTestImpactSerialization(Collections.SingletonList(new Impact(1, -100L)));
        // omit norms
        DoTestImpactSerialization(Collections.SingletonList(new Impact(30, 1L)));
        // omit norms with large freq
        DoTestImpactSerialization(Collections.SingletonList(new Impact(500, 1L)));
        // freqs and norms, basic
        DoTestImpactSerialization(Arrays.AsList(new Impact(1, 7L), new Impact(3, 9L), new Impact(7, 10L), new Impact(15, 11L), new Impact(20, 13L), new Impact(28, 14L)));
        // freqs and norms, high values
        DoTestImpactSerialization(Arrays.AsList(new Impact(2, 2L), new Impact(10, 10L), new Impact(12, 50L), new Impact(50, -100L), new Impact(1000, -80L), new Impact(1005, -3L)));
    }

    private void DoTestImpactSerialization(IList<Impact> impacts)
    {
        CompetitiveImpactAccumulator acc = new CompetitiveImpactAccumulator();
        foreach (Impact impact in impacts)
        {
            acc.Add(impact.freq, impact.norm);
        }

        using (Directory dir = NewDirectory())
        {
            using (IndexOutput @out = dir.CreateOutput("foo", IOContext.DEFAULT))
            {
                Lucene104PostingsWriter.WriteImpacts(acc.GetCompetitiveFreqNormPairs(), @out);
            }

            using (IndexInput @in = dir.OpenInput("foo", IOContext.DEFAULT))
            {
                byte[] b = new byte[checked((int)@in.Length())];
                @in.ReadBytes(b, 0, b.Length);
                FreqAndNormBuffer impactBuffer = new FreqAndNormBuffer();
                impactBuffer.GrowNoCopy(impacts.Count + Random().NextInt(3));
                impactBuffer = Lucene104PostingsReader.ReadImpacts(new ByteArrayDataInput(b), impactBuffer);
                IList<Impact> impacts2 = new List<Impact>();
                for (int i = 0; i < impactBuffer.size; ++i)
                {
                    impacts2.Add(new Impact(impactBuffer.freqs[i], impactBuffer.norms[i]));
                }
            }
        }
    }
}
