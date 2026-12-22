using static Lucene.Search.DocIdSetIterator;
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

namespace Lucene.Index;
public class TestDocIDMerger : LuceneTestCase
{
    private class TestSubUnsorted : DocIDMerger<TestSubUnsorted>.Sub
    {
        private int docID = -1;
        internal readonly int valueStart;
        internal readonly int maxDoc;
        public TestSubUnsorted(MergeState.DocMap docMap, int maxDoc, int valueStart) : base(docMap)
        {
            this.maxDoc = maxDoc;
            this.valueStart = valueStart;
        }

        public override int NextDoc()
        {
            docID++;
            if (docID == maxDoc)
            {
                return NO_MORE_DOCS;
            }
            else
            {
                return docID;
            }
        }

        public virtual int GetValue()
        {
            return valueStart + docID;
        }
    }

    public virtual void TestNoSort()
    {
        int subCount = TestUtil.NextInt(Random(), 1, 20);
        IList<TestSubUnsorted> subs = new List<TestSubUnsorted>();
        int valueStart = 0;
        for (int i = 0; i < subCount; i++)
        {
            int maxDoc = TestUtil.NextInt(Random(), 1, 1000);
            int docBase = valueStart;
            subs.Add(new TestSubUnsorted(((docID) => docBase + docID), maxDoc, valueStart));
            valueStart += maxDoc;
        }

        DocIDMerger<TestSubUnsorted> merger = DocIDMerger<TestSubUnsorted>.Of(subs, false);
        int count = 0;
        while (true)
        {
            TestSubUnsorted sub = merger.Next();
            if (sub == null)
            {
                break;
            }

            AssertEquals(count, sub.mappedDocID);
            AssertEquals(count, sub.GetValue());
            count++;
        }

        AssertEquals(valueStart, count);
    }

    private class TestSubSorted : DocIDMerger<TestSubSorted>.Sub
    {
        private int docID = -1;
        internal readonly int maxDoc;
        internal readonly int index;
        public TestSubSorted(MergeState.DocMap docMap, int maxDoc, int index) : base(docMap)
        {
            this.maxDoc = maxDoc;
            this.index = index;
        }

        public override int NextDoc()
        {
            docID++;
            if (docID == maxDoc)
            {
                return NO_MORE_DOCS;
            }
            else
            {
                return docID;
            }
        }

        public override string ToString()
        {
            return "TestSubSorted(index=" + index + ", mappedDocID=" + mappedDocID + ")";
        }
    }

    public virtual void TestWithSort()
    {
        int subCount = TestUtil.NextInt(Random(), 1, 20);
        IList<int[]> oldToNew = new List<int[]>();
        // how many docs we've written to each sub:
        IList<int> uptos = new List<int>();
        int totDocCount = 0;
        for (int i = 0; i < subCount; i++)
        {
            int maxDoc = TestUtil.NextInt(Random(), 1, 1000);
            uptos.Add(0);
            oldToNew.Add(new int[maxDoc]);
            totDocCount += maxDoc;
        }

        IList<int[]> completedSubs = new List<int[]>();
        // randomly distribute target docIDs into the segments:
        for (int docID = 0; docID < totDocCount; docID++)
        {
            int sub = Random().NextInt(oldToNew.Count);
            int upto = uptos[sub];
            int[] subDocs = oldToNew[sub];
            subDocs[upto] = docID;
            upto++;
            if (upto == subDocs.Length)
            {
                completedSubs.Add(subDocs);
                oldToNew.RemoveAt(sub);
                uptos.RemoveAt(sub);
            }
            else
            {
                uptos[sub] = upto;
            }
        }

        AssertEquals(0, oldToNew.Count);
        // sometimes do some deletions:
        FixedBitSet liveDocs;
        if (Random().NextBoolean())
        {
            liveDocs = new FixedBitSet(totDocCount);
            liveDocs.Set(0, totDocCount);
            int deleteAttemptCount = TestUtil.NextInt(Random(), 1, totDocCount);
            for (int i = 0; i < deleteAttemptCount; i++)
            {
                liveDocs.Clear(Random().NextInt(totDocCount));
            }
        }
        else
        {
            liveDocs = null;
        }

        IList<TestSubSorted> subs = new List<TestSubSorted>();
        for (int i = 0; i < subCount; i++)
        {
            int[] docMap = completedSubs[i];
            subs.Add(new TestSubSorted(((docID) =>
            {
                int mapped = docMap[docID];
                if (liveDocs == null || liveDocs[mapped])
                {
                    return mapped;
                }
                else
                {
                    return -1;
                }
            }), docMap.Length, i));
        }

        DocIDMerger<TestSubSorted> merger = DocIDMerger<TestSubSorted>.Of<TestSubSorted>(subs, true);
        int count = 0;
        while (true)
        {
            TestSubSorted sub = merger.Next();
            if (sub == null)
            {
                break;
            }

            if (liveDocs != null)
            {
                count = liveDocs.NextSetBit(count);
            }

            AssertEquals(count, sub.mappedDocID);
            count++;
        }

        if (liveDocs != null)
        {
            if (count < totDocCount)
            {
                AssertEquals(NO_MORE_DOCS, liveDocs.NextSetBit(count));
            }
            else
            {
                AssertEquals(totDocCount, count);
            }
        }
        else
        {
            AssertEquals(totDocCount, count);
        }
    }
}