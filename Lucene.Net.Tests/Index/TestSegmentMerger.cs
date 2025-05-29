using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Packed;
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
public class TestSegmentMerger : LuceneTestCase
{
    // The variables for the new merged segment
    private Org.Apache.Lucene.Store.Directory mergedDir;
    private string mergedSegment = "test";
    // First segment to be merged
    private Org.Apache.Lucene.Store.Directory merge1Dir;
    private Org.Apache.Lucene.Document.Document doc1 = new Org.Apache.Lucene.Document.Document();
    private SegmentReader reader1 = null;
    // Second Segment to be merged
    private Org.Apache.Lucene.Store.Directory merge2Dir;
    private Org.Apache.Lucene.Document.Document doc2 = new Org.Apache.Lucene.Document.Document();
    private SegmentReader reader2 = null;
    public override void SetUp()
    {
        base.SetUp();
        mergedDir = NewDirectory();
        merge1Dir = NewDirectory();
        merge2Dir = NewDirectory();
        DocHelper.SetupDoc(doc1);
        SegmentCommitInfo info1 = DocHelper.WriteDoc(Random(), merge1Dir, doc1);
        DocHelper.SetupDoc(doc2);
        SegmentCommitInfo info2 = DocHelper.WriteDoc(Random(), merge2Dir, doc2);
        reader1 = new SegmentReader(info1, Version.LATEST.major, NewIOContext(Random()));
        reader2 = new SegmentReader(info2, Version.LATEST.major, NewIOContext(Random()));
    }

    public override void TearDown()
    {
        reader1.Dispose();
        reader2.Dispose();
        mergedDir.Dispose();
        merge1Dir.Dispose();
        merge2Dir.Dispose();
        base.TearDown();
    }

    public virtual void Test()
    {
        AssertTrue(mergedDir != null);
        AssertTrue(merge1Dir != null);
        AssertTrue(merge2Dir != null);
        AssertTrue(reader1 != null);
        AssertTrue(reader2 != null);
    }

    public virtual void TestMerge()
    {
        Codec codec = Codec.GetDefault();
        Org.Apache.Lucene.Index.SegmentInfo si = new Org.Apache.Lucene.Index.SegmentInfo(mergedDir, Version.LATEST, null, mergedSegment, -1, false, false, codec, Collections.EmptyMap(), StringHelper.RandomId(), new Dictionary(), null);
        SegmentMerger merger = new SegmentMerger(Arrays.AsList(reader1, reader2), si, InfoStream.GetDefault(), mergedDir, new FieldInfos.FieldNumbers(null, null), NewIOContext(Random(), new Org.Apache.Lucene.Store.IOContext(new MergeInfo(-1, -1, false, -1))), new SameThreadExecutorService());
        MergeState mergeState = merger.Merge();
        int docsMerged = mergeState.segmentInfo.MaxDoc();
        AssertTrue(docsMerged == 2);
        // Should be able to open a new SegmentReader against the new directory
        SegmentReader mergedReader = new SegmentReader(new SegmentCommitInfo(mergeState.segmentInfo, 0, 0, -1L, -1L, -1L, StringHelper.RandomId()), Version.LATEST.major, NewIOContext(Random()));
        AssertTrue(mergedReader != null);
        AssertTrue(mergedReader.NumDocs() == 2);
        Org.Apache.Lucene.Document.Document newDoc1 = mergedReader.StoredFields().Document(0);
        AssertTrue(newDoc1 != null);
        // There are 2 unstored fields on the document
        AssertTrue(DocHelper.NumFields(newDoc1) == DocHelper.NumFields(doc1) - DocHelper.unstored.Count);
        Org.Apache.Lucene.Document.Document newDoc2 = mergedReader.StoredFields().Document(1);
        AssertTrue(newDoc2 != null);
        AssertTrue(DocHelper.NumFields(newDoc2) == DocHelper.NumFields(doc2) - DocHelper.unstored.Count);
        PostingsEnum termDocs = TestUtil.Docs(Random(), mergedReader, DocHelper.TEXT_FIELD_2_KEY, new BytesRef("field"), null, 0);
        AssertTrue(termDocs != null);
        AssertTrue(termDocs.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        int tvCount = 0;
        foreach (FieldInfo fieldInfo in mergedReader.GetFieldInfos())
        {
            if (fieldInfo.HasTermVectors())
            {
                tvCount++;
            }
        }

        // System.out.println("stored size: " + stored.size());
        AssertEquals("We do not have 3 fields that were indexed with term vector", 3, tvCount);
        Terms vector = mergedReader.TermVectors()[0].Terms(DocHelper.TEXT_FIELD_2_KEY);
        AssertNotNull(vector);
        AssertEquals(3, vector.Count);
        Org.Apache.Lucene.Index.TermsEnum termsEnum = vector.GetEnumerator();
        int i = 0;
        while (termsEnum.Next() != null)
        {
            string term = termsEnum.Term().Utf8ToString();
            int freq = (int)(termsEnum.TotalTermFreq());
            // System.out.println("Term: " + term + " Freq: " + freq);
            AssertTrue(DocHelper.FIELD_2_TEXT.IndexOf(term) != -1);
            AssertTrue(DocHelper.FIELD_2_FREQS[i] == freq);
            i++;
        }

        TestSegmentReader.CheckNorms(mergedReader);
        mergedReader.Dispose();
    }

    public virtual void TestBuildDocMap()
    {
        int maxDoc = TestUtil.NextInt(Random(), 1, 128);
        int numDocs = TestUtil.NextInt(Random(), 0, maxDoc);
        FixedBitSet liveDocs = new FixedBitSet(maxDoc);
        for (int i = 0; i < numDocs; ++i)
        {
            while (true)
            {
                int docID = Random().NextInt(maxDoc);
                if (!liveDocs[docID])
                {
                    liveDocs.Set(docID);
                    break;
                }
            }
        }

        PackedLongValues docMap = MergeState.RemoveDeletes(maxDoc, liveDocs);
        // assert the mapping is compact
        for (int i = 0, del = 0; i < maxDoc; ++i)
        {
            if (liveDocs[i] == false)
            {
                ++del;
            }
            else
            {
                AssertEquals(i - del, docMap[i]);
            }
        }
    }
}