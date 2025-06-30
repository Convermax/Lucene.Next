using Lucene.Analysis;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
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
public class TestPayloadFilteredInterval : LuceneTestCase
{
    public virtual void TestPayloadFilteredInterval()
    {
        Analyzer analyzer = new AnonymousAnalyzer();
        Lucene.Store.Directory directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, NewIndexWriterConfig(analyzer).SetMaxBufferedDocs(TestUtil.NextInt(Random(), 100, 1000)).SetMergePolicy(NewLogMergePolicy()));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewTextField("field", "a sentence with words repeated words words quite often words", Field.Store.NO));
        writer.AddDocument(doc);
        IndexReader reader = writer.GetReader();
        writer.Dispose();
        IntervalsSource source = Intervals.Term("words", ((b) => b.Utf8ToString().EndsWith("5") == false));
        AssertEquals("PAYLOAD_FILTERED(words)", source.ToString());
        IntervalIterator it = source.Intervals("field", reader.Leaves()[0]);
        AssertEquals(0, it.NextDoc());
        AssertEquals(3, it.NextInterval());
        AssertEquals(6, it.NextInterval());
        AssertEquals(9, it.NextInterval());
        AssertEquals(IntervalIterator.NO_MORE_INTERVALS, it.NextInterval());
        MatchesIterator mi = source.Matches("field", reader.Leaves()[0], 0);
        AssertNotNull(mi);
        AssertTrue(mi.Next());
        AssertEquals(3, mi.StartPosition());
        AssertTrue(mi.Next());
        AssertEquals(6, mi.StartPosition());
        AssertTrue(mi.Next());
        AssertEquals(9, mi.StartPosition());
        AssertFalse(mi.Next());
        reader.Dispose();
        directory.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tok = new MockTokenizer(MockTokenizer.SIMPLE, true);
            return new TokenStreamComponents(tok, new SimplePayloadFilter(tok));
        }
    }

    public virtual void TestPayloadFilteredTermIntervalsSourceEquals()
    {
        IntervalsSource interval = Intervals.Term("test", ((payload) => true));
        IntervalsSource sameInterval = Intervals.Term("test", ((payload) => true));
        IntervalsSource differentInterval = Intervals.Term("test");
        AssertTrue(interval.Equals(sameInterval));
        AssertFalse(interval.Equals(differentInterval));
        AssertFalse(interval.Equals(null));
    }
}