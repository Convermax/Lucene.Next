using Lucene.Store;
using Lucene.Index;
using Lucene.Search;
using Lucene.Util;
using static Lucene.Search.DocIdSetIterator;

namespace Lucene.Codecs;

/// <summary>
/// Codec API for writing term vectors:
///
/// <list type="number">
/// <item><description>For every document, <c>StartDocument(int)</c> is called, informing the Codec how many
///       fields will be written.</description></item>
/// <item><description><c>StartField(FieldInfo, int, bool, bool, bool)</c> is called for each field in
///       the document, informing the codec how many terms will be written for that field, and
///       whether or not positions, offsets, or payloads are enabled.</description></item>
/// <item><description>Within each field, <c>StartTerm(BytesRef, int)</c> is called for each term.</description></item>
/// <item><description>If offsets and/or positions are enabled, then <c>AddPosition(int, int, int, BytesRef)</c>
///       will be called for each term occurrence.</description></item>
/// <item><description>After all documents have been written, <c>Finish(int)</c> is called for
///       verification/sanity-checks.</description></item>
/// <item><description>Finally the writer is closed (<c>Dispose()</c>)</description></item>
/// </list>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class TermVectorsWriter : IDisposable, IAccountable
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected TermVectorsWriter()
    {
    }

    /// <summary>
    /// Called before writing the term vectors of the document. <see cref="StartField(FieldInfo, int, bool, bool, bool)"/> will be called <c>numVectorFields</c> times. Note that if
    /// term vectors are enabled, this is called even if the document has no vector fields, in this
    /// case <c>numVectorFields</c> will be zero.
    /// </summary>
    public abstract void StartDocument(int numVectorFields);
    /// <summary>
    /// Called after a doc and all its fields have been added.
    /// </summary>
    public virtual void FinishDocument()
    {
    }

    /// <summary>
    /// Called before writing the terms of the field. <see cref="StartTerm(BytesRef, int)"/> will be called
    /// <c>numTerms</c> times.
    /// </summary>
    public abstract void StartField(FieldInfo info, int numTerms, bool positions, bool offsets, bool payloads);
    /// <summary>
    /// Called after a field and all its terms have been added.
    /// </summary>
    public virtual void FinishField()
    {
    }

    /// <summary>
    /// Adds a term and its term frequency <c>freq</c>. If this field has positions and/or
    /// offsets enabled, then <see cref="AddPosition(int, int, int, BytesRef)"/> will be called <c>freq</c> times respectively.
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
    /// Called before <see cref="Dispose()"/>, passing in the number of documents that were written. Note that
    /// this is intentionally redundant (equivalent to the number of calls to <see cref="StartDocument(int)"/>, but a Codec should check that this is the case to detect the JRE bug
    /// described in LUCENE-1282.
    /// </summary>
    public abstract void Finish(int numDocs);
    // TODO: we should probably nuke this and make a more efficient 4.x format
    // PreFlex-RW could then be slow and buffer (it's only used in tests...)
    /// <summary>
    /// <para>
    /// Called by IndexWriter when writing new segments.
    /// </para>
    /// <para>
    /// This is an expert API that allows the codec to consume positions and offsets directly from
    /// the indexer.
    /// </para>
    /// <para>
    /// The default implementation calls <see cref="AddPosition(int, int, int, BytesRef)"/>, but
    /// subclasses can override this if they want to efficiently write all the positions, then all the
    /// offsets, for example.
    /// </para>
    /// <para>
    /// NOTE: This API is extremely expert and subject to change or removal!!!
    /// </para>
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public virtual void AddProx(int numProx, DataInput positions, DataInput offsets)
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
    /// Merges in the term vectors from the readers in <c>mergeState</c>. The default
    /// implementation skips over deleted documents, and uses <see cref="StartDocument(int)"/>, <see cref="StartField(FieldInfo, int, bool, bool, bool)"/>, <see cref="StartTerm(BytesRef, int)"/>,
    /// <see cref="AddPosition(int, int, int, BytesRef)"/>, and <see cref="Finish(int)"/>, returning the number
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
        TermsEnum termsEnum = null;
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
            int numTerms = (int)terms.Size();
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
                int freq = (int)termsEnum.TotalTermFreq();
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
