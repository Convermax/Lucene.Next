using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Index;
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

namespace Org.Apache.Lucene.Codecs.Lucene90;
public sealed class Lucene90LiveDocsFormat : LiveDocsFormat
{
    /// <summary>
    /// extension of live docs
    /// </summary>
    private static readonly string EXTENSION = "liv";
    /// <summary>
    /// codec of live docs
    /// </summary>
    private static readonly string CODEC_NAME = "Lucene90LiveDocs";
    /// <summary>
    /// supported version range
    /// </summary>
    private static readonly int VERSION_START = 0;
    private static readonly int VERSION_CURRENT = VERSION_START;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public Lucene90LiveDocsFormat()
    {
    }

    public override Bits ReadLiveDocs(Org.Apache.Lucene.Store.Directory dir, SegmentCommitInfo info, Org.Apache.Lucene.Store.IOContext context)
    {
        long gen = info.GetDelGen();
        string name = IndexFileNames.FileNameFromGeneration(info.info.name, EXTENSION, gen);
        int length = info.info.MaxDoc();
        using (Org.Apache.Lucene.Store.ChecksumIndexInput input = dir.OpenChecksumInput(name))
        {
            Exception priorE = null;
            try
            {
                CodecUtil.CheckIndexHeader(input, CODEC_NAME, VERSION_START, VERSION_CURRENT, info.info.GetId(), Convert.ToString(gen, Character.MAX_RADIX));
                FixedBitSet fbs = ReadFixedBitSet(input, length);
                if (fbs.Length() - fbs.Cardinality() != info.GetDelCount())
                {
                    throw new Org.Apache.Lucene.Index.CorruptIndexException("bits.deleted=" + (fbs.Length() - fbs.Cardinality()) + " info.delcount=" + info.GetDelCount(), input);
                }

                return fbs.AsReadOnlyBits();
            }
            catch (Exception exception)
            {
                priorE = exception;
            }
            finally
            {
                CodecUtil.CheckFooter(input, priorE);
            }
        }

        throw new InvalidOperationException();
    }

    private FixedBitSet ReadFixedBitSet(IndexInput input, int length)
    {
        long[] data = new long[FixedBitSet.Bits2words(length)];
        for (int i = 0; i < data.Length; i++)
        {
            data[i] = input.ReadLong();
        }

        return new FixedBitSet(data, length);
    }

    public override void WriteLiveDocs(Bits bits, Org.Apache.Lucene.Store.Directory dir, SegmentCommitInfo info, int newDelCount, Org.Apache.Lucene.Store.IOContext context)
    {
        long gen = info.GetNextDelGen();
        string name = IndexFileNames.FileNameFromGeneration(info.info.name, EXTENSION, gen);
        int delCount;
        using (Org.Apache.Lucene.Store.IndexOutput output = dir.CreateOutput(name, context))
        {
            CodecUtil.WriteIndexHeader(output, CODEC_NAME, VERSION_CURRENT, info.info.GetId(), Convert.ToString(gen, Character.MAX_RADIX));
            delCount = WriteBits(output, bits);
            CodecUtil.WriteFooter(output);
        }

        if (delCount != info.GetDelCount() + newDelCount)
        {
            throw new Org.Apache.Lucene.Index.CorruptIndexException("bits.deleted=" + delCount + " info.delcount=" + info.GetDelCount() + " newdelcount=" + newDelCount, name);
        }
    }

    private int WriteBits(Org.Apache.Lucene.Store.IndexOutput output, Bits bits)
    {
        int delCount = 0;
        int longCount = FixedBitSet.Bits2words(bits.Length());
        for (int i = 0; i < longCount; ++i)
        {
            long currentBits = 0;
            for (int j = i << 6, end = Math.Min(j + 63, bits.Length() - 1); j <= end; ++j)
            {
                if (bits[j])
                {
                    // mod 64
                    currentBits |= 1L << j;
                }
                else
                {
                    delCount += 1;
                }
            }

            output.WriteLong(currentBits);
        }

        return delCount;
    }

    public override void Files(SegmentCommitInfo info, Collection<string> files)
    {
        if (info.HasDeletions())
        {
            files.Add(IndexFileNames.FileNameFromGeneration(info.info.name, EXTENSION, info.GetDelGen()));
        }
    }
}