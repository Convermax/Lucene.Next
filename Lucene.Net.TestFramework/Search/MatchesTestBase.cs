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

namespace Lucene.Tests.Search;
public abstract class MatchesTestBase : LuceneTestCase
{
    /// <summary>
    /// </summary>
    /// <returns>an array of documents to be indexed</returns>
    protected abstract string[] GetDocuments();
    protected IndexSearcher searcher;
    protected Lucene.Store.Directory directory;
    protected IndexReader reader = null;
    protected static readonly string FIELD_WITH_OFFSETS = "field_offsets";
    protected static readonly string FIELD_NO_OFFSETS = "field_no_offsets";
    protected static readonly string FIELD_DOCS_ONLY = "field_docs_only";
    protected static readonly string FIELD_FREQS = "field_freqs";
    protected static readonly string FIELD_POINT = "field_point";
    private static readonly FieldType OFFSETS = new FieldType(TextField.TYPE_STORED);
    static MatchesTestBase()
    {
        OFFSETS.SetIndexOptions(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS);
        MatchesTestBase2();
    }

    private static readonly FieldType DOCS = new FieldType(TextField.TYPE_STORED);
    static void MatchesTestBase2()
    {
        DOCS.SetIndexOptions(IndexOptions.DOCS);
        MatchesTestBase3();
    }

    private static readonly FieldType DOCS_AND_FREQS = new FieldType(TextField.TYPE_STORED);
    static void MatchesTestBase3()
    {
        DOCS_AND_FREQS.SetIndexOptions(IndexOptions.DOCS_AND_FREQS);
    }

    public override void TearDown()
    {
        reader.Dispose();
        directory.Dispose();
        base.TearDown();
    }

    public override void SetUp()
    {
        base.SetUp();
        directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy()));
        string[] docFields = GetDocuments();
        for (int i = 0; i < docFields.Length; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewField(FIELD_WITH_OFFSETS, docFields[i], OFFSETS));
            doc.Add(NewField(FIELD_NO_OFFSETS, docFields[i], TextField.TYPE_STORED));
            doc.Add(NewField(FIELD_DOCS_ONLY, docFields[i], DOCS));
            doc.Add(NewField(FIELD_FREQS, docFields[i], DOCS_AND_FREQS));
            doc.Add(new IntPoint(FIELD_POINT, 10));
            doc.Add(new NumericDocValuesField(FIELD_POINT, 10));
            doc.Add(new NumericDocValuesField("id", i));
            doc.Add(NewField("id", Convert.ToString(i), TextField.TYPE_STORED));
            writer.AddDocument(doc);
        }

        writer.ForceMerge(1);
        reader = writer.GetReader();
        writer.Dispose();
        searcher = NewSearcher(GetOnlyLeafReader(reader));
    }

    /// <summary>
    /// For a given query and field, check that expected matches are retrieved
    /// </summary>
    /// <param name = "q">the query</param>
    /// <param name = "field">the field to pull matches from</param>
    /// <param name = "expected">an array of arrays of ints; for each entry, the first int is the expected
    ///     docid, followed by pairs of start and end positions</param>
    protected virtual void CheckMatches(Query q, string field, int[][] expected)
    {
        Weight w = searcher.CreateWeight(searcher.Rewrite(q), ScoreMode.COMPLETE, 1);
        for (int i = 0; i < expected.Length; i++)
        {
            IList<LeafReaderContext> leafContexts = searcher.GetLeafContexts();
            LeafReaderContext ctx = leafContexts[ReaderUtil.SubIndex(expected[i][0], leafContexts)];
            int doc = expected[i][0] - ctx.docBase;
            Matches matches = w.Matches(ctx, doc);
            if (matches == null)
            {
                AssertEquals(expected[i].Length, 1);
                continue;
            }

            MatchesIterator it = matches.GetMatches(field);
            if (expected[i].Length == 1)
            {
                AssertNull(it);
                continue;
            }

            CheckFieldMatches(it, expected[i]);
            // test multiple calls
            CheckFieldMatches(matches.GetMatches(field), expected[i]);
        }
    }

    /// <summary>
    /// For a given query and field, check that the expected numbers of query labels were found
    /// </summary>
    /// <param name = "q">the query</param>
    /// <param name = "field">the field to pull matches from</param>
    /// <param name = "expected">an array of expected label counts, one entry per document</param>
    protected virtual void CheckLabelCount(Query q, string field, int[] expected)
    {
        Weight w = searcher.CreateWeight(searcher.Rewrite(q), ScoreMode.COMPLETE, 1);
        for (int i = 0; i < expected.Length; i++)
        {
            IList<LeafReaderContext> leafContexts = searcher.GetLeafContexts();
            LeafReaderContext ctx = leafContexts[ReaderUtil.SubIndex(i, leafContexts)];
            int doc = i - ctx.docBase;
            Matches matches = w.Matches(ctx, doc);
            if (matches == null)
            {
                AssertEquals("Expected to get matches on document " + i, 0, expected[i]);
                continue;
            }

            MatchesIterator it = matches.GetMatches(field);
            if (expected[i] == 0)
            {
                AssertNull(it);
                continue;
            }
            else
            {
                AssertNotNull(it);
            }

            IdentityHashMap<Query, int> labels = new IdentityHashMap<Query, int>();
            while (it.Next())
            {
                labels.Put(it.GetQuery(), 1);
            }

            AssertEquals(expected[i], labels.Count);
        }
    }

    /// <summary>
    /// Given a MatchesIterator, check that it has the expected set of start and end positions
    /// </summary>
    /// <param name = "it">an iterator</param>
    /// <param name = "expected">an array of expected start and end pairs and start and end offsets; the entry
    ///     at position 0 is ignored</param>
    protected virtual void CheckFieldMatches(MatchesIterator it, int[] expected)
    {
        int pos = 1;
        while (it.Next())
        {
            // System.out.println(expected[i][pos] + "->" + expected[i][pos + 1] + "[" + expected[i][pos +
            // 2] + "->" + expected[i][pos + 3] + "]");
            AssertEquals("Wrong start position", expected[pos], it.StartPosition());
            AssertEquals("Wrong end position", expected[pos + 1], it.EndPosition());
            AssertEquals("Wrong start offset", expected[pos + 2], it.StartOffset());
            AssertEquals("Wrong end offset", expected[pos + 3], it.EndOffset());
            pos += 4;
        }

        AssertEquals(expected.Length, pos);
    }

    /// <summary>
    /// Given a query and field, check that matches are returned from expected documents and that they
    /// return -1 for start and end positions
    /// </summary>
    /// <param name = "q">the query</param>
    /// <param name = "field">the field to pull matches from</param>
    /// <param name = "expected">an array of booleans indicating if matches are expected from each document</param>
    protected virtual void CheckNoPositionsMatches(Query q, string field, bool[] expected)
    {
        Weight w = searcher.CreateWeight(searcher.Rewrite(q), ScoreMode.COMPLETE, 1);
        for (int i = 0; i < expected.Length; i++)
        {
            IList<LeafReaderContext> leafContexts = searcher.GetLeafContexts();
            LeafReaderContext ctx = leafContexts[ReaderUtil.SubIndex(i, leafContexts)];
            int doc = i - ctx.docBase;
            Matches matches = w.Matches(ctx, doc);
            if (expected[i])
            {
                MatchesIterator mi = matches.GetMatches(field);
                AssertTrue(mi.Next());
                AssertEquals(-1, mi.StartPosition());
                while (mi.Next())
                {
                    AssertEquals(-1, mi.StartPosition());
                }
            }
            else
            {
                AssertNull(matches);
            }
        }
    }

    /// <summary>
    /// Given a query, check that matches contain the expected NamedQuery wrapper names
    /// </summary>
    /// <param name = "q">the query</param>
    /// <param name = "expectedNames">an array of arrays of Strings; for each document, an array of expected
    ///     query names that match</param>
    protected virtual void CheckSubMatches(Query q, string[][] expectedNames)
    {
        Weight w = searcher.CreateWeight(searcher.Rewrite(q), ScoreMode.COMPLETE_NO_SCORES, 1);
        for (int i = 0; i < expectedNames.Length; i++)
        {
            IList<LeafReaderContext> leafContexts = searcher.GetLeafContexts();
            LeafReaderContext ctx = leafContexts[ReaderUtil.SubIndex(i, leafContexts)];
            int doc = i - ctx.docBase;
            Matches matches = w.Matches(ctx, doc);
            if (matches == null)
            {
                AssertEquals("Expected to get no matches on document " + i, 0, expectedNames[i].Length);
                continue;
            }

            HashSet<string> expectedQueries = new HashSet<string>(DummyArrays.AsList(expectedNames[i]));
            HashSet<string> actualQueries = NamedMatches.FindNamedMatches(matches).Stream().Map(v=>v.GetName()).Collect(Collectors.ToSet<string>());
            HashSet<string> unexpected = new HashSet<string>(actualQueries);
            unexpected.RemoveAll(expectedQueries);
            AssertEquals("Unexpected matching leaf queries: " + unexpected, 0, unexpected.Count);
            HashSet<string> missing = new HashSet<string>(expectedQueries);
            missing.RemoveAll(actualQueries);
            AssertEquals("Missing matching leaf queries: " + missing, 0, missing.Count);
        }
    }

    /// <summary>
    /// Assert that query matches from a field are all leaf matches and do not contain sub matches
    /// </summary>
    /// <param name = "q">the query</param>
    /// <param name = "field">the field</param>
    protected virtual void AssertIsLeafMatch(Query q, string field)
    {
        Weight w = searcher.CreateWeight(searcher.Rewrite(q), ScoreMode.COMPLETE, 1);
        for (int i = 0; i < searcher.GetIndexReader().MaxDoc(); i++)
        {
            IList<LeafReaderContext> leafContexts = searcher.GetLeafContexts();
            LeafReaderContext ctx = leafContexts[ReaderUtil.SubIndex(i, leafContexts)];
            int doc = i - ctx.docBase;
            Matches matches = w.Matches(ctx, doc);
            if (matches == null)
            {
                return;
            }

            MatchesIterator mi = matches.GetMatches(field);
            if (mi == null)
            {
                return;
            }

            while (mi.Next())
            {
                AssertNull(mi.GetSubMatches());
            }
        }
    }

    /// <summary>
    /// For a query and field, check that each document's submatches conform to an expected TermMatch
    /// </summary>
    /// <param name = "q">the query</param>
    /// <param name = "field">the field to pull matches for</param>
    /// <param name = "expected">an array per doc of arrays per match of an array of expected submatches</param>
    protected virtual void CheckTermMatches(Query q, string field, TermMatch[][][] expected)
    {
        Weight w = searcher.CreateWeight(searcher.Rewrite(q), ScoreMode.COMPLETE, 1);
        for (int i = 0; i < expected.Length; i++)
        {
            IList<LeafReaderContext> leafContexts = searcher.GetLeafContexts();
            LeafReaderContext ctx = leafContexts[ReaderUtil.SubIndex(i, leafContexts)];
            int doc = i - ctx.docBase;
            Matches matches = w.Matches(ctx, doc);
            if (matches == null)
            {
                AssertEquals(expected[i].Length, 0);
                continue;
            }

            MatchesIterator it = matches.GetMatches(field);
            if (expected[i].Length == 0)
            {
                AssertNull(it);
                continue;
            }

            CheckTerms(expected[i], it);
        }
    }

    private void CheckTerms(TermMatch[][] expected, MatchesIterator it)
    {
        int upTo = 0;
        while (it.Next())
        {
            HashSet<TermMatch> expectedMatches = new HashSet<TermMatch>(DummyArrays.AsList(expected[upTo]));
            MatchesIterator submatches = it.GetSubMatches();
            while (submatches.Next())
            {
                TermMatch tm = new TermMatch(submatches.StartPosition(), submatches.StartOffset(), submatches.EndOffset());
                if (expectedMatches.Remove(tm) == false)
                {
                    Fail("Unexpected term match: " + tm);
                }
            }

            if (expectedMatches.Count != 0)
            {
                Fail("Missing term matches: " + expectedMatches.Stream().Map(v=>v.ToString()).Collect(Collectors.Joining(", ")));
            }

            upTo++;
        }

        if (upTo < expected.Length - 1)
        {
            Fail("Missing expected match");
        }
    }

    /// <summary>
    /// Encapsulates a term position, start and end offset
    /// </summary>
    protected class TermMatch
    {
        /// <summary>
        /// The position
        /// </summary>
        public readonly int position;
        /// <summary>
        /// The start offset
        /// </summary>
        public readonly int startOffset;
        /// <summary>
        /// The end offset
        /// </summary>
        public readonly int endOffset;
        /// <summary>
        /// Create a new TermMatch
        /// </summary>
        public TermMatch(int position, int startOffset, int endOffset)
        {
            this.position = position;
            this.startOffset = startOffset;
            this.endOffset = endOffset;
        }

        public override bool Equals(object o)
        {
            if (this == o)
                return true;
            if (o == null || GetType() != o.GetType())
                return false;
            TermMatch termMatch = (TermMatch)(o);
            return position == termMatch.position && startOffset == termMatch.startOffset && endOffset == termMatch.endOffset;
        }

        public override int GetHashCode()
        {
            return Objects.Hash(position, startOffset, endOffset);
        }

        public override string ToString()
        {
            return position + "[" + startOffset + "->" + endOffset + "]";
        }
    }
}