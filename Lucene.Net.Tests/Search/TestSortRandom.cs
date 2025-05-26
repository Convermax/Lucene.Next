using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Search;
public class TestSortRandom : LuceneTestCase
{
    public virtual void TestRandomStringSort()
    {
        TestRandomStringSort(SortField.Type.STRING);
    }

    private void TestRandomStringSort(SortField.Type type)
    {
        Random random = new Random(Random().NextLong());
        int NUM_DOCS = AtLeast(100);
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(random, dir);
        bool allowDups = random.NextBoolean();
        HashSet<string> seen = new HashSet();
        int maxLength = TestUtil.NextInt(random, 5, 100);
        if (VERBOSE)
        {
            System.@out.Println("TEST: NUM_DOCS=" + NUM_DOCS + " maxLength=" + maxLength + " allowDups=" + allowDups);
        }

        int numDocs = 0;
        IList<BytesRef> docValues = new List();
        // TODO: deletions
        while (numDocs < NUM_DOCS)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            // 10% of the time, the document is missing the value:
            BytesRef br;
            if (Random().NextInt(10) != 7)
            {
                string s;
                if (random.NextBoolean())
                {
                    s = TestUtil.RandomSimpleString(random, maxLength);
                }
                else
                {
                    s = TestUtil.RandomUnicodeString(random, maxLength);
                }

                if (!allowDups)
                {
                    if (seen.Contains(s))
                    {
                        continue;
                    }

                    seen.Add(s);
                }

                if (VERBOSE)
                {
                    System.@out.Println("  " + numDocs + ": s=" + s);
                }

                br = new BytesRef(s);
                doc.Add(new SortedDocValuesField("stringdv", br));
                docValues.Add(br);
            }
            else
            {
                br = null;
                if (VERBOSE)
                {
                    System.@out.Println("  " + numDocs + ": <missing>");
                }

                docValues.Add(null);
            }

            doc.Add(new NumericDocValuesField("id", numDocs));
            doc.Add(new StoredField("id", numDocs));
            writer.AddDocument(doc);
            numDocs++;
            if (random.NextInt(40) == 17)
            {
                // force flush
                writer.GetReader().Dispose();
            }
        }

        IndexReader r = writer.GetReader();
        writer.Dispose();
        if (VERBOSE)
        {
            System.@out.Println("  reader=" + r);
        }

        IndexSearcher s = NewSearcher(r, false);
        int ITERS = AtLeast(100);
        for (int iter = 0; iter < ITERS; iter++)
        {
            bool reverse = random.NextBoolean();
            TopFieldDocs hits;
            SortField sf;
            bool sortMissingLast;
            sf = new SortField("stringdv", type, reverse);
            sortMissingLast = Random().NextBoolean();
            if (sortMissingLast)
            {
                sf.SetMissingValue(SortField.STRING_LAST);
            }

            Sort sort;
            if (random.NextBoolean())
            {
                sort = new Sort(sf);
            }
            else
            {
                sort = new Sort(sf, SortField.FIELD_DOC);
            }

            int hitCount = TestUtil.NextInt(random, 1, r.MaxDoc() + 20);
            RandomQuery f = new RandomQuery(random.NextLong(), random.NextFloat(), docValues);
            hits = s.Search(f, hitCount, sort, false);
            if (VERBOSE)
            {
                System.@out.Println("\nTEST: iter=" + iter + " " + hits.totalHits + " hits; topN=" + hitCount + "; reverse=" + reverse + "; sortMissingLast=" + sortMissingLast + " sort=" + sort);
            }

            // Compute expected results:
            Collections.Sort(f.matchValues, new AnonymousIComparer());
            if (reverse)
            {
                Collections.Reverse(f.matchValues);
            }

            IList<BytesRef> expected = f.matchValues;
            if (VERBOSE)
            {
                System.@out.Println("  expected:");
                for (int idx = 0; idx < expected.Count; idx++)
                {
                    BytesRef br = expected[idx];
                    System.@out.Println("    " + idx + ": " + (br == null ? "<missing>" : br.Utf8ToString()));
                    if (idx == hitCount - 1)
                    {
                        break;
                    }
                }
            }

            if (VERBOSE)
            {
                System.@out.Println("  actual:");
                StoredFields storedFields = s.StoredFields();
                for (int hitIDX = 0; hitIDX < hits.scoreDocs.Length; hitIDX++)
                {
                    FieldDoc fd = (FieldDoc)(hits.scoreDocs[hitIDX]);
                    BytesRef br = (BytesRef)(fd.fields[0]);
                    System.@out.Println("    " + hitIDX + ": " + (br == null ? "<missing>" : br.Utf8ToString()) + " id=" + storedFields.Document(fd.doc)["id"]);
                }
            }

            for (int hitIDX = 0; hitIDX < hits.scoreDocs.Length; hitIDX++)
            {
                FieldDoc fd = (FieldDoc)(hits.scoreDocs[hitIDX]);
                BytesRef br = expected[hitIDX];
                BytesRef br2 = (BytesRef)(fd.fields[0]);
                AssertEquals(br, br2);
            }
        }

        r.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousIComparer : IComparer<BytesRef>
    {
        public int Compare(BytesRef a, BytesRef b)
        {
            if (a == null)
            {
                if (b == null)
                {
                    return 0;
                }

                if (sortMissingLast)
                {
                    return 1;
                }
                else
                {
                    return -1;
                }
            }
            else if (b == null)
            {
                if (sortMissingLast)
                {
                    return -1;
                }
                else
                {
                    return 1;
                }
            }
            else
            {
                return a.CompareTo(b);
            }
        }
    }

    private class RandomQuery : Query
    {
        private readonly long seed;
        private float density;
        private readonly IList<BytesRef> docValues;
        public readonly IList<BytesRef> matchValues = Collections.SynchronizedList(new List<BytesRef>());
        private readonly Dictionary<LeafReaderContext, FixedBitSet> bitsets = new ConcurrentDictionary();
        // density should be 0.0 ... 1.0
        public RandomQuery(long seed, float density, IList<BytesRef> docValues)
        {
            this.seed = seed;
            this.density = density;
            this.docValues = docValues;
        }

        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            return new AnonymousConstantScoreWeight(this, boost, this, scoreMode);
        }

        private sealed class AnonymousConstantScoreWeight : ConstantScoreWeight
        {
            public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
            {
                FixedBitSet bits = this.pclass.bitsets.ComputeIfAbsent(context, ((ctx) =>
                {
                    Random random = new Random(context.docBase ^ seed);
                    int maxDoc = context.Reader().MaxDoc();
                    try
                    {
                        NumericDocValues idSource = DocValues.GetNumeric(context.Reader(), "id");
                        AssertNotNull(idSource);
                        FixedBitSet bitset = new FixedBitSet(maxDoc);
                        for (int docID = 0; docID < maxDoc; docID++)
                        {
                            AssertEquals(docID, idSource.NextDoc());
                            if (random.NextFloat() <= density)
                            {
                                bitset.Set(docID);
                                // System.out.println("  acc id=" + idSource.getInt(docID) + " docID=" +
                                // docID);
                                matchValues.Add(docValues[(int)(idSource.LongValue())]);
                            }
                        }

                        return bitset;
                    }
                    catch (System.IO.IOException e)
                    {
                        throw new System.IO.IOException(e);
                    }
                }));
                // The bitset is built for the whole segment, the first time each leaf is seen. Every
                // partition iterates through its own set of doc ids, using a separate iterator backed by
                // the shared bitset.
                var scorer = new ConstantScoreScorer(Score(), scoreMode, new BitSetIterator(bits, bits.ApproximateCardinality()));
                return new DefaultScorerSupplier(scorer);
            }

            public override bool IsCacheable(LeafReaderContext ctx)
            {
                return false;
            }

            private readonly Org.Apache.Lucene.Search.Query query;
            private readonly float boost;
            private readonly RandomQuery pclass;
            private readonly ScoreMode scoreMode;
            public AnonymousConstantScoreWeight(Org.Apache.Lucene.Search.Query query, float boost, RandomQuery pclass, ScoreMode scoreMode) : base(query, boost)
            {
                this.boost = boost;
                this.pclass = pclass;
                this.scoreMode = scoreMode;
            }
        }

        public override void Visit(QueryVisitor visitor)
        {
        }

        public override string ToString(string field)
        {
            return "RandomFilter(density=" + density + ")";
        }

        public override bool Equals(object other)
        {
            return SameClassAs(other) && EqualsTo(GetType().Cast(other));
        }

        private bool EqualsTo(RandomQuery other)
        {
            return seed == other.seed && docValues == other.docValues;
        }

        public override int GetHashCode()
        {
            int h = Objects.Hash(seed, density);
            h = 31 * h + System.IdentityHashCode(docValues);
            h = 31 * h + ClassHash();
            return h;
        }
    }
}