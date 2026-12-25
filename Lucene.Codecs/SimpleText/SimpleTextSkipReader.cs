using System.Globalization;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Util;
using static Lucene.Codecs.SimpleText.SimpleTextSkipWriter;

namespace Lucene.Codecs.SimpleText;

/// <summary>
/// <para>
/// This class reads skip lists with multiple levels.
/// </para>
/// <para>
/// See <see cref="SimpleTextFieldsWriter"/> for the information about the encoding of the multi level
/// skip lists.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
internal class SimpleTextSkipReader : MultiLevelSkipListReader
{
    private readonly CharsRefBuilder scratchUTF16 = new CharsRefBuilder();
    private readonly BytesRefBuilder scratch = new BytesRefBuilder();
    private Impacts impacts;
    private IList<FreqAndNormBuffer> perLevelImpacts;
    private long nextSkipDocFP = -1;
    private int numLevels = 1;
    private bool hasSkipList = false;
    internal SimpleTextSkipReader(IndexInput skipStream) : base(skipStream, SimpleTextSkipWriter.maxSkipLevels, SimpleTextSkipWriter.BlockSize, SimpleTextSkipWriter.skipMultiplier)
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
        int skipDoc = DocIdSetIterator.NoMoreDocs;
        ChecksumIndexInput input = new BufferedChecksumIndexInput(skipStream);
        int freq = 1;
        while (true)
        {
            SimpleTextUtil.ReadLine(input, scratch);
            if (scratch.Get().Equals(SimpleTextFieldsWriter.End))
            {
                SimpleTextUtil.CheckFooter(input);
                break;
            }
            else if (scratch.Get().Equals(ImpactsEnd) || scratch.Get().Equals(SimpleTextFieldsWriter.term) || scratch.Get().Equals(SimpleTextFieldsWriter.field))
            {
                break;
            }
            else if (StringHelper.StartsWith(scratch.Get(), SkipList))
            {
            }
            else if (StringHelper.StartsWith(scratch.Get(), SkipDoc))
            {
                scratchUTF16.CopyUTF8Bytes(scratch.Bytes(), SkipDoc.length, scratch.Length() - SkipDoc.length);
                skipDoc = ArrayUtil.ParseInt(scratchUTF16.Chars(), 0, scratchUTF16.Length());
                // Because the MultiLevelSkipListReader stores doc id delta,but simple text codec stores doc
                // id
                skipDoc = skipDoc - base.skipDoc[level];
            }
            else if (StringHelper.StartsWith(scratch.Get(), SkipDocFp))
            {
                scratchUTF16.CopyUTF8Bytes(scratch.Bytes(), SkipDocFp.length, scratch.Length() - SkipDocFp.length);
                nextSkipDocFP = ArrayUtil.ParseInt(scratchUTF16.Chars(), 0, scratchUTF16.Length());
            }
            else if (StringHelper.StartsWith(scratch.Get(), SimpleTextSkipWriter.impacts) || StringHelper.StartsWith(scratch.Get(), impact))
            {
            }
            else if (StringHelper.StartsWith(scratch.Get(), Freq))
            {
                scratchUTF16.CopyUTF8Bytes(scratch.Bytes(), Freq.length, scratch.Length() - Freq.length);
                freq = ArrayUtil.ParseInt(scratchUTF16.Chars(), 0, scratchUTF16.Length());
            }
            else if (StringHelper.StartsWith(scratch.Get(), Norm))
            {
                scratchUTF16.CopyUTF8Bytes(scratch.Bytes(), Norm.length, scratch.Length() - Norm.length);
                long norm = long.Parse(scratchUTF16.ToString(), CultureInfo.InvariantCulture);
                perLevelImpacts[level].Add(freq, norm);
            }
        }

        return skipDoc;
    }

    protected override long ReadLevelLength(IndexInput skipStream)
    {
        SimpleTextUtil.ReadLine(skipStream, scratch);
        scratchUTF16.CopyUTF8Bytes(scratch.Bytes(), LevelLength.length, scratch.Length() - LevelLength.length);
        return long.Parse(scratchUTF16.ToString(), CultureInfo.InvariantCulture);
    }

    protected override long ReadChildPointer(IndexInput skipStream)
    {
        SimpleTextUtil.ReadLine(skipStream, scratch);
        scratchUTF16.CopyUTF8Bytes(scratch.Bytes(), ChildPointer.length, scratch.Length() - ChildPointer.length);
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
            return DocIdSetIterator.NoMoreDocs;
        }

        return skipDoc[0];
    }

    internal virtual bool HasSkipList()
    {
        return hasSkipList;
    }
}
