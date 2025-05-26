using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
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

namespace Org.Apache.Lucene.Index;
public class TestDocsAndPositions : LuceneTestCase
{
    private string fieldName;
    public override void SetUp()
    {
        base.SetUp();
        fieldName = "field" + Random().NextInt();
    }

    /// <summary>
    /// Simple testcase for {@link PostingsEnum}
    /// </summary>
    public virtual void TestPositionsSimple()
    {
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, NewIndexWriterConfig(new MockAnalyzer(Random())));
        for (int i = 0; i < 39; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            FieldType customType = new FieldType(TextField.TYPE_NOT_STORED);
            customType.SetOmitNorms(true);
            doc.Add(NewField(fieldName, "1 2 3 4 5 6 7 8 9 10 " + "1 2 3 4 5 6 7 8 9 10 " + "1 2 3 4 5 6 7 8 9 10 " + "1 2 3 4 5 6 7 8 9 10", customType));
            writer.AddDocument(doc);
        }

        IndexReader reader = writer.GetReader();
        writer.Dispose();
        int num = AtLeast(13);
        for (int i = 0; i < num; i++)
        {
            BytesRef bytes = NewBytesRef("1");
            IndexReaderContext topReaderContext = reader.GetContext();
            foreach (LeafReaderContext leafReaderContext in topReaderContext.Leaves())
            {
                PostingsEnum docsAndPosEnum = GetDocsAndPositions(leafReaderContext.Reader(), bytes);
                AssertNotNull(docsAndPosEnum);
                if (leafReaderContext.Reader().MaxDoc() == 0)
                {
                    continue;
                }

                int advance = docsAndPosEnum.Advance(Random().NextInt(leafReaderContext.Reader().MaxDoc()));
                do
                {
                    string msg = "Advanced to: " + advance + " current doc: " + docsAndPosEnum.DocID(); // TODO: + " usePayloads: " + usePayload;
                    AssertEquals(msg, 4, docsAndPosEnum.Freq());
                    AssertEquals(msg, 0, docsAndPosEnum.NextPosition());
                    AssertEquals(msg, 4, docsAndPosEnum.Freq());
                    AssertEquals(msg, 10, docsAndPosEnum.NextPosition());
                    AssertEquals(msg, 4, docsAndPosEnum.Freq());
                    AssertEquals(msg, 20, docsAndPosEnum.NextPosition());
                    AssertEquals(msg, 4, docsAndPosEnum.Freq());
                    AssertEquals(msg, 30, docsAndPosEnum.NextPosition());
                }
                while (docsAndPosEnum.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
            }
        }

        reader.Dispose();
        directory.Dispose();
    }

    public virtual PostingsEnum GetDocsAndPositions(LeafReader reader, BytesRef bytes)
    {
        Terms terms = reader.Terms(fieldName);
        if (terms != null)
        {
            Org.Apache.Lucene.Index.TermsEnum te = terms.GetEnumerator();
            if (te.SeekExact(bytes))
            {
                return te.Postings(null, PostingsEnum.ALL);
            }
        }

        return null;
    }

    /// <summary>
    /// this test indexes random numbers within a range into a field and checks their occurrences by
    /// searching for a number from that range selected at random. All positions for that number are
    /// saved up front and compared to the enums positions.
    /// </summary>
    public virtual void TestRandomPositions()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy()));
        int numDocs = AtLeast(47);
        int max = 1051;
        int term = Random().NextInt(max);
        int[][] positionsInDoc = new int[numDocs][];
        FieldType customType = new FieldType(TextField.TYPE_NOT_STORED);
        customType.SetOmitNorms(true);
        for (int i = 0; i < numDocs; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            List<int> positions = new List();
            StringBuilder builder = new StringBuilder();
            int num = AtLeast(131);
            for (int j = 0; j < num; j++)
            {
                int nextInt = Random().NextInt(max);
                builder.Append(nextInt).Append(" ");
                if (nextInt == term)
                {
                    positions.Add(Integer.ValueOf(j));
                }
            }

            if (positions.Count == 0)
            {
                builder.Append(term);
                positions.Add(num);
            }

            doc.Add(NewField(fieldName, builder.ToString(), customType));
            positionsInDoc[i] = positions.ToArray(new int[0]);
            writer.AddDocument(doc);
        }

        IndexReader reader = writer.GetReader();
        writer.Dispose();
        int num = AtLeast(13);
        for (int i = 0; i < num; i++)
        {
            BytesRef bytes = NewBytesRef("" + term);
            IndexReaderContext topReaderContext = reader.GetContext();
            foreach (LeafReaderContext leafReaderContext in topReaderContext.Leaves())
            {
                PostingsEnum docsAndPosEnum = GetDocsAndPositions(leafReaderContext.Reader(), bytes);
                AssertNotNull(docsAndPosEnum);
                int initDoc = 0;
                int maxDoc = leafReaderContext.Reader().MaxDoc();
                // initially advance or do next doc
                if (Random().NextBoolean())
                {
                    initDoc = docsAndPosEnum.NextDoc();
                }
                else
                {
                    initDoc = docsAndPosEnum.Advance(Random().NextInt(maxDoc));
                }

                // now run through the scorer and check if all positions are there...
                do
                {
                    int docID = docsAndPosEnum.DocID();
                    if (docID == DocIdSetIterator.NO_MORE_DOCS)
                    {
                        break;
                    }

                    int[] pos = positionsInDoc[leafReaderContext.docBase + docID];
                    AssertEquals(pos.Length, docsAndPosEnum.Freq());
                    // number of positions read should be random - don't read all of them
                    // allways
                    int howMany = Random().NextInt(20) == 0 ? pos.Length - Random().NextInt(pos.Length) : pos.Length;
                    for (int j = 0; j < howMany; j++)
                    {
                        AssertEquals("iteration: " + i + " initDoc: " + initDoc + " doc: " + docID + " base: " + leafReaderContext.docBase + " positions: " + DummyArrays.ToString(pos), pos[j].IntValue(), docsAndPosEnum.NextPosition());
                    }

                    if (Random().NextInt(10) == 0)
                    {
                        // once is a while advance
                        if (docsAndPosEnum.Advance(docID + 1 + Random().NextInt((maxDoc - docID))) == DocIdSetIterator.NO_MORE_DOCS)
                        {
                            break;
                        }
                    }
                }
                while (docsAndPosEnum.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
            }
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestRandomDocs()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy()));
        int numDocs = AtLeast(49);
        int max = 15678;
        int term = Random().NextInt(max);
        int[] freqInDoc = new int[numDocs];
        FieldType customType = new FieldType(TextField.TYPE_NOT_STORED);
        customType.SetOmitNorms(true);
        for (int i = 0; i < numDocs; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            StringBuilder builder = new StringBuilder();
            for (int j = 0; j < 199; j++)
            {
                int nextInt = Random().NextInt(max);
                builder.Append(nextInt).Append(' ');
                if (nextInt == term)
                {
                    freqInDoc[i]++;
                }
            }

            doc.Add(NewField(fieldName, builder.ToString(), customType));
            writer.AddDocument(doc);
        }

        IndexReader reader = writer.GetReader();
        writer.Dispose();
        int num = AtLeast(13);
        for (int i = 0; i < num; i++)
        {
            BytesRef bytes = NewBytesRef("" + term);
            IndexReaderContext topReaderContext = reader.GetContext();
            foreach (LeafReaderContext context in topReaderContext.Leaves())
            {
                int maxDoc = context.Reader().MaxDoc();
                PostingsEnum postingsEnum = TestUtil.Docs(Random(), context.Reader(), fieldName, bytes, null, PostingsEnum.FREQS);
                if (FindNext(freqInDoc, context.docBase, context.docBase + maxDoc) == int.MaxValue)
                {
                    AssertNull(postingsEnum);
                    continue;
                }

                AssertNotNull(postingsEnum);
                postingsEnum.NextDoc();
                for (int j = 0; j < maxDoc; j++)
                {
                    if (freqInDoc[context.docBase + j] != 0)
                    {
                        AssertEquals(j, postingsEnum.DocID());
                        AssertEquals(postingsEnum.Freq(), freqInDoc[context.docBase + j]);
                        if (i % 2 == 0 && Random().NextInt(10) == 0)
                        {
                            int next = FindNext(freqInDoc, context.docBase + j + 1, context.docBase + maxDoc) - context.docBase;
                            int advancedTo = postingsEnum.Advance(next);
                            if (next >= maxDoc)
                            {
                                AssertEquals(DocIdSetIterator.NO_MORE_DOCS, advancedTo);
                            }
                            else
                            {
                                AssertTrue("advanced to: " + advancedTo + " but should be <= " + next, next >= advancedTo);
                            }
                        }
                        else
                        {
                            postingsEnum.NextDoc();
                        }
                    }
                }

                AssertEquals("docBase: " + context.docBase + " maxDoc: " + maxDoc + " " + postingsEnum.GetType(), DocIdSetIterator.NO_MORE_DOCS, postingsEnum.DocID());
            }
        }

        reader.Dispose();
        dir.Dispose();
    }

    private static int FindNext(int[] docs, int pos, int max)
    {
        for (int i = pos; i < max; i++)
        {
            if (docs[i] != 0)
            {
                return i;
            }
        }

        return int.MaxValue;
    }

    /// <summary>
    /// tests retrieval of positions for terms that have a large number of occurrences to force test of
    /// buffer refill during positions iteration.
    /// </summary>
    public virtual void TestLargeNumberOfPositions()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        int howMany = 1000;
        FieldType customType = new FieldType(TextField.TYPE_NOT_STORED);
        customType.SetOmitNorms(true);
        for (int i = 0; i < 39; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            StringBuilder builder = new StringBuilder();
            for (int j = 0; j < howMany; j++)
            {
                if (j % 2 == 0)
                {
                    builder.Append("even ");
                }
                else
                {
                    builder.Append("odd ");
                }
            }

            doc.Add(NewField(fieldName, builder.ToString(), customType));
            writer.AddDocument(doc);
        }

        // now do searches
        IndexReader reader = writer.GetReader();
        writer.Dispose();
        int num = AtLeast(13);
        for (int i = 0; i < num; i++)
        {
            BytesRef bytes = NewBytesRef("even");
            IndexReaderContext topReaderContext = reader.GetContext();
            foreach (LeafReaderContext leafReaderContext in topReaderContext.Leaves())
            {
                PostingsEnum docsAndPosEnum = GetDocsAndPositions(leafReaderContext.Reader(), bytes);
                AssertNotNull(docsAndPosEnum);
                int initDoc = 0;
                int maxDoc = leafReaderContext.Reader().MaxDoc();
                // initially advance or do next doc
                if (Random().NextBoolean())
                {
                    initDoc = docsAndPosEnum.NextDoc();
                }
                else
                {
                    initDoc = docsAndPosEnum.Advance(Random().NextInt(maxDoc));
                }

                string msg = "Iteration: " + i + " initDoc: " + initDoc; // TODO: + " payloads: " + usePayload;
                AssertEquals(howMany / 2, docsAndPosEnum.Freq());
                for (int j = 0; j < howMany; j += 2)
                {
                    AssertEquals("position missmatch index: " + j + " with freq: " + docsAndPosEnum.Freq() + " -- " + msg, j, docsAndPosEnum.NextPosition());
                }
            }
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestDocsEnumStart()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewStringField("foo", "bar", Field.Store.NO));
        writer.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader reader = writer.GetReader();
        LeafReader r = GetOnlyLeafReader(reader);
        PostingsEnum disi = TestUtil.Docs(Random(), r, "foo", NewBytesRef("bar"), null, PostingsEnum.NONE);
        int docid = disi.DocID();
        AssertEquals(-1, docid);
        AssertTrue(disi.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        // now reuse and check again
        Org.Apache.Lucene.Index.TermsEnum te = r.Terms("foo").GetEnumerator();
        AssertTrue(te.SeekExact(NewBytesRef("bar")));
        disi = TestUtil.Docs(Random(), te, disi, PostingsEnum.NONE);
        docid = disi.DocID();
        AssertEquals(-1, docid);
        AssertTrue(disi.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        writer.Dispose();
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestDocsAndPositionsEnumStart()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("foo", "bar", Field.Store.NO));
        writer.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader reader = writer.GetReader();
        LeafReader r = GetOnlyLeafReader(reader);
        PostingsEnum disi = r.Postings(new Term("foo", "bar"), PostingsEnum.ALL);
        int docid = disi.DocID();
        AssertEquals(-1, docid);
        AssertTrue(disi.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        // now reuse and check again
        Org.Apache.Lucene.Index.TermsEnum te = r.Terms("foo").GetEnumerator();
        AssertTrue(te.SeekExact(NewBytesRef("bar")));
        disi = te.Postings(disi, PostingsEnum.ALL);
        docid = disi.DocID();
        AssertEquals(-1, docid);
        AssertTrue(disi.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        writer.Dispose();
        r.Dispose();
        dir.Dispose();
    }
}