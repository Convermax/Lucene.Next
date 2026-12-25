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
    private readonly PositiveIntOutputs fstOutputs = PositiveIntOutputs.Singleton;
    internal readonly Dictionary<string, FST<Long>> fields = new Dictionary<string, FST<Long>>();
    public VariableGapTermsIndexReader(SegmentReadState state)
    {
        string metaFileName = IndexFileNames.SegmentFileName(state.SegmentInfo.Name, state.SegmentSuffix, VariableGapTermsIndexWriter.TermsMetaExtension);
        string indexFileName = IndexFileNames.SegmentFileName(state.SegmentInfo.Name, state.SegmentSuffix, VariableGapTermsIndexWriter.TermsIndexExtension);
        using (ChecksumIndexInput metaIn = state.Directory.OpenChecksumInput(metaFileName))
        using (ChecksumIndexInput indexIn = state.Directory.OpenChecksumInput(indexFileName))
        {
            Exception priorE = null;
            try
            {
                CodecUtil.CheckIndexHeader(metaIn, VariableGapTermsIndexWriter.MetaCodecName, VariableGapTermsIndexWriter.VersionStart, VariableGapTermsIndexWriter.VersionCurrent, state.SegmentInfo.Id, state.SegmentSuffix);
                CodecUtil.CheckIndexHeader(indexIn, VariableGapTermsIndexWriter.CodecName, VariableGapTermsIndexWriter.VersionStart, VariableGapTermsIndexWriter.VersionCurrent, state.SegmentInfo.Id, state.SegmentSuffix);
                // Read directory
                for (int field = metaIn.ReadInt(); field != -1; field = metaIn.ReadInt())
                {
                    Long indexStart = metaIn.ReadVLong();
                    FieldInfo fieldInfo = state.FieldInfos.GetFieldInfo(field);
                    if (indexIn.FilePointer != indexStart)
                    {
                        throw new CorruptIndexException("Gap in FST, expected position " + indexIn.FilePointer + ", got " + indexStart, metaIn);
                    }

                    FST<Long> fst = new FST<Long>(FST.ReadMetadata(metaIn, fstOutputs), indexIn);
                    FST<Long> previous = fields.Put(fieldInfo.Name, fst);
                    if (previous != null)
                    {
                        throw new CorruptIndexException("duplicate field: " + fieldInfo.Name, metaIn);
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

        public override BytesRef Term
        {
            get
            {
                if (current == null)
                {
                    return null;
                }
                else
                {
                    return current.Input;
                }
            }
        }

        public override long Seek(BytesRef target)
        {
            // System.out.println("VGR: seek field=" + fieldInfo.name + " target=" + target);
            current = fstEnum.SeekFloor(target);
            // System.out.println("  got input=" + current.input + " output=" + current.output);
            return current.Output;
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
                return current.Output;
            }
        }

        public override long Ord
        {
            get
            {
                throw new NotSupportedException();
            }
        }

        public override long Seek(long ord)
        {
            throw new NotSupportedException();
        }
    }

    public override bool SupportsOrd => false;

    public override FieldIndexEnum GetFieldEnum(FieldInfo fieldInfo)
    {
        FST<Long> fieldData = fields.GetValueOrDefault(fieldInfo.Name);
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
