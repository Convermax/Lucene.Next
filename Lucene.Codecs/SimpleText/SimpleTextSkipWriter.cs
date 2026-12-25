using Lucene.Store;
using Lucene.Index;
using Lucene.Util;

namespace Lucene.Codecs.SimpleText;

/// <summary>
/// plain text skip data.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
internal class SimpleTextSkipWriter : MultiLevelSkipListWriter
{
    internal static readonly int skipMultiplier = 3;
    internal static readonly int maxSkipLevels = 4;
    internal static readonly int BlockSize = 8;
    private Dictionary<int, bool> wroteHeaderPerLevelMap = new Dictionary<int, bool>();
    private int curDoc;
    private long curDocFilePointer;
    private CompetitiveImpactAccumulator[] curCompetitiveFreqNorms;
    private readonly BytesRefBuilder scratch = new BytesRefBuilder();
    internal static readonly BytesRef SkipList = new BytesRef("    skipList ");
    internal static readonly BytesRef LevelLength = new BytesRef("      levelLength ");
    internal static readonly BytesRef level = new BytesRef("      level ");
    internal static readonly BytesRef SkipDoc = new BytesRef("        skipDoc ");
    internal static readonly BytesRef SkipDocFp = new BytesRef("        skipDocFP ");
    internal static readonly BytesRef impacts = new BytesRef("        impacts ");
    internal static readonly BytesRef impact = new BytesRef("          impact ");
    internal static readonly BytesRef Freq = new BytesRef("            freq ");
    internal static readonly BytesRef Norm = new BytesRef("            norm ");
    internal static readonly BytesRef ImpactsEnd = new BytesRef("        impactsEnd ");
    internal static readonly BytesRef ChildPointer = new BytesRef("        childPointer ");
    internal SimpleTextSkipWriter(SegmentWriteState writeState) : base(BlockSize, skipMultiplier, maxSkipLevels, writeState.segmentInfo.MaxDoc())
    {
        curCompetitiveFreqNorms = new CompetitiveImpactAccumulator[maxSkipLevels];
        for (int i = 0; i < maxSkipLevels; ++i)
        {
            curCompetitiveFreqNorms[i] = new CompetitiveImpactAccumulator();
        }

        ResetSkip();
    }

    protected override void WriteSkipData(int level, DataOutput skipBuffer)
    {
        bool? wroteHeader = wroteHeaderPerLevelMap.GetValueOrDefaultNullable(level, null);
        if ((wroteHeader == null) || !wroteHeader.Value)
        {
            SimpleTextUtil.Write(skipBuffer, SimpleTextSkipWriter.level);
            SimpleTextUtil.Write(skipBuffer, level + "", scratch);
            SimpleTextUtil.WriteNewline(skipBuffer);
            wroteHeaderPerLevelMap.Put(level, true);
        }

        SimpleTextUtil.Write(skipBuffer, SkipDoc);
        SimpleTextUtil.Write(skipBuffer, curDoc + "", scratch);
        SimpleTextUtil.WriteNewline(skipBuffer);
        SimpleTextUtil.Write(skipBuffer, SkipDocFp);
        SimpleTextUtil.Write(skipBuffer, curDocFilePointer + "", scratch);
        SimpleTextUtil.WriteNewline(skipBuffer);
        CompetitiveImpactAccumulator competitiveFreqNorms = curCompetitiveFreqNorms[level];
        IReadOnlyList<Impact> impacts = competitiveFreqNorms.GetCompetitiveFreqNormPairs();
        if (Asserts.Enabled && !(impacts.Count > 0))
            throw new InvalidOperationException("impacts.Count>0");
        if (level + 1 < numberOfSkipLevels)
        {
            curCompetitiveFreqNorms[level + 1].AddAll(competitiveFreqNorms);
        }

        SimpleTextUtil.Write(skipBuffer, SimpleTextSkipWriter.impacts);
        SimpleTextUtil.WriteNewline(skipBuffer);
        foreach (Impact impact in impacts)
        {
            SimpleTextUtil.Write(skipBuffer, SimpleTextSkipWriter.impact);
            SimpleTextUtil.WriteNewline(skipBuffer);
            SimpleTextUtil.Write(skipBuffer, Freq);
            SimpleTextUtil.Write(skipBuffer, impact.freq + "", scratch);
            SimpleTextUtil.WriteNewline(skipBuffer);
            SimpleTextUtil.Write(skipBuffer, Norm);
            SimpleTextUtil.Write(skipBuffer, impact.norm + "", scratch);
            SimpleTextUtil.WriteNewline(skipBuffer);
        }

        SimpleTextUtil.Write(skipBuffer, ImpactsEnd);
        SimpleTextUtil.WriteNewline(skipBuffer);
        competitiveFreqNorms.Clear();
    }

    public override void ResetSkip()
    {
        base.ResetSkip();
        wroteHeaderPerLevelMap.Clear();
        this.curDoc = -1;
        this.curDocFilePointer = -1;
        foreach (CompetitiveImpactAccumulator acc in curCompetitiveFreqNorms)
        {
            acc.Clear();
        }
    }

    public override long WriteSkip(IndexOutput output)
    {
        long skipOffset = output.GetFilePointer();
        SimpleTextUtil.Write(output, SkipList);
        SimpleTextUtil.WriteNewline(output);
        base.WriteSkip(output);
        return skipOffset;
    }

    internal virtual void BufferSkip(int doc, long docFilePointer, int numDocs, CompetitiveImpactAccumulator competitiveImpactAccumulator)
    {
        if (Asserts.Enabled && !(doc > curDoc))
            throw new InvalidOperationException("doc>curDoc");
        this.curDoc = doc;
        this.curDocFilePointer = docFilePointer;
        this.curCompetitiveFreqNorms[0].AddAll(competitiveImpactAccumulator);
        BufferSkip(numDocs);
    }

    protected override void WriteLevelLength(long levelLength, IndexOutput output)
    {
        SimpleTextUtil.Write(output, LevelLength);
        SimpleTextUtil.Write(output, levelLength + "", scratch);
        SimpleTextUtil.WriteNewline(output);
    }

    protected override void WriteChildPointer(long childPointer, DataOutput skipBuffer)
    {
        SimpleTextUtil.Write(skipBuffer, ChildPointer);
        SimpleTextUtil.Write(skipBuffer, childPointer + "", scratch);
        SimpleTextUtil.WriteNewline(skipBuffer);
    }
}
