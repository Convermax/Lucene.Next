using Lucene.Index;
using Lucene.Util;

namespace Lucene.Codecs;

/// <summary>
/// Extension of <see cref="PostingsWriterBase"/>, adding a push API for writing each element of the
/// postings. This API is somewhat analogous to an XML SAX API, while <see cref="PostingsWriterBase"/> is
/// more like an XML DOM API.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="PostingsReaderBase"/>
public abstract class PushPostingsWriterBase : PostingsWriterBase
{
    // Reused in writeTerm
    private PostingsEnum postingsEnum;
    private int enumFlags;
    /// <summary>
    /// <see cref="FieldInfo"/> of current field being written.
    /// </summary>
    protected FieldInfo fieldInfo;
    /// <summary>
    /// <see cref="IndexOptions"/> of current field being written
    /// </summary>
    protected IndexOptions indexOptions;
    /// <summary>
    /// True if the current field writes freqs.
    /// </summary>
    protected bool writeFreqs;
    /// <summary>
    /// True if the current field writes positions.
    /// </summary>
    protected bool writePositions;
    /// <summary>
    /// True if the current field writes payloads.
    /// </summary>
    protected bool writePayloads;
    /// <summary>
    /// True if the current field writes offsets.
    /// </summary>
    protected bool writeOffsets;
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected PushPostingsWriterBase()
    {
    }

    /// <summary>
    /// Return a newly created empty TermState
    /// </summary>
    public abstract BlockTermState NewTermState();
    /// <summary>
    /// Start a new term. Note that a matching call to <see cref="FinishTerm(BlockTermState)"/> is done,
    /// only if the term has at least one document.
    /// </summary>
    public abstract void StartTerm(NumericDocValues norms);
    /// <summary>
    /// Finishes the current term. The provided <see cref="BlockTermState"/> contains the term's summary
    /// statistics, and will holds metadata from PBF when returned
    /// </summary>
    public abstract void FinishTerm(BlockTermState state);
    /// <summary>
    /// Sets the current field for writing, and returns the fixed length of long[] metadata (which is
    /// fixed per field), called when the writing switches to another field.
    /// </summary>
    public override void SetField(FieldInfo fieldInfo)
    {
        this.fieldInfo = fieldInfo;
        indexOptions = fieldInfo.GetIndexOptions();
        writeFreqs = indexOptions.Subsumes(IndexOptions.DOCS_AND_FREQS);
        writePositions = indexOptions.Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
        writeOffsets = indexOptions.Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS);
        writePayloads = fieldInfo.HasPayloads();
        if (writeFreqs == false)
        {
            enumFlags = 0;
        }
        else if (writePositions == false)
        {
            enumFlags = PostingsEnum.FREQS;
        }
        else if (writeOffsets == false)
        {
            if (writePayloads)
            {
                enumFlags = PostingsEnum.PAYLOADS;
            }
            else
            {
                enumFlags = PostingsEnum.POSITIONS;
            }
        }
        else
        {
            if (writePayloads)
            {
                enumFlags = PostingsEnum.PAYLOADS | PostingsEnum.OFFSETS;
            }
            else
            {
                enumFlags = PostingsEnum.OFFSETS;
            }
        }
    }

    public override BlockTermState WriteTerm(BytesRef term, TermsEnum termsEnum, FixedBitSet docsSeen, NormsProducer norms)
    {
        NumericDocValues normValues;
        if (fieldInfo.HasNorms() == false)
        {
            normValues = null;
        }
        else
        {
            normValues = norms.GetNorms(fieldInfo);
        }

        StartTerm(normValues);
        postingsEnum = termsEnum.Postings(postingsEnum, enumFlags);
        if (Asserts.Enabled && !(postingsEnum != null))
            throw new InvalidOperationException("postingsEnum!=null");
        int docFreq = 0;
        long totalTermFreq = 0;
        while (true)
        {
            int docID = postingsEnum.NextDoc();
            if (docID == PostingsEnum.NO_MORE_DOCS)
            {
                break;
            }

            docFreq++;
            docsSeen.Set(docID);
            int freq;
            if (writeFreqs)
            {
                freq = postingsEnum.Freq();
                totalTermFreq += freq;
            }
            else
            {
                freq = -1;
            }

            StartDoc(docID, freq);
            if (writePositions)
            {
                for (int i = 0; i < freq; i++)
                {
                    int pos = postingsEnum.NextPosition();
                    BytesRef payload = writePayloads ? postingsEnum.GetPayload() : null;
                    int startOffset;
                    int endOffset;
                    if (writeOffsets)
                    {
                        startOffset = postingsEnum.StartOffset();
                        endOffset = postingsEnum.EndOffset();
                    }
                    else
                    {
                        startOffset = -1;
                        endOffset = -1;
                    }

                    AddPosition(pos, payload, startOffset, endOffset);
                }
            }

            FinishDoc();
        }

        if (docFreq == 0)
        {
            return null;
        }
        else
        {
            BlockTermState state = NewTermState();
            state.docFreq = docFreq;
            state.totalTermFreq = writeFreqs ? totalTermFreq : -1;
            FinishTerm(state);
            return state;
        }
    }

    /// <summary>
    /// Adds a new doc in this term. <c>freq</c> will be -1 when term frequencies are omitted for
    /// the field.
    /// </summary>
    public abstract void StartDoc(int docID, int freq);
    /// <summary>
    /// Add a new position and payload, and start/end offset. A null payload means no payload; a
    /// non-null payload with zero length also means no payload. Caller may reuse the <see cref="BytesRef"/>
    /// for the payload between calls (method must fully consume the payload). <c>startOffset</c>
    /// and <c>endOffset</c> will be -1 when offsets are not indexed.
    /// </summary>
    public abstract void AddPosition(int position, BytesRef payload, int startOffset, int endOffset);
    /// <summary>
    /// Called when we are done adding positions and payloads for each doc.
    /// </summary>
    public abstract void FinishDoc();
}
