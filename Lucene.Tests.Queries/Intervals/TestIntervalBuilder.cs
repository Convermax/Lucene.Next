using Lucene.Analysis;
using Lucene.Document;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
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

namespace Lucene.Queries.Intervals;
public class TestIntervalBuilder : LuceneTestCase
{
    public virtual void TestSimpleTerm()
    {
        CannedTokenStream ts = new CannedTokenStream(new Token("term1", 1, 2));
        IntervalsSource source = IntervalBuilder.AnalyzeText(new CachingTokenFilter(ts), -1, true);
        IntervalsSource expected = Intervals.Term("term1");
        AssertEquals(expected, source);
    }

    public virtual void TestOrdered()
    {
        CannedTokenStream ts = new CannedTokenStream(new Token("term1", 1, 2), new Token("term2", 3, 4), new Token("term3", 5, 6));
        IntervalsSource source = IntervalBuilder.AnalyzeText(new CachingTokenFilter(ts), -1, true);
        IntervalsSource expected = Intervals.Ordered(Intervals.Term("term1"), Intervals.Term("term2"), Intervals.Term("term3"));
        AssertEquals(expected, source);
    }

    public virtual void TestUnordered()
    {
        CannedTokenStream ts = new CannedTokenStream(new Token("term1", 1, 2), new Token("term2", 3, 4), new Token("term3", 5, 6));
        IntervalsSource source = IntervalBuilder.AnalyzeText(new CachingTokenFilter(ts), -1, false);
        IntervalsSource expected = Intervals.Unordered(Intervals.Term("term1"), Intervals.Term("term2"), Intervals.Term("term3"));
        AssertEquals(expected, source);
    }

    public virtual void TestPhrase()
    {
        CannedTokenStream ts = new CannedTokenStream(new Token("term1", 1, 2), new Token("term2", 3, 4), new Token("term3", 5, 6));
        IntervalsSource source = IntervalBuilder.AnalyzeText(new CachingTokenFilter(ts), 0, true);
        IntervalsSource expected = Intervals.Phrase(Intervals.Term("term1"), Intervals.Term("term2"), Intervals.Term("term3"));
        AssertEquals(expected, source);
    }

    public virtual void TestPhraseWithStopword()
    {
        CannedTokenStream ts = new CannedTokenStream(new Token("term1", 1, 1, 2), new Token("term3", 2, 5, 6));
        IntervalsSource source = IntervalBuilder.AnalyzeText(new CachingTokenFilter(ts), 0, true);
        IntervalsSource expected = Intervals.Phrase(Intervals.Term("term1"), Intervals.Extend(Intervals.Term("term3"), 1, 0));
        AssertEquals(expected, source);
    }

    public virtual void TestEmptyTokenStream()
    {
        CannedTokenStream ts = new CannedTokenStream();
        IntervalsSource source = IntervalBuilder.AnalyzeText(new CachingTokenFilter(ts), 0, true);
        AssertEquals(Intervals.NoIntervals("No terms in analyzed text"), source);
    }

    public virtual void TestSimpleSynonyms()
    {
        CannedTokenStream ts = new CannedTokenStream(new Token("term1", 1, 2), new Token("term2", 3, 4), new Token("term4", 0, 3, 4), new Token("term3", 5, 6));
        IntervalsSource source = IntervalBuilder.AnalyzeText(new CachingTokenFilter(ts), -1, true);
        IntervalsSource expected = Intervals.Ordered(Intervals.Term("term1"), Intervals.Or(Intervals.Term("term2"), Intervals.Term("term4")), Intervals.Term("term3"));
        AssertEquals(expected, source);
    }

    public virtual void TestSimpleSynonymsWithGap()
    {
        // term1 [] term2/term3/term4 term5
        CannedTokenStream ts = new CannedTokenStream(new Token("term1", 1, 2), new Token("term2", 2, 3, 4), new Token("term3", 0, 3, 4), new Token("term4", 0, 3, 4), new Token("term5", 5, 6));
        IntervalsSource source = IntervalBuilder.AnalyzeText(new CachingTokenFilter(ts), -1, true);
        IntervalsSource expected = Intervals.Ordered(Intervals.Term("term1"), Intervals.Extend(Intervals.Or(Intervals.Term("term2"), Intervals.Term("term3"), Intervals.Term("term4")), 1, 0), Intervals.Term("term5"));
        AssertEquals(expected, source);
    }

    public virtual void TestGraphSynonyms()
    {
        // term1 term2:2/term3 term4 term5
        CannedTokenStream ts = new CannedTokenStream(new Token("term1", 1, 2), new Token("term2", 1, 3, 4, 2), new Token("term3", 0, 3, 4), new Token("term4", 5, 6), new Token("term5", 6, 7));
        IntervalsSource source = IntervalBuilder.AnalyzeText(new CachingTokenFilter(ts), -1, true);
        IntervalsSource expected = Intervals.Ordered(Intervals.Term("term1"), Intervals.Or(Intervals.Term("term2"), Intervals.Phrase("term3", "term4")), Intervals.Term("term5"));
        AssertEquals(expected, source);
    }

    public virtual void TestGraphSynonymsWithGaps()
    {
        // term1 [] term2:4/term3 [] [] term4 term5
        CannedTokenStream ts = new CannedTokenStream(new Token("term1", 1, 2), new Token("term2", 2, 3, 4, 4), new Token("term3", 0, 3, 4), new Token("term4", 3, 5, 6), new Token("term5", 6, 7));
        IntervalsSource source = IntervalBuilder.AnalyzeText(new CachingTokenFilter(ts), -1, true);
        IntervalsSource expected = Intervals.Ordered(Intervals.Term("term1"), Intervals.Or(Intervals.Extend(Intervals.Term("term2"), 1, 0), Intervals.Phrase(Intervals.Extend(Intervals.Term("term3"), 1, 0), Intervals.Extend(Intervals.Term("term4"), 2, 0))), Intervals.Term("term5"));
        AssertEquals(expected, source);
    }

    public virtual void TestGraphTerminatesOnGap()
    {
        // term1 term2:2/term3 term4 [] term5
        CannedTokenStream ts = new CannedTokenStream(new Token("term1", 1, 2), new Token("term2", 1, 2, 3, 2), new Token("term3", 0, 2, 3), new Token("term4", 2, 3), new Token("term5", 2, 6, 7));
        IntervalsSource source = IntervalBuilder.AnalyzeText(new CachingTokenFilter(ts), -1, true);
        IntervalsSource expected = Intervals.Ordered(Intervals.Term("term1"), Intervals.Or(Intervals.Term("term2"), Intervals.Phrase("term3", "term4")), Intervals.Extend(Intervals.Term("term5"), 1, 0));
        AssertEquals(expected, source);
    }

    public virtual void TestEmptyIntervals()
    {
        CannedTokenStream ts = new CannedTokenStream();
        IntervalsSource source = IntervalBuilder.AnalyzeText(new CachingTokenFilter(ts), -1, true);
        Lucene.Store.Directory directory = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), directory);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewStringField("field", "value", Field.Store.NO));
        w.AddDocument(doc);
        w.Dispose();
        IndexReader reader = DirectoryReader.Open(directory);
        LeafReaderContext ctx = reader.Leaves()[0];
        IntervalIterator it = source.Intervals("field", ctx);
        AssertNull(it);
        reader.Dispose();
        directory.Dispose();
    }
}