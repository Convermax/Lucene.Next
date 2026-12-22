using Lucene.Document;
using Lucene.Index;
using Lucene.Store;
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

namespace Lucene.Search;
public class TestDoubleValuesSourceRescorer : LuceneTestCase
{
    private static readonly string ID_FIELD = "id";
    private static readonly string DOC_VAL_FIELD = "docVal";
    private static readonly string DOC_VAL_STORED_FIELD = "storedDocVal";
    private readonly DoubleValuesSource doubleValuesSource = DoubleValuesSource.FromIntField(DOC_VAL_FIELD);
    private readonly DoubleValuesSourceRescorer rescorer;

    public TestDoubleValuesSourceRescorer()
    {
        rescorer = new AnonymousDoubleValuesSourceRescorer(doubleValuesSource);
    }

    private sealed class AnonymousDoubleValuesSourceRescorer : DoubleValuesSourceRescorer
    {
        public AnonymousDoubleValuesSourceRescorer(DoubleValuesSource valuesSource) : base(valuesSource)
        {
        }

        protected override float Combine(float firstPassScore, bool valuePresent, double sourceValue)
        {
            return valuePresent ? (float)(sourceValue) : 0F;
        }
    }

    private static readonly IList<string> dictionary = DummyArrays.AsList("river", "quick", "brown", "fox", "jumped", "lazy", "fence", "wizard", "of", "a", "an", "the", "cookie", "golf", "golden", "tennis", "boy", "plays", "likes", "wants");
    internal virtual string RandomSentence()
    {
        int length = Random().NextInt(3, 10);
        StringBuilder sentence = new StringBuilder();
        for (int i = 0; i < length; i++)
        {
            sentence.Append(dictionary[Random().NextInt(dictionary.Count - 1)] + " ");
        }

        return sentence.ToString();
    }

    private void PublishDocs(int numDocs, string fieldName, bool indexDocValues, Lucene.Store.Directory dir)
    {
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig());
        for (int i = 0; i < numDocs; i++)
        {
            Lucene.Document.Document d = new Lucene.Document.Document();
            d.Add(NewStringField(ID_FIELD, Convert.ToString(i), Field.Store.YES));
            d.Add(NewTextField(fieldName, RandomSentence(), Field.Store.NO));
            if (indexDocValues)
            {
                int val = i + 100;
                d.Add(new NumericDocValuesField(DOC_VAL_FIELD, val));
                d.Add(NewStringField(DOC_VAL_STORED_FIELD, Convert.ToString(val), Field.Store.YES));
            }

            w.AddDocument(d);
        }

        w.Dispose();
    }

    public virtual void TestBasic()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            PublishDocs(Random().NextInt(50, 100), "title", true, dir);
            using (IndexReader r = DirectoryReader.Open(dir))
            {
                IndexSearcher s = new IndexSearcher(r);
                TermQuery query = new TermQuery(new Term("title", dictionary[Random().NextInt(dictionary.Count - 1)]));
                TopDocs queryHits = s.Search(query, 50);
                TopDocs rescoredHits = rescorer.Rescore(s, queryHits, 15);
                AssertTrue(rescoredHits.scoreDocs.Length <= 15);
                AssertEquals(queryHits.totalHits, rescoredHits.totalHits);
                for (int i = 1; i < rescoredHits.scoreDocs.Length; i++)
                {
                    AssertTrue(rescoredHits.scoreDocs[i - 1].score > rescoredHits.scoreDocs[i].score);
                }

                foreach (ScoreDoc hit in rescoredHits.scoreDocs)
                {
                    AssertEquals(s.StoredFields().Document(hit.doc)[DOC_VAL_STORED_FIELD], Convert.ToString((int)(hit.score)));
                }

                int doc = rescoredHits.scoreDocs[0].doc;
                Explanation e = rescorer.Explain(s, s.Explain(query, doc), doc);
                string msg = e.ToString();
                AssertTrue(msg.Contains("combined score from firstPass and DoubleValuesSource"));
                AssertTrue(msg.Contains(GetType().ToString()));
                AssertTrue(msg.Contains("first pass score"));
                AssertTrue(msg.Contains("value from DoubleValuesSource"));
            }
        }
    }

    public virtual void TestSubsetAndIdempotency()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            PublishDocs(Random().NextInt(60, 200), "title", true, dir);
            using (IndexReader r = DirectoryReader.Open(dir))
            {
                IndexSearcher s = new IndexSearcher(r);
                TermQuery query = new TermQuery(new Term("title", dictionary[Random().NextInt(dictionary.Count - 1)]));
                TopDocs queryHits = s.Search(query, 50);
                TopDocs rescoredHits1 = rescorer.Rescore(s, queryHits, 15);
                int hits1Len = rescoredHits1.scoreDocs.Length;
                int hit2N = Math.Max(hits1Len / 2, 1);
                TopDocs rescoredHits2 = rescorer.Rescore(s, queryHits, hit2N);
                AssertEquals(hit2N, rescoredHits2.scoreDocs.Length);
                for (int i = 0; i < hit2N; i++)
                {
                    AssertEquals(rescoredHits1.scoreDocs[i].doc, rescoredHits2.scoreDocs[i].doc);
                    AssertEquals(rescoredHits1.scoreDocs[i].score, rescoredHits2.scoreDocs[i].score, 1E-5);
                }
            }
        }
    }

    public virtual void TestMissingValues()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            PublishDocs(Random().NextInt(60, 200), "title", false, dir);
            using (IndexReader r = DirectoryReader.Open(dir))
            {
                IndexSearcher s = new IndexSearcher(r);
                TermQuery query = new TermQuery(new Term("title", dictionary[Random().NextInt(dictionary.Count - 1)]));
                TopDocs queryHits = s.Search(query, 50);
                TopDocs rescoredHits = rescorer.Rescore(s, queryHits, 15);
                AssertTrue(rescoredHits.scoreDocs.Length <= 15);
                AssertEquals(queryHits.totalHits, rescoredHits.totalHits);
                for (int i = 0; i < rescoredHits.scoreDocs.Length; i++)
                {
                    AssertEquals(rescoredHits.scoreDocs[i].score, 0F, 1E-5);
                    if (i > 0)
                    {
                        AssertTrue(rescoredHits.scoreDocs[i - 1].doc < rescoredHits.scoreDocs[i].doc);
                    }
                }

                int doc = rescoredHits.scoreDocs[0].doc;
                Explanation e = rescorer.Explain(s, s.Explain(query, doc), doc);
                string msg = e.ToString();
                AssertTrue(msg.Contains("combined score from firstPass and DoubleValuesSource"));
                AssertTrue(msg.Contains(GetType().ToString()));
                AssertTrue(msg.Contains("first pass score"));
                AssertTrue(msg.Contains("no value in DoubleValuesSource"));
            }
        }
    }
}