using Lucene.Codecs;
using Lucene.Codecs.Lucene90.Compressing;
using Lucene.Search;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Index;

internal sealed class SortingTermVectorsConsumer : TermVectorsConsumer
{
    // One document in a block, where Java has up to 128: they are read in another order than they are written, and to read one its whole block is decoded
    private static readonly TermVectorsFormat TempTermVectorsFormat = new Lucene90CompressingTermVectorsFormat("TempTermVectors", "", SortingStoredFieldsConsumer.NoCompression, 8 * 1024, 1, 10);
    internal TrackingTmpOutputDirectoryWrapper tmpDirectory;
    internal SortingTermVectorsConsumer(IntBlockPool.Allocator intBlockAllocator, ByteBlockPool.Allocator byteBlockAllocator, Directory directory, SegmentInfo info, Codec codec) : base(intBlockAllocator, byteBlockAllocator, directory, info, codec)
    {
    }

    internal override void Flush(Dictionary<string, TermsHashPerField> fieldsToFlush, SegmentWriteState state, Sorter.DocMap sortMap, NormsProducer norms)
    {
        base.Flush(fieldsToFlush, state, sortMap, norms);
        if (tmpDirectory != null)
        {
            TermVectorsReader reader = TempTermVectorsFormat.GetVectorsReader(tmpDirectory, state.SegmentInfo, state.FieldInfos, IOContext.ReadonceSinglethread.OverrideHints(DataAccessHint.Random));
            // Don't pull a merge instance, since merge instances optimize for
            // sequential access while term vectors will likely be accessed in random
            // order here.
            TermVectorsWriter writer = codec.TermVectorsFormat.GetVectorsWriter(state.Directory, state.SegmentInfo, state.Context);
            try
            {
                reader.CheckIntegrity(null);
                TermVectorsBlock block = writer is Lucene90CompressingTermVectorsWriter ? new TermVectorsBlock((Lucene90CompressingTermVectorsReader)reader) : null;
                for (int docID = 0; docID < state.SegmentInfo.MaxDoc; docID++)
                {
                    int oldDocID = sortMap == null ? docID : sortMap.NewToOld(docID);
                    if (block != null)
                    {
                        ((Lucene90CompressingTermVectorsWriter)writer).AddDocVectors(block, oldDocID);
                        continue;
                    }

                    Fields vectors = reader[oldDocID];
                    WriteTermVectors(writer, vectors, state.FieldInfos);
                }

                writer.Finish(state.SegmentInfo.MaxDoc);
            }
            finally
            {
                IOUtils.Dispose(reader, writer);
                IOUtils.DeleteFiles(tmpDirectory, tmpDirectory.TemporaryFiles.Values());
            }
        }
    }

    internal override void InitTermVectorsWriter()
    {
        if (writer == null)
        {
            IOContext context = IOContext.Flush(new FlushInfo(lastDocID, bytesUsed.Get()));
            tmpDirectory = new TrackingTmpOutputDirectoryWrapper(directory);
            writer = TempTermVectorsFormat.GetVectorsWriter(tmpDirectory, info, context);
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
                IOUtils.DeleteFilesIgnoringExceptions(tmpDirectory, tmpDirectory.TemporaryFiles.Values());
            }
        }
    }

    /// <summary>
    /// Safe (but, slowish) default method to copy every vector field in the provided <see cref="TermVectorsWriter"/>.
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
                numFields++;
            }
        }

        writer.StartDocument(numFields);
        string lastFieldName = null;
        TermsEnum termsEnum = null;
        PostingsEnum docsAndPositionsEnum = null;
        int fieldCount = 0;
        foreach (string fieldName in vectors)
        {
            fieldCount++;
            FieldInfo fieldInfo = fieldInfos.GetFieldInfo(fieldName);
            if (Asserts.Enabled && !(lastFieldName == null || string.CompareOrdinal(fieldName, lastFieldName) > 0))
                throw new InvalidOperationException("lastFieldName=" + lastFieldName + " fieldName=" + fieldName);
            lastFieldName = fieldName;
            Terms terms = vectors.GetTerms(fieldName);
            if (terms == null)
            {
                // FieldsEnum shouldn't lie...
                continue;
            }

            bool hasPositions = terms.HasPositions;
            bool hasOffsets = terms.HasOffsets;
            bool hasPayloads = terms.HasPayloads;
            if (Asserts.Enabled && !(!hasPayloads || hasPositions))
                throw new InvalidOperationException("!hasPayloads||hasPositions");
            int numTerms = (int)terms.Count;
            if (numTerms == -1)
            {
                // count manually. It is stupid, but needed, as Terms.size() is not a mandatory statistics
                // function
                numTerms = 0;
                termsEnum = terms.GetIterator();
                while (termsEnum.Next() != null)
                {
                    numTerms++;
                }
            }

            writer.StartField(fieldInfo, numTerms, hasPositions, hasOffsets, hasPayloads);
            termsEnum = terms.GetIterator();
            int termCount = 0;
            while (termsEnum.Next() != null)
            {
                termCount++;
                int freq = (int)termsEnum.TotalTermFreq;
                writer.StartTerm(termsEnum.Term, freq);
                if (hasPositions || hasOffsets)
                {
                    docsAndPositionsEnum = termsEnum.GetPostings(docsAndPositionsEnum, PostingsEnum.Offsets | PostingsEnum.Payloads);
                    if (Asserts.Enabled && !(docsAndPositionsEnum != null))
                        throw new InvalidOperationException("docsAndPositionsEnum!=null");
                    int docID = docsAndPositionsEnum.NextDoc();
                    if (Asserts.Enabled && !(docID != DocIdSetIterator.NoMoreDocs))
                        throw new InvalidOperationException("docID!=DocIdSetIterator.NO_MORE_DOCS");
                    if (Asserts.Enabled && !(docsAndPositionsEnum.Freq == freq))
                        throw new InvalidOperationException("docsAndPositionsEnum.Freq()==freq");
                    for (int posUpto = 0; posUpto < freq; posUpto++)
                    {
                        int pos = docsAndPositionsEnum.NextPosition();
                        int startOffset = docsAndPositionsEnum.StartOffset;
                        int endOffset = docsAndPositionsEnum.EndOffset;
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
