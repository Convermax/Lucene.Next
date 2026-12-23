using static Lucene.Codecs.Simpletext.SimpleTextSkipWriter;
using Lucene.Codecs;
using Lucene.Index;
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
using System.Globalization;

namespace Lucene.Codecs.Simpletext;
internal class SimpleTextSkipReader : MultiLevelSkipListReader
{
    private readonly CharsRefBuilder scratchUTF16 = new CharsRefBuilder();
    private readonly BytesRefBuilder scratch = new BytesRefBuilder();
    private Impacts impacts;
    private IList<FreqAndNormBuffer> perLevelImpacts;
    private long nextSkipDocFP = -1;
    private int numLevels = 1;
    private bool hasSkipList = false;
    internal SimpleTextSkipReader(IndexInput skipStream) : base(skipStream, SimpleTextSkipWriter.maxSkipLevels, SimpleTextSkipWriter.BLOCK_SIZE, SimpleTextSkipWriter.skipMultiplier)
    {
        impacts = new AnonymousImpacts(this);
        Init();
    }

    private sealed class AnonymousImpacts : Impacts
    {
        public override int NumLevels()
        {
            return this.pclass.numLevels;
        }

        public override int GetDocIdUpTo(int level)
        {
            return this.pclass.skipDoc[level];
        }

        public override FreqAndNormBuffer GetImpacts(int level)
        {
            if (Asserts.Enabled && !(level < this.pclass.numLevels))
                throw new InvalidOperationException("level<numLevels");
            return this.pclass.perLevelImpacts[level];
        }

        private readonly SimpleTextSkipReader pclass;
        public AnonymousImpacts(SimpleTextSkipReader pclass)
        {
            this.pclass = pclass;
        }
    }

    public override int SkipTo(int target)
    {
        if (!hasSkipList)
        {
            return -1;
        }

        int result = base.SkipTo(target);
        if (numberOfSkipLevels > 0)
        {
            numLevels = numberOfSkipLevels;
        }
        else
        {
            // End of postings don't have skip data anymore, so we fill with dummy data
            // like SlowImpactsEnum.
            numLevels = 1;
            FreqAndNormBuffer freqAndNorms = new FreqAndNormBuffer();
            freqAndNorms.Add(int.MaxValue, 1L);
            perLevelImpacts.Add(0, freqAndNorms);
        }

        return result;
    }

    protected override int ReadSkipData(int level, IndexInput skipStream)
    {
        perLevelImpacts[level].size = 0;
        int skipDoc = DocIdSetIterator.NO_MORE_DOCS;
        Lucene.Store.ChecksumIndexInput input = new BufferedChecksumIndexInput(skipStream);
        int freq = 1;
        while (true)
        {
            SimpleTextUtil.ReadLine(input, scratch);
            if (scratch.Get().Equals(SimpleTextFieldsWriter.END))
            {
                SimpleTextUtil.CheckFooter(input);
                break;
            }
            else if (scratch.Get().Equals(IMPACTS_END) || scratch.Get().Equals(SimpleTextFieldsWriter.TERM) || scratch.Get().Equals(SimpleTextFieldsWriter.FIELD))
            {
                break;
            }
            else if (StringHelper.StartsWith(scratch.Get(), SKIP_LIST))
            {
            }
            else if (StringHelper.StartsWith(scratch.Get(), SKIP_DOC))
            {
                scratchUTF16.CopyUTF8Bytes(scratch.Bytes(), SKIP_DOC.length, scratch.Length() - SKIP_DOC.length);
                skipDoc = ArrayUtil.ParseInt(scratchUTF16.Chars(), 0, scratchUTF16.Length());
                // Because the MultiLevelSkipListReader stores doc id delta,but simple text codec stores doc
                // id
                skipDoc = skipDoc - base.skipDoc[level];
            }
            else if (StringHelper.StartsWith(scratch.Get(), SKIP_DOC_FP))
            {
                scratchUTF16.CopyUTF8Bytes(scratch.Bytes(), SKIP_DOC_FP.length, scratch.Length() - SKIP_DOC_FP.length);
                nextSkipDocFP = ArrayUtil.ParseInt(scratchUTF16.Chars(), 0, scratchUTF16.Length());
            }
            else if (StringHelper.StartsWith(scratch.Get(), IMPACTS) || StringHelper.StartsWith(scratch.Get(), IMPACT))
            {
            }
            else if (StringHelper.StartsWith(scratch.Get(), FREQ))
            {
                scratchUTF16.CopyUTF8Bytes(scratch.Bytes(), FREQ.length, scratch.Length() - FREQ.length);
                freq = ArrayUtil.ParseInt(scratchUTF16.Chars(), 0, scratchUTF16.Length());
            }
            else if (StringHelper.StartsWith(scratch.Get(), NORM))
            {
                scratchUTF16.CopyUTF8Bytes(scratch.Bytes(), NORM.length, scratch.Length() - NORM.length);
                long norm = long.Parse(scratchUTF16.ToString(), CultureInfo.InvariantCulture);
                perLevelImpacts[level].Add(freq, norm);
            }
        }

        return skipDoc;
    }

    protected override long ReadLevelLength(IndexInput skipStream)
    {
        SimpleTextUtil.ReadLine(skipStream, scratch);
        scratchUTF16.CopyUTF8Bytes(scratch.Bytes(), LEVEL_LENGTH.length, scratch.Length() - LEVEL_LENGTH.length);
        return long.Parse(scratchUTF16.ToString(), CultureInfo.InvariantCulture);
    }

    protected override long ReadChildPointer(IndexInput skipStream)
    {
        SimpleTextUtil.ReadLine(skipStream, scratch);
        scratchUTF16.CopyUTF8Bytes(scratch.Bytes(), CHILD_POINTER.length, scratch.Length() - CHILD_POINTER.length);
        return long.Parse(scratchUTF16.ToString(), CultureInfo.InvariantCulture);
    }

    internal virtual void Reset(long skipPointer, int docFreq)
    {
        Init();
        if (skipPointer > 0)
        {
            base.Init(skipPointer, docFreq);
            hasSkipList = true;
        }
    }

    private void Init()
    {
        nextSkipDocFP = -1;
        numLevels = 1;
        perLevelImpacts = new List<FreqAndNormBuffer>(maxNumberOfSkipLevels);
        for (int level = 0; level < maxNumberOfSkipLevels; level++)
        {
            FreqAndNormBuffer impacts = new FreqAndNormBuffer();
            impacts.Add(int.MaxValue, 1L);
            perLevelImpacts.Add(level, impacts);
        }

        hasSkipList = false;
    }

    internal virtual Impacts GetImpacts()
    {
        return impacts;
    }

    internal virtual long GetNextSkipDocFP()
    {
        return nextSkipDocFP;
    }

    internal virtual int GetNextSkipDoc()
    {
        if (!hasSkipList)
        {
            return DocIdSetIterator.NO_MORE_DOCS;
        }

        return skipDoc[0];
    }

    internal virtual bool HasSkipList()
    {
        return hasSkipList;
    }
}