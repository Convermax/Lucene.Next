using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Lucene90.Compressing;
using Org.Apache.Lucene.Search;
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

namespace Org.Apache.Lucene.Index;
internal sealed class SortingTermVectorsConsumer : TermVectorsConsumer
{
    private static readonly TermVectorsFormat TEMP_TERM_VECTORS_FORMAT = new Lucene90CompressingTermVectorsFormat("TempTermVectors", "", SortingStoredFieldsConsumer.NO_COMPRESSION, 8 * 1024, 128, 10);
    internal TrackingTmpOutputDirectoryWrapper tmpDirectory;
    internal SortingTermVectorsConsumer(IntBlockPool.Allocator intBlockAllocator, ByteBlockPool.Allocator byteBlockAllocator, Org.Apache.Lucene.Store.Directory directory, Org.Apache.Lucene.Index.SegmentInfo info, Codec codec) : base(intBlockAllocator, byteBlockAllocator, directory, info, codec)
    {
    }

    internal override void Flush(Dictionary<string, TermsHashPerField> fieldsToFlush, SegmentWriteState state, Org.Apache.Lucene.Index.Sorter.DocMap sortMap, NormsProducer norms)
    {
        base.Flush(fieldsToFlush, state, sortMap, norms);
        if (tmpDirectory != null)
        {
            TermVectorsReader reader = TEMP_TERM_VECTORS_FORMAT.VectorsReader(tmpDirectory, state.segmentInfo, state.fieldInfos, IOContext.DEFAULT);
            // Don't pull a merge instance, since merge instances optimize for
            // sequential access while term vectors will likely be accessed in random
            // order here.
            TermVectorsWriter writer = codec.TermVectorsFormat().VectorsWriter(state.directory, state.segmentInfo, state.context);
            try
            {
                reader.CheckIntegrity();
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
            Org.Apache.Lucene.Store.IOContext context = new Org.Apache.Lucene.Store.IOContext(new FlushInfo(lastDocID, bytesUsed.Get()));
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
            for (IEnumerator<string> it = vectors.GetEnumerator(); it.HasNext();)
            {
                it.Next();
                numFields++;
            }
        }

        writer.StartDocument(numFields);
        string lastFieldName = null;
        Org.Apache.Lucene.Index.TermsEnum termsEnum = null;
        PostingsEnum docsAndPositionsEnum = null;
        int fieldCount = 0;
        foreach (string fieldName in vectors)
        {
            fieldCount++;
            FieldInfo fieldInfo = fieldInfos.FieldInfo(fieldName);
            if (!(lastFieldName == null || fieldName.CompareTo(lastFieldName) > 0))
                Debug.Fail("lastFieldName=" + lastFieldName + " fieldName=" + fieldName);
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
            if (!(!hasPayloads || hasPositions))
                Debug.Fail("!hasPayloads||hasPositions");
            int numTerms = (int)(terms.Count);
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
                    if (!(docsAndPositionsEnum != null))
                        Debug.Fail("docsAndPositionsEnum!=null");
                    int docID = docsAndPositionsEnum.NextDoc();
                    if (!(docID != DocIdSetIterator.NO_MORE_DOCS))
                        Debug.Fail("docID!=DocIdSetIterator.NO_MORE_DOCS");
                    if (!(docsAndPositionsEnum.Freq() == freq))
                        Debug.Fail("docsAndPositionsEnum.Freq()==freq");
                    for (int posUpto = 0; posUpto < freq; posUpto++)
                    {
                        int pos = docsAndPositionsEnum.NextPosition();
                        int startOffset = docsAndPositionsEnum.StartOffset();
                        int endOffset = docsAndPositionsEnum.EndOffset();
                        BytesRef payload = docsAndPositionsEnum.GetPayload();
                        if (!(!hasPositions || pos >= 0))
                            Debug.Fail("!hasPositions||pos>=0");
                        writer.AddPosition(pos, startOffset, endOffset, payload);
                    }
                }

                writer.FinishTerm();
            }

            if (!(termCount == numTerms))
                Debug.Fail("termCount==numTerms");
            writer.FinishField();
        }

        if (!(fieldCount == numFields))
            Debug.Fail("fieldCount==numFields");
        writer.FinishDocument();
    }
}
