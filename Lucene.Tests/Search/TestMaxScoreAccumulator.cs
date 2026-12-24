using Lucene.Tests.Util;

namespace Lucene.Search;

public class TestMaxScoreAccumulator : LuceneTestCase
{
    public virtual void TestSimple()
    {
        MaxScoreAccumulator acc = new MaxScoreAccumulator();
        acc.Accumulate(DocScoreEncoder.Encode(0, 0F));
        AssertEquals(0F, DocScoreEncoder.ToScore(acc.GetRaw()), 0);
        AssertEquals(0, DocScoreEncoder.DocId(acc.GetRaw()), 0);
        acc.Accumulate(DocScoreEncoder.Encode(10, 0F));
        AssertEquals(0F, DocScoreEncoder.ToScore(acc.GetRaw()), 0);
        AssertEquals(0, DocScoreEncoder.DocId(acc.GetRaw()), 0);
        acc.Accumulate(DocScoreEncoder.Encode(100, 1000F));
        AssertEquals(1000F, DocScoreEncoder.ToScore(acc.GetRaw()), 0);
        AssertEquals(100, DocScoreEncoder.DocId(acc.GetRaw()), 0);
        acc.Accumulate(DocScoreEncoder.Encode(1000, 5F));
        AssertEquals(1000F, DocScoreEncoder.ToScore(acc.GetRaw()), 0);
        AssertEquals(100, DocScoreEncoder.DocId(acc.GetRaw()), 0);
        acc.Accumulate(DocScoreEncoder.Encode(99, 1000F));
        AssertEquals(1000F, DocScoreEncoder.ToScore(acc.GetRaw()), 0);
        AssertEquals(99, DocScoreEncoder.DocId(acc.GetRaw()), 0);
        acc.Accumulate(DocScoreEncoder.Encode(1000, 1001F));
        AssertEquals(1001F, DocScoreEncoder.ToScore(acc.GetRaw()), 0);
        AssertEquals(1000, DocScoreEncoder.DocId(acc.GetRaw()), 0);
        acc.Accumulate(DocScoreEncoder.Encode(10, 1001F));
        AssertEquals(1001F, DocScoreEncoder.ToScore(acc.GetRaw()), 0);
        AssertEquals(10, DocScoreEncoder.DocId(acc.GetRaw()), 0);
        acc.Accumulate(DocScoreEncoder.Encode(100, 1001F));
        AssertEquals(1001F, DocScoreEncoder.ToScore(acc.GetRaw()), 0);
        AssertEquals(10, DocScoreEncoder.DocId(acc.GetRaw()), 0);
    }
}
