using Lucene.Codecs;
using Lucene.Index;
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

namespace Lucene.Codecs.Uniformsplit;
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
    /// Updates the field stats with the given {@link BlockTermState} for the current block line (for
    /// one term).
    /// </summary>
    public virtual void UpdateStats(BlockTermState state)
    {
        if (Asserts.Enabled && !(isMutable))
            throw new InvalidOperationException("isMutable");
        if (Asserts.Enabled && !(state.docFreq > 0))
            throw new InvalidOperationException("state.docFreq>0");
        sumDocFreq += state.docFreq;
        if (state.totalTermFreq > 0)
        {
            sumTotalTermFreq += state.totalTermFreq;
        }

        numTerms++;
    }

    /// <summary>
    /// Provides the {@link FixedBitSet} to keep track of the docs seen when calling {@link
    /// lucene.codecs.PostingsWriterBase#writeTerm(BytesRef, TermsEnum, FixedBitSet,
    /// lucene.codecs.NormsProducer)}.
    /// 
    /// <p>The returned {@link FixedBitSet} is created once in this {@link FieldMetadata} constructor.
    /// </summary>
    /// <returns>The {@link FixedBitSet} for the docs seen, during segment writing; or null if this
    ///     {@link FieldMetadata} is created immutable during segment reading.</returns>
    public virtual FixedBitSet GetDocsSeen()
    {
        return docsSeen;
    }

    public virtual FieldInfo GetFieldInfo()
    {
        return fieldInfo;
    }

    public virtual long GetSumDocFreq()
    {
        return sumDocFreq;
    }

    public virtual long GetNumTerms()
    {
        return numTerms;
    }

    public virtual long GetSumTotalTermFreq()
    {
        return sumTotalTermFreq;
    }

    public virtual int GetDocCount()
    {
        return isMutable ? docsSeen.Cardinality() : docCount;
    }

    /// <summary>
    /// </summary>
    /// <returns>The file pointer to the start of the first block of the field.</returns>
    public virtual long GetFirstBlockStartFP()
    {
        return firstBlockStartFP;
    }

    /// <summary>
    /// Sets the file pointer to the start of the first block of the field.
    /// </summary>
    public virtual void SetFirstBlockStartFP(long firstBlockStartFP)
    {
        if (Asserts.Enabled && !(isMutable))
            throw new InvalidOperationException("isMutable");
        this.firstBlockStartFP = firstBlockStartFP;
    }

    /// <summary>
    /// </summary>
    /// <returns>The start file pointer for the last block of the field.</returns>
    public virtual long GetLastBlockStartFP()
    {
        return lastBlockStartFP;
    }

    /// <summary>
    /// Sets the file pointer after the end of the last block of the field.
    /// </summary>
    public virtual void SetLastBlockStartFP(long lastBlockStartFP)
    {
        if (Asserts.Enabled && !(isMutable))
            throw new InvalidOperationException("isMutable");
        this.lastBlockStartFP = lastBlockStartFP;
    }

    /// <summary>
    /// </summary>
    /// <returns>The file pointer to the start of the dictionary of the field.</returns>
    public virtual long GetDictionaryStartFP()
    {
        return dictionaryStartFP;
    }

    /// <summary>
    /// Sets the file pointer to the start of the dictionary of the field.
    /// </summary>
    public virtual void SetDictionaryStartFP(long dictionaryStartFP)
    {
        if (Asserts.Enabled && !(isMutable))
            throw new InvalidOperationException("isMutable");
        this.dictionaryStartFP = dictionaryStartFP;
    }

    public virtual void SetLastTerm(BytesRef lastTerm)
    {
        if (Asserts.Enabled && !(lastTerm != null))
            throw new InvalidOperationException("lastTerm!=null");
        this.lastTerm = lastTerm;
    }

    public virtual BytesRef GetLastTerm()
    {
        return lastTerm;
    }

    /// <summary>
    /// Reads/writes field metadata.
    /// </summary>
    public class Serializer
    {
        /// <summary>
        /// Stateless singleton.
        /// </summary>
        public static readonly Serializer INSTANCE = new Serializer();
        public virtual void Write(Lucene.Store.DataOutput output, FieldMetadata fieldMetadata)
        {
            if (Asserts.Enabled && !(fieldMetadata.dictionaryStartFP >= 0))
                throw new InvalidOperationException("fieldMetadata.dictionaryStartFP>=0");
            if (Asserts.Enabled && !(fieldMetadata.firstBlockStartFP >= 0))
                throw new InvalidOperationException("fieldMetadata.firstBlockStartFP>=0");
            if (Asserts.Enabled && !(fieldMetadata.lastBlockStartFP >= 0))
                throw new InvalidOperationException("fieldMetadata.lastBlockStartFP>=0");
            if (Asserts.Enabled && !(fieldMetadata.numTerms > 0))
                throw new InvalidOperationException("There should be at least one term for field " + fieldMetadata.fieldInfo.name + ": " + fieldMetadata.numTerms);
            if (Asserts.Enabled && !(fieldMetadata.firstBlockStartFP <= fieldMetadata.lastBlockStartFP))
                throw new InvalidOperationException("start: " + fieldMetadata.firstBlockStartFP + " end: " + fieldMetadata.lastBlockStartFP);
            if (Asserts.Enabled && !(fieldMetadata.lastTerm != null))
                throw new InvalidOperationException("you must set the last term");
            output.WriteVInt(fieldMetadata.fieldInfo.number);
            output.WriteVLong(fieldMetadata.numTerms);
            output.WriteVLong(fieldMetadata.sumDocFreq);
            if (fieldMetadata.fieldInfo.GetIndexOptions().Subsumes(IndexOptions.DOCS_AND_FREQS))
            {
                if (Asserts.Enabled && !(fieldMetadata.sumTotalTermFreq >= fieldMetadata.sumDocFreq))
                    throw new InvalidOperationException("sumTotalFQ: " + fieldMetadata.sumTotalTermFreq + " sumDocFQ: " + fieldMetadata.sumDocFreq);
                output.WriteVLong(fieldMetadata.sumTotalTermFreq - fieldMetadata.sumDocFreq);
            }

            output.WriteVInt(fieldMetadata.GetDocCount());
            output.WriteVLong(fieldMetadata.dictionaryStartFP);
            output.WriteVLong(fieldMetadata.firstBlockStartFP);
            output.WriteVLong(fieldMetadata.lastBlockStartFP);
            if (fieldMetadata.lastTerm.length > 0)
            {
                output.WriteVInt(fieldMetadata.lastTerm.length);
                output.WriteBytes(fieldMetadata.lastTerm.bytes, fieldMetadata.lastTerm.offset, fieldMetadata.lastTerm.length);
            }
            else
            {
                output.WriteVInt(0);
            }
        }

        public virtual FieldMetadata Read(Lucene.Store.DataInput input, FieldInfos fieldInfos, int maxNumDocs)
        {
            int fieldId = input.ReadVInt();
            FieldInfo fieldInfo = fieldInfos.FieldInfo(fieldId);
            if (fieldInfo == null)
            {
                throw new Lucene.Index.CorruptIndexException("Illegal field id= " + fieldId, input);
            }

            FieldMetadata fieldMetadata = new FieldMetadata(fieldInfo, 0, false);
            fieldMetadata.numTerms = input.ReadVLong();
            if (fieldMetadata.numTerms <= 0)
            {
                throw new Lucene.Index.CorruptIndexException("Illegal number of terms= " + fieldMetadata.numTerms + " for field= " + fieldId, input);
            }

            fieldMetadata.sumDocFreq = input.ReadVLong();
            fieldMetadata.sumTotalTermFreq = fieldMetadata.sumDocFreq;
            if (fieldMetadata.fieldInfo.GetIndexOptions().Subsumes(IndexOptions.DOCS_AND_FREQS))
            {
                fieldMetadata.sumTotalTermFreq += input.ReadVLong();
                if (fieldMetadata.sumTotalTermFreq < fieldMetadata.sumDocFreq)
                {
                    // #positions must be >= #postings.
                    throw new Lucene.Index.CorruptIndexException("Illegal sumTotalTermFreq= " + fieldMetadata.sumTotalTermFreq + " sumDocFreq= " + fieldMetadata.sumDocFreq + " for field= " + fieldId, input);
                }
            }

            fieldMetadata.docCount = input.ReadVInt();
            if (fieldMetadata.docCount < 0 || fieldMetadata.docCount > maxNumDocs)
            {
                // #docs with field must be <= #docs.
                throw new Lucene.Index.CorruptIndexException("Illegal number of docs= " + fieldMetadata.docCount + " maxNumDocs= " + maxNumDocs + " for field=" + fieldId, input);
            }

            if (fieldMetadata.sumDocFreq < fieldMetadata.docCount)
            {
                // #postings must be >= #docs with field.
                throw new Lucene.Index.CorruptIndexException("Illegal sumDocFreq= " + fieldMetadata.sumDocFreq + " docCount= " + fieldMetadata.docCount + " for field= " + fieldId, input);
            }

            fieldMetadata.dictionaryStartFP = input.ReadVLong();
            fieldMetadata.firstBlockStartFP = input.ReadVLong();
            fieldMetadata.lastBlockStartFP = input.ReadVLong();
            int lastTermLength = input.ReadVInt();
            BytesRef lastTerm = new BytesRef(lastTermLength);
            if (lastTermLength > 0)
            {
                input.ReadBytes(lastTerm.bytes, 0, lastTermLength);
                lastTerm.length = lastTermLength;
            }
            else if (lastTermLength < 0)
            {
                throw new Lucene.Index.CorruptIndexException("Illegal last term length= " + lastTermLength + " for field= " + fieldId, input);
            }

            fieldMetadata.SetLastTerm(lastTerm);
            return fieldMetadata;
        }
    }
}