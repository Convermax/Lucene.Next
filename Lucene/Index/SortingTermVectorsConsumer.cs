using Lucene.Codecs;
using Lucene.Codecs.Lucene90.Compressing;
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

namespace Lucene.Index;
internal sealed class SortingTermVectorsConsumer : TermVectorsConsumer
{
    private static readonly TermVectorsFormat TEMP_TERM_VECTORS_FORMAT = new Lucene90CompressingTermVectorsFormat("TempTermVectors", "", SortingStoredFieldsConsumer.NO_COMPRESSION, 8 * 1024, 128, 10);
    internal TrackingTmpOutputDirectoryWrapper tmpDirectory;
    internal SortingTermVectorsConsumer(IntBlockPool.Allocator intBlockAllocator, ByteBlockPool.Allocator byteBlockAllocator, Lucene.Store.Directory directory, Lucene.Index.SegmentInfo info, Codec codec) : base(intBlockAllocator, byteBlockAllocator, directory, info, codec)
    {
    }

    internal override void Flush(Dictionary<string, TermsHashPerField> fieldsToFlush, SegmentWriteState state, Lucene.Index.Sorter.DocMap sortMap, NormsProducer norms)
    {
        base.Flush(fieldsToFlush, state, sortMap, norms);
        if (tmpDirectory != null)
        {
            TermVectorsReader reader = TEMP_TERM_VECTORS_FORMAT.VectorsReader(tmpDirectory, state.segmentInfo, state.fieldInfos, IOContext.READONCE_SINGLETHREAD.OverrideHints(DataAccessHint.RANDOM));
            // Don't pull a merge instance, since merge instances optimize for
            // sequential access while term vectors will likely be accessed in random
            // order here.
            TermVectorsWriter writer = codec.TermVectorsFormat().VectorsWriter(state.directory, state.segmentInfo, state.context);
            try
            {
                reader.CheckIntegrity(null);
                for (int docID = 0; docID < state.segmentInfo.MaxDoc(); docID++)
                {
                    Fields vectors = reader[sortMap == null ? docID : sortMap.NewToOld(docID)];
                    WriteTermVectors(writer, vectors, state.fieldInfos);
                }

                writer.Finish(state.segmentInfo.MaxDoc());
            }
            finally
            {
                IOUtils.Dispose(reader, writer);
                IOUtils.DeleteFiles(tmpDirectory, tmpDirectory.GetTemporaryFiles().Values());
            }
        }
    }

    internal override void InitTermVectorsWriter()
    {
        if (writer == null)
        {
            Lucene.Store.IOContext context = IOContext.Flush(new FlushInfo(lastDocID, bytesUsed.Get()));
            tmpDirectory = new TrackingTmpOutputDirectoryWrapper(directory);
            writer = TEMP_TERM_VECTORS_FORMAT.VectorsWriter(tmpDirectory, info, context);
            lastDocID = 0;
        }
    }

    public override void Abort()
    {
        try
        {
            base.Abort();
        }
        finally
        {
            if (tmpDirectory != null)
            {
                IOUtils.DeleteFilesIgnoringExceptions(tmpDirectory, tmpDirectory.GetTemporaryFiles().Values());
            }
        }
    }

    /// <summary>
    /// Safe (but, slowish) default method to copy every vector field in the provided {@link
    /// TermVectorsWriter}.
    /// </summary>
    private static void WriteTermVectors(TermVectorsWriter writer, Fields vectors, FieldInfos fieldInfos)
    {
        if (vectors == null)
        {
            writer.StartDocument(0);
            writer.FinishDocument();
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

        writer.StartDocument(numFields);
        string lastFieldName = null;
        Lucene.Index.TermsEnum termsEnum = null;
        PostingsEnum docsAndPositionsEnum = null;
        int fieldCount = 0;
        foreach (string fieldName in vectors)
        {
            fieldCount++;
            FieldInfo fieldInfo = fieldInfos.FieldInfo(fieldName);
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

            writer.StartField(fieldInfo, numTerms, hasPositions, hasOffsets, hasPayloads);
            termsEnum = terms.GetEnumerator();
            int termCount = 0;
            while (termsEnum.Next() != null)
            {
                termCount++;
                int freq = (int)(termsEnum.TotalTermFreq());
                writer.StartTerm(termsEnum.Term(), freq);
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
                        writer.AddPosition(pos, startOffset, endOffset, payload);
                    }
                }

                writer.FinishTerm();
            }

            if (Asserts.Enabled && !(termCount == numTerms))
                throw new InvalidOperationException("termCount==numTerms");
            writer.FinishField();
        }

        if (Asserts.Enabled && !(fieldCount == numFields))
            throw new InvalidOperationException("fieldCount==numFields");
        writer.FinishDocument();
    }
}
