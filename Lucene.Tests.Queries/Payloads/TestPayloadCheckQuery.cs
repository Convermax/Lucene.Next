using Lucene.Analysis;
using Lucene.Document;
using Lucene.Index;
using static Lucene.Queries.Payloads.SpanPayloadCheckQuery;
using Lucene.Queries.Spans;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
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

namespace Lucene.Queries.Payloads;
public class TestPayloadCheckQuery : LuceneTestCase
{
    private static IndexSearcher searcher;
    private static IndexReader reader;
    private static Lucene.Store.Directory directory;
    public TestPayloadCheckQuery()
    {
        Analyzer simplePayloadAnalyzer = new AnonymousAnalyzer();
        directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, NewIndexWriterConfig(simplePayloadAnalyzer).SetMaxBufferedDocs(TestUtil.NextInt(Random(), 100, 1000)).SetMergePolicy(NewLogMergePolicy()));
        // writer.infoStream = System.out;
        for (int i = 0; i < 2000; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewTextField("field", English.IntToEnglish(i), Field.Store.YES));
            writer.AddDocument(doc);
        }

        reader = writer.GetReader();
        searcher = NewSearcher(reader);
        writer.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.SIMPLE, true);
            return new TokenStreamComponents(tokenizer, new SimplePayloadFilter(tokenizer));
        }
    }
    public override void Dispose()
    {
        base.Dispose();
        IOUtils.Dispose(reader, directory);
        searcher = null;
        reader = null;
        directory = null;
    }

    private void CheckHits(Query query, int[] results)
    {
        Lucene.Tests.Search.CheckHits.DoCheckHits(Random(), query, "field", searcher, results);
    }

    public virtual void TestSpanPayloadCheck()
    {
        SpanQuery term1 = new SpanTermQuery(new Term("field", "five"));
        BytesRef pay = new BytesRef("pos: " + 5);
        SpanQuery query = new SpanPayloadCheckQuery(term1, Collections.SingletonList(pay));
        CheckHits(query, new int[] { 1125, 1135, 1145, 1155, 1165, 1175, 1185, 1195, 1225, 1235, 1245, 1255, 1265, 1275, 1285, 1295, 1325, 1335, 1345, 1355, 1365, 1375, 1385, 1395, 1425, 1435, 1445, 1455, 1465, 1475, 1485, 1495, 1525, 1535, 1545, 1555, 1565, 1575, 1585, 1595, 1625, 1635, 1645, 1655, 1665, 1675, 1685, 1695, 1725, 1735, 1745, 1755, 1765, 1775, 1785, 1795, 1825, 1835, 1845, 1855, 1865, 1875, 1885, 1895, 1925, 1935, 1945, 1955, 1965, 1975, 1985, 1995 });
        AssertTrue(searcher.Explain(query, 1125).GetValue().DoubleValue() > 0.0F);
        SpanTermQuery term2 = new SpanTermQuery(new Term("field", "hundred"));
        SpanNearQuery snq;
        SpanQuery[] clauses;
        IList<BytesRef> list;
        BytesRef pay2;
        clauses = new SpanQuery[2];
        clauses[0] = term1;
        clauses[1] = term2;
        snq = new SpanNearQuery(clauses, 0, true);
        pay = new BytesRef("pos: " + 0);
        pay2 = new BytesRef("pos: " + 1);
        list = new List<BytesRef>();
        list.Add(pay);
        list.Add(pay2);
        query = new SpanPayloadCheckQuery(snq, list);
        CheckHits(query, new int[] { 500, 501, 502, 503, 504, 505, 506, 507, 508, 509, 510, 511, 512, 513, 514, 515, 516, 517, 518, 519, 520, 521, 522, 523, 524, 525, 526, 527, 528, 529, 530, 531, 532, 533, 534, 535, 536, 537, 538, 539, 540, 541, 542, 543, 544, 545, 546, 547, 548, 549, 550, 551, 552, 553, 554, 555, 556, 557, 558, 559, 560, 561, 562, 563, 564, 565, 566, 567, 568, 569, 570, 571, 572, 573, 574, 575, 576, 577, 578, 579, 580, 581, 582, 583, 584, 585, 586, 587, 588, 589, 590, 591, 592, 593, 594, 595, 596, 597, 598, 599 });
        clauses = new SpanQuery[3];
        clauses[0] = term1;
        clauses[1] = term2;
        clauses[2] = new SpanTermQuery(new Term("field", "five"));
        snq = new SpanNearQuery(clauses, 0, true);
        pay = new BytesRef("pos: " + 0);
        pay2 = new BytesRef("pos: " + 1);
        BytesRef pay3 = new BytesRef("pos: " + 2);
        list = new List<BytesRef>();
        list.Add(pay);
        list.Add(pay2);
        list.Add(pay3);
        query = new SpanPayloadCheckQuery(snq, list);
        CheckHits(query, new int[] { 505 });
    }

    public virtual void TestInequalityPayloadChecks()
    {
        // searching for the term five with a payload of either "pos: 0" or a payload of "pos: 1"
        SpanQuery termFive = new SpanTermQuery(new Term("field", "five"));
        SpanQuery termFifty = new SpanTermQuery(new Term("field", "fifty"));
        BytesRef payloadZero = new BytesRef("pos: " + 0);
        BytesRef payloadOne = new BytesRef("pos: " + 1);
        BytesRef payloadTwo = new BytesRef("pos: " + 2);
        BytesRef payloadThree = new BytesRef("pos: " + 3);
        BytesRef payloadFour = new BytesRef("pos: " + 4);
        BytesRef payloadFive = new BytesRef("pos: " + 5);
        // Terms that equal five with a payload of "pos: 1"
        SpanQuery stringEQ1 = new SpanPayloadCheckQuery(termFive, Collections.SingletonList(payloadOne), SpanPayloadCheckQuery.PayloadType.STRING, MatchOperation.EQ);
        CheckHits(stringEQ1, new int[] { 25, 35, 45, 55, 65, 75, 85, 95 });
        // These queries return the same thing
        SpanQuery stringLT = new SpanPayloadCheckQuery(termFive, Collections.SingletonList(payloadOne), SpanPayloadCheckQuery.PayloadType.STRING, MatchOperation.LT);
        SpanQuery stringLTE = new SpanPayloadCheckQuery(termFive, Collections.SingletonList(payloadZero), SpanPayloadCheckQuery.PayloadType.STRING, MatchOperation.LTE);
        // string less than and string less than or equal
        CheckHits(stringLT, new int[] { 5, 500, 501, 502, 503, 504, 505, 506, 507, 508, 509, 510, 511, 512, 513, 514, 515, 516, 517, 518, 519, 520, 521, 522, 523, 524, 525, 526, 527, 528, 529, 530, 531, 532, 533, 534, 535, 536, 537, 538, 539, 540, 541, 542, 543, 544, 545, 546, 547, 548, 549, 550, 551, 552, 553, 554, 555, 556, 557, 558, 559, 560, 561, 562, 563, 564, 565, 566, 567, 568, 569, 570, 571, 572, 573, 574, 575, 576, 577, 578, 579, 580, 581, 582, 583, 584, 585, 586, 587, 588, 589, 590, 591, 592, 593, 594, 595, 596, 597, 598, 599 });
        CheckHits(stringLTE, new int[] { 5, 500, 501, 502, 503, 504, 505, 506, 507, 508, 509, 510, 511, 512, 513, 514, 515, 516, 517, 518, 519, 520, 521, 522, 523, 524, 525, 526, 527, 528, 529, 530, 531, 532, 533, 534, 535, 536, 537, 538, 539, 540, 541, 542, 543, 544, 545, 546, 547, 548, 549, 550, 551, 552, 553, 554, 555, 556, 557, 558, 559, 560, 561, 562, 563, 564, 565, 566, 567, 568, 569, 570, 571, 572, 573, 574, 575, 576, 577, 578, 579, 580, 581, 582, 583, 584, 585, 586, 587, 588, 589, 590, 591, 592, 593, 594, 595, 596, 597, 598, 599 });
        // greater than and greater than or equal tests.
        SpanQuery stringGT = new SpanPayloadCheckQuery(termFive, Collections.SingletonList(payloadFour), SpanPayloadCheckQuery.PayloadType.STRING, MatchOperation.GT);
        SpanQuery stringGTE = new SpanPayloadCheckQuery(termFive, Collections.SingletonList(payloadFive), SpanPayloadCheckQuery.PayloadType.STRING, MatchOperation.GTE);
        CheckHits(stringGT, new int[] { 1125, 1135, 1145, 1155, 1165, 1175, 1185, 1195, 1225, 1235, 1245, 1255, 1265, 1275, 1285, 1295, 1325, 1335, 1345, 1355, 1365, 1375, 1385, 1395, 1425, 1435, 1445, 1455, 1465, 1475, 1485, 1495, 1525, 1535, 1545, 1555, 1565, 1575, 1585, 1595, 1625, 1635, 1645, 1655, 1665, 1675, 1685, 1695, 1725, 1735, 1745, 1755, 1765, 1775, 1785, 1795, 1825, 1835, 1845, 1855, 1865, 1875, 1885, 1895, 1925, 1935, 1945, 1955, 1965, 1975, 1985, 1995 });
        CheckHits(stringGTE, new int[] { 1125, 1135, 1145, 1155, 1165, 1175, 1185, 1195, 1225, 1235, 1245, 1255, 1265, 1275, 1285, 1295, 1325, 1335, 1345, 1355, 1365, 1375, 1385, 1395, 1425, 1435, 1445, 1455, 1465, 1475, 1485, 1495, 1525, 1535, 1545, 1555, 1565, 1575, 1585, 1595, 1625, 1635, 1645, 1655, 1665, 1675, 1685, 1695, 1725, 1735, 1745, 1755, 1765, 1775, 1785, 1795, 1825, 1835, 1845, 1855, 1865, 1875, 1885, 1895, 1925, 1935, 1945, 1955, 1965, 1975, 1985, 1995 });
        // now a not so happy path...
        SpanQuery stringEQ2many = new SpanPayloadCheckQuery(termFive, DummyArrays.AsList(payloadOne, payloadZero), SpanPayloadCheckQuery.PayloadType.STRING, MatchOperation.EQ);
        // fewer terms than payloads should not match anything, one wonders if this should be an error,
        // but it's been explicitly ignored previously, so changing it is a possible back compat issue.
        CheckHits(stringEQ2many, new int[] { });
        // now some straight forward two term cases...
        SpanQuery stringEQ2 = new SpanPayloadCheckQuery(new SpanNearQuery(new SpanQuery[] { termFifty, termFive }, 0, true), DummyArrays.AsList(payloadZero, payloadOne), SpanPayloadCheckQuery.PayloadType.STRING, MatchOperation.EQ);
        CheckHits(stringEQ2, new int[] { 55 });
        SpanQuery stringGT2 = new SpanPayloadCheckQuery(new SpanNearQuery(new SpanQuery[] { termFifty, termFive }, 0, true), DummyArrays.AsList(payloadZero, payloadOne), SpanPayloadCheckQuery.PayloadType.STRING, MatchOperation.GT);
        CheckHits(stringGT2, AlignedIntArray("            155,  255,  355,  455,  555,  655,  755,  855,  955,\r\n            1055, 1155, 1255, 1355, 1455, 1555, 1655, 1755, 1855, 1955\r\n            "));
        SpanQuery stringGTE2 = new SpanPayloadCheckQuery(new SpanNearQuery(new SpanQuery[] { termFifty, termFive }, 0, true), DummyArrays.AsList(payloadZero, payloadOne), SpanPayloadCheckQuery.PayloadType.STRING, MatchOperation.GTE);
        CheckHits(stringGTE2, AlignedIntArray("            55,  155,  255,  355,  455,  555,  655,  755,  855,  955,\r\n            1055, 1155, 1255, 1355, 1455, 1555, 1655, 1755, 1855, 1955\r\n            "));
        SpanQuery stringLT2 = new SpanPayloadCheckQuery(new SpanNearQuery(new SpanQuery[] { termFifty, termFive }, 0, true), DummyArrays.AsList(payloadTwo, payloadThree), SpanPayloadCheckQuery.PayloadType.STRING, MatchOperation.LT);
        CheckHits(stringLT2, new int[] { 55 });
        SpanQuery stringLTE2 = new SpanPayloadCheckQuery(new SpanNearQuery(new SpanQuery[] { termFifty, termFive }, 0, true), DummyArrays.AsList(payloadTwo, payloadThree), SpanPayloadCheckQuery.PayloadType.STRING, MatchOperation.LTE);
        CheckHits(stringLTE2, new int[] { 55, 155, 255, 355, 455, 555, 655, 755, 855, 955, 1055 }); // note: I can imagine support for SpanOrQuery might be interesting but that's for some other
    // time, currently such support is  made intractable by the fact that reset() gets called and
    // sets "upto" back to zero between SpanOrQuery subclauses.
    }

    /// <summary>
    /// Parses a comma-separated array of integers, ignoring white space around them. This allows for
    /// arbitrary alignment of integers in the source string to convey additional information about
    /// their mutual relations. For example:
    /// 
    /// <pre>{@code
    /// var ints =
    /// """
    ///   1,  2,  3,
    ///  11, 12, 13
    /// """
    /// }</pre>
    /// </summary>
    private static int[] AlignedIntArray(string ints)
    {
        return DummyArrays.Stream(ints.Split(",")).Map(v=>v.Trim()).MapToInt(int.Parse).ToArray();
    }

    public virtual void TestUnorderedPayloadChecks()
    {
        SpanTermQuery term5 = new SpanTermQuery(new Term("field", "five"));
        SpanTermQuery term100 = new SpanTermQuery(new Term("field", "hundred"));
        SpanTermQuery term4 = new SpanTermQuery(new Term("field", "four"));
        SpanNearQuery nearQuery = new SpanNearQuery(new SpanQuery[] { term5, term100, term4 }, 0, false);
        IList<BytesRef> payloads = new List<BytesRef>();
        payloads.Add(new BytesRef("pos: " + 2));
        payloads.Add(new BytesRef("pos: " + 1));
        payloads.Add(new BytesRef("pos: " + 0));
        SpanPayloadCheckQuery payloadQuery = new SpanPayloadCheckQuery(nearQuery, payloads);
        CheckHits(payloadQuery, new int[] { 405 });
        payloads.Clear();
        payloads.Add(new BytesRef("pos: " + 0));
        payloads.Add(new BytesRef("pos: " + 1));
        payloads.Add(new BytesRef("pos: " + 2));
        payloadQuery = new SpanPayloadCheckQuery(nearQuery, payloads);
        CheckHits(payloadQuery, new int[] { 504 });
    }

    public virtual void TestComplexSpanChecks()
    {
        SpanTermQuery one = new SpanTermQuery(new Term("field", "one"));
        SpanTermQuery thous = new SpanTermQuery(new Term("field", "thousand"));
        // should be one position in between
        SpanTermQuery hundred = new SpanTermQuery(new Term("field", "hundred"));
        SpanTermQuery three = new SpanTermQuery(new Term("field", "three"));
        SpanNearQuery oneThous = new SpanNearQuery(new SpanQuery[] { one, thous }, 0, true);
        SpanNearQuery hundredThree = new SpanNearQuery(new SpanQuery[] { hundred, three }, 0, true);
        SpanNearQuery oneThousHunThree = new SpanNearQuery(new SpanQuery[] { oneThous, hundredThree }, 1, true);
        SpanQuery query;
        // this one's too small
        query = new SpanPositionRangeQuery(oneThousHunThree, 1, 2);
        CheckHits(query, new int[] { });
        // this one's just right
        query = new SpanPositionRangeQuery(oneThousHunThree, 0, 6);
        CheckHits(query, new int[] { 1103, 1203, 1303, 1403, 1503, 1603, 1703, 1803, 1903 });
        IList<BytesRef> payloads = new List<BytesRef>();
        BytesRef pay = new BytesRef(("pos: " + 0).GetBytes(Encoding.UTF8));
        BytesRef pay2 = new BytesRef(("pos: " + 1).GetBytes(Encoding.UTF8));
        BytesRef pay3 = new BytesRef(("pos: " + 3).GetBytes(Encoding.UTF8));
        BytesRef pay4 = new BytesRef(("pos: " + 4).GetBytes(Encoding.UTF8));
        payloads.Add(pay);
        payloads.Add(pay2);
        payloads.Add(pay3);
        payloads.Add(pay4);
        query = new SpanPayloadCheckQuery(oneThousHunThree, payloads);
        CheckHits(query, new int[] { 1103, 1203, 1303, 1403, 1503, 1603, 1703, 1803, 1903 });
    }

    public virtual void TestEquality()
    {
        SpanQuery sq1 = new SpanTermQuery(new Term("field", "one"));
        SpanQuery sq2 = new SpanTermQuery(new Term("field", "two"));
        BytesRef payload1 = new BytesRef("pay1");
        BytesRef payload2 = new BytesRef("pay2");
        SpanQuery query1 = new SpanPayloadCheckQuery(sq1, Collections.SingletonList(payload1));
        SpanQuery query2 = new SpanPayloadCheckQuery(sq2, Collections.SingletonList(payload1));
        SpanQuery query3 = new SpanPayloadCheckQuery(sq1, Collections.SingletonList(payload2));
        SpanQuery query4 = new SpanPayloadCheckQuery(sq2, Collections.SingletonList(payload2));
        SpanQuery query5 = new SpanPayloadCheckQuery(sq1, Collections.SingletonList(payload1));
        AssertEquals(query1, query5);
        AssertFalse(query1.Equals(query2));
        AssertFalse(query1.Equals(query3));
        AssertFalse(query1.Equals(query4));
        AssertFalse(query2.Equals(query3));
        AssertFalse(query2.Equals(query4));
        AssertFalse(query3.Equals(query4));
        // Create an integer and a float encoded payload
        int i = 451;
        BytesRef intPayload = new BytesRef(Special.ByteBuffer.Allocate(4).PutInt(i).Array);
        float e = 2.71828F;
        BytesRef floatPayload = new BytesRef(Special.ByteBuffer.Allocate(4).PutFloat(e).Array);
        SpanQuery floatLTQuery = new SpanPayloadCheckQuery(sq1, Collections.SingletonList(floatPayload), PayloadType.FLOAT, MatchOperation.LT);
        SpanQuery floatLTEQuery = new SpanPayloadCheckQuery(sq1, Collections.SingletonList(floatPayload), PayloadType.FLOAT, MatchOperation.LTE);
        SpanQuery floatGTQuery = new SpanPayloadCheckQuery(sq1, Collections.SingletonList(floatPayload), PayloadType.FLOAT, MatchOperation.GT);
        SpanQuery floatGTEQuery = new SpanPayloadCheckQuery(sq1, Collections.SingletonList(floatPayload), PayloadType.FLOAT, MatchOperation.GTE);
        SpanQuery intLTQuery = new SpanPayloadCheckQuery(sq1, Collections.SingletonList(intPayload), PayloadType.INT, MatchOperation.LT);
        SpanQuery intLTEQuery = new SpanPayloadCheckQuery(sq1, Collections.SingletonList(intPayload), PayloadType.INT, MatchOperation.LTE);
        SpanQuery intGTQuery = new SpanPayloadCheckQuery(sq1, Collections.SingletonList(intPayload), PayloadType.INT, MatchOperation.GT);
        SpanQuery intGTEQuery = new SpanPayloadCheckQuery(sq1, Collections.SingletonList(intPayload), PayloadType.INT, MatchOperation.GT);
        // string inequality checks
        SpanQuery stringLTQuery = new SpanPayloadCheckQuery(sq1, Collections.SingletonList(intPayload), PayloadType.STRING, MatchOperation.LT);
        SpanQuery stringLTEQuery = new SpanPayloadCheckQuery(sq1, Collections.SingletonList(intPayload), PayloadType.STRING, MatchOperation.LTE);
        SpanQuery stringGTQuery = new SpanPayloadCheckQuery(sq1, Collections.SingletonList(intPayload), PayloadType.STRING, MatchOperation.GT);
        SpanQuery stringGTEQuery = new SpanPayloadCheckQuery(sq1, Collections.SingletonList(intPayload), PayloadType.STRING, MatchOperation.GT);
        SpanQuery stringEQQuery = new SpanPayloadCheckQuery(sq1, Collections.SingletonList(intPayload), PayloadType.STRING, MatchOperation.EQ);
        SpanQuery stringDefaultQuery = new SpanPayloadCheckQuery(sq1, Collections.SingletonList(intPayload));
        AssertTrue(stringDefaultQuery.Equals(stringEQQuery));
        AssertFalse(stringDefaultQuery.Equals(stringGTQuery));
        AssertFalse(stringDefaultQuery.Equals(stringGTEQuery));
        AssertFalse(stringDefaultQuery.Equals(stringLTQuery));
        AssertFalse(stringDefaultQuery.Equals(stringLTEQuery));
        AssertFalse(floatLTQuery.Equals(floatLTEQuery));
        AssertFalse(floatLTQuery.Equals(floatGTQuery));
        AssertFalse(floatLTQuery.Equals(floatGTEQuery));
        AssertFalse(floatLTQuery.Equals(intLTQuery));
        AssertFalse(floatLTQuery.Equals(intLTEQuery));
        AssertFalse(floatLTQuery.Equals(intGTQuery));
        AssertFalse(floatLTQuery.Equals(intGTEQuery));
    }

    public virtual void TestRewrite()
    {
        SpanMultiTermQueryWrapper<WildcardQuery> fiv = new SpanMultiTermQueryWrapper<WildcardQuery>(new WildcardQuery(new Term("field", "fiv*")));
        SpanMultiTermQueryWrapper<WildcardQuery> hund = new SpanMultiTermQueryWrapper<WildcardQuery>(new WildcardQuery(new Term("field", "hund*")));
        SpanMultiTermQueryWrapper<WildcardQuery> twent = new SpanMultiTermQueryWrapper<WildcardQuery>(new WildcardQuery(new Term("field", "twent*")));
        SpanMultiTermQueryWrapper<WildcardQuery> nin = new SpanMultiTermQueryWrapper<WildcardQuery>(new WildcardQuery(new Term("field", "nin*")));
        SpanNearQuery sq = new SpanNearQuery(new SpanQuery[] { fiv, hund, twent, nin }, 0, true);
        IList<BytesRef> payloads = new List<BytesRef>();
        payloads.Add(new BytesRef("pos: 0"));
        payloads.Add(new BytesRef("pos: 1"));
        payloads.Add(new BytesRef("pos: 2"));
        payloads.Add(new BytesRef("pos: 3"));
        SpanPayloadCheckQuery query = new SpanPayloadCheckQuery(sq, payloads);
        // if query wasn't rewritten properly, the query would have failed with "Rewrite first!"
        CheckHits(query, new int[] { 529 });
    }
}