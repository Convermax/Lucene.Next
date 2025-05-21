using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Index;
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

namespace Org.Apache.Lucene.Tests.Codecs.Asserting;
public sealed class AssertingPostingsFormat : PostingsFormat
{
    private readonly PostingsFormat @in = TestUtil.GetDefaultPostingsFormat();
    public AssertingPostingsFormat() : base("Asserting")
    {
    }

    public override FieldsConsumer FieldsConsumer(SegmentWriteState state)
    {
        return new AssertingFieldsConsumer(state, @in.FieldsConsumer(state));
    }

    public override FieldsProducer FieldsProducer(SegmentReadState state)
    {
        return new AssertingFieldsProducer(@in.FieldsProducer(state));
    }

    internal class AssertingFieldsProducer : FieldsProducer
    {
        private readonly FieldsProducer @in;
        internal AssertingFieldsProducer(FieldsProducer @in)
        {
            this.@in = @in;
            // do a few simple checks on init
            if (!(ToString() != null))
                Debug.Fail("ToString()!=null");
        }

        public override void Dispose()
        {
            @in.Dispose();
            // close again
            @in.Dispose();
        }

        public override IEnumerator<string> GetEnumerator()
        {
            IEnumerator<string> iterator = @in.GetEnumerator();
            if (!(iterator != null))
                Debug.Fail("iterator!=null");
            return iterator;
        }

        public override Terms Terms(string field)
        {
            Terms terms = @in.Terms(field);
            return terms == null ? null : new AssertingLeafReader.AssertingTerms(terms);
        }

        public override int Size()
        {
            return @in.Count();
        }

        public override void CheckIntegrity()
        {
            @in.CheckIntegrity();
        }

        public override FieldsProducer GetMergeInstance()
        {
            return new AssertingFieldsProducer(@in.GetMergeInstance());
        }

        public override string ToString()
        {
            return GetType().GetSimpleName() + "(" + @in.ToString() + ")";
        }
    }

    internal class AssertingFieldsConsumer : FieldsConsumer
    {
        private readonly FieldsConsumer @in;
        private readonly SegmentWriteState writeState;
        internal AssertingFieldsConsumer(SegmentWriteState writeState, FieldsConsumer @in)
        {
            this.writeState = writeState;
            this.@in = @in;
        }

        public override void Write(Fields fields, NormsProducer norms)
        {
            @in.Write(fields, norms);
            string lastField = null;
            foreach (string field in fields)
            {
                FieldInfo fieldInfo = writeState.fieldInfos.FieldInfo(field);
                if (!(fieldInfo != null))
                    Debug.Fail("fieldInfo!=null");
                if (!(lastField == null || lastField.CompareTo(field) < 0))
                    Debug.Fail("lastField==null||lastField.CompareTo(field)<0");
                lastField = field;
                Terms terms = fields.Terms(field);
                if (terms == null)
                {
                    continue;
                }

                if (!(terms != null))
                    Debug.Fail("terms!=null");
                Org.Apache.Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
                BytesRefBuilder lastTerm = null;
                PostingsEnum postingsEnum = null;
                bool hasFreqs = fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS) >= 0;
                bool hasPositions = fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS) >= 0;
                bool hasOffsets = fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS) >= 0;
                bool hasPayloads = terms.HasPayloads();
                if (!(hasPositions == terms.HasPositions()))
                    Debug.Fail("hasPositions==terms.HasPositions()");
                if (!(hasOffsets == terms.HasOffsets()))
                    Debug.Fail("hasOffsets==terms.HasOffsets()");
                while (true)
                {
                    BytesRef term = termsEnum.Next();
                    if (term == null)
                    {
                        break;
                    }

                    if (!(lastTerm == null || lastTerm.Get().CompareTo(term) < 0))
                        Debug.Fail("lastTerm==null||lastTerm.Get().CompareTo(term)<0");
                    if (lastTerm == null)
                    {
                        lastTerm = new BytesRefBuilder();
                        lastTerm.Append(term);
                    }
                    else
                    {
                        lastTerm.CopyBytes(term);
                    }

                    int flags = 0;
                    if (hasPositions == false)
                    {
                        if (hasFreqs)
                        {
                            flags = flags | PostingsEnum.FREQS;
                        }

                        postingsEnum = termsEnum.Postings(postingsEnum, flags);
                    }
                    else
                    {
                        flags = PostingsEnum.POSITIONS;
                        if (hasPayloads)
                        {
                            flags |= PostingsEnum.PAYLOADS;
                        }

                        if (hasOffsets)
                        {
                            flags = flags | PostingsEnum.OFFSETS;
                        }

                        postingsEnum = termsEnum.Postings(postingsEnum, flags);
                    }

                    if (!(postingsEnum != null))
                        Debug.Fail("termsEnum=" + termsEnum + " hasPositions=" + hasPositions);
                    int lastDocID = -1;
                    while (true)
                    {
                        int docID = postingsEnum.NextDoc();
                        if (docID == PostingsEnum.NO_MORE_DOCS)
                        {
                            break;
                        }

                        if (!(docID > lastDocID))
                            Debug.Fail("docID>lastDocID");
                        lastDocID = docID;
                        if (hasFreqs)
                        {
                            int freq = postingsEnum.Freq();
                            if (!(freq > 0))
                                Debug.Fail("freq>0");
                            if (hasPositions)
                            {
                                int lastPos = -1;
                                int lastStartOffset = -1;
                                for (int i = 0; i < freq; i++)
                                {
                                    int pos = postingsEnum.NextPosition();
                                    if (!(pos >= lastPos))
                                        Debug.Fail("pos=" + pos + " vs lastPos=" + lastPos + " i=" + i + " freq=" + freq);
                                    if (!(pos <= IndexWriter.MAX_POSITION))
                                        Debug.Fail("pos=" + pos + " is > IndexWriter.MAX_POSITION=" + IndexWriter.MAX_POSITION);
                                    lastPos = pos;
                                    if (hasOffsets)
                                    {
                                        int startOffset = postingsEnum.StartOffset();
                                        int endOffset = postingsEnum.EndOffset();
                                        if (!(endOffset >= startOffset))
                                            Debug.Fail("endOffset>=startOffset");
                                        if (!(startOffset >= lastStartOffset))
                                            Debug.Fail("startOffset>=lastStartOffset");
                                        lastStartOffset = startOffset;
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }

        public override void Dispose()
        {
            @in.Dispose();
            // close again
            @in.Dispose();
        }
    }
}
