using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Lucene.Codecs;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Search.Similarities;
using Lucene.Tests.Analysis;
using Lucene.Tests.Codecs.Asserting;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search.Join;

public class TestBlockJoin : LuceneTestCase
{
    // One resume...
    private Document MakeResume(string name, string country)
    {
        Document resume = new Document();
        resume.Add(NewStringField("docType", "resume", Field.Store.No));
        resume.Add(NewStringField("name", name, Field.Store.Yes));
        resume.Add(NewStringField("country", country, Field.Store.No));
        return resume;
    }

    // ... has multiple jobs
    private Document MakeJob(string skill, int year)
    {
        Document job = new Document();
        job.Add(NewStringField("skill", skill, Field.Store.Yes));
        job.Add(new IntPoint("year", year));
        job.Add(new StoredField("year", year));
        return job;
    }

    // ... has multiple qualifications
    private Document MakeQualification(string qualification, int year)
    {
        Document job = new Document();
        job.Add(NewStringField("qualification", qualification, Field.Store.Yes));
        job.Add(new IntPoint("year", year));
        job.Add(new StoredField("year", year));
        return job;
    }

    private Document MakeVector(string vectorField, string parentOfChild, float[] value)
    {
        Document vectorDoc = new Document();
        vectorDoc.Add(new KnnFloatVectorField(vectorField, value));
        vectorDoc.Add(NewStringField("my_parent_id", parentOfChild, Field.Store.Yes));
        return vectorDoc;
    }

    private Document MakeParent(string parentId)
    {
        Document parent = new Document();
        parent.Add(NewStringField("docType", "_parent", Field.Store.No));
        parent.Add(NewStringField("parent_id", parentId, Field.Store.Yes));
        return parent;
    }

    public virtual void TestEmptyChildFilter()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig config = new IndexWriterConfig(new MockAnalyzer(Random()));
        config.MergePolicy = NoMergePolicy.Instance;
        // we don't want to merge - since we rely on certain segment setup
        IndexWriter w = new IndexWriter(dir, config);
        IList<Document> docs = new List<Document>();

        docs.Add(MakeJob("java", 2007));
        docs.Add(MakeJob("python", 2010));
        docs.Add(MakeResume("Lisa", "United Kingdom"));
        w.AddDocuments(docs);

        docs.Clear();
        docs.Add(MakeJob("ruby", 2005));
        docs.Add(MakeJob("java", 2006));
        docs.Add(MakeResume("Frank", "United States"));
        w.AddDocuments(docs);
        w.Commit();

        IndexReader r = DirectoryReader.Open(w);
        w.Dispose();
        IndexSearcher s = NewSearcher(r);
        IBitSetProducer parentsFilter = new QueryBitSetProducer(new TermQuery(new Term("docType", "resume")));
        CheckJoinIndex.Check(r, parentsFilter);

        BooleanQuery.Builder childQuery = new BooleanQuery.Builder();
        childQuery.Add(new BooleanClause(new TermQuery(new Term("skill", "java")), Occur.Must));
        childQuery.Add(new BooleanClause(IntPoint.NewRangeQuery("year", 2006, 2011), Occur.Must));

        ToParentBlockJoinQuery childJoinQuery = new ToParentBlockJoinQuery(childQuery.Build(), parentsFilter, ScoreMode.Avg);

        BooleanQuery.Builder fullQuery = new BooleanQuery.Builder();
        fullQuery.Add(new BooleanClause(childJoinQuery, Occur.Must));
        fullQuery.Add(new BooleanClause(MatchAllDocsQuery.Instance, Occur.Must));
        TopDocs topDocs = s.Search(fullQuery.Build(), 2);
        AssertEquals(2, topDocs.TotalHits.Value);
        AssertEquals(AsSet("Lisa", "Frank"), AsSet(s.GetStoredFields().GetDocument(topDocs.ScoreDocs[0].Doc).Get("name"), s.GetStoredFields().GetDocument(topDocs.ScoreDocs[1].Doc).Get("name")));

        ParentChildrenBlockJoinQuery childrenQuery = new ParentChildrenBlockJoinQuery(parentsFilter, childQuery.Build(), topDocs.ScoreDocs[0].Doc);
        TopDocs matchingChildren = s.Search(childrenQuery, 1);
        AssertEquals(1, matchingChildren.TotalHits.Value);
        AssertEquals("java", s.GetStoredFields().GetDocument(matchingChildren.ScoreDocs[0].Doc).Get("skill"));

        childrenQuery = new ParentChildrenBlockJoinQuery(parentsFilter, childQuery.Build(), topDocs.ScoreDocs[1].Doc);
        matchingChildren = s.Search(childrenQuery, 1);
        AssertEquals(1, matchingChildren.TotalHits.Value);
        AssertEquals("java", s.GetStoredFields().GetDocument(matchingChildren.ScoreDocs[0].Doc).Get("skill"));

        r.Dispose();
        dir.Dispose();
    }

    // You must use ToParentBlockJoinSearcher if you want to do BQ SHOULD queries:
    public virtual void TestBQShouldJoinedChild()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig wIwc = NewIndexWriterConfig();
        wIwc.MergePolicy = NewMergePolicy(Random(), false);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, wIwc);
        IList<Document> docs = new List<Document>();

        docs.Add(MakeJob("java", 2007));
        docs.Add(MakeJob("python", 2010));
        docs.Add(MakeResume("Lisa", "United Kingdom"));
        w.AddDocuments(docs);

        docs.Clear();
        docs.Add(MakeJob("ruby", 2005));
        docs.Add(MakeJob("java", 2006));
        docs.Add(MakeResume("Frank", "United States"));
        w.AddDocuments(docs);

        IndexReader r = w.GetReader();
        w.Dispose();
        IndexSearcher s = NewSearcher(r, false);
        // IndexSearcher s = new IndexSearcher(r);

        // Create a filter that defines "parent" documents in the index - in this case resumes
        IBitSetProducer parentsFilter = new QueryBitSetProducer(new TermQuery(new Term("docType", "resume")));
        CheckJoinIndex.Check(r, parentsFilter);

        // Define child document criteria (finds an example of relevant work experience)
        BooleanQuery.Builder childQuery = new BooleanQuery.Builder();
        childQuery.Add(new BooleanClause(new TermQuery(new Term("skill", "java")), Occur.Must));
        childQuery.Add(new BooleanClause(IntPoint.NewRangeQuery("year", 2006, 2011), Occur.Must));

        // Define parent document criteria (find a resident in the UK)
        Query parentQuery = new TermQuery(new Term("country", "United Kingdom"));

        // Wrap the child document query to 'join' any matches
        // up to corresponding parent:
        ToParentBlockJoinQuery childJoinQuery = new ToParentBlockJoinQuery(childQuery.Build(), parentsFilter, ScoreMode.Avg);

        // Combine the parent and nested child queries into a single query for a candidate
        BooleanQuery.Builder fullQuery = new BooleanQuery.Builder();
        fullQuery.Add(new BooleanClause(parentQuery, Occur.Should));
        fullQuery.Add(new BooleanClause(childJoinQuery, Occur.Should));
        TopDocs topDocs = s.Search(fullQuery.Build(), 2);
        AssertEquals(2, topDocs.TotalHits.Value);
        AssertEquals(AsSet("Lisa", "Frank"), AsSet(s.GetStoredFields().GetDocument(topDocs.ScoreDocs[0].Doc).Get("name"), s.GetStoredFields().GetDocument(topDocs.ScoreDocs[1].Doc).Get("name")));

        ParentChildrenBlockJoinQuery childrenQuery = new ParentChildrenBlockJoinQuery(parentsFilter, childQuery.Build(), topDocs.ScoreDocs[0].Doc);
        TopDocs matchingChildren = s.Search(childrenQuery, 1);
        AssertEquals(1, matchingChildren.TotalHits.Value);
        AssertEquals("java", s.GetStoredFields().GetDocument(matchingChildren.ScoreDocs[0].Doc).Get("skill"));

        childrenQuery = new ParentChildrenBlockJoinQuery(parentsFilter, childQuery.Build(), topDocs.ScoreDocs[1].Doc);
        matchingChildren = s.Search(childrenQuery, 1);
        AssertEquals(1, matchingChildren.TotalHits.Value);
        AssertEquals("java", s.GetStoredFields().GetDocument(matchingChildren.ScoreDocs[0].Doc).Get("skill"));

        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestSimpleKnn()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.Codec = new AnonymousAssertingCodec();
        iwc.MergePolicy = NewMergePolicy(Random(), false);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        IList<Document> docs = new List<Document>();

        docs.Add(MakeVector("vector", "parent1", new float[] { 1F, 2F, 3F }));
        docs.Add(MakeVector("vector", "parent1", new float[] { 3F, 3F, 3F }));
        docs.Add(MakeParent("parent1"));
        w.AddDocuments(docs);

        docs.Clear();
        docs.Add(MakeVector("vector", "parent2", new float[] { 0F, 0F, 1F }));
        docs.Add(MakeVector("vector", "parent2", new float[] { 1F, 1F, 1F }));
        docs.Add(MakeParent("parent2"));
        w.AddDocuments(docs);

        IndexReader r = w.GetReader();
        w.Dispose();
        IndexSearcher s = NewSearcher(r, false);

        // Create a filter that defines "parent" documents in the index
        IBitSetProducer parentsFilter = new QueryBitSetProducer(new TermQuery(new Term("docType", "_parent")));
        CheckJoinIndex.Check(r, parentsFilter);

        DiversifyingChildrenFloatKnnVectorQuery childKnnJoin = new DiversifyingChildrenFloatKnnVectorQuery("vector", new float[] { 4F, 4F, 4F }, null, 3, parentsFilter);

        TopDocs topDocs = s.Search(childKnnJoin, 5);
        AssertEquals(2, topDocs.TotalHits.Value);
        Document childDoc = s.GetStoredFields().GetDocument(topDocs.ScoreDocs[0].Doc);
        AssertEquals("parent1", childDoc.Get("my_parent_id"));
        AssertEquals(topDocs.ScoreDocs[0].Score, VectorSimilarityFunction.Euclidean.Compare(new float[] { 4F, 4F, 4F }, new float[] { 3F, 3F, 3F }), 1e-7);
        childDoc = s.GetStoredFields().GetDocument(topDocs.ScoreDocs[1].Doc);
        AssertEquals("parent2", childDoc.Get("my_parent_id"));
        r.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousAssertingCodec() : AssertingCodec
    {
        public override KnnVectorsFormat GetKnnVectorsFormatForField(string field)
        {
            return TestUtil.GetDefaultKnnVectorsFormat();
        }
    }

    public virtual void TestSimple()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig wIwc = NewIndexWriterConfig();
        wIwc.MergePolicy = NewMergePolicy(Random(), false);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, wIwc);
        IList<Document> docs = new List<Document>();

        docs.Add(MakeJob("java", 2007));
        docs.Add(MakeJob("python", 2010));
        docs.Add(MakeResume("Lisa", "United Kingdom"));
        w.AddDocuments(docs);

        docs.Clear();
        docs.Add(MakeJob("ruby", 2005));
        docs.Add(MakeJob("java", 2006));
        docs.Add(MakeResume("Frank", "United States"));
        w.AddDocuments(docs);

        IndexReader r = w.GetReader();
        w.Dispose();
        IndexSearcher s = NewSearcher(r, false);

        // Create a filter that defines "parent" documents in the index - in this case resumes
        IBitSetProducer parentsFilter = new QueryBitSetProducer(new TermQuery(new Term("docType", "resume")));
        CheckJoinIndex.Check(r, parentsFilter);

        // Define child document criteria (finds an example of relevant work experience)
        BooleanQuery.Builder childQuery = new BooleanQuery.Builder();
        childQuery.Add(new BooleanClause(new TermQuery(new Term("skill", "java")), Occur.Must));
        childQuery.Add(new BooleanClause(IntPoint.NewRangeQuery("year", 2006, 2011), Occur.Must));

        // Define parent document criteria (find a resident in the UK)
        Query parentQuery = new TermQuery(new Term("country", "United Kingdom"));

        // Wrap the child document query to 'join' any matches
        // up to corresponding parent:
        ToParentBlockJoinQuery childJoinQuery = new ToParentBlockJoinQuery(childQuery.Build(), parentsFilter, ScoreMode.Avg);

        // Combine the parent and nested child queries into a single query for a candidate
        BooleanQuery.Builder fullQuery = new BooleanQuery.Builder();
        fullQuery.Add(new BooleanClause(parentQuery, Occur.Must));
        fullQuery.Add(new BooleanClause(childJoinQuery, Occur.Must));

        CheckHits.CheckHitCollector(Random(), fullQuery.Build(), "country", s, new int[] { 2 });

        TopDocs topDocs = s.Search(fullQuery.Build(), 1);
        // assertEquals(1, results.totalHitCount);
        AssertEquals(1, topDocs.TotalHits.Value);
        Document parentDoc = s.GetStoredFields().GetDocument(topDocs.ScoreDocs[0].Doc);
        AssertEquals("Lisa", parentDoc.Get("name"));

        ParentChildrenBlockJoinQuery childrenQuery = new ParentChildrenBlockJoinQuery(parentsFilter, childQuery.Build(), topDocs.ScoreDocs[0].Doc);
        TopDocs matchingChildren = s.Search(childrenQuery, 1);
        AssertEquals(1, matchingChildren.TotalHits.Value);
        AssertEquals("java", s.GetStoredFields().GetDocument(matchingChildren.ScoreDocs[0].Doc).Get("skill"));

        // System.out.println("TEST: now test up");

        // Now join "up" (map parent hits to child docs) instead...:
        ToChildBlockJoinQuery parentJoinQuery = new ToChildBlockJoinQuery(parentQuery, parentsFilter);
        BooleanQuery.Builder fullChildQuery = new BooleanQuery.Builder();
        fullChildQuery.Add(new BooleanClause(parentJoinQuery, Occur.Must));
        fullChildQuery.Add(new BooleanClause(childQuery.Build(), Occur.Must));

        // System.out.println("FULL: " + fullChildQuery);
        TopDocs hits = s.Search(fullChildQuery.Build(), 10);
        AssertEquals(1, hits.TotalHits.Value);
        Document childDoc = s.GetStoredFields().GetDocument(hits.ScoreDocs[0].Doc);
        // System.out.println("CHILD = " + childDoc + " docID=" + hits.scoreDocs[0].doc);
        AssertEquals("java", childDoc.Get("skill"));
        AssertEquals(2007, childDoc.GetField("year").NumericValue);
        AssertEquals("Lisa", GetParentDoc(r, parentsFilter, hits.ScoreDocs[0].Doc).Get("name"));

        // Test with filter on child docs:
        fullChildQuery.Add(new TermQuery(new Term("skill", "foosball")), Occur.Filter);
        AssertEquals(0, s.Count(fullChildQuery.Build()));

        r.Dispose();
        dir.Dispose();
    }

    protected virtual Query Skill(string skill)
    {
        return new TermQuery(new Term("skill", skill));
    }

    public virtual void TestSimpleFilter()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig wIwc = NewIndexWriterConfig();
        wIwc.MergePolicy = NewMergePolicy(Random(), false);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, wIwc);
        IList<Document> docs = new List<Document>();
        docs.Add(MakeJob("java", 2007));
        docs.Add(MakeJob("python", 2010));
        Collections.Shuffle(docs, Random());
        docs.Add(MakeResume("Lisa", "United Kingdom"));
        IList<Document> docs2 = new List<Document>();
        docs2.Add(MakeJob("ruby", 2005));
        docs2.Add(MakeJob("java", 2006));
        Collections.Shuffle(docs2, Random());
        docs2.Add(MakeResume("Frank", "United States"));

        AddSkillless(w);
        bool turn = Random().NextBoolean();
        w.AddDocuments(turn ? docs : docs2);

        AddSkillless(w);

        w.AddDocuments(!turn ? docs : docs2);

        AddSkillless(w);

        IndexReader r = w.GetReader();
        w.Dispose();
        IndexSearcher s = NewSearcher(r, false);

        // Create a filter that defines "parent" documents in the index - in this case resumes
        IBitSetProducer parentsFilter = new QueryBitSetProducer(new TermQuery(new Term("docType", "resume")));
        CheckJoinIndex.Check(r, parentsFilter);

        // Define child document criteria (finds an example of relevant work experience)
        BooleanQuery.Builder childQuery = new BooleanQuery.Builder();
        childQuery.Add(new BooleanClause(new TermQuery(new Term("skill", "java")), Occur.Must));
        childQuery.Add(new BooleanClause(IntPoint.NewRangeQuery("year", 2006, 2011), Occur.Must));

        // Define parent document criteria (find a resident in the UK)
        Query parentQuery = new TermQuery(new Term("country", "United Kingdom"));

        // Wrap the child document query to 'join' any matches
        // up to corresponding parent:
        ToParentBlockJoinQuery childJoinQuery = new ToParentBlockJoinQuery(childQuery.Build(), parentsFilter, ScoreMode.Avg);

        AssertEquals("no filter - both passed", 2, s.Count(childJoinQuery));

        Query query = new BooleanQuery.Builder().Add(childJoinQuery, Occur.Must).Add(new TermQuery(new Term("docType", "resume")), Occur.Filter).Build();
        AssertEquals("dummy filter passes everyone ", 2, s.Count(query));
        query = new BooleanQuery.Builder().Add(childJoinQuery, Occur.Must).Add(new TermQuery(new Term("docType", "resume")), Occur.Filter).Build();
        AssertEquals("dummy filter passes everyone ", 2, s.Count(query));

        // not found test
        query = new BooleanQuery.Builder().Add(childJoinQuery, Occur.Must).Add(new TermQuery(new Term("country", "Oz")), Occur.Filter).Build();
        AssertEquals("noone live there", 0, s.Count(query));

        // apply the UK filter by the searcher
        query = new BooleanQuery.Builder().Add(childJoinQuery, Occur.Must).Add(parentQuery, Occur.Filter).Build();
        TopDocs ukOnly = s.Search(query, 1);
        AssertEquals("has filter - single passed", 1, ukOnly.TotalHits.Value);
        AssertEquals("Lisa", r.GetStoredFields().GetDocument(ukOnly.ScoreDocs[0].Doc).Get("name"));

        query = new BooleanQuery.Builder().Add(childJoinQuery, Occur.Must).Add(new TermQuery(new Term("country", "United States")), Occur.Filter).Build();
        // looking for US candidates
        TopDocs usThen = s.Search(query, 1);
        AssertEquals("has filter - single passed", 1, usThen.TotalHits.Value);
        AssertEquals("Frank", r.GetStoredFields().GetDocument(usThen.ScoreDocs[0].Doc).Get("name"));

        TermQuery us = new TermQuery(new Term("country", "United States"));
        AssertEquals("@ US we have java and ruby", 2, s.Count(new ToChildBlockJoinQuery(us, parentsFilter)));

        query = new BooleanQuery.Builder().Add(new ToChildBlockJoinQuery(us, parentsFilter), Occur.Must).Add(Skill("java"), Occur.Filter).Build();
        AssertEquals("java skills in US", 1, s.Count(query));

        BooleanQuery.Builder rubyPython = new BooleanQuery.Builder();
        rubyPython.Add(new TermQuery(new Term("skill", "ruby")), Occur.Should);
        rubyPython.Add(new TermQuery(new Term("skill", "python")), Occur.Should);
        query = new BooleanQuery.Builder().Add(new ToChildBlockJoinQuery(us, parentsFilter), Occur.Must).Add(rubyPython.Build(), Occur.Filter).Build();
        AssertEquals("ruby skills in US", 1, s.Count(query));

        r.Dispose();
        dir.Dispose();
    }

    private void AddSkillless(RandomIndexWriter w)
    {
        if (Random().NextBoolean())
        {
            w.AddDocument(MakeResume("Skillless", Random().NextBoolean() ? "United Kingdom" : "United States"));
        }
    }

    private Document GetParentDoc(IndexReader reader, IBitSetProducer parents, int childDocID)
    {
        IList<LeafReaderContext> leaves = reader.Leaves;
        int subIndex = ReaderUtil.GetSubIndex(childDocID, leaves);
        LeafReaderContext leaf = leaves[subIndex];
        BitSet bits = parents.GetBitSet(leaf);
        return leaf.Reader.GetStoredFields().GetDocument(bits.NextSetBit(childDocID - leaf.DocBase));
    }

    public virtual void TestBoostBug()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig wIwc = NewIndexWriterConfig();
        wIwc.MergePolicy = NewMergePolicy(Random(), false);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, wIwc);
        IndexReader r = w.GetReader();
        w.Dispose();
        IndexSearcher s = NewSearcher(r);

        ToParentBlockJoinQuery q = new ToParentBlockJoinQuery(MatchNoDocsQuery.Instance, new QueryBitSetProducer(MatchAllDocsQuery.Instance), ScoreMode.Avg);
        QueryUtils.Check(Random(), q, s);
        s.Search(q, 10);
        BooleanQuery.Builder bqB = new BooleanQuery.Builder();
        bqB.Add(q, Occur.Must);
        BooleanQuery bq = bqB.Build();
        s.Search(new BoostQuery(bq, 2F), 10);
        r.Dispose();
        dir.Dispose();
    }

    private string[][] GetRandomFields(int maxUniqueValues)
    {
        string[][] fields = new string[TestUtil.NextInt(Random(), 2, 4)][];
        for (int fieldID = 0; fieldID < fields.Length; fieldID++)
        {
            int valueCount;
            if (fieldID == 0)
            {
                valueCount = 2;
            }
            else
            {
                valueCount = TestUtil.NextInt(Random(), 1, maxUniqueValues);
            }

            string[] values = fields[fieldID] = new string[valueCount];
            for (int i = 0; i < valueCount; i++)
            {
                values[i] = TestUtil.RandomRealisticUnicodeString(Random());
                // values[i] = TestUtil.randomSimpleString(random());
            }
        }

        return fields;
    }

    private Term RandomParentTerm(string[] values)
    {
        return new Term("parent0", values[Random().NextInt(values.Length)]);
    }

    private Term RandomChildTerm(string[] values)
    {
        return new Term("child0", values[Random().NextInt(values.Length)]);
    }

    private Sort GetRandomSort(string prefix, int numFields)
    {
        IList<SortField> sortFields = new List<SortField>();
        // TODO: sometimes sort by score; problem is scores are
        // not comparable across the two indices
        // sortFields.add(SortField.FIELD_SCORE);
        if (Random().NextBoolean())
        {
            sortFields.Add(new SortField(prefix + Random().NextInt(numFields), SortFieldType.String, Random().NextBoolean()));
        }
        else if (Random().NextBoolean())
        {
            sortFields.Add(new SortField(prefix + Random().NextInt(numFields), SortFieldType.String, Random().NextBoolean()));
            sortFields.Add(new SortField(prefix + Random().NextInt(numFields), SortFieldType.String, Random().NextBoolean()));
        }
        // Break ties:
        sortFields.Add(new SortField(prefix + "ID", SortFieldType.Int));
        return new Sort(sortFields.ToArray());
    }

    // TODO: incredibly slow
    [Nightly]
    public virtual void TestRandom()
    {
        // We build two indices at once: one normalized (which
        // ToParentBlockJoinQuery/Collector,
        // ToChildBlockJoinQuery can query) and the other w/
        // the same docs, just fully denormalized:
        Directory dir = NewDirectory();
        Directory joinDir = NewDirectory();
        int maxNumChildrenPerParent = 20;
        int numParentDocs = TestUtil.NextInt(Random(), 10 * RandomMultiplier, 30 * RandomMultiplier);
        // final int numParentDocs = 30;

        // Values for parent fields:
        string[][] parentFields = GetRandomFields(numParentDocs / 2);
        // Values for child fields:
        string[][] childFields = GetRandomFields(numParentDocs);
        bool doDeletes = Random().NextBoolean();
        IList<int> toDelete = new List<int>();

        // TODO: parallel star join, nested join cases too!
        IndexWriterConfig wIwc = NewIndexWriterConfig();
        wIwc.MergePolicy = NewMergePolicy(Random(), false);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, wIwc);
        IndexWriterConfig joinIwc = NewIndexWriterConfig();
        joinIwc.MergePolicy = NewMergePolicy(Random(), false);
        RandomIndexWriter joinW = new RandomIndexWriter(Random(), joinDir, joinIwc);
        for (int parentDocID = 0; parentDocID < numParentDocs; parentDocID++)
        {
            Document parentDoc = new Document();
            Document parentJoinDoc = new Document();
            Field id = new StoredField("parentID", parentDocID);
            parentDoc.Add(id);
            parentJoinDoc.Add(id);
            parentJoinDoc.Add(NewStringField("isParent", "x", Field.Store.No));
            id = new NumericDocValuesField("parentID", parentDocID);
            parentDoc.Add(id);
            parentJoinDoc.Add(id);
            parentJoinDoc.Add(NewStringField("isParent", "x", Field.Store.No));
            for (int field = 0; field < parentFields.Length; field++)
            {
                if (Random().NextDouble() < 0.9)
                {
                    string sv = parentFields[field][Random().NextInt(parentFields[field].Length)];
                    Field f = NewStringField("parent" + field, sv, Field.Store.No);
                    parentDoc.Add(f);
                    parentJoinDoc.Add(f);

                    f = new SortedDocValuesField("parent" + field, new BytesRef(sv));
                    parentDoc.Add(f);
                    parentJoinDoc.Add(f);
                }
            }

            if (doDeletes)
            {
                parentDoc.Add(new IntPoint("blockID", parentDocID));
                parentJoinDoc.Add(new IntPoint("blockID", parentDocID));
            }

            IList<Document> joinDocs = new List<Document>();

            if (Verbose)
            {
                StringBuilder sb = new StringBuilder();
                sb.Append("parentID=").Append(parentDoc.Get("parentID"));
                for (int fieldID = 0; fieldID < parentFields.Length; fieldID++)
                {
                    string sv = parentDoc.Get("parent" + fieldID);
                    if (sv != null)
                    {
                        sb.Append(" parent" + fieldID + "=" + sv);
                    }
                }

                JavaSystem.Out.Println("  " + sb.ToString());
            }

            int numChildDocs = TestUtil.NextInt(Random(), 1, maxNumChildrenPerParent);
            for (int childDocID = 0; childDocID < numChildDocs; childDocID++)
            {
                // Denormalize: copy all parent fields into child doc:
                Document childDoc = TestUtil.CloneDocument(parentDoc);
                Document joinChildDoc = new Document();
                joinDocs.Add(joinChildDoc);

                Field childID = new StoredField("childID", childDocID);
                childDoc.Add(childID);
                joinChildDoc.Add(childID);
                childID = new NumericDocValuesField("childID", childDocID);
                childDoc.Add(childID);
                joinChildDoc.Add(childID);

                for (int childFieldID = 0; childFieldID < childFields.Length; childFieldID++)
                {
                    if (Random().NextDouble() < 0.9)
                    {
                        string sv = childFields[childFieldID][Random().NextInt(childFields[childFieldID].Length)];
                        Field f = NewStringField("child" + childFieldID, sv, Field.Store.No);
                        childDoc.Add(f);
                        joinChildDoc.Add(f);

                        f = new SortedDocValuesField("child" + childFieldID, new BytesRef(sv));
                        childDoc.Add(f);
                        joinChildDoc.Add(f);
                    }
                }

                if (Verbose)
                {
                    StringBuilder sb = new StringBuilder();
                    sb.Append("childID=").Append(joinChildDoc.Get("childID"));
                    for (int fieldID = 0; fieldID < childFields.Length; fieldID++)
                    {
                        string sv = joinChildDoc.Get("child" + fieldID);
                        if (sv != null)
                        {
                            sb.Append(" child" + fieldID + "=" + sv);
                        }
                    }

                    JavaSystem.Out.Println("    " + sb.ToString());
                }

                if (doDeletes)
                {
                    joinChildDoc.Add(new IntPoint("blockID", parentDocID));
                }

                w.AddDocument(childDoc);
            }

            // Parent last:
            joinDocs.Add(parentJoinDoc);
            joinW.AddDocuments(joinDocs);

            if (doDeletes && Random().NextInt(30) == 7)
            {
                toDelete.Add(parentDocID);
            }
        }

        if (!toDelete.IsEmpty())
        {
            Query query = IntPoint.NewSetQuery("blockID", toDelete);
            w.DeleteDocuments(query);
            joinW.DeleteDocuments(query);
        }

        IndexReader r = w.GetReader();
        w.Dispose();
        IndexReader joinR = joinW.GetReader();
        joinW.Dispose();

        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: reader=" + r);
            JavaSystem.Out.Println("TEST: joinReader=" + joinR);

            IBits liveDocs = MultiBits.GetLiveDocs(joinR);
            for (int docIDX = 0; docIDX < joinR.MaxDoc; docIDX++)
            {
                JavaSystem.Out.Println("  docID=" + docIDX + " doc=" + joinR.GetStoredFields().GetDocument(docIDX) + " deleted?=" + (liveDocs != null && liveDocs.Get(docIDX) == false));
            }

            PostingsEnum parents = MultiTerms.GetTermPostingsEnum(joinR, "isParent", new BytesRef("x"), (int)PostingsEnum.Freqs);
            JavaSystem.Out.Println("parent docIDs:");
            while (parents.NextDoc() != PostingsEnum.NoMoreDocs)
            {
                JavaSystem.Out.Println("  " + parents.DocID);
            }
        }

        IndexSearcher s = NewSearcher(r, false);
        IndexSearcher joinS = NewSearcher(joinR);
        IBitSetProducer parentsFilter = new QueryBitSetProducer(new TermQuery(new Term("isParent", "x")));
        CheckJoinIndex.Check(joinS.IndexReader, parentsFilter);
        int iters = 200 * RandomMultiplier;

        for (int iter = 0; iter < iters; iter++)
        {
            if (Verbose)
            {
                JavaSystem.Out.Println("TEST: iter=" + (1 + iter) + " of " + iters);
            }

            Query childQuery;
            if (Random().NextInt(3) == 2)
            {
                int childFieldID = Random().NextInt(childFields.Length);
                childQuery = new TermQuery(new Term("child" + childFieldID, childFields[childFieldID][Random().NextInt(childFields[childFieldID].Length)]));
            }
            else if (Random().NextInt(3) == 2)
            {
                BooleanQuery.Builder bq = new BooleanQuery.Builder();
                int numClauses = TestUtil.NextInt(Random(), 2, 4);
                bool didMust = false;
                for (int clauseIDX = 0; clauseIDX < numClauses; clauseIDX++)
                {
                    Query clause;
                    Occur occur;
                    if (!didMust && Random().NextBoolean())
                    {
                        occur = Random().NextBoolean() ? Occur.Must : Occur.MustNot;
                        clause = new TermQuery(RandomChildTerm(childFields[0]));
                        didMust = true;
                    }
                    else
                    {
                        occur = Occur.Should;
                        int childFieldID = TestUtil.NextInt(Random(), 1, childFields.Length - 1);
                        clause = new TermQuery(new Term("child" + childFieldID, childFields[childFieldID][Random().NextInt(childFields[childFieldID].Length)]));
                    }

                    bq.Add(clause, occur);
                }

                childQuery = bq.Build();
            }
            else
            {
                BooleanQuery.Builder bq = new BooleanQuery.Builder();

                bq.Add(new TermQuery(RandomChildTerm(childFields[0])), Occur.Must);
                int childFieldID = TestUtil.NextInt(Random(), 1, childFields.Length - 1);
                bq.Add(new TermQuery(new Term("child" + childFieldID, childFields[childFieldID][Random().NextInt(childFields[childFieldID].Length)])), Random().NextBoolean() ? Occur.Must : Occur.MustNot);
                childQuery = bq.Build();
            }

            if (Random().NextBoolean())
            {
                childQuery = new RandomApproximationQuery(childQuery, Random());
            }

            ScoreMode agg = Enum.GetValues<ScoreMode>()[Random().NextInt(Enum.GetValues<ScoreMode>().Length)];
            ToParentBlockJoinQuery childJoinQuery = new ToParentBlockJoinQuery(childQuery, parentsFilter, agg);

            // To run against the block-join index:
            Query parentJoinQuery;

            // Same query as parentJoinQuery, but to run against
            // the fully denormalized index (so we can compare
            // results):
            Query parentQuery;

            if (Random().NextBoolean())
            {
                parentQuery = childQuery;
                parentJoinQuery = childJoinQuery;
            }
            else
            {
                // AND parent field w/ child field
                BooleanQuery.Builder bq = new BooleanQuery.Builder();
                Term parentTerm = RandomParentTerm(parentFields[0]);
                if (Random().NextBoolean())
                {
                    bq.Add(childJoinQuery, Occur.Must);
                    bq.Add(new TermQuery(parentTerm), Occur.Must);
                }
                else
                {
                    bq.Add(new TermQuery(parentTerm), Occur.Must);
                    bq.Add(childJoinQuery, Occur.Must);
                }

                BooleanQuery.Builder bq2 = new BooleanQuery.Builder();
                if (Random().NextBoolean())
                {
                    bq2.Add(childQuery, Occur.Must);
                    bq2.Add(new TermQuery(parentTerm), Occur.Must);
                }
                else
                {
                    bq2.Add(new TermQuery(parentTerm), Occur.Must);
                    bq2.Add(childQuery, Occur.Must);
                }

                parentJoinQuery = bq.Build();
                parentQuery = bq2.Build();
            }

            Sort parentSort = GetRandomSort("parent", parentFields.Length);
            Sort childSort = GetRandomSort("child", childFields.Length);

            if (Verbose)
            {
                JavaSystem.Out.Println("\nTEST: query=" + parentQuery + " joinQuery=" + parentJoinQuery + " parentSort=" + parentSort + " childSort=" + childSort);
            }

            // Merge both sorts:
            IList<SortField> sortFields = new List<SortField>(Arrays.AsList(parentSort.GetSort()));
            sortFields.AddAll(Arrays.AsList(childSort.GetSort()));
            Sort parentAndChildSort = new Sort(sortFields.ToArray());
            TopDocs results = s.Search(parentQuery, r.NumDocs, parentAndChildSort);

            if (Verbose)
            {
                JavaSystem.Out.Println("\nTEST: normal index gets " + results.TotalHits.Value + " hits; sort=" + parentAndChildSort);
                ScoreDoc[] hits = results.ScoreDocs;
                for (int hitIDX = 0; hitIDX < hits.Length; hitIDX++)
                {
                    Document doc = s.GetStoredFields().GetDocument(hits[hitIDX].Doc);
                    // System.out.println("  score=" + hits[hitIDX].score + " parentID=" + doc.get("parentID")
                    // + " childID=" + doc.get("childID") + " (docID=" + hits[hitIDX].doc + ")");
                    JavaSystem.Out.Println("  parentID=" + doc.Get("parentID") + " childID=" + doc.Get("childID") + " (docID=" + hits[hitIDX].Doc + ")");
                    FieldDoc fd = (FieldDoc)hits[hitIDX];
                    if (fd.Fields != null)
                    {
                        JavaSystem.Out.Print("    " + fd.Fields.Length + " sort values: ");
                        foreach (object o in fd.Fields)
                        {
                            if (o is BytesRef)
                            {
                                JavaSystem.Out.Print(((BytesRef)o).Utf8ToString() + " ");
                            }
                            else
                            {
                                JavaSystem.Out.Print(o + " ");
                            }
                        }

                        JavaSystem.Out.Println();
                    }
                }
            }

            TopDocs joinedResults = joinS.Search(parentJoinQuery, numParentDocs);
            SortedDictionary<int, TopDocs> joinResults = new SortedDictionary<int, TopDocs>();
            foreach (ScoreDoc parentHit in joinedResults.ScoreDocs)
            {
                ParentChildrenBlockJoinQuery childrenQuery = new ParentChildrenBlockJoinQuery(parentsFilter, childQuery, parentHit.Doc);
                TopDocs childTopDocs = joinS.Search(childrenQuery, maxNumChildrenPerParent, childSort);
                Document parentDoc = joinS.GetStoredFields().GetDocument(parentHit.Doc);
                joinResults.Put(int.Parse(parentDoc.Get("parentID"), CultureInfo.InvariantCulture), childTopDocs);
            }

            int hitsPerGroup = TestUtil.NextInt(Random(), 1, 20);
            // final int hitsPerGroup = 100;
            if (Verbose)
            {
                JavaSystem.Out.Println("\nTEST: block join index gets " + joinResults.Count + " groups; hitsPerGroup=" + hitsPerGroup);
                foreach (KeyValuePair<int, TopDocs> entry in joinResults)
                {
                    JavaSystem.Out.Println("  group parentID=" + entry.Key + " (docID=" + entry.Key + ")");
                    foreach (ScoreDoc childHit in entry.Value.ScoreDocs)
                    {
                        Document doc = joinS.GetStoredFields().GetDocument(childHit.Doc);
                        //              System.out.println("    score=" + childHit.score + " childID=" +
                        // doc.get("childID") + " (docID=" + childHit.doc + ")");
                        JavaSystem.Out.Println("    childID=" + doc.Get("childID") + " child0=" + doc.Get("child0") + " (docID=" + childHit.Doc + ")");
                    }
                }
            }

            if (results.TotalHits.Value == 0)
            {
                AssertEquals(0, joinResults.Count);
            }
            else
            {
                CompareHits(r, joinR, results, joinResults);
                TopDocs b = joinS.Search(childJoinQuery, 10);
                foreach (ScoreDoc hit in b.ScoreDocs)
                {
                    Explanation explanation = joinS.Explain(childJoinQuery, hit.Doc);
                    Document document = joinS.GetStoredFields().GetDocument(hit.Doc - 1);
                    int childId = int.Parse(document.Get("childID"), CultureInfo.InvariantCulture);
                    AssertTrue(explanation.IsMatch);
                    AssertEquals(hit.Score, explanation.Value.DoubleValue, 0.0F);
                    Match m = Regex.Match(explanation.Description, "^Score based on ([0-9]+) child docs in range from ([0-9]+) to ([0-9]+), using score mode (None|Avg|Min|Max|Total)$");
                    AssertTrue("Block Join description not matches", m.Success);
                    AssertTrue("Matched children not positive", int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) > 0);
                    AssertEquals("Wrong child range start", hit.Doc - 1 - childId, int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture));
                    AssertEquals("Wrong child range end", hit.Doc - 1, int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture));
                    Explanation childWeightExplanation = explanation.Details[0];
                    if ("sum of:".Equals(childWeightExplanation.Description))
                    {
                        childWeightExplanation = childWeightExplanation.Details[0];
                    }

                    if (agg == ScoreMode.None)
                    {
                        AssertTrue("Wrong child weight description", childWeightExplanation.Description.StartsWith("ConstantScore(", StringComparison.Ordinal));
                    }
                    else
                    {
                        AssertTrue("Wrong child weight description", childWeightExplanation.Description.StartsWith("weight(child", StringComparison.Ordinal));
                    }
                }
            }

            // Test joining in the opposite direction (parent to
            // child):

            // Get random query against parent documents:
            Query parentQuery2;
            if (Random().NextInt(3) == 2)
            {
                int fieldID = Random().NextInt(parentFields.Length);
                parentQuery2 = new TermQuery(new Term("parent" + fieldID, parentFields[fieldID][Random().NextInt(parentFields[fieldID].Length)]));
            }
            else if (Random().NextInt(3) == 2)
            {
                BooleanQuery.Builder bq = new BooleanQuery.Builder();
                int numClauses = TestUtil.NextInt(Random(), 2, 4);
                bool didMust = false;
                for (int clauseIDX = 0; clauseIDX < numClauses; clauseIDX++)
                {
                    Query clause;
                    Occur occur;
                    if (!didMust && Random().NextBoolean())
                    {
                        occur = Random().NextBoolean() ? Occur.Must : Occur.MustNot;
                        clause = new TermQuery(RandomParentTerm(parentFields[0]));
                        didMust = true;
                    }
                    else
                    {
                        occur = Occur.Should;
                        int fieldID = TestUtil.NextInt(Random(), 1, parentFields.Length - 1);
                        clause = new TermQuery(new Term("parent" + fieldID, parentFields[fieldID][Random().NextInt(parentFields[fieldID].Length)]));
                    }

                    bq.Add(clause, occur);
                }

                parentQuery2 = bq.Build();
            }
            else
            {
                BooleanQuery.Builder bq = new BooleanQuery.Builder();

                bq.Add(new TermQuery(RandomParentTerm(parentFields[0])), Occur.Must);
                int fieldID = TestUtil.NextInt(Random(), 1, parentFields.Length - 1);
                bq.Add(new TermQuery(new Term("parent" + fieldID, parentFields[fieldID][Random().NextInt(parentFields[fieldID].Length)])), Random().NextBoolean() ? Occur.Must : Occur.MustNot);
                parentQuery2 = bq.Build();
            }

            if (Verbose)
            {
                JavaSystem.Out.Println("\nTEST: top down: parentQuery2=" + parentQuery2);
            }

            // Maps parent query to child docs:
            ToChildBlockJoinQuery parentJoinQuery2 = new ToChildBlockJoinQuery(parentQuery2, parentsFilter);

            // To run against the block-join index:
            Query childJoinQuery2;

            // Same query as parentJoinQuery, but to run against
            // the fully denormalized index (so we can compare
            // results):
            Query childQuery2;

            if (Random().NextBoolean())
            {
                childQuery2 = parentQuery2;
                childJoinQuery2 = parentJoinQuery2;
            }
            else
            {
                Term childTerm = RandomChildTerm(childFields[0]);
                if (Random().NextBoolean())
                { // filtered case
                    childJoinQuery2 = parentJoinQuery2;
                    childJoinQuery2 = new BooleanQuery.Builder().Add(childJoinQuery2, Occur.Must).Add(new TermQuery(childTerm), Occur.Filter).Build();
                }
                else
                {
                    // AND child field w/ parent query:
                    BooleanQuery.Builder bq = new BooleanQuery.Builder();
                    if (Random().NextBoolean())
                    {
                        bq.Add(parentJoinQuery2, Occur.Must);
                        bq.Add(new TermQuery(childTerm), Occur.Must);
                    }
                    else
                    {
                        bq.Add(new TermQuery(childTerm), Occur.Must);
                        bq.Add(parentJoinQuery2, Occur.Must);
                    }

                    childJoinQuery2 = bq.Build();
                }

                if (Random().NextBoolean())
                { // filtered case
                    childQuery2 = parentQuery2;
                    childQuery2 = new BooleanQuery.Builder().Add(childQuery2, Occur.Must).Add(new TermQuery(childTerm), Occur.Filter).Build();
                }
                else
                {
                    BooleanQuery.Builder bq2 = new BooleanQuery.Builder();
                    if (Random().NextBoolean())
                    {
                        bq2.Add(parentQuery2, Occur.Must);
                        bq2.Add(new TermQuery(childTerm), Occur.Must);
                    }
                    else
                    {
                        bq2.Add(new TermQuery(childTerm), Occur.Must);
                        bq2.Add(parentQuery2, Occur.Must);
                    }

                    childQuery2 = bq2.Build();
                }
            }

            Sort childSort2 = GetRandomSort("child", childFields.Length);

            // Search denormalized index:
            if (Verbose)
            {
                JavaSystem.Out.Println("TEST: run top down query=" + childQuery2 + " sort=" + childSort2);
            }

            TopDocs results2 = s.Search(childQuery2, r.NumDocs, childSort2);
            if (Verbose)
            {
                JavaSystem.Out.Println("  " + results2.TotalHits.Value + " totalHits:");
                foreach (ScoreDoc sd in results2.ScoreDocs)
                {
                    Document doc = s.GetStoredFields().GetDocument(sd.Doc);
                    JavaSystem.Out.Println("  childID=" + doc.Get("childID") + " parentID=" + doc.Get("parentID") + " docID=" + sd.Doc);
                }
            }

            // Search join index:
            if (Verbose)
            {
                JavaSystem.Out.Println("TEST: run top down join query=" + childJoinQuery2 + " sort=" + childSort2);
            }

            TopDocs joinResults2 = joinS.Search(childJoinQuery2, joinR.NumDocs, childSort2);
            if (Verbose)
            {
                JavaSystem.Out.Println("  " + joinResults2.TotalHits.Value + " totalHits:");
                foreach (ScoreDoc sd in joinResults2.ScoreDocs)
                {
                    Document doc = joinS.GetStoredFields().GetDocument(sd.Doc);
                    Document parentDoc = GetParentDoc(joinR, parentsFilter, sd.Doc);
                    JavaSystem.Out.Println("  childID=" + doc.Get("childID") + " parentID=" + parentDoc.Get("parentID") + " docID=" + sd.Doc);
                }
            }

            CompareChildHits(r, joinR, results2, joinResults2);
        }

        r.Dispose();
        joinR.Dispose();
        dir.Dispose();
        joinDir.Dispose();
    }

    private void CompareChildHits(IndexReader r, IndexReader joinR, TopDocs results, TopDocs joinResults)
    {
        AssertEquals(results.TotalHits.Value, joinResults.TotalHits.Value);
        AssertEquals(results.ScoreDocs.Length, joinResults.ScoreDocs.Length);
        for (int hitCount = 0; hitCount < results.ScoreDocs.Length; hitCount++)
        {
            ScoreDoc hit = results.ScoreDocs[hitCount];
            ScoreDoc joinHit = joinResults.ScoreDocs[hitCount];
            Document doc1 = r.GetStoredFields().GetDocument(hit.Doc);
            Document doc2 = joinR.GetStoredFields().GetDocument(joinHit.Doc);
            AssertEquals("hit " + hitCount + " differs", doc1.Get("childID"), doc2.Get("childID"));
            // don't compare scores -- they are expected to differ
            AssertTrue(hit is FieldDoc);
            AssertTrue(joinHit is FieldDoc);

            FieldDoc hit0 = (FieldDoc)hit;
            FieldDoc joinHit0 = (FieldDoc)joinHit;
            AssertArrayEquals(hit0.Fields, joinHit0.Fields);
        }
    }

    private void CompareHits(IndexReader r, IndexReader joinR, TopDocs controlHits, IDictionary<int, TopDocs> joinResults)
    {
        int currentParentID = -1;
        int childHitSlot = 0;
        TopDocs childHits = new TopDocs(new TotalHits(0, TotalHitsRelation.EqualTo), new ScoreDoc[0]);
        foreach (ScoreDoc controlHit in controlHits.ScoreDocs)
        {
            Document controlDoc = r.GetStoredFields().GetDocument(controlHit.Doc);
            int parentID = int.Parse(controlDoc.Get("parentID"), CultureInfo.InvariantCulture);
            if (parentID != currentParentID)
            {
                AssertEquals(childHitSlot, childHits.ScoreDocs.Length);
                currentParentID = parentID;
                childHitSlot = 0;
                childHits = joinResults.GetValueOrDefaultNullable(parentID);
            }

            string controlChildID = controlDoc.Get("childID");
            Document childDoc = joinR.GetStoredFields().GetDocument(childHits.ScoreDocs[childHitSlot++].Doc);
            string childID = childDoc.Get("childID");
            AssertEquals(controlChildID, childID);
        }
    }

    public virtual void TestMultiChildTypes()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig wIwc = NewIndexWriterConfig();
        wIwc.MergePolicy = NewMergePolicy(Random(), false);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, wIwc);
        IList<Document> docs = new List<Document>();

        docs.Add(MakeJob("java", 2007));
        docs.Add(MakeJob("python", 2010));
        docs.Add(MakeQualification("maths", 1999));
        docs.Add(MakeResume("Lisa", "United Kingdom"));
        w.AddDocuments(docs);

        IndexReader r = w.GetReader();
        w.Dispose();
        IndexSearcher s = NewSearcher(r, false);

        // Create a filter that defines "parent" documents in the index - in this case resumes
        IBitSetProducer parentsFilter = new QueryBitSetProducer(new TermQuery(new Term("docType", "resume")));
        CheckJoinIndex.Check(s.IndexReader, parentsFilter);

        // Define child document criteria (finds an example of relevant work experience)
        BooleanQuery.Builder childJobQuery = new BooleanQuery.Builder();
        childJobQuery.Add(new BooleanClause(new TermQuery(new Term("skill", "java")), Occur.Must));
        childJobQuery.Add(new BooleanClause(IntPoint.NewRangeQuery("year", 2006, 2011), Occur.Must));

        BooleanQuery.Builder childQualificationQuery = new BooleanQuery.Builder();
        childQualificationQuery.Add(new BooleanClause(new TermQuery(new Term("qualification", "maths")), Occur.Must));
        childQualificationQuery.Add(new BooleanClause(IntPoint.NewRangeQuery("year", 1980, 2000), Occur.Must));

        // Define parent document criteria (find a resident in the UK)
        Query parentQuery = new TermQuery(new Term("country", "United Kingdom"));

        // Wrap the child document query to 'join' any matches
        // up to corresponding parent:
        ToParentBlockJoinQuery childJobJoinQuery = new ToParentBlockJoinQuery(childJobQuery.Build(), parentsFilter, ScoreMode.Avg);
        ToParentBlockJoinQuery childQualificationJoinQuery = new ToParentBlockJoinQuery(childQualificationQuery.Build(), parentsFilter, ScoreMode.Avg);

        // Combine the parent and nested child queries into a single query for a candidate
        BooleanQuery.Builder fullQuery = new BooleanQuery.Builder();
        fullQuery.Add(new BooleanClause(parentQuery, Occur.Must));
        fullQuery.Add(new BooleanClause(childJobJoinQuery, Occur.Must));
        fullQuery.Add(new BooleanClause(childQualificationJoinQuery, Occur.Must));
        TopDocs topDocs = s.Search(fullQuery.Build(), 10);
        AssertEquals(1, topDocs.TotalHits.Value);
        Document parentDoc = s.GetStoredFields().GetDocument(topDocs.ScoreDocs[0].Doc);
        AssertEquals("Lisa", parentDoc.Get("name"));

        ParentChildrenBlockJoinQuery childrenQuery = new ParentChildrenBlockJoinQuery(parentsFilter, childJobQuery.Build(), topDocs.ScoreDocs[0].Doc);
        TopDocs matchingChildren = s.Search(childrenQuery, 1);
        AssertEquals(1, matchingChildren.TotalHits.Value);
        AssertEquals("java", s.GetStoredFields().GetDocument(matchingChildren.ScoreDocs[0].Doc).Get("skill"));

        childrenQuery = new ParentChildrenBlockJoinQuery(parentsFilter, childQualificationQuery.Build(), topDocs.ScoreDocs[0].Doc);
        matchingChildren = s.Search(childrenQuery, 1);
        AssertEquals(1, matchingChildren.TotalHits.Value);
        AssertEquals("maths", s.GetStoredFields().GetDocument(matchingChildren.ScoreDocs[0].Doc).Get("qualification"));

        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestAdvanceSingleParentSingleChild()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig wIwc = NewIndexWriterConfig();
        wIwc.MergePolicy = NewMergePolicy(Random(), false);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, wIwc);
        Document childDoc = new Document();
        childDoc.Add(NewStringField("child", "1", Field.Store.No));
        Document parentDoc = new Document();
        parentDoc.Add(NewStringField("parent", "1", Field.Store.No));
        w.AddDocuments(Arrays.AsList(childDoc, parentDoc));
        IndexReader r = w.GetReader();
        w.Dispose();
        IndexSearcher s = NewSearcher(r);
        Query tq = new TermQuery(new Term("child", "1"));
        IBitSetProducer parentFilter = new QueryBitSetProducer(new TermQuery(new Term("parent", "1")));
        CheckJoinIndex.Check(s.IndexReader, parentFilter);

        ToParentBlockJoinQuery q = new ToParentBlockJoinQuery(tq, parentFilter, ScoreMode.Avg);
        Weight weight = s.CreateWeight(s.Rewrite(q), Lucene.Search.ScoreMode.Complete, 1);
        Scorer sc = weight.GetScorer(s.IndexReader.Leaves[0]);
        AssertEquals(1, sc.GetIterator().Advance(1));
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestAdvanceSingleParentNoChild()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig wIwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        wIwc.MergePolicy = new LogDocMergePolicy();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, wIwc);
        Document parentDoc = new Document();
        parentDoc.Add(NewStringField("parent", "1", Field.Store.No));
        parentDoc.Add(NewStringField("isparent", "yes", Field.Store.No));
        w.AddDocuments(Arrays.AsList(parentDoc));

        // Add another doc so scorer is not null
        parentDoc = new Document();
        parentDoc.Add(NewStringField("parent", "2", Field.Store.No));
        parentDoc.Add(NewStringField("isparent", "yes", Field.Store.No));
        Document childDoc = new Document();
        childDoc.Add(NewStringField("child", "2", Field.Store.No));
        w.AddDocuments(Arrays.AsList(childDoc, parentDoc));

        // Need single seg:
        w.ForceMerge(1);
        IndexReader r = w.GetReader();
        w.Dispose();
        IndexSearcher s = NewSearcher(r);
        Query tq = new TermQuery(new Term("child", "2"));
        IBitSetProducer parentFilter = new QueryBitSetProducer(new TermQuery(new Term("isparent", "yes")));
        CheckJoinIndex.Check(s.IndexReader, parentFilter);

        ToParentBlockJoinQuery q = new ToParentBlockJoinQuery(tq, parentFilter, ScoreMode.Avg);
        Weight weight = s.CreateWeight(s.Rewrite(q), Lucene.Search.ScoreMode.Complete, 1);
        Scorer sc = weight.GetScorer(s.IndexReader.Leaves[0]);
        AssertEquals(2, sc.GetIterator().Advance(0));
        r.Dispose();
        dir.Dispose();
    }

    // LUCENE-4968
    public virtual void TestChildQueryNeverMatches()
    {
        Directory d = NewDirectory();
        IndexWriterConfig wIwc = NewIndexWriterConfig();
        wIwc.MergePolicy = NewMergePolicy(Random(), false);
        RandomIndexWriter w = new RandomIndexWriter(Random(), d, wIwc);
        Document parent = new Document();
        parent.Add(new StoredField("parentID", "0"));
        parent.Add(new SortedDocValuesField("parentID", new BytesRef("0")));
        parent.Add(NewTextField("parentText", "text", Field.Store.No));
        parent.Add(NewStringField("isParent", "yes", Field.Store.No));

        IList<Document> docs = new List<Document>();

        Document child = new Document();
        docs.Add(child);
        child.Add(new StoredField("childID", "0"));
        child.Add(NewTextField("childText", "text", Field.Store.No));

        // parent last:
        docs.Add(parent);
        w.AddDocuments(docs);

        docs.Clear();

        parent = new Document();
        parent.Add(NewTextField("parentText", "text", Field.Store.No));
        parent.Add(NewStringField("isParent", "yes", Field.Store.No));
        parent.Add(new StoredField("parentID", "1"));
        parent.Add(new SortedDocValuesField("parentID", new BytesRef("1")));

        // parent last:
        docs.Add(parent);
        w.AddDocuments(docs);

        IndexReader r = w.GetReader();
        w.Dispose();

        IndexSearcher searcher = NewSearcher(r);

        // never matches:
        Query childQuery = new TermQuery(new Term("childBogusField", "bogus"));
        IBitSetProducer parentsFilter = new QueryBitSetProducer(new TermQuery(new Term("isParent", "yes")));
        CheckJoinIndex.Check(r, parentsFilter);
        ToParentBlockJoinQuery childJoinQuery = new ToParentBlockJoinQuery(childQuery, parentsFilter, ScoreMode.Avg);

        Weight weight = searcher.CreateWeight(searcher.Rewrite(childJoinQuery), RandomPicks.RandomFrom(Random(), Enum.GetValues<Lucene.Search.ScoreMode>()), 1);
        Scorer scorer = weight.GetScorer(searcher.IndexReader.Leaves[0]);
        AssertNull(scorer);

        // never matches and produces a null scorer
        childQuery = new TermQuery(new Term("bogus", "bogus"));
        childJoinQuery = new ToParentBlockJoinQuery(childQuery, parentsFilter, ScoreMode.Avg);

        weight = searcher.CreateWeight(searcher.Rewrite(childJoinQuery), RandomPicks.RandomFrom(Random(), Enum.GetValues<Lucene.Search.ScoreMode>()), 1);
        scorer = weight.GetScorer(searcher.IndexReader.Leaves[0]);
        AssertNull(scorer);

        r.Dispose();
        d.Dispose();
    }

    public virtual void TestAdvanceSingleDeletedParentNoChild()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig wIwc = NewIndexWriterConfig();
        wIwc.MergePolicy = NewMergePolicy(Random(), false);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, wIwc);

        // First doc with 1 children
        Document parentDoc = new Document();
        parentDoc.Add(NewStringField("parent", "1", Field.Store.No));
        parentDoc.Add(NewStringField("isparent", "yes", Field.Store.No));
        Document childDoc = new Document();
        childDoc.Add(NewStringField("child", "1", Field.Store.No));
        w.AddDocuments(Arrays.AsList(childDoc, parentDoc));

        parentDoc = new Document();
        parentDoc.Add(NewStringField("parent", "2", Field.Store.No));
        parentDoc.Add(NewStringField("isparent", "yes", Field.Store.No));
        w.AddDocuments(Arrays.AsList(parentDoc));

        w.DeleteDocuments(new Term("parent", "2"));

        parentDoc = new Document();
        parentDoc.Add(NewStringField("parent", "2", Field.Store.No));
        parentDoc.Add(NewStringField("isparent", "yes", Field.Store.No));
        childDoc = new Document();
        childDoc.Add(NewStringField("child", "2", Field.Store.No));
        w.AddDocuments(Arrays.AsList(childDoc, parentDoc));

        IndexReader r = w.GetReader();
        w.Dispose();
        IndexSearcher s = NewSearcher(r);

        // Create a filter that defines "parent" documents in the index - in this case resumes
        IBitSetProducer parentsFilter = new QueryBitSetProducer(new TermQuery(new Term("isparent", "yes")));
        CheckJoinIndex.Check(r, parentsFilter);

        Query parentQuery = new TermQuery(new Term("parent", "2"));

        ToChildBlockJoinQuery parentJoinQuery = new ToChildBlockJoinQuery(parentQuery, parentsFilter);
        TopDocs topdocs = s.Search(parentJoinQuery, 3);
        AssertEquals(1, topdocs.TotalHits.Value);

        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestIntersectionWithRandomApproximation()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig wIwc = NewIndexWriterConfig();
        wIwc.MergePolicy = NewMergePolicy(Random(), false);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, wIwc);
        int numBlocks = AtLeast(100);
        for (int i = 0; i < numBlocks; ++i)
        {
            IList<Document> docs = new List<Document>();
            int numChildren = Random().NextInt(3);
            for (int j = 0; j < numChildren; ++j)
            {
                Document child = new Document();
                child.Add(new StringField("foo_child", Random().NextBoolean() ? "bar" : "baz", Field.Store.No));
                docs.Add(child);
            }

            Document parent = new Document();
            parent.Add(new StringField("parent", "true", Field.Store.No));
            parent.Add(new StringField("foo_parent", Random().NextBoolean() ? "bar" : "baz", Field.Store.No));
            docs.Add(parent);
            w.AddDocuments(docs);
        }

        IndexReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        searcher.QueryCache = null; // to have real advance() calls
        IBitSetProducer parentsFilter = new QueryBitSetProducer(new TermQuery(new Term("parent", "true")));
        Query toChild = new ToChildBlockJoinQuery(new TermQuery(new Term("foo_parent", "bar")), parentsFilter);
        Query childQuery = new TermQuery(new Term("foo_child", "baz"));

        BooleanQuery bq1 = new BooleanQuery.Builder().Add(toChild, Occur.Must).Add(childQuery, Occur.Must).Build();
        BooleanQuery bq2 = new BooleanQuery.Builder().Add(toChild, Occur.Must).Add(new RandomApproximationQuery(childQuery, Random()), Occur.Must).Build();

        AssertEquals(searcher.Count(bq1), searcher.Count(bq2));

        searcher.IndexReader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    // LUCENE-6588
    // delete documents to simulate FilteredQuery applying a filter as acceptDocs
    public virtual void TestParentScoringBug()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig wIwc = NewIndexWriterConfig();
        wIwc.MergePolicy = NewMergePolicy(Random(), false);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, wIwc);
        IList<Document> docs = new List<Document>();
        docs.Add(MakeJob("java", 2007));
        docs.Add(MakeJob("python", 2010));
        docs.Add(MakeResume("Lisa", "United Kingdom"));
        w.AddDocuments(docs);

        docs.Clear();
        docs.Add(MakeJob("java", 2006));
        docs.Add(MakeJob("ruby", 2005));
        docs.Add(MakeResume("Frank", "United States"));
        w.AddDocuments(docs);
        w.DeleteDocuments(new Term("skill", "java")); // delete the first child of every parent

        IndexReader r = w.GetReader();
        w.Dispose();
        IndexSearcher s = NewSearcher(r, false);

        // Create a filter that defines "parent" documents in the index - in this case resumes
        IBitSetProducer parentsFilter = new QueryBitSetProducer(new TermQuery(new Term("docType", "resume")));
        Query parentQuery = new PrefixQuery(new Term("country", "United"));

        ToChildBlockJoinQuery toChildQuery = new ToChildBlockJoinQuery(parentQuery, parentsFilter);

        TopDocs hits = s.Search(toChildQuery, 10);
        AssertEquals(hits.ScoreDocs.Length, 2);
        for (int i = 0; i < hits.ScoreDocs.Length; i++)
        {
            if (hits.ScoreDocs[i].Score == 0.0)
                Fail("Failed to calculate score for hit #" + i);
        }

        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestToChildBlockJoinQueryExplain()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig wIwc = NewIndexWriterConfig();
        wIwc.MergePolicy = NewMergePolicy(Random(), false);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, wIwc);
        IList<Document> docs = new List<Document>();
        docs.Add(MakeJob("java", 2007));
        docs.Add(MakeJob("python", 2010));
        docs.Add(MakeResume("Lisa", "United Kingdom"));
        w.AddDocuments(docs);

        docs.Clear();
        docs.Add(MakeJob("java", 2006));
        docs.Add(MakeJob("ruby", 2005));
        docs.Add(MakeResume("Frank", "United States"));
        w.AddDocuments(docs);
        w.DeleteDocuments(new Term("skill", "java")); // delete the first child of every parent

        IndexReader r = w.GetReader();
        w.Dispose();
        IndexSearcher s = NewSearcher(r, false);

        // Create a filter that defines "parent" documents in the index - in this case resumes
        IBitSetProducer parentsFilter = new QueryBitSetProducer(new TermQuery(new Term("docType", "resume")));
        Query parentQuery = new PrefixQuery(new Term("country", "United"));

        ToChildBlockJoinQuery toChildQuery = new ToChildBlockJoinQuery(parentQuery, parentsFilter);

        TopDocs hits = s.Search(toChildQuery, 10);
        AssertEquals(hits.ScoreDocs.Length, 2);
        for (int i = 0; i < hits.ScoreDocs.Length; i++)
        {
            AssertEquals(hits.ScoreDocs[i].Score, s.Explain(toChildQuery, hits.ScoreDocs[i].Doc).Value.DoubleValue, 0F);
        }

        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestToChildInitialAdvanceParentButNoKids()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig wIwc = NewIndexWriterConfig();
        wIwc.MergePolicy = NewMergePolicy(Random(), false);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, wIwc);

        // degenerate case: first doc has no children
        w.AddDocument(MakeResume("first", "nokids"));
        w.AddDocuments(Arrays.AsList(MakeJob("job", 42), MakeResume("second", "haskid")));

        // single segment
        w.ForceMerge(1);
        IndexReader r = w.GetReader();
        IndexSearcher s = NewSearcher(r, false);
        w.Dispose();

        IBitSetProducer parentFilter = new QueryBitSetProducer(new TermQuery(new Term("docType", "resume")));
        Query parentQuery = new TermQuery(new Term("docType", "resume"));

        ToChildBlockJoinQuery parentJoinQuery = new ToChildBlockJoinQuery(parentQuery, parentFilter);

        Weight weight = s.CreateWeight(s.Rewrite(parentJoinQuery), RandomPicks.RandomFrom(Random(), Enum.GetValues<Lucene.Search.ScoreMode>()), 1);
        Scorer advancingScorer = weight.GetScorer(s.IndexReader.Leaves[0]);
        Scorer nextDocScorer = weight.GetScorer(s.IndexReader.Leaves[0]);
        int firstKid = nextDocScorer.GetIterator().NextDoc();
        AssertTrue("firstKid not found", DocIdSetIterator.NoMoreDocs != firstKid);
        AssertEquals(firstKid, advancingScorer.GetIterator().Advance(0));

        r.Dispose();
        dir.Dispose();
    }

    // TODO: incredibly slow
    [Nightly]
    public virtual void TestMultiChildQueriesOfDiffParentLevels()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig wIwc = NewIndexWriterConfig();
        wIwc.MergePolicy = NewMergePolicy(Random(), false);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, wIwc);

        // randomly generate resume->jobs[]->qualifications[]
        int numResumes = AtLeast(100);
        for (int resumeIdx = 0; resumeIdx < numResumes; resumeIdx++)
        {
            IList<Document> docs = new List<Document>();
            int rv = TestUtil.NextInt(Random(), 1, 10);
            int numJobs = AtLeast(10);
            for (int j = 0; j < numJobs; j++)
            {
                int jv = TestUtil.NextInt(Random(), -10, -1); // neg so no overlap with q (both used for "year")
                int numQualifications = AtLeast(10);
                for (int q = 0; q < numQualifications; q++)
                {
                    docs.Add(MakeQualification("q" + q + "_rv" + rv + "_jv" + jv, q));
                }

                docs.Add(MakeJob("j" + j, jv));
            }

            docs.Add(MakeResume("r" + resumeIdx, "rv" + rv));
            w.AddDocuments(docs);
        }

        IndexReader r = w.GetReader();
        IndexSearcher s = NewSearcher(r, false);
        w.Dispose();

        IBitSetProducer resumeFilter = new QueryBitSetProducer(new TermQuery(new Term("docType", "resume")));
        // anything with a skill is a job
        IBitSetProducer jobFilter = new QueryBitSetProducer(new PrefixQuery(new Term("skill", "")));
        int numQueryIters = AtLeast(1);
        for (int i = 0; i < numQueryIters; i++)
        {
            int qjv = TestUtil.NextInt(Random(), -10, -1);
            int qrv = TestUtil.NextInt(Random(), 1, 10);

            Query resumeQuery = new ToChildBlockJoinQuery(new TermQuery(new Term("country", "rv" + qrv)), resumeFilter);

            Query jobQuery = new ToChildBlockJoinQuery(IntPoint.NewRangeQuery("year", qjv, qjv), jobFilter);

            BooleanQuery.Builder fullQuery = new BooleanQuery.Builder();
            fullQuery.Add(new BooleanClause(jobQuery, Occur.Must));
            fullQuery.Add(new BooleanClause(resumeQuery, Occur.Must));

            TopDocs hits = s.Search(fullQuery.Build(), 100); // NOTE: totally possible that we'll get no matches

            foreach (ScoreDoc sd in hits.ScoreDocs)
            {
                // since we're looking for children of jobs, all results must be qualifications
                string q = r.GetStoredFields().GetDocument(sd.Doc).Get("qualification");
                AssertNotNull(sd.Doc + " has no qualification", q);
                AssertTrue(q + " MUST contain jv" + qjv, q.Contains("jv" + qjv));
                AssertTrue(q + " MUST contain rv" + qrv, q.Contains("rv" + qrv));
            }
        }

        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestScoreMode()
    {
        Similarity sim = new AnonymousSimilarityBase();
        Directory dir = NewDirectory();
        IndexWriterConfig wIwc = NewIndexWriterConfig();
        wIwc.Similarity = sim;
        wIwc.MergePolicy = NewMergePolicy(Random(), false);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, wIwc);
        w.AddDocuments(Arrays.AsList<ICollection<IIndexableField>>(Collections.Singleton<IIndexableField>(NewTextField("foo", "bar bar", Field.Store.No)), Collections.Singleton<IIndexableField>(NewTextField("foo", "bar", Field.Store.No)), Collections.EmptyList<IIndexableField>(), Collections.Singleton<IIndexableField>(NewStringField("type", new BytesRef("parent"), Field.Store.No))));
        DirectoryReader reader = w.GetReader();
        w.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        searcher.Similarity = sim;
        IBitSetProducer parents = new QueryBitSetProducer(new TermQuery(new Term("type", "parent")));
        foreach (ScoreMode scoreMode in Enum.GetValues<ScoreMode>())
        {
            Query query = new ToParentBlockJoinQuery(new TermQuery(new Term("foo", "bar")), parents, scoreMode);
            TopDocs topDocs = searcher.Search(query, 10);
            AssertEquals(1, topDocs.TotalHits.Value);
            AssertEquals(3, topDocs.ScoreDocs[0].Doc);
            float expectedScore;
            switch (scoreMode)
            {
                case ScoreMode.Avg:
                    expectedScore = 1.5F;
                    break;
                case ScoreMode.Max:
                    expectedScore = 2F;
                    break;
                case ScoreMode.Min:
                    expectedScore = 1F;
                    break;
                case ScoreMode.None:
                    expectedScore = 0F;
                    break;
                case ScoreMode.Total:
                    expectedScore = 3F;
                    break;
                default:
                    throw new InvalidOperationException();
            }

            AssertEquals(expectedScore, topDocs.ScoreDocs[0].Score, 0F);
        }

        reader.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousSimilarityBase() : SimilarityBase
    {
        public override string ToString()
        {
            return "TestSim";
        }

        protected override double Score(BasicStats stats, double freq, double docLen)
        {
            return freq;
        }
    }
}
