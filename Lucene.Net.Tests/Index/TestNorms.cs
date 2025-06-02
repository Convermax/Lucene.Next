using Lucene.Document;
using static Lucene.Document.Field;
using Lucene.Search;
using Lucene.Search.Similarities;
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

namespace Lucene.Index;
public class TestNorms : LuceneTestCase
{
    internal static readonly string BYTE_TEST_FIELD = "normsTestByte";
    public virtual void TestMaxByteNorms()
    {
        Lucene.Store.Directory dir = NewFSDirectory(CreateTempDir("TestNorms.testMaxByteNorms"));
        BuildIndex(dir);
        Lucene.Index.DirectoryReader open = DirectoryReader.Open(dir);
        NumericDocValues normValues = MultiDocValues.GetNormValues(open, BYTE_TEST_FIELD);
        AssertNotNull(normValues);
        StoredFields storedFields = open.StoredFields();
        for (int i = 0; i < open.MaxDoc(); i++)
        {
            Lucene.Document.Document document = storedFields.Document(i);
            int expected = int.Parse(document[BYTE_TEST_FIELD].Split(" ")[0]);
            AssertEquals(i, normValues.NextDoc());
            AssertEquals(expected, normValues.LongValue());
        }

        open.Dispose();
        dir.Dispose();
    }

    public virtual void BuildIndex(Lucene.Store.Directory dir)
    {
        Random random = Random();
        MockAnalyzer analyzer = new MockAnalyzer(Random());
        // we need at least 3 for maxTokenLength otherwise norms are messed up
        analyzer.SetMaxTokenLength(TestUtil.NextInt(Random(), 3, IndexWriter.MAX_TERM_LENGTH));
        Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig(analyzer);
        Similarity provider = new MySimProvider();
        config.SetSimilarity(provider);
        RandomIndexWriter writer = new RandomIndexWriter(random, dir, config);
        int num = AtLeast(100);
        for (int i = 0; i < num; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            int boost = TestUtil.NextInt(random, 1, 255);
            string value = IntStream.Range(0, boost).MapToObj(((k) => Convert.ToString(boost))).Collect(Collectors.Joining(" "));
            Lucene.Document.Field f = new TextField(BYTE_TEST_FIELD, value, Field.Store.YES);
            doc.Add(f);
            writer.AddDocument(doc);
            doc.RemoveField(BYTE_TEST_FIELD);
        }

        writer.Commit();
        writer.Dispose();
    }

    public class MySimProvider : PerFieldSimilarityWrapper
    {
        internal Similarity @delegate = new ClassicSimilarity();
        public override Similarity Get(string field)
        {
            if (BYTE_TEST_FIELD.Equals(field))
            {
                return new ByteEncodingBoostSimilarity();
            }
            else
            {
                return @delegate;
            }
        }
    }

    public class ByteEncodingBoostSimilarity : Similarity
    {
        public override long ComputeNorm(FieldInvertState state)
        {
            return state.GetLength();
        }

        public override Lucene.Search.Similarities.Similarity.SimScorer Scorer(float boost, CollectionStatistics collectionStats, params TermStatistics[] termStats)
        {
            throw new NotSupportedException();
        }
    }

    public virtual void TestEmptyValueVsNoValue()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig cfg = NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy());
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, cfg);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        w.AddDocument(doc);
        doc.Add(NewTextField("foo", "", Store.NO));
        w.AddDocument(doc);
        w.ForceMerge(1);
        IndexReader reader = DirectoryReader.Open(w);
        w.Dispose();
        LeafReader leafReader = GetOnlyLeafReader(reader);
        NumericDocValues normValues = leafReader.GetNormValues("foo");
        AssertNotNull(normValues);
        // doc 0 does not have norms
        AssertEquals(1, normValues.NextDoc());
        AssertEquals(0, normValues.LongValue());
        reader.Dispose();
        dir.Dispose();
    }
}