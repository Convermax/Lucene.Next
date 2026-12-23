using Lucene.Codecs;
using Lucene.Codecs.Compressing;
using Lucene.Codecs.Lucene90.Compressing;
using Lucene.Document;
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
internal sealed class SortingStoredFieldsConsumer : StoredFieldsConsumer
{
    internal static readonly CompressionMode NO_COMPRESSION = new AnonymousCompressionMode();
    private sealed class AnonymousCompressor : Compressor
    {
        public override void Dispose()
        {
        }

        public override void Compress(ByteBuffersDataInput buffersInput, Lucene.Store.DataOutput @out)
        {
            @out.CopyBytes(buffersInput, buffersInput.Length());
        }
    }

    private sealed class AnonymousDecompressor : Decompressor
    {
        public override void Decompress(Lucene.Store.DataInput @in, int originalLength, int offset, int length, BytesRef bytes)
        {
            bytes.bytes = ArrayUtil.GrowNoCopy(bytes.bytes, length);
            @in.SkipBytes(offset);
            @in.ReadBytes(bytes.bytes, 0, length);
            bytes.offset = 0;
            bytes.length = length;
        }

        public override Decompressor Clone()
        {
            return this;
        }
    }

    private sealed class AnonymousCompressionMode : CompressionMode
    {
        public override Compressor NewCompressor()
        {
            return new AnonymousCompressor();
        }

        public override Decompressor NewDecompressor()
        {
            return new AnonymousDecompressor();
        }
    }

    private static readonly StoredFieldsFormat TEMP_STORED_FIELDS_FORMAT = new Lucene90CompressingStoredFieldsFormat("TempStoredFields", NO_COMPRESSION, 128 * 1024, 1, 10);
    internal TrackingTmpOutputDirectoryWrapper tmpDirectory;
    /// <summary>
    /// Tracks whether any stored field value was written; used to skip stored field reads at flush
    /// time when segments do not contain any stored fields.
    /// </summary>
    private bool hasStoredFields;
    internal SortingStoredFieldsConsumer(Codec codec, Lucene.Store.Directory directory, Lucene.Index.SegmentInfo info) : base(codec, directory, info)
    {
    }

    protected override void InitStoredFieldsWriter()
    {
        if (writer == null)
        {
            this.tmpDirectory = new TrackingTmpOutputDirectoryWrapper(directory);
            this.writer = TEMP_STORED_FIELDS_FORMAT.FieldsWriter(tmpDirectory, info, IOContext.DEFAULT);
        }
    }

    internal override void WriteField(FieldInfo info, StoredValue value)
    {
        base.WriteField(info, value);
        hasStoredFields = true;
    }

    internal override void Flush(SegmentWriteState state, Lucene.Index.Sorter.DocMap sortMap)
    {
        base.Flush(state, sortMap);
        StoredFieldsReader reader = TEMP_STORED_FIELDS_FORMAT.FieldsReader(tmpDirectory, state.segmentInfo, state.fieldInfos, IOContext.READONCE_SINGLETHREAD.OverrideHints(DataAccessHint.RANDOM));
        // Don't pull a merge instance, since merge instances optimize for
        // sequential access while we consume stored fields in random order here.
        StoredFieldsWriter sortWriter = codec.StoredFieldsFormat().FieldsWriter(state.directory, state.segmentInfo, state.context);
        try
        {
            // Don't perform a full integrity check via reader.checkIntegrity() here,
            // in order to avoid reading the tmp stored field files twice.
            // The light-weight integrity check via Lucene90CompressingStoredFieldsReader should be
            // sufficient
            // in the context of flushing.
            CopyVisitor visitor = new CopyVisitor(sortWriter);
            for (int docID = 0; docID < state.segmentInfo.MaxDoc(); docID++)
            {
                sortWriter.StartDocument();
                // Skip per-document stored field reads when no stored fields were written,
                // avoiding unnecessary seeks and reads on the stored fields file.
                if (hasStoredFields)
                {
                    reader.Document(sortMap == null ? docID : sortMap.NewToOld(docID), visitor);
                }

                sortWriter.FinishDocument();
            }

            sortWriter.Finish(state.segmentInfo.MaxDoc());
        }
        finally
        {
            IOUtils.Dispose(reader, sortWriter);
            IOUtils.DeleteFiles(tmpDirectory, tmpDirectory.GetTemporaryFiles().Values());
        }
    }

    internal override void Abort()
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
    /// A visitor that copies every field it sees in the provided {@link StoredFieldsWriter}.
    /// </summary>
    private class CopyVisitor : StoredFieldVisitor
    {
        internal readonly StoredFieldsWriter writer;
        internal CopyVisitor(StoredFieldsWriter writer)
        {
            this.writer = writer;
        }

        public override void BinaryField(FieldInfo fieldInfo, StoredFieldDataInput value)
        {
            writer.WriteField(fieldInfo, value);
        }

        public override void BinaryField(FieldInfo fieldInfo, byte[] value)
        {
            // TODO: can we avoid new BR here?
            writer.WriteField(fieldInfo, new BytesRef(value));
        }

        public override void StringField(FieldInfo fieldInfo, string value)
        {
            writer.WriteField(fieldInfo, Objects.RequireNonNull(value, "String value should not be null"));
        }

        public override void IntField(FieldInfo fieldInfo, int value)
        {
            writer.WriteField(fieldInfo, value);
        }

        public override void LongField(FieldInfo fieldInfo, long value)
        {
            writer.WriteField(fieldInfo, value);
        }

        public override void FloatField(FieldInfo fieldInfo, float value)
        {
            writer.WriteField(fieldInfo, value);
        }

        public override void DoubleField(FieldInfo fieldInfo, double value)
        {
            writer.WriteField(fieldInfo, value);
        }

        public override Status NeedsField(FieldInfo fieldInfo)
        {
            return Status.YES;
        }
    }
}