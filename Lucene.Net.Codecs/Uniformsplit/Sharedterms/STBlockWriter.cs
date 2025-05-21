using Org.Apache.Lucene.Codecs.Uniformsplit;
using Org.Apache.Lucene.Store;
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

namespace Org.Apache.Lucene.Codecs.Uniformsplit.Sharedterms;
public class STBlockWriter : BlockWriter
{
    protected readonly HashSet<FieldMetadata> fieldsInBlock;
    public STBlockWriter(Org.Apache.Lucene.Store.IndexOutput blockOutput, int targetNumBlockLines, int deltaNumLines, BlockEncoder blockEncoder) : base(blockOutput, targetNumBlockLines, deltaNumLines, blockEncoder)
    {
        fieldsInBlock = new HashSet();
    }

    /// <summary>
    /// Adds a new {@link BlockLine} term for the current field.
    /// 
    /// <p>This method determines whether the new term is part of the current block, or if it is part
    /// of the next block. In the latter case, a new block is started (including one or more of the
    /// lastly added lines), the current block is written to the block file, and the current block key
    /// is added to the {@link org.apache.lucene.codecs.uniformsplit.IndexDictionary.Builder}.
    /// </summary>
    /// <param name = "term">The block line term. The {@link BytesRef} instance is used directly, the caller is
    ///     responsible to make a deep copy if needed. This is required because we keep a list of block
    ///     lines until we decide to write the current block, and each line must have a different term
    ///     instance.</param>
    /// <param name = "termStates">Block line details for all fields in the line.</param>
    /// <param name = "dictionaryBuilder">to which the block keys are added.</param>
    public virtual void AddLine(BytesRef term, IList<FieldMetadataTermState> termStates, IndexDictionary.Builder dictionaryBuilder)
    {
        if (termStates.IsEmpty())
        {
            return;
        }

        int mdpLength = TermBytes.ComputeMdpLength(lastTerm, term);
        blockLines.Add(new STBlockLine(new TermBytes(mdpLength, term), termStates));
        lastTerm = term;
        if (blockLines.Count >= targetNumBlockLines + deltaNumLines)
        {
            SplitAndWriteBlock(dictionaryBuilder);
        }
    }

    protected override void FinishLastBlock(IndexDictionary.Builder dictionaryBuilder)
    {
        // Make this method accessible to package.
        base.FinishLastBlock(dictionaryBuilder);
    }

    protected override BlockLine.Serializer CreateBlockLineSerializer()
    {
        return new STBlockLine.Serializer();
    }

    protected override void WriteBlockLine(bool isIncrementalEncodingSeed, BlockLine line, BlockLine previousLine)
    {
        blockLineWriter.WriteLine(blockLinesWriteBuffer, line, previousLine, Math.ToIntExact(termStatesWriteBuffer.Count), isIncrementalEncodingSeed);
        ((STBlockLine.Serializer)(blockLineWriter)).WriteLineTermStates(termStatesWriteBuffer, (STBlockLine)(line), termStateSerializer);
        ((STBlockLine)(line)).CollectFields(fieldsInBlock);
    }

    protected override void UpdateFieldMetadata(long blockStartFP)
    {
        if (!(!fieldsInBlock.IsEmpty()))
            Debug.Fail("!fieldsInBlock.IsEmpty()");
        foreach (FieldMetadata fieldMetadata in fieldsInBlock)
        {
            if (fieldMetadata.GetFirstBlockStartFP() == -1)
            {
                fieldMetadata.SetFirstBlockStartFP(blockStartFP);
            }

            fieldMetadata.SetLastBlockStartFP(blockStartFP);
        }

        fieldsInBlock.Clear();
    }
}