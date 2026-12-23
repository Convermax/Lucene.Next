using static Lucene.Search.DocIdSetIterator;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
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

namespace Lucene.Codecs;
public abstract class TermVectorsWriter : IDisposable, Accountable
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected TermVectorsWriter()
    {
    }

    /// <summary>
    /// Called before writing the term vectors of the document. {@link #startField(FieldInfo, int,
    /// boolean, boolean, boolean)} will be called <code>numVectorFields</code> times. Note that if
    /// term vectors are enabled, this is called even if the document has no vector fields, in this
    /// case <code>numVectorFields</code> will be zero.
    /// </summary>
    public abstract void StartDocument(int numVectorFields);
    /// <summary>
    /// Called after a doc and all its fields have been added.
    /// </summary>
    public virtual void FinishDocument()
    {
    }

    /// <summary>
    /// Called before writing the terms of the field. {@link #startTerm(BytesRef, int)} will be called
    /// <code>numTerms</code> times.
    /// </summary>
    public abstract void StartField(FieldInfo info, int numTerms, bool positions, bool offsets, bool payloads);
    /// <summary>
    /// Called after a field and all its terms have been added.
    /// </summary>
    public virtual void FinishField()
    {
    }

    /// <summary>
    /// Adds a term and its term frequency <code>freq</code>. If this field has positions and/or
    /// offsets enabled, then {@link #addPosition(int, int, int, BytesRef)} will be called <code>freq
    /// </code> times respectively.
    /// </summary>
    public abstract void StartTerm(BytesRef term, int freq);
    /// <summary>
    /// Called after a term and all its positions have been added.
    /// </summary>
    public virtual void FinishTerm()
    {
    }

    /// <summary>
    /// Adds a term position and offsets
    /// </summary>
    public abstract void AddPosition(int position, int startOffset, int endOffset, BytesRef payload);
    /// <summary>
    /// Called before {@link #close()}, passing in the number of documents that were written. Note that
    /// this is intentionally redundant (equivalent to the number of calls to {@link
    /// #startDocument(int)}, but a Codec should check that this is the case to detect the JRE bug
    /// described in LUCENE-1282.
    /// </summary>
    public abstract void Finish(int numDocs);
    /// <summary>
    /// Called by IndexWriter when writing new segments.
    /// 
    /// <p>This is an expert API that allows the codec to consume positions and offsets directly from
    /// the indexer.
    /// 
    /// <p>The default implementation calls {@link #addPosition(int, int, int, BytesRef)}, but
    /// subclasses can override this if they want to efficiently write all the positions, then all the
    /// offsets, for example.
    /// 
    /// <p>NOTE: This API is extremely expert and subject to change or removal!!!
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
     // TODO: we should probably nuke this and make a more efficient 4.x format
    // PreFlex-RW could then be slow and buffer (it's only used in tests...)
    public virtual void AddProx(int numProx, Lucene.Store.DataInput positions, Lucene.Store.DataInput offsets)
    {
        int position = 0;
        int lastOffset = 0;
        BytesRefBuilder payload = null;
        for (int i = 0; i < numProx; i++)
        {
            int startOffset;
            int endOffset;
            BytesRef thisPayload;
            if (positions == null)
            {
                position = -1;
                thisPayload = null;
            }
            else
            {
                int code = positions.ReadVInt();
                position += code >>> 1;
                if ((code & 1) != 0)
                {
                    // This position has a payload
                    int payloadLength = positions.ReadVInt();
                    if (payload == null)
                    {
                        payload = new BytesRefBuilder();
                    }

                    payload.GrowNoCopy(payloadLength);
                    positions.ReadBytes(payload.Bytes(), 0, payloadLength);
                    payload.SetLength(payloadLength);
                    thisPayload = payload.Get();
                }
                else
                {
                    thisPayload = null;
                }
            }

            if (offsets == null)
            {
                startOffset = endOffset = -1;
            }
            else
            {
                startOffset = lastOffset + offsets.ReadVInt();
                endOffset = startOffset + offsets.ReadVInt();
                lastOffset = endOffset;
            }

            AddPosition(position, startOffset, endOffset, thisPayload);
        }
    }

    private class TermVectorsMergeSub : DocIDMerger<TermVectorsMergeSub>.Sub
    {
        internal readonly TermVectorsReader reader;
        private readonly int maxDoc;
        internal int docID = -1;
        public TermVectorsMergeSub(MergeState.DocMap docMap, TermVectorsReader reader, int maxDoc) : base(docMap)
        {
            this.maxDoc = maxDoc;
            this.reader = reader;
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
    }

    /// <summary>
    /// Merges in the term vectors from the readers in <code>mergeState</code>. The default
    /// implementation skips over deleted documents, and uses {@link #startDocument(int)}, {@link
    /// #startField(FieldInfo, int, boolean, boolean, boolean)}, {@link #startTerm(BytesRef, int)},
    /// {@link #addPosition(int, int, int, BytesRef)}, and {@link #finish(int)}, returning the number
    /// of documents that were written. Implementations can override this method for more sophisticated
    /// merging (bulk-byte copying, etc).
    /// </summary>
    public virtual int Merge(MergeState mergeState)
    {
        IList<TermVectorsMergeSub> subs = new List<TermVectorsMergeSub>();
        for (int i = 0; i < mergeState.termVectorsReaders.Length; i++)
        {
            TermVectorsReader reader = mergeState.termVectorsReaders[i];
            if (reader != null)
            {
                mergeState.CheckAborted();
                reader.CheckIntegrity(mergeState.oneMerge);
            }

            subs.Add(new TermVectorsMergeSub(mergeState.docMaps[i], reader, mergeState.maxDocs[i]));
        }

        DocIDMerger<TermVectorsMergeSub> docIDMerger = DocIDMerger<TermVectorsMergeSub>.Of(subs, mergeState.needsIndexSort);
        int docCount = 0;
        while (true)
        {
            TermVectorsMergeSub sub = docIDMerger.Next();
            if (sub == null)
            {
                break;
            }

            // NOTE: it's very important to first assign to vectors then pass it to
            // termVectorsWriter.addAllDocVectors; see LUCENE-1282
            Fields vectors;
            if (sub.reader == null)
            {
                vectors = null;
            }
            else
            {
                vectors = sub.reader[sub.docID];
            }

            AddAllDocVectors(vectors, mergeState);
            docCount++;
        }

        Finish(docCount);
        return docCount;
    }

    /// <summary>
    /// Safe (but, slowish) default method to write every vector field in the document.
    /// </summary>
    protected void AddAllDocVectors(Fields vectors, MergeState mergeState)
    {
        if (vectors == null)
        {
            StartDocument(0);
            FinishDocument();
            return;
        }

        int numFields = vectors.Count();
        if (numFields == -1)
        {
            // count manually! TODO: Maybe enforce that Fields.size() returns something valid?
            numFields = 0;
            for (IEnumerator<string> it = vectors.GetEnumerator(); it.MoveNext();)
            {
                //it.Next();
                numFields++;
            }
        }

        StartDocument(numFields);
        string lastFieldName = null;
        Lucene.Index.TermsEnum termsEnum = null;
        PostingsEnum docsAndPositionsEnum = null;
        int fieldCount = 0;
        foreach (string fieldName in vectors)
        {
            fieldCount++;
            FieldInfo fieldInfo = mergeState.mergeFieldInfos.FieldInfo(fieldName);
            if (Asserts.Enabled && !(lastFieldName == null || string.CompareOrdinal(fieldName, lastFieldName) > 0))
                throw new InvalidOperationException("lastFieldName=" + lastFieldName + " fieldName=" + fieldName);
            lastFieldName = fieldName;
            Terms terms = vectors.Terms(fieldName);
            if (terms == null)
            {
                // FieldsEnum shouldn't lie...
                continue;
            }

            bool hasPositions = terms.HasPositions();
            bool hasOffsets = terms.HasOffsets();
            bool hasPayloads = terms.HasPayloads();
            if (Asserts.Enabled && !(!hasPayloads || hasPositions))
                throw new InvalidOperationException("!hasPayloads||hasPositions");
            int numTerms = (int)(terms.Size());
            if (numTerms == -1)
            {
                // count manually. It is stupid, but needed, as Terms.size() is not a mandatory statistics
                // function
                numTerms = 0;
                termsEnum = terms.GetEnumerator();
                while (termsEnum.Next() != null)
                {
                    numTerms++;
                }
            }

            StartField(fieldInfo, numTerms, hasPositions, hasOffsets, hasPayloads);
            termsEnum = terms.GetEnumerator();
            int termCount = 0;
            while (termsEnum.Next() != null)
            {
                termCount++;
                int freq = (int)(termsEnum.TotalTermFreq());
                StartTerm(termsEnum.Term(), freq);
                if (hasPositions || hasOffsets)
                {
                    docsAndPositionsEnum = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.OFFSETS | PostingsEnum.PAYLOADS);
                    if (Asserts.Enabled && !(docsAndPositionsEnum != null))
                        throw new InvalidOperationException("docsAndPositionsEnum!=null");
                    int docID = docsAndPositionsEnum.NextDoc();
                    if (Asserts.Enabled && !(docID != DocIdSetIterator.NO_MORE_DOCS))
                        throw new InvalidOperationException("docID!=DocIdSetIterator.NO_MORE_DOCS");
                    if (Asserts.Enabled && !(docsAndPositionsEnum.Freq() == freq))
                        throw new InvalidOperationException("docsAndPositionsEnum.Freq()==freq");
                    for (int posUpto = 0; posUpto < freq; posUpto++)
                    {
                        int pos = docsAndPositionsEnum.NextPosition();
                        int startOffset = docsAndPositionsEnum.StartOffset();
                        int endOffset = docsAndPositionsEnum.EndOffset();
                        BytesRef payload = docsAndPositionsEnum.GetPayload();
                        if (Asserts.Enabled && !(!hasPositions || pos >= 0))
                            throw new InvalidOperationException("!hasPositions||pos>=0");
                        AddPosition(pos, startOffset, endOffset, payload);
                    }
                }

                FinishTerm();
            }

            if (Asserts.Enabled && !(termCount == numTerms))
                throw new InvalidOperationException("termCount==numTerms");
            FinishField();
        }

        if (Asserts.Enabled && !(fieldCount == numFields))
            throw new InvalidOperationException("fieldCount==numFields");
        FinishDocument();
    }

    public abstract void Dispose();
    public abstract long RamBytesUsed();
}
