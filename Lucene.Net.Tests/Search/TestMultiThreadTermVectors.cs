using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Util;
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
public class TestMultiThreadTermVectors : LuceneTestCase
{
    private Org.Apache.Lucene.Store.Directory directory;
    private int numDocs;
    private int numThreads;
    private int numIterations;
    public override void SetUp()
    {
        base.SetUp();
        numDocs = TEST_NIGHTLY ? 1000 : 50;
        numThreads = TEST_NIGHTLY ? 3 : 2;
        numIterations = TEST_NIGHTLY ? 100 : 50;
        directory = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(directory, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy()));
        FieldType customType = new FieldType(TextField.TYPE_STORED);
        customType.SetTokenized(false);
        customType.SetStoreTermVectors(true);
        for (int i = 0; i < numDocs; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            Org.Apache.Lucene.Document.Field fld = NewField("field", English.IntToEnglish(i), customType);
            doc.Add(fld);
            writer.AddDocument(doc);
        }

        writer.Dispose();
    }

    public override void TearDown()
    {
        directory.Dispose();
        base.TearDown();
    }

    public virtual void Test()
    {
        using (IndexReader reader = DirectoryReader.Open(directory))
        {
            TestTermPositionVectors(reader, numThreads);
        }
    }

    public virtual void TestTermPositionVectors(IndexReader reader, int threadCount)
    {
        MultiThreadTermVectorsReader[] mtr = new MultiThreadTermVectorsReader[threadCount];
        for (int i = 0; i < threadCount; i++)
        {
            mtr[i] = new MultiThreadTermVectorsReader();
            mtr[i].Init(reader);
        }

        foreach (MultiThreadTermVectorsReader vectorReader in mtr)
        {
            vectorReader.Start();
        }

        foreach (MultiThreadTermVectorsReader vectorReader in mtr)
        {
            vectorReader.Join();
        }
    }

    internal static void VerifyVectors(Fields vectors, int num)
    {
        foreach (string field in vectors)
        {
            Terms terms = vectors.Terms(field);
            if (!(terms != null))
                Debug.Fail("terms!=null");
            VerifyVector(terms.GetEnumerator(), num);
        }
    }

    internal static void VerifyVector(Org.Apache.Lucene.Index.TermsEnum vector, int num)
    {
        StringBuilder temp = new StringBuilder();
        while (vector.Next() != null)
        {
            temp.Append(vector.Term().Utf8ToString());
        }

        AssertEquals(English.IntToEnglish(num).Trim(), temp.ToString().Trim());
    }

    internal class MultiThreadTermVectorsReader : ThreadWrapper
    {
        private IndexReader reader = null;
        public virtual void Init(IndexReader reader)
        {
            this.reader = reader;
        }

        public virtual void Run()
        {
            try
            {
                for (int i = 0; i < this.pclass.numIterations; i++)
                {
                    TestTermVectors();
                }
            }
            catch (Exception e)
            {
                throw new Exception(e);
            }
        }

        private void TestTermVectors()
        {
            // check:
            int numDocs = reader.NumDocs();
            TermVectors termVectors = reader.TermVectors();
            for (int docId = 0; docId < numDocs; docId++)
            {
                Fields vectors = termVectors[docId];
                // verify vectors result
                VerifyVectors(vectors, docId);
                Terms vector = termVectors[docId].Terms("field");
                VerifyVector(vector.GetEnumerator(), docId);
            }
        }

        private readonly TestMultiThreadTermVectors pclass;
    }
}