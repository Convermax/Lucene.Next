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

namespace Org.Apache.Lucene.Codecs.Simpletext;
internal class SimpleTextSkipWriter : MultiLevelSkipListWriter
{
    internal static readonly int skipMultiplier = 3;
    internal static readonly int maxSkipLevels = 4;
    internal static readonly int BLOCK_SIZE = 8;
    private Dictionary<int, bool> wroteHeaderPerLevelMap = new Dictionary();
    private int curDoc;
    private long curDocFilePointer;
    private CompetitiveImpactAccumulator[] curCompetitiveFreqNorms;
    private readonly BytesRefBuilder scratch = new BytesRefBuilder();
    internal static readonly BytesRef SKIP_LIST = new BytesRef("    skipList ");
    internal static readonly BytesRef LEVEL_LENGTH = new BytesRef("      levelLength ");
    internal static readonly BytesRef LEVEL = new BytesRef("      level ");
    internal static readonly BytesRef SKIP_DOC = new BytesRef("        skipDoc ");
    internal static readonly BytesRef SKIP_DOC_FP = new BytesRef("        skipDocFP ");
    internal static readonly BytesRef IMPACTS = new BytesRef("        impacts ");
    internal static readonly BytesRef IMPACT = new BytesRef("          impact ");
    internal static readonly BytesRef FREQ = new BytesRef("            freq ");
    internal static readonly BytesRef NORM = new BytesRef("            norm ");
    internal static readonly BytesRef IMPACTS_END = new BytesRef("        impactsEnd ");
    internal static readonly BytesRef CHILD_POINTER = new BytesRef("        childPointer ");
    internal SimpleTextSkipWriter(SegmentWriteState writeState) : base(BLOCK_SIZE, skipMultiplier, maxSkipLevels, writeState.segmentInfo.MaxDoc())
    {
        curCompetitiveFreqNorms = new CompetitiveImpactAccumulator[maxSkipLevels];
        for (int i = 0; i < maxSkipLevels; ++i)
        {
            curCompetitiveFreqNorms[i] = new CompetitiveImpactAccumulator();
        }

        ResetSkip();
    }

    protected override void WriteSkipData(int level, Org.Apache.Lucene.Store.DataOutput skipBuffer)
    {
        bool wroteHeader = wroteHeaderPerLevelMap[level];
        if (wroteHeader == null || !wroteHeader)
        {
            SimpleTextUtil.Write(skipBuffer, LEVEL);
            SimpleTextUtil.Write(skipBuffer, level + "", scratch);
            SimpleTextUtil.WriteNewline(skipBuffer);
            wroteHeaderPerLevelMap.Put(level, true);
        }

        SimpleTextUtil.Write(skipBuffer, SKIP_DOC);
        SimpleTextUtil.Write(skipBuffer, curDoc + "", scratch);
        SimpleTextUtil.WriteNewline(skipBuffer);
        SimpleTextUtil.Write(skipBuffer, SKIP_DOC_FP);
        SimpleTextUtil.Write(skipBuffer, curDocFilePointer + "", scratch);
        SimpleTextUtil.WriteNewline(skipBuffer);
        CompetitiveImpactAccumulator competitiveFreqNorms = curCompetitiveFreqNorms[level];
        Collection<Org.Apache.Lucene.Index.Impact> impacts = competitiveFreqNorms.GetCompetitiveFreqNormPairs();
        if (!(impacts.Count > 0))
            Debug.Fail("impacts.Count>0");
        if (level + 1 < numberOfSkipLevels)
        {
            curCompetitiveFreqNorms[level + 1].AddAll(competitiveFreqNorms);
        }

        SimpleTextUtil.Write(skipBuffer, IMPACTS);
        SimpleTextUtil.WriteNewline(skipBuffer);
        foreach (Org.Apache.Lucene.Index.Impact impact in impacts)
        {
            SimpleTextUtil.Write(skipBuffer, IMPACT);
            SimpleTextUtil.WriteNewline(skipBuffer);
            SimpleTextUtil.Write(skipBuffer, FREQ);
            SimpleTextUtil.Write(skipBuffer, impact.freq + "", scratch);
            SimpleTextUtil.WriteNewline(skipBuffer);
            SimpleTextUtil.Write(skipBuffer, NORM);
            SimpleTextUtil.Write(skipBuffer, impact.norm + "", scratch);
            SimpleTextUtil.WriteNewline(skipBuffer);
        }

        SimpleTextUtil.Write(skipBuffer, IMPACTS_END);
        SimpleTextUtil.WriteNewline(skipBuffer);
        competitiveFreqNorms.Clear();
    }

    protected override void ResetSkip()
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

    public override long WriteSkip(Org.Apache.Lucene.Store.IndexOutput output)
    {
        long skipOffset = output.GetFilePointer();
        SimpleTextUtil.Write(output, SKIP_LIST);
        SimpleTextUtil.WriteNewline(output);
        base.WriteSkip(output);
        return skipOffset;
    }

    internal virtual void BufferSkip(int doc, long docFilePointer, int numDocs, CompetitiveImpactAccumulator competitiveImpactAccumulator)
    {
        if (!(doc > curDoc))
            Debug.Fail("doc>curDoc");
        this.curDoc = doc;
        this.curDocFilePointer = docFilePointer;
        this.curCompetitiveFreqNorms[0].AddAll(competitiveImpactAccumulator);
        BufferSkip(numDocs);
    }

    protected override void WriteLevelLength(long levelLength, Org.Apache.Lucene.Store.IndexOutput output)
    {
        SimpleTextUtil.Write(output, LEVEL_LENGTH);
        SimpleTextUtil.Write(output, levelLength + "", scratch);
        SimpleTextUtil.WriteNewline(output);
    }

    protected override void WriteChildPointer(long childPointer, Org.Apache.Lucene.Store.DataOutput skipBuffer)
    {
        SimpleTextUtil.Write(skipBuffer, CHILD_POINTER);
        SimpleTextUtil.Write(skipBuffer, childPointer + "", scratch);
        SimpleTextUtil.WriteNewline(skipBuffer);
    }
}