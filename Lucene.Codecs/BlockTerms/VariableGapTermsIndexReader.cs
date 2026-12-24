using Lucene.Store;
using Lucene.Index;
using Lucene.Util;
using Lucene.Util.Fst;

namespace Lucene.Codecs.BlockTerms;

/// <summary>
/// See <see cref="VariableGapTermsIndexWriter"/>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class VariableGapTermsIndexReader : TermsIndexReaderBase
{
    private readonly PositiveIntOutputs fstOutputs = PositiveIntOutputs.GetSingleton();
    internal readonly Dictionary<string, FST<Long>> fields = new Dictionary<string, FST<Long>>();
    public VariableGapTermsIndexReader(SegmentReadState state)
    {
        string metaFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, VariableGapTermsIndexWriter.TERMS_META_EXTENSION);
        string indexFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, VariableGapTermsIndexWriter.TERMS_INDEX_EXTENSION);
        using (ChecksumIndexInput metaIn = state.directory.OpenChecksumInput(metaFileName))
        using (ChecksumIndexInput indexIn = state.directory.OpenChecksumInput(indexFileName))
        {
            Exception priorE = null;
            try
            {
                CodecUtil.CheckIndexHeader(metaIn, VariableGapTermsIndexWriter.META_CODEC_NAME, VariableGapTermsIndexWriter.VERSION_START, VariableGapTermsIndexWriter.VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
                CodecUtil.CheckIndexHeader(indexIn, VariableGapTermsIndexWriter.CODEC_NAME, VariableGapTermsIndexWriter.VERSION_START, VariableGapTermsIndexWriter.VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
                // Read directory
                for (int field = metaIn.ReadInt(); field != -1; field = metaIn.ReadInt())
                {
                    Long indexStart = metaIn.ReadVLong();
                    FieldInfo fieldInfo = state.fieldInfos.FieldInfo(field);
                    if (indexIn.GetFilePointer() != indexStart)
                    {
                        throw new CorruptIndexException("Gap in FST, expected position " + indexIn.GetFilePointer() + ", got " + indexStart, metaIn);
                    }

                    FST<Long> fst = new FST<Long>(FST.ReadMetadata(metaIn, fstOutputs), indexIn);
                    FST<Long> previous = fields.Put(fieldInfo.name, fst);
                    if (previous != null)
                    {
                        throw new CorruptIndexException("duplicate field: " + fieldInfo.name, metaIn);
                    }
                }
            }
            catch (Exception t)
            {
                priorE = t;
            }
            finally
            {
                CodecUtil.CheckFooter(metaIn, priorE);
                CodecUtil.CheckFooter(indexIn, priorE);
            }
        }
    }

    private class IndexEnum : FieldIndexEnum
    {
        private readonly BytesRefFSTEnum<Long> fstEnum;
        private BytesRefFSTEnum<Long>.InputOutput<Long> current;
        public IndexEnum(FST<Long> fst)
        {
            fstEnum = new BytesRefFSTEnum<Long>(fst);
        }

        public override BytesRef Term()
        {
            if (current == null)
            {
                return null;
            }
            else
            {
                return current.input;
            }
        }

        public override long Seek(BytesRef target)
        {
            // System.out.println("VGR: seek field=" + fieldInfo.name + " target=" + target);
            current = fstEnum.SeekFloor(target);
            // System.out.println("  got input=" + current.input + " output=" + current.output);
            return current.output;
        }

        public override long Next()
        {
            // System.out.println("VGR: next field=" + fieldInfo.name);
            current = fstEnum.Next();
            if (current == null)
            {
                // System.out.println("  eof");
                return -1;
            }
            else
            {
                return current.output;
            }
        }

        public override long Ord()
        {
            throw new NotSupportedException();
        }

        public override long Seek(long ord)
        {
            throw new NotSupportedException();
        }
    }

    public override bool SupportsOrd()
    {
        return false;
    }

    public override FieldIndexEnum GetFieldEnum(FieldInfo fieldInfo)
    {
        FST<Long> fieldData = fields.GetValueOrDefault(fieldInfo.name);
        if (fieldData == null)
        {
            return null;
        }
        else
        {
            return new IndexEnum(fieldData);
        }
    }

    public override void Dispose()
    {
    }

    public override string ToString()
    {
        return GetType().GetSimpleName() + "(fields=" + fields.Count + ")";
    }
}
