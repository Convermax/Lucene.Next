using Lucene.Store;
using Lucene.Index;
using Lucene.Util;

namespace Lucene.Codecs.UniformSplit;

/// <summary>
/// <para>
/// Metadata and stats for one field in the index.
/// </para>
/// <para>
/// There is only one instance of <see cref="FieldMetadata"/> per <see cref="FieldInfo"/>.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class FieldMetadata
{
    protected readonly FieldInfo fieldInfo;
    protected readonly bool isMutable;
    protected readonly FixedBitSet docsSeen;
    protected long sumDocFreq;
    protected long numTerms;
    protected long sumTotalTermFreq;
    protected int docCount;
    protected long dictionaryStartFP;
    protected long firstBlockStartFP;
    protected long lastBlockStartFP;
    protected BytesRef lastTerm;
    /// <summary>
    /// Constructs field metadata for writing.
    /// </summary>
    /// <param name = "maxDoc">The total number of documents in the segment being written.</param>
    public FieldMetadata(FieldInfo fieldInfo, int maxDoc) : this(fieldInfo, maxDoc, true)
    {
    }

    /// <summary>
    /// Constructs immutable virtual field metadata for reading.
    /// </summary>
    public FieldMetadata(long dictionaryStartFP, long firstBlockStartFP, long lastBlockStartFP, BytesRef lastTerm) : this(null, 0, false)
    {
        this.dictionaryStartFP = dictionaryStartFP;
        this.firstBlockStartFP = firstBlockStartFP;
        this.lastBlockStartFP = lastBlockStartFP;
        this.lastTerm = lastTerm;
    }

    /// <summary>
    /// Constructs field metadata for reading or writing.
    /// </summary>
    /// <param name = "maxDoc">The total number of documents in the segment being written.</param>
    /// <param name = "isMutable">Set true if this FieldMetadata is created for writing the index. Set false if
    ///     it is used for reading the index.</param>
    protected FieldMetadata(FieldInfo fieldInfo, int maxDoc, bool isMutable)
    {
        if (Asserts.Enabled && !(isMutable || maxDoc == 0))
            throw new InvalidOperationException("isMutable||maxDoc==0");
        this.fieldInfo = fieldInfo;
        this.isMutable = isMutable;
        // docsSeen must not be set if this FieldMetadata is immutable, that means it is used for
        // reading the index.
        this.docsSeen = isMutable ? new FixedBitSet(maxDoc) : null;
        this.dictionaryStartFP = -1;
        this.firstBlockStartFP = -1;
        this.lastBlockStartFP = -1;
    }

    /// <summary>
    /// Updates the field stats with the given <see cref="Lucene.Codecs.BlockTermState"/> for the current block line (for
    /// one term).
    /// </summary>
    public virtual void UpdateStats(BlockTermState state)
    {
        if (Asserts.Enabled && !isMutable)
            throw new InvalidOperationException("isMutable");
        if (Asserts.Enabled && !(state.DocFreq > 0))
            throw new InvalidOperationException("state.docFreq>0");
        sumDocFreq += state.DocFreq;
        if (state.TotalTermFreq > 0)
        {
            sumTotalTermFreq += state.TotalTermFreq;
        }

        numTerms++;
    }

    /// <summary>
    /// <para>
    /// Provides the <see cref="FixedBitSet"/> to keep track of the docs seen when calling <c>lucene.codecs.PostingsWriterBase.WriteTerm(BytesRef, TermsEnum, FixedBitSet, lucene.codecs.NormsProducer)</c>.
    /// </para>
    /// <para>
    /// The returned <see cref="FixedBitSet"/> is created once in this <see cref="Lucene.Codecs.UniformSplit.FieldMetadata"/> constructor.
    /// </para>
    /// </summary>
    /// <returns>The <see cref="FixedBitSet"/> for the docs seen, during segment writing; or null if this
    ///     <see cref="Lucene.Codecs.UniformSplit.FieldMetadata"/> is created immutable during segment reading.</returns>
    public virtual FixedBitSet DocsSeen => docsSeen;

    public virtual FieldInfo FieldInfo => fieldInfo;

    public virtual long SumDocFreq => sumDocFreq;

    public virtual long NumTerms => numTerms;

    public virtual long SumTotalTermFreq => sumTotalTermFreq;

    public virtual int DocCount => isMutable ? docsSeen.Cardinality() : docCount;

    /// <summary>
    /// Gets or sets the file pointer to the start of the first block of the field.
    /// </summary>
    public virtual long FirstBlockStartFP
    {
        get => firstBlockStartFP;
        set
        {
            if (Asserts.Enabled && !isMutable)
                throw new InvalidOperationException("isMutable");
            this.firstBlockStartFP = value;
        }
    }

    /// <summary>
    /// Gets or sets the file pointer after the end of the last block of the field.
    /// </summary>
    public virtual long LastBlockStartFP
    {
        get => lastBlockStartFP;
        set
        {
            if (Asserts.Enabled && !isMutable)
                throw new InvalidOperationException("isMutable");
            this.lastBlockStartFP = value;
        }
    }

    /// <summary>
    /// Gets or sets the file pointer to the start of the dictionary of the field.
    /// </summary>
    public virtual long DictionaryStartFP
    {
        get => dictionaryStartFP;
        set
        {
            if (Asserts.Enabled && !isMutable)
                throw new InvalidOperationException("isMutable");
            this.dictionaryStartFP = value;
        }
    }

    public virtual BytesRef LastTerm
    {
        get => lastTerm;
        set
        {
            if (Asserts.Enabled && !(value != null))
                throw new InvalidOperationException("lastTerm!=null");
            this.lastTerm = value;
        }
    }

    /// <summary>
    /// Reads/writes field metadata.
    /// </summary>
    public class Serializer
    {
        /// <summary>
        /// Stateless singleton.
        /// </summary>
        public static readonly Serializer Instance = new Serializer();
        public virtual void Write(DataOutput output, FieldMetadata fieldMetadata)
        {
            if (Asserts.Enabled && !(fieldMetadata.dictionaryStartFP >= 0))
                throw new InvalidOperationException("fieldMetadata.dictionaryStartFP>=0");
            if (Asserts.Enabled && !(fieldMetadata.firstBlockStartFP >= 0))
                throw new InvalidOperationException("fieldMetadata.firstBlockStartFP>=0");
            if (Asserts.Enabled && !(fieldMetadata.lastBlockStartFP >= 0))
                throw new InvalidOperationException("fieldMetadata.lastBlockStartFP>=0");
            if (Asserts.Enabled && !(fieldMetadata.numTerms > 0))
                throw new InvalidOperationException("There should be at least one term for field " + fieldMetadata.fieldInfo.Name + ": " + fieldMetadata.numTerms);
            if (Asserts.Enabled && !(fieldMetadata.firstBlockStartFP <= fieldMetadata.lastBlockStartFP))
                throw new InvalidOperationException("start: " + fieldMetadata.firstBlockStartFP + " end: " + fieldMetadata.lastBlockStartFP);
            if (Asserts.Enabled && !(fieldMetadata.lastTerm != null))
                throw new InvalidOperationException("you must set the last term");
            output.WriteVInt(fieldMetadata.fieldInfo.Number);
            output.WriteVLong(fieldMetadata.numTerms);
            output.WriteVLong(fieldMetadata.sumDocFreq);
            if (fieldMetadata.fieldInfo.IndexOptions.Subsumes(IndexOptions.DocsAndFreqs))
            {
                if (Asserts.Enabled && !(fieldMetadata.sumTotalTermFreq >= fieldMetadata.sumDocFreq))
                    throw new InvalidOperationException("sumTotalFQ: " + fieldMetadata.sumTotalTermFreq + " sumDocFQ: " + fieldMetadata.sumDocFreq);
                output.WriteVLong(fieldMetadata.sumTotalTermFreq - fieldMetadata.sumDocFreq);
            }

            output.WriteVInt(fieldMetadata.DocCount);
            output.WriteVLong(fieldMetadata.dictionaryStartFP);
            output.WriteVLong(fieldMetadata.firstBlockStartFP);
            output.WriteVLong(fieldMetadata.lastBlockStartFP);
            if (fieldMetadata.lastTerm.Length > 0)
            {
                output.WriteVInt(fieldMetadata.lastTerm.Length);
                output.WriteBytes(fieldMetadata.lastTerm.Bytes, fieldMetadata.lastTerm.Offset, fieldMetadata.lastTerm.Length);
            }
            else
            {
                output.WriteVInt(0);
            }
        }

        public virtual FieldMetadata Read(DataInput input, FieldInfos fieldInfos, int maxNumDocs)
        {
            int fieldId = input.ReadVInt();
            FieldInfo fieldInfo = fieldInfos.GetFieldInfo(fieldId);
            if (fieldInfo == null)
            {
                throw new CorruptIndexException("Illegal field id= " + fieldId, input);
            }

            FieldMetadata fieldMetadata = new FieldMetadata(fieldInfo, 0, false);
            fieldMetadata.numTerms = input.ReadVLong();
            if (fieldMetadata.numTerms <= 0)
            {
                throw new CorruptIndexException("Illegal number of terms= " + fieldMetadata.numTerms + " for field= " + fieldId, input);
            }

            fieldMetadata.sumDocFreq = input.ReadVLong();
            fieldMetadata.sumTotalTermFreq = fieldMetadata.sumDocFreq;
            if (fieldMetadata.fieldInfo.IndexOptions.Subsumes(IndexOptions.DocsAndFreqs))
            {
                fieldMetadata.sumTotalTermFreq += input.ReadVLong();
                if (fieldMetadata.sumTotalTermFreq < fieldMetadata.sumDocFreq)
                {
                    // #positions must be >= #postings.
                    throw new CorruptIndexException("Illegal sumTotalTermFreq= " + fieldMetadata.sumTotalTermFreq + " sumDocFreq= " + fieldMetadata.sumDocFreq + " for field= " + fieldId, input);
                }
            }

            fieldMetadata.docCount = input.ReadVInt();
            if (fieldMetadata.docCount < 0 || fieldMetadata.docCount > maxNumDocs)
            {
                // #docs with field must be <= #docs.
                throw new CorruptIndexException("Illegal number of docs= " + fieldMetadata.docCount + " maxNumDocs= " + maxNumDocs + " for field=" + fieldId, input);
            }

            if (fieldMetadata.sumDocFreq < fieldMetadata.docCount)
            {
                // #postings must be >= #docs with field.
                throw new CorruptIndexException("Illegal sumDocFreq= " + fieldMetadata.sumDocFreq + " docCount= " + fieldMetadata.docCount + " for field= " + fieldId, input);
            }

            fieldMetadata.dictionaryStartFP = input.ReadVLong();
            fieldMetadata.firstBlockStartFP = input.ReadVLong();
            fieldMetadata.lastBlockStartFP = input.ReadVLong();
            int lastTermLength = input.ReadVInt();
            BytesRef lastTerm = new BytesRef(lastTermLength);
            if (lastTermLength > 0)
            {
                input.ReadBytes(lastTerm.Bytes, 0, lastTermLength);
                lastTerm.Length = lastTermLength;
            }
            else if (lastTermLength < 0)
            {
                throw new CorruptIndexException("Illegal last term length= " + lastTermLength + " for field= " + fieldId, input);
            }

            fieldMetadata.LastTerm = lastTerm;
            return fieldMetadata;
        }
    }
}
