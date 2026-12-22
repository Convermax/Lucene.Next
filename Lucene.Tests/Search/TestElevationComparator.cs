using Lucene.Document;
using Lucene.Index;
using Lucene.Search.Similarities;
using Lucene.Store;
using Lucene.Tests.Analysis;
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

namespace Lucene.Search;
public class TestElevationComparator : LuceneTestCase
{
    private Lucene.Store.Directory directory;
    private IndexReader reader;
    private IndexSearcher searcher;
    internal readonly Dictionary<BytesRef, int> priority = new Dictionary<BytesRef, int>();
    public override void SetUp()
    {
        base.SetUp();
        directory = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(directory, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetMergePolicy(NewLogMergePolicy(1000)).SetSimilarity(new ClassicSimilarity()));
        writer.AddDocument(Adoc(new string[] { "id", "a", "title", "ipod", "str_s", "a" }));
        writer.AddDocument(Adoc(new string[] { "id", "b", "title", "ipod ipod", "str_s", "b" }));
        writer.AddDocument(Adoc(new string[] { "id", "c", "title", "ipod ipod ipod", "str_s", "c" }));
        writer.AddDocument(Adoc(new string[] { "id", "x", "title", "boosted", "str_s", "x" }));
        writer.AddDocument(Adoc(new string[] { "id", "y", "title", "boosted boosted", "str_s", "y" }));
        writer.AddDocument(Adoc(new string[] { "id", "z", "title", "boosted boosted boosted", "str_s", "z" }));
        reader = DirectoryReader.Open(writer);
        writer.Dispose();
        searcher = NewSearcher(reader);
        searcher.SetSimilarity(new BM25Similarity());
    }

    public override void Dispose()
    {
        base.Dispose();
        reader.Dispose();
        directory.Dispose();
    }

    public virtual void TestSorting()
    {
        RunTest(false);
    }

    public virtual void TestSortingReversed()
    {
        RunTest(true);
    }

    private void RunTest(bool reversed)
    {
        BooleanQuery.Builder newq = new BooleanQuery.Builder();
        TermQuery query = new TermQuery(new Term("title", "ipod"));
        newq.Add(query, BooleanClause.Occur.SHOULD);
        newq.Add(GetElevatedQuery(new string[] { "id", "a", "id", "x" }), BooleanClause.Occur.SHOULD);
        Sort sort = new Sort(new SortField("id", new ElevationComparatorSource(priority), false), new SortField(null, SortField.Type.SCORE, reversed));
        TopDocs topDocs = searcher.Search(newq.Build(), new TopFieldCollectorManager(sort, 50, null, int.MaxValue));
        int nDocsReturned = topDocs.scoreDocs.Length;
        AssertEquals(4, nDocsReturned);
        // 0 & 3 were elevated
        AssertEquals(0, topDocs.scoreDocs[0].doc);
        AssertEquals(3, topDocs.scoreDocs[1].doc);
        if (reversed)
        {
            AssertEquals(1, topDocs.scoreDocs[2].doc);
            AssertEquals(2, topDocs.scoreDocs[3].doc);
        }
        else
        {
            AssertEquals(2, topDocs.scoreDocs[2].doc);
            AssertEquals(1, topDocs.scoreDocs[3].doc);
        } /*
     * StoredFields storedFields = searcher.storedFields();
     * for (int i = 0; i < nDocsReturned; i++) {
     *   ScoreDoc scoreDoc = topDocs.scoreDocs[i];
     *   ids[i] = scoreDoc.doc;
     *   scores[i] = scoreDoc.score;
     *   documents[i] = storedFields.document(ids[i]);
     *   System.out.println("ids[i] = " + ids[i]);
     *   System.out.println("documents[i] = " + documents[i]);
     *   System.out.println("scores[i] = " + scores[i]);
     * }
     */
    }

    private Query GetElevatedQuery(string[] vals)
    {
        BooleanQuery.Builder b = new BooleanQuery.Builder();
        int max = (vals.Length / 2) + 5;
        for (int i = 0; i < vals.Length - 1; i += 2)
        {
            b.Add(new TermQuery(new Term(vals[i], vals[i + 1])), BooleanClause.Occur.SHOULD);
            priority.Put(new BytesRef(vals[i + 1]), max--);// System.out.println(" pri doc=" + vals[i+1] + " pri=" + (1+max));
        }

        BooleanQuery q = b.Build();
        return new BoostQuery(q, 0F);
    }

    private Lucene.Document.Document Adoc(string[] vals)
    {
        Lucene.Document.Document doc = new Lucene.Document.Document();
        for (int i = 0; i < vals.Length - 2; i += 2)
        {
            doc.Add(NewTextField(vals[i], vals[i + 1], Field.Store.YES));
            if (vals[i].Equals("id"))
            {
                doc.Add(new SortedDocValuesField(vals[i], new BytesRef(vals[i + 1])));
            }
        }

        return doc;
    }
}

internal class ElevationComparatorSource : FieldComparatorSource
{
    private readonly Dictionary<BytesRef, int> priority;
    public ElevationComparatorSource(Dictionary<BytesRef, int> boosts)
    {
        this.priority = boosts;
    }

    public virtual FieldComparator NewComparator(string fieldname, int numHits, Pruning pruning, bool reversed)
    {
        return new AnonymousFieldComparator(this, numHits, fieldname);
    }

    private sealed class AnonymousLeafFieldComparator : LeafFieldComparator
    {
        public void SetBottom(int slot)
        {
            this.aclass.bottomVal = this.aclass.values[slot];
        }

        public int CompareTop(int doc)
        {
            throw new NotSupportedException();
        }

        private int DocVal(int doc)
        {
            SortedDocValues idIndex = DocValues.GetSorted(context.Reader(), this.aclass.fieldname);
            if (idIndex.Advance(doc) == doc)
            {
                BytesRef term = idIndex.LookupOrd(idIndex.OrdValue());
                int? prio = this.pclass.priority.GetValueOrDefaultNullable(term);
                return prio == null ? 0 : prio.Value;
            }
            else
            {
                return 0;
            }
        }

        public int CompareBottom(int doc)
        {
            return DocVal(doc) - this.aclass.bottomVal;
        }

        public void Copy(int slot, int doc)
        {
            this.aclass.values[slot] = DocVal(doc);
        }

        public void SetScorer(Scorable scorer)
        {
        }

        private readonly AnonymousFieldComparator aclass;
        private readonly ElevationComparatorSource pclass;
        private readonly LeafReaderContext context;
        public AnonymousLeafFieldComparator(ElevationComparatorSource pclass, AnonymousFieldComparator aclass, LeafReaderContext context)
        {
            this.aclass = aclass;
            this.pclass = pclass;
            this.context = context;
        }
    }

    private sealed class AnonymousFieldComparator : FieldComparator<int>
    {
        internal readonly int[] values;
        internal int bottomVal;
        public override LeafFieldComparator GetLeafComparator(LeafReaderContext context)
        {
            return new AnonymousLeafFieldComparator(pclass, this, context);
        }

        public override int Compare(int slot1, int slot2)
        {
            // values will be small enough that there is no overflow concern
            return values[slot2] - values[slot1];
        }

        public override int CompareValues(int first, int second)
        {
            // values will be small enough that there is no overflow concern
            return second - first;
        }

        public override void SetTopValue(int value)
        {
            throw new NotSupportedException();
        }

        public override int Value(int slot)
        {
            return values[slot];
        }

        private readonly int numHits;
        private readonly ElevationComparatorSource pclass;
        internal readonly string fieldname;

        public AnonymousFieldComparator(ElevationComparatorSource pclass, int numHits, string fieldname)
        {
            this.pclass = pclass;
            this.numHits = numHits;
            this.fieldname = fieldname;
            values = new int[numHits];
        }
    }
}