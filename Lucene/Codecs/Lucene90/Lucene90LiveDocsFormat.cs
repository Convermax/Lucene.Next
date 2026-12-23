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
using System.Runtime.CompilerServices;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Codecs.Lucene90;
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
    /// Deletion rate threshold for choosing sparse vs dense representation. If deletion rate is at or
    /// below this threshold, use SparseFixedBitSet; otherwise use dense FixedBitSet.
    /// </summary>
     // 1%
    private static readonly double SPARSE_DENSE_THRESHOLD = 0.01;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public Lucene90LiveDocsFormat()
    {
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.NoOptimization)]
    public override Bits ReadLiveDocs(Lucene.Store.Directory dir, SegmentCommitInfo info, Lucene.Store.IOContext context)
    {
        long gen = info.GetDelGen();
        string name = IndexFileNames.FileNameFromGeneration(info.info.name, EXTENSION, gen);
        int maxDoc = info.info.MaxDoc();
        int delCount = info.GetDelCount();
        double deletionRate = (double)(delCount) / maxDoc;
        using (Lucene.Store.ChecksumIndexInput input = dir.OpenChecksumInput(name))
        {
            Exception priorE = null;
            try
            {
                CodecUtil.CheckIndexHeader(input, CODEC_NAME, VERSION_START, VERSION_CURRENT, info.info.GetId(), LongUtils.ToString(gen, Character.MaxRadix));
                return ReadLiveDocs(input, maxDoc, deletionRate, delCount);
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

    /// <summary>
    /// Reads live docs from input and chooses between sparse and dense representation based on
    /// deletion rate.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.NoOptimization)]
    private Bits ReadLiveDocs(IndexInput input, int maxDoc, double deletionRate, int expectedDelCount)
    {
        Bits liveDocs;
        int actualDelCount;
        if (deletionRate <= SPARSE_DENSE_THRESHOLD)
        {
            SparseFixedBitSet sparse = ReadSparseFixedBitSet(input, maxDoc);
            actualDelCount = sparse.Cardinality();
            liveDocs = SparseLiveDocs.Builder(sparse, maxDoc).WithDeletedCount(actualDelCount).Build();
        }
        else
        {
            FixedBitSet dense = ReadFixedBitSet(input, maxDoc);
            actualDelCount = maxDoc - dense.Cardinality();
            liveDocs = DenseLiveDocs.Builder(dense, maxDoc).WithDeletedCount(actualDelCount).Build();
        }

        if (actualDelCount != expectedDelCount)
        {
            throw new Lucene.Index.CorruptIndexException("bits.deleted=" + actualDelCount + " info.delcount=" + expectedDelCount, input);
        }

        return liveDocs;
    }

    private FixedBitSet ReadFixedBitSet(IndexInput input, int length)
    {
        long[] data = new long[FixedBitSet.Bits2words(length)];
        input.ReadLongs(data, 0, data.Length);
        return new FixedBitSet(data, length);
    }

    private SparseFixedBitSet ReadSparseFixedBitSet(IndexInput input, int length)
    {
        long[] data = new long[FixedBitSet.Bits2words(length)];
        input.ReadLongs(data, 0, data.Length);
        SparseFixedBitSet sparse = new SparseFixedBitSet(length);
        for (int wordIndex = 0; wordIndex < data.Length; wordIndex++)
        {
            long word = data[wordIndex];
            // Semantic inversion: disk format stores LIVE docs (bit=1 means live, bit=0 means deleted)
            // but SparseLiveDocs stores DELETED docs (bit=1 means deleted).
            // Skip words with all bits set (all docs live in disk format = no deletions to convert)
            if (word == -1L)
            {
                continue;
            }

            int baseDocId = wordIndex << 6;
            int maxDocInWord = Math.Min(baseDocId + 64, length);
            for (int docId = baseDocId; docId < maxDocInWord; docId++)
            {
                int bitIndex = docId & 63;
                // If bit is 0 in disk format (deleted doc), set it in sparse representation (bit=1 means
                // deleted)
                if ((word & (1L << bitIndex)) == 0)
                {
                    sparse.Set(docId);
                }
            }
        }

        return sparse;
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.NoOptimization)]
    public override void WriteLiveDocs(Bits bits, Lucene.Store.Directory dir, SegmentCommitInfo info, int newDelCount, Lucene.Store.IOContext context)
    {
        long gen = info.GetNextDelGen();
        string name = IndexFileNames.FileNameFromGeneration(info.info.name, EXTENSION, gen);
        int delCount;
        using (Lucene.Store.IndexOutput output = dir.CreateOutput(name, context))
        {
            CodecUtil.WriteIndexHeader(output, CODEC_NAME, VERSION_CURRENT, info.info.GetId(), LongUtils.ToString(gen, Character.MaxRadix));
            delCount = WriteBits(output, bits);
            CodecUtil.WriteFooter(output);
        }

        if (delCount != info.GetDelCount() + newDelCount)
        {
            throw new Lucene.Index.CorruptIndexException("bits.deleted=" + delCount + " info.delcount=" + info.GetDelCount() + " newdelcount=" + newDelCount, name);
        }
    }

    private int WriteBits(Lucene.Store.IndexOutput output, Bits bits)
    {
        int delCount = bits.Length();
        // Copy bits in batches of 1024 bits at once using Bits#applyMask, which is faster than checking
        // bits one by one.
        FixedBitSet copy = new FixedBitSet(1024);
        for (int offset = 0; offset < bits.Length(); offset += copy.Length())
        {
            int numBitsToCopy = Math.Min(bits.Length() - offset, copy.Length());
            copy.Set(0, copy.Length());
            if (numBitsToCopy < copy.Length())
            {
                // Clear ghost bits
                copy.Clear(numBitsToCopy, copy.Length());
            }

            bits.ApplyMask(copy, offset);
            delCount -= copy.Cardinality();
            int longCount = FixedBitSet.Bits2words(numBitsToCopy);
            for (int i = 0; i < longCount; ++i)
            {
                output.WriteLong(copy.GetBits()[i]);
            }
        }

        return delCount;
    }

    public override void Files(SegmentCommitInfo info, ICollection<string> files)
    {
        if (info.HasDeletions())
        {
            files.Add(IndexFileNames.FileNameFromGeneration(info.info.name, EXTENSION, info.GetDelGen()));
        }
    }
}