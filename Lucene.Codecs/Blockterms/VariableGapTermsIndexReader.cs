using Lucene.Codecs;
using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Fst;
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
using Int64 = J2N.Numerics.Int64;

namespace Lucene.Codecs.Blockterms;
public class VariableGapTermsIndexReader : TermsIndexReaderBase
{
    private readonly PositiveIntOutputs fstOutputs = PositiveIntOutputs.GetSingleton();
    internal readonly Dictionary<string, FST<Int64>> fields = new Dictionary<string, FST<Int64>>();
    public VariableGapTermsIndexReader(SegmentReadState state)
    {
        string metaFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, VariableGapTermsIndexWriter.TERMS_META_EXTENSION);
        string indexFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, VariableGapTermsIndexWriter.TERMS_INDEX_EXTENSION);
        using (Lucene.Store.ChecksumIndexInput metaIn = state.directory.OpenChecksumInput(metaFileName))
        using (Lucene.Store.ChecksumIndexInput indexIn = state.directory.OpenChecksumInput(indexFileName))
        {
            Exception priorE = null;
            try
            {
                CodecUtil.CheckIndexHeader(metaIn, VariableGapTermsIndexWriter.META_CODEC_NAME, VariableGapTermsIndexWriter.VERSION_START, VariableGapTermsIndexWriter.VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
                CodecUtil.CheckIndexHeader(indexIn, VariableGapTermsIndexWriter.CODEC_NAME, VariableGapTermsIndexWriter.VERSION_START, VariableGapTermsIndexWriter.VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
                // Read directory
                for (int field = metaIn.ReadInt(); field != -1; field = metaIn.ReadInt())
                {
                    Int64 indexStart = metaIn.ReadVLong();
                    FieldInfo fieldInfo = state.fieldInfos.FieldInfo(field);
                    if (indexIn.GetFilePointer() != indexStart)
                    {
                        throw new Lucene.Index.CorruptIndexException("Gap in FST, expected position " + indexIn.GetFilePointer() + ", got " + indexStart, metaIn);
                    }

                    FST<Int64> fst = new FST<Int64>(FST.ReadMetadata(metaIn, fstOutputs), indexIn);
                    FST<Int64> previous = fields.Put(fieldInfo.name, fst);
                    if (previous != null)
                    {
                        throw new Lucene.Index.CorruptIndexException("duplicate field: " + fieldInfo.name, metaIn);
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
        private readonly BytesRefFSTEnum<Int64> fstEnum;
        private BytesRefFSTEnum<Int64>.InputOutput<Int64> current;
        public IndexEnum(FST<Int64> fst)
        {
            fstEnum = new BytesRefFSTEnum<Int64>(fst);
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
        FST<Int64> fieldData = fields.GetValueOrDefault(fieldInfo.name);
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