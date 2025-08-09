using static Lucene.Queries.Spans.SpanTestUtil;
using Lucene.Analysis;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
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

namespace Lucene.Queries.Spans;
public class TestBasics : LuceneTestCase
{
    private static IndexSearcher searcher;
    private static IndexReader reader;
    private static Lucene.Store.Directory directory;
    public TestBasics()
    {
        directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.SIMPLE, true)).SetMaxBufferedDocs(TestUtil.NextInt(Random(), 100, 1000)).SetMergePolicy(NewLogMergePolicy()));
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

    public override void Dispose()
    {
        base.Dispose();
        reader.Dispose();
        directory.Dispose();
        searcher = null;
        reader = null;
        directory = null;
    }

    public virtual void TestTerm()
    {
        Query query = new TermQuery(new Term("field", "seventy"));
        CheckHits(query, new int[] { 70, 71, 72, 73, 74, 75, 76, 77, 78, 79, 170, 171, 172, 173, 174, 175, 176, 177, 178, 179, 270, 271, 272, 273, 274, 275, 276, 277, 278, 279, 370, 371, 372, 373, 374, 375, 376, 377, 378, 379, 470, 471, 472, 473, 474, 475, 476, 477, 478, 479, 570, 571, 572, 573, 574, 575, 576, 577, 578, 579, 670, 671, 672, 673, 674, 675, 676, 677, 678, 679, 770, 771, 772, 773, 774, 775, 776, 777, 778, 779, 870, 871, 872, 873, 874, 875, 876, 877, 878, 879, 970, 971, 972, 973, 974, 975, 976, 977, 978, 979, 1070, 1071, 1072, 1073, 1074, 1075, 1076, 1077, 1078, 1079, 1170, 1171, 1172, 1173, 1174, 1175, 1176, 1177, 1178, 1179, 1270, 1271, 1272, 1273, 1274, 1275, 1276, 1277, 1278, 1279, 1370, 1371, 1372, 1373, 1374, 1375, 1376, 1377, 1378, 1379, 1470, 1471, 1472, 1473, 1474, 1475, 1476, 1477, 1478, 1479, 1570, 1571, 1572, 1573, 1574, 1575, 1576, 1577, 1578, 1579, 1670, 1671, 1672, 1673, 1674, 1675, 1676, 1677, 1678, 1679, 1770, 1771, 1772, 1773, 1774, 1775, 1776, 1777, 1778, 1779, 1870, 1871, 1872, 1873, 1874, 1875, 1876, 1877, 1878, 1879, 1970, 1971, 1972, 1973, 1974, 1975, 1976, 1977, 1978, 1979 });
    }

    public virtual void TestTerm2()
    {
        Query query = new TermQuery(new Term("field", "seventish"));
        CheckHits(query, new int[] { });
    }

    public virtual void TestPhrase()
    {
        PhraseQuery query = new PhraseQuery("field", "seventy", "seven");
        CheckHits(query, new int[] { 77, 177, 277, 377, 477, 577, 677, 777, 877, 977, 1077, 1177, 1277, 1377, 1477, 1577, 1677, 1777, 1877, 1977 });
    }

    public virtual void TestPhrase2()
    {
        PhraseQuery query = new PhraseQuery("field", "seventish", "sevenon");
        CheckHits(query, new int[] { });
    }

    public virtual void TestBoolean()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term("field", "seventy")), BooleanClause.Occur.MUST);
        query.Add(new TermQuery(new Term("field", "seven")), BooleanClause.Occur.MUST);
        CheckHits(query.Build(), new int[] { 77, 177, 277, 377, 477, 577, 677, 770, 771, 772, 773, 774, 775, 776, 777, 778, 779, 877, 977, 1077, 1177, 1277, 1377, 1477, 1577, 1677, 1770, 1771, 1772, 1773, 1774, 1775, 1776, 1777, 1778, 1779, 1877, 1977 });
    }

    public virtual void TestBoolean2()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term("field", "sevento")), BooleanClause.Occur.MUST);
        query.Add(new TermQuery(new Term("field", "sevenly")), BooleanClause.Occur.MUST);
        CheckHits(query.Build(), new int[] { });
    }

    public virtual void TestSpanNearExact()
    {
        SpanQuery query = SpanNearOrderedQuery("field", 0, "seventy", "seven");
        CheckHits(query, new int[] { 77, 177, 277, 377, 477, 577, 677, 777, 877, 977, 1077, 1177, 1277, 1377, 1477, 1577, 1677, 1777, 1877, 1977 });
        AssertTrue(searcher.Explain(query, 77).GetValue().DoubleValue() > 0.0F);
        AssertTrue(searcher.Explain(query, 977).GetValue().DoubleValue() > 0.0F);
    }

    public virtual void TestSpanTermQuery()
    {
        CheckHits(SpanTermQuery("field", "seventy"), new int[] { 70, 71, 72, 73, 74, 75, 76, 77, 78, 79, 170, 171, 172, 173, 174, 175, 176, 177, 178, 179, 270, 271, 272, 273, 274, 275, 276, 277, 278, 279, 370, 371, 372, 373, 374, 375, 376, 377, 378, 379, 470, 471, 472, 473, 474, 475, 476, 477, 478, 479, 570, 571, 572, 573, 574, 575, 576, 577, 578, 579, 670, 671, 672, 673, 674, 675, 676, 677, 678, 679, 770, 771, 772, 773, 774, 775, 776, 777, 778, 779, 870, 871, 872, 873, 874, 875, 876, 877, 878, 879, 970, 971, 972, 973, 974, 975, 976, 977, 978, 979, 1070, 1071, 1072, 1073, 1074, 1075, 1076, 1077, 1078, 1079, 1170, 1270, 1370, 1470, 1570, 1670, 1770, 1870, 1970, 1171, 1172, 1173, 1174, 1175, 1176, 1177, 1178, 1179, 1271, 1272, 1273, 1274, 1275, 1276, 1277, 1278, 1279, 1371, 1372, 1373, 1374, 1375, 1376, 1377, 1378, 1379, 1471, 1472, 1473, 1474, 1475, 1476, 1477, 1478, 1479, 1571, 1572, 1573, 1574, 1575, 1576, 1577, 1578, 1579, 1671, 1672, 1673, 1674, 1675, 1676, 1677, 1678, 1679, 1771, 1772, 1773, 1774, 1775, 1776, 1777, 1778, 1779, 1871, 1872, 1873, 1874, 1875, 1876, 1877, 1878, 1879, 1971, 1972, 1973, 1974, 1975, 1976, 1977, 1978, 1979 });
    }

    public virtual void TestSpanNearUnordered()
    {
        CheckHits(SpanNearUnorderedQuery("field", 4, "nine", "six"), new int[] { 609, 629, 639, 649, 659, 669, 679, 689, 699, 906, 926, 936, 946, 956, 966, 976, 986, 996, 1609, 1629, 1639, 1649, 1659, 1669, 1679, 1689, 1699, 1906, 1926, 1936, 1946, 1956, 1966, 1976, 1986, 1996 });
    }

    public virtual void TestSpanNearOrdered()
    {
        CheckHits(SpanNearOrderedQuery("field", 4, "nine", "six"), new int[] { 906, 926, 936, 946, 956, 966, 976, 986, 996, 1906, 1926, 1936, 1946, 1956, 1966, 1976, 1986, 1996 });
    }

    public virtual void TestSpanNot()
    {
        SpanQuery near = SpanNearOrderedQuery("field", 4, "eight", "one");
        SpanQuery query = SpanNotQuery(near, SpanTermQuery("field", "forty"));
        CheckHits(query, new int[] { 801, 821, 831, 851, 861, 871, 881, 891, 1801, 1821, 1831, 1851, 1861, 1871, 1881, 1891 });
        AssertTrue(searcher.Explain(query, 801).GetValue().DoubleValue() > 0.0F);
        AssertTrue(searcher.Explain(query, 891).GetValue().DoubleValue() > 0.0F);
    }

    public virtual void TestSpanNotNoOverflowOnLargeSpans()
    {
        SpanQuery near = SpanNearOrderedQuery("field", 4, "eight", "one");
        SpanQuery query = SpanNotQuery(near, SpanTermQuery("field", "forty"), int.MaxValue, int.MaxValue);
        CheckHits(query, new int[] { 801, 821, 831, 851, 861, 871, 881, 891, 1801, 1821, 1831, 1851, 1861, 1871, 1881, 1891 });
    }

    public virtual void TestSpanWithMultipleNotSingle()
    {
        SpanQuery near = SpanNearOrderedQuery("field", 4, "eight", "one");
        SpanQuery or = SpanOrQuery("field", "forty");
        SpanQuery query = SpanNotQuery(near, or);
        CheckHits(query, new int[] { 801, 821, 831, 851, 861, 871, 881, 891, 1801, 1821, 1831, 1851, 1861, 1871, 1881, 1891 });
        AssertTrue(searcher.Explain(query, 801).GetValue().DoubleValue() > 0.0F);
        AssertTrue(searcher.Explain(query, 891).GetValue().DoubleValue() > 0.0F);
    }

    public virtual void TestSpanWithMultipleNotMany()
    {
        SpanQuery near = SpanNearOrderedQuery("field", 4, "eight", "one");
        SpanQuery or = SpanOrQuery("field", "forty", "sixty", "eighty");
        SpanQuery query = SpanNotQuery(near, or);
        CheckHits(query, new int[] { 801, 821, 831, 851, 871, 891, 1801, 1821, 1831, 1851, 1871, 1891 });
        AssertTrue(searcher.Explain(query, 801).GetValue().DoubleValue() > 0.0F);
        AssertTrue(searcher.Explain(query, 891).GetValue().DoubleValue() > 0.0F);
    }

    public virtual void TestNpeInSpanNearWithSpanNot()
    {
        SpanQuery near = SpanNearOrderedQuery("field", 4, "eight", "one");
        SpanQuery exclude = SpanNearOrderedQuery("field", 1, "hundred", "forty");
        SpanQuery query = SpanNotQuery(near, exclude);
        CheckHits(query, new int[] { 801, 821, 831, 851, 861, 871, 881, 891, 1801, 1821, 1831, 1851, 1861, 1871, 1881, 1891 });
        AssertTrue(searcher.Explain(query, 801).GetValue().DoubleValue() > 0.0F);
        AssertTrue(searcher.Explain(query, 891).GetValue().DoubleValue() > 0.0F);
    }

    public virtual void TestNpeInSpanNearInSpanFirstInSpanNot()
    {
        int n = 5;
        SpanQuery include = SpanFirstQuery(SpanTermQuery("field", "forty"), n);
        SpanQuery near = SpanNearOrderedQuery("field", n - 1, "hundred", "forty");
        SpanQuery exclude = SpanFirstQuery(near, n - 1);
        SpanQuery q = SpanNotQuery(include, exclude);
        CheckHits(q, new int[] { 40, 41, 42, 43, 44, 45, 46, 47, 48, 49, 1040, 1041, 1042, 1043, 1044, 1045, 1046, 1047, 1048, 1049, 1140, 1141, 1142, 1143, 1144, 1145, 1146, 1147, 1148, 1149, 1240, 1241, 1242, 1243, 1244, 1245, 1246, 1247, 1248, 1249, 1340, 1341, 1342, 1343, 1344, 1345, 1346, 1347, 1348, 1349, 1440, 1441, 1442, 1443, 1444, 1445, 1446, 1447, 1448, 1449, 1540, 1541, 1542, 1543, 1544, 1545, 1546, 1547, 1548, 1549, 1640, 1641, 1642, 1643, 1644, 1645, 1646, 1647, 1648, 1649, 1740, 1741, 1742, 1743, 1744, 1745, 1746, 1747, 1748, 1749, 1840, 1841, 1842, 1843, 1844, 1845, 1846, 1847, 1848, 1849, 1940, 1941, 1942, 1943, 1944, 1945, 1946, 1947, 1948, 1949 });
    }

    public virtual void TestSpanNotWindowOne()
    {
        SpanQuery near = SpanNearOrderedQuery("field", 4, "eight", "forty");
        SpanQuery query = SpanNotQuery(near, SpanTermQuery("field", "one"), 1, 1);
        CheckHits(query, new int[] { 840, 842, 843, 844, 845, 846, 847, 848, 849, 1840, 1842, 1843, 1844, 1845, 1846, 1847, 1848, 1849 });
        AssertTrue(searcher.Explain(query, 840).GetValue().DoubleValue() > 0.0F);
        AssertTrue(searcher.Explain(query, 1842).GetValue().DoubleValue() > 0.0F);
    }

    public virtual void TestSpanNotWindowTwoBefore()
    {
        SpanQuery near = SpanNearOrderedQuery("field", 4, "eight", "forty");
        SpanQuery query = SpanNotQuery(near, SpanTermQuery("field", "one"), 2, 0);
        CheckHits(query, new int[] { 840, 841, 842, 843, 844, 845, 846, 847, 848, 849 });
        AssertTrue(searcher.Explain(query, 840).GetValue().DoubleValue() > 0.0F);
        AssertTrue(searcher.Explain(query, 849).GetValue().DoubleValue() > 0.0F);
    }

    public virtual void TestSpanNotWindowNegPost()
    {
        // test handling of invalid window < 0
        SpanQuery near = SpanNearOrderedQuery("field", 4, "eight", "one");
        SpanQuery or = SpanOrQuery("field", "forty");
        SpanQuery query = SpanNotQuery(near, or, 0, -1);
        CheckHits(query, new int[] { 801, 821, 831, 851, 861, 871, 881, 891, 1801, 1821, 1831, 1851, 1861, 1871, 1881, 1891 });
        query = SpanNotQuery(near, or, 0, -2);
        CheckHits(query, new int[] { 801, 821, 831, 841, 851, 861, 871, 881, 891, 1801, 1821, 1831, 1841, 1851, 1861, 1871, 1881, 1891 });
        AssertTrue(searcher.Explain(query, 801).GetValue().DoubleValue() > 0.0F);
        AssertTrue(searcher.Explain(query, 891).GetValue().DoubleValue() > 0.0F);
    }

    public virtual void TestSpanNotWindowNegPre()
    {
        // test handling of invalid window < 0
        SpanQuery near = SpanNearOrderedQuery("field", 4, "eight", "one");
        SpanQuery or = SpanOrQuery("field", "forty");
        SpanQuery query = SpanNotQuery(near, or, -2, 0);
        CheckHits(query, new int[] { 801, 821, 831, 851, 861, 871, 881, 891, 1801, 1821, 1831, 1851, 1861, 1871, 1881, 1891 });
        query = SpanNotQuery(near, or, -3, 0);
        CheckHits(query, new int[] { 801, 821, 831, 841, 851, 861, 871, 881, 891, 1801, 1821, 1831, 1841, 1851, 1861, 1871, 1881, 1891 });
        AssertTrue(searcher.Explain(query, 801).GetValue().DoubleValue() > 0.0F);
        AssertTrue(searcher.Explain(query, 891).GetValue().DoubleValue() > 0.0F);
    }

    public virtual void TestSpanNotWindowDoubleExcludesBefore()
    {
        // test hitting two excludes before an include
        SpanQuery near = SpanNearOrderedQuery("field", 2, "forty", "two");
        SpanQuery exclude = SpanTermQuery("field", "one");
        SpanQuery query = SpanNotQuery(near, exclude, 4, 1);
        CheckHits(query, new int[] { 42, 242, 342, 442, 542, 642, 742, 842, 942 });
        AssertTrue(searcher.Explain(query, 242).GetValue().DoubleValue() > 0.0F);
        AssertTrue(searcher.Explain(query, 942).GetValue().DoubleValue() > 0.0F);
    }

    public virtual void TestSpanFirst()
    {
        SpanQuery query = SpanFirstQuery(SpanTermQuery("field", "five"), 1);
        CheckHits(query, new int[] { 5, 500, 501, 502, 503, 504, 505, 506, 507, 508, 509, 510, 511, 512, 513, 514, 515, 516, 517, 518, 519, 520, 521, 522, 523, 524, 525, 526, 527, 528, 529, 530, 531, 532, 533, 534, 535, 536, 537, 538, 539, 540, 541, 542, 543, 544, 545, 546, 547, 548, 549, 550, 551, 552, 553, 554, 555, 556, 557, 558, 559, 560, 561, 562, 563, 564, 565, 566, 567, 568, 569, 570, 571, 572, 573, 574, 575, 576, 577, 578, 579, 580, 581, 582, 583, 584, 585, 586, 587, 588, 589, 590, 591, 592, 593, 594, 595, 596, 597, 598, 599 });
        AssertTrue(searcher.Explain(query, 5).GetValue().DoubleValue() > 0.0F);
        AssertTrue(searcher.Explain(query, 599).GetValue().DoubleValue() > 0.0F);
    }

    public virtual void TestSpanPositionRange()
    {
        SpanQuery term1 = SpanTermQuery("field", "five");
        SpanQuery query = SpanPositionRangeQuery(term1, 1, 2);
        CheckHits(query, new int[] { 25, 35, 45, 55, 65, 75, 85, 95 });
        AssertTrue(searcher.Explain(query, 25).GetValue().DoubleValue() > 0.0F);
        AssertTrue(searcher.Explain(query, 95).GetValue().DoubleValue() > 0.0F);
        query = SpanPositionRangeQuery(term1, 0, 1);
        CheckHits(query, new int[] { 5, 500, 501, 502, 503, 504, 505, 506, 507, 508, 509, 510, 511, 512, 513, 514, 515, 516, 517, 518, 519, 520, 521, 522, 523, 524, 525, 526, 527, 528, 529, 530, 531, 532, 533, 534, 535, 536, 537, 538, 539, 540, 541, 542, 543, 544, 545, 546, 547, 548, 549, 550, 551, 552, 553, 554, 555, 556, 557, 558, 559, 560, 561, 562, 563, 564, 565, 566, 567, 568, 569, 570, 571, 572, 573, 574, 575, 576, 577, 578, 579, 580, 581, 582, 583, 584, 585, 586, 587, 588, 589, 590, 591, 592, 593, 594, 595, 596, 597, 598, 599 });
        query = SpanPositionRangeQuery(term1, 6, 7);
        CheckHits(query, new int[] { });
    }

    public virtual void TestSpanOr()
    {
        SpanQuery near1 = SpanNearOrderedQuery("field", 0, "thirty", "three");
        SpanQuery near2 = SpanNearOrderedQuery("field", 0, "forty", "seven");
        SpanQuery query = SpanTestUtil.SpanOrQuery(near1, near2);
        CheckHits(query, new int[] { 33, 47, 133, 147, 233, 247, 333, 347, 433, 447, 533, 547, 633, 647, 733, 747, 833, 847, 933, 947, 1033, 1047, 1133, 1147, 1233, 1247, 1333, 1347, 1433, 1447, 1533, 1547, 1633, 1647, 1733, 1747, 1833, 1847, 1933, 1947 });
        AssertTrue(searcher.Explain(query, 33).GetValue().DoubleValue() > 0.0F);
        AssertTrue(searcher.Explain(query, 947).GetValue().DoubleValue() > 0.0F);
    }

    public virtual void TestSpanExactNested()
    {
        SpanQuery near1 = SpanNearOrderedQuery("field", 0, "three", "hundred");
        SpanQuery near2 = SpanNearOrderedQuery("field", 0, "thirty", "three");
        SpanQuery query = SpanTestUtil.SpanNearOrderedQuery(0, near1, near2);
        CheckHits(query, new int[] { 333, 1333 });
        AssertTrue(searcher.Explain(query, 333).GetValue().DoubleValue() > 0.0F);
    }

    public virtual void TestSpanNearOr()
    {
        SpanQuery to1 = SpanOrQuery("field", "six", "seven");
        SpanQuery to2 = SpanOrQuery("field", "seven", "six");
        SpanQuery query = SpanTestUtil.SpanNearOrderedQuery(10, to1, to2);
        CheckHits(query, new int[] { 606, 607, 626, 627, 636, 637, 646, 647, 656, 657, 666, 667, 676, 677, 686, 687, 696, 697, 706, 707, 726, 727, 736, 737, 746, 747, 756, 757, 766, 767, 776, 777, 786, 787, 796, 797, 1606, 1607, 1626, 1627, 1636, 1637, 1646, 1647, 1656, 1657, 1666, 1667, 1676, 1677, 1686, 1687, 1696, 1697, 1706, 1707, 1726, 1727, 1736, 1737, 1746, 1747, 1756, 1757, 1766, 1767, 1776, 1777, 1786, 1787, 1796, 1797 });
    }

    public virtual void TestSpanComplex1()
    {
        SpanQuery tt1 = SpanNearOrderedQuery("field", 0, "six", "hundred");
        SpanQuery tt2 = SpanNearOrderedQuery("field", 0, "seven", "hundred");
        SpanQuery to1 = SpanTestUtil.SpanOrQuery(tt1, tt2);
        SpanQuery to2 = SpanOrQuery("field", "seven", "six");
        SpanQuery query = SpanTestUtil.SpanNearOrderedQuery(100, to1, to2);
        CheckHits(query, new int[] { 606, 607, 626, 627, 636, 637, 646, 647, 656, 657, 666, 667, 676, 677, 686, 687, 696, 697, 706, 707, 726, 727, 736, 737, 746, 747, 756, 757, 766, 767, 776, 777, 786, 787, 796, 797, 1606, 1607, 1626, 1627, 1636, 1637, 1646, 1647, 1656, 1657, 1666, 1667, 1676, 1677, 1686, 1687, 1696, 1697, 1706, 1707, 1726, 1727, 1736, 1737, 1746, 1747, 1756, 1757, 1766, 1767, 1776, 1777, 1786, 1787, 1796, 1797 });
    }

    private void CheckHits(Query query, int[] results)
    {
        Lucene.Tests.Search.CheckHits.DoCheckHits(Random(), query, "field", searcher, results);
    }

    // LUCENE-4477 / LUCENE-4401:
    public virtual void TestBooleanSpanQuery()
    {
        bool failed = false;
        int hits = 0;
        Lucene.Store.Directory directory = NewDirectory();
        Analyzer indexerAnalyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig(indexerAnalyzer);
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(directory, config);
        string FIELD = "content";
        Lucene.Document.Document d = new Lucene.Document.Document();
        d.Add(new TextField(FIELD, "clockwork orange", Field.Store.YES));
        writer.AddDocument(d);
        writer.Dispose();
        IndexReader indexReader = DirectoryReader.Open(directory);
        IndexSearcher searcher = NewSearcher(indexReader);
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        SpanQuery sq1 = new SpanTermQuery(new Term(FIELD, "clockwork"));
        SpanQuery sq2 = new SpanTermQuery(new Term(FIELD, "clckwork"));
        query.Add(sq1, BooleanClause.Occur.SHOULD);
        query.Add(sq2, BooleanClause.Occur.SHOULD);
        TopScoreDocCollectorManager collectorManager = new TopScoreDocCollectorManager(1000, int.MaxValue);
        TopDocs topDocs = searcher.Search(query.Build(), collectorManager);
        hits = topDocs.scoreDocs.Length;
        foreach (ScoreDoc scoreDoc in topDocs.scoreDocs)
        {
            DummySystem.@out.Println(scoreDoc.doc);
        }

        indexReader.Dispose();
        AssertEquals("Bug in boolean query composed of span queries", failed, false);
        AssertEquals("Bug in boolean query composed of span queries", hits, 1);
        directory.Dispose();
    }

    // LUCENE-4477 / LUCENE-4401:
    public virtual void TestDismaxSpanQuery()
    {
        int hits = 0;
        Lucene.Store.Directory directory = NewDirectory();
        Analyzer indexerAnalyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig(indexerAnalyzer);
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(directory, config);
        string FIELD = "content";
        Lucene.Document.Document d = new Lucene.Document.Document();
        d.Add(new TextField(FIELD, "clockwork orange", Field.Store.YES));
        writer.AddDocument(d);
        writer.Dispose();
        IndexReader indexReader = DirectoryReader.Open(directory);
        IndexSearcher searcher = NewSearcher(indexReader);
        DisjunctionMaxQuery query = new DisjunctionMaxQuery(DummyArrays.AsList(new SpanTermQuery(new Term(FIELD, "clockwork")), new SpanTermQuery(new Term(FIELD, "clckwork"))), 1.0F);
        TopScoreDocCollectorManager collectorManager = new TopScoreDocCollectorManager(1000, int.MaxValue);
        TopDocs topDocs = searcher.Search(query, collectorManager);
        hits = topDocs.scoreDocs.Length;
        foreach (ScoreDoc scoreDoc in topDocs.scoreDocs)
        {
            DummySystem.@out.Println(scoreDoc.doc);
        }

        indexReader.Dispose();
        AssertEquals(hits, 1);
        directory.Dispose();
    }
}