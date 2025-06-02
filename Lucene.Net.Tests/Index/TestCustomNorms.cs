using Lucene.Document;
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
public class TestCustomNorms : LuceneTestCase
{
    internal static readonly string FLOAT_TEST_FIELD = "normsTestFloat";
    internal static readonly string EXCEPTION_TEST_FIELD = "normsTestExcp";
    public virtual void TestFloatNorms()
    {
        Lucene.Store.Directory dir = NewDirectory();
        MockAnalyzer analyzer = new MockAnalyzer(Random());
        analyzer.SetMaxTokenLength(TestUtil.NextInt(Random(), 2, IndexWriter.MAX_TERM_LENGTH));
        Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig(analyzer);
        Similarity provider = new MySimProvider();
        config.SetSimilarity(provider);
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, config);
        LineFileDocs docs = new LineFileDocs(Random());
        int num = AtLeast(100);
        for (int i = 0; i < num; i++)
        {
            Lucene.Document.Document doc = docs.NextDoc();
            int boost = TestUtil.NextInt(Random(), 1, 10);
            string value = IntStream.Range(0, boost).MapToObj(((k) => Convert.ToString(boost))).Collect(Collectors.Joining(" "));
            Lucene.Document.Field f = new TextField(FLOAT_TEST_FIELD, value, Field.Store.YES);
            doc.Add(f);
            writer.AddDocument(doc);
            doc.RemoveField(FLOAT_TEST_FIELD);
            if (Rarely())
            {
                writer.Commit();
            }
        }

        writer.Commit();
        writer.Dispose();
        Lucene.Index.DirectoryReader open = DirectoryReader.Open(dir);
        NumericDocValues norms = MultiDocValues.GetNormValues(open, FLOAT_TEST_FIELD);
        AssertNotNull(norms);
        StoredFields storedFields = open.StoredFields();
        for (int i = 0; i < open.MaxDoc(); i++)
        {
            Lucene.Document.Document document = storedFields.Document(i);
            int expected = int.Parse(document[FLOAT_TEST_FIELD].Split(" ")[0]);
            AssertEquals(i, norms.NextDoc());
            AssertEquals(expected, norms.LongValue());
        }

        open.Dispose();
        dir.Dispose();
        docs.Dispose();
    }

    public class MySimProvider : PerFieldSimilarityWrapper
    {
        internal Similarity @delegate = new ClassicSimilarity();
        public override Similarity Get(string field)
        {
            if (FLOAT_TEST_FIELD.Equals(field))
            {
                return new FloatEncodingBoostSimilarity();
            }
            else
            {
                return @delegate;
            }
        }
    }

    public class FloatEncodingBoostSimilarity : Similarity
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
}