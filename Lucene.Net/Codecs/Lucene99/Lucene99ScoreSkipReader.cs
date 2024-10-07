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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Codecs.Lucene99;
internal sealed class Lucene99ScoreSkipReader : Lucene99SkipReader
{
    private readonly byte[][] impactData;
    private readonly int[] impactDataLength;
    private readonly ByteArrayDataInput badi = new ByteArrayDataInput();
    private readonly Impacts impacts;
    private int numLevels = 1;
    private readonly MutableImpactList[] perLevelImpacts;
    public Lucene99ScoreSkipReader(IndexInput skipStream, int maxSkipLevels, bool hasPos, bool hasOffsets, bool hasPayloads) : base(skipStream, maxSkipLevels, hasPos, hasOffsets, hasPayloads)
    {
        this.impactData = new byte[maxSkipLevels][];
        DummyArrays.Fill(impactData, new byte[0]);
        this.impactDataLength = new int[maxSkipLevels];
        this.perLevelImpacts = new MutableImpactList[maxSkipLevels];
        for (int i = 0; i < perLevelImpacts.Length; ++i)
        {
            perLevelImpacts[i] = new MutableImpactList();
        }

        impacts = new AnonymousImpacts(this);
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

        public override IList<Org.Apache.Lucene.Index.Impact> GetImpacts(int level)
        {
            if (this.pclass.impactDataLength[level] > 0)
            {
                this.pclass.badi.Reset(this.pclass.impactData[level], 0, this.pclass.impactDataLength[level]);
                this.pclass.perLevelImpacts[level] = ReadImpacts(this.pclass.badi, this.pclass.perLevelImpacts[level]);
                this.pclass.impactDataLength[level] = 0;
            }

            return this.pclass.perLevelImpacts[level];
        }

        private readonly Lucene99ScoreSkipReader pclass;
        public AnonymousImpacts(Lucene99ScoreSkipReader pclass)
        {
            this.pclass = pclass;
        }
    }

    public override int SkipTo(int target)
    {
        int result = base.SkipTo(target);
        if (numberOfSkipLevels > 0)
        {
            numLevels = numberOfSkipLevels;
        }
        else
        {
            // like SlowImpactsEnum.
            numLevels = 1;
            perLevelImpacts[0].length = 1;
            perLevelImpacts[0].impacts[0].freq = int.MaxValue;
            perLevelImpacts[0].impacts[0].norm = 1;
            impactDataLength[0] = 0;
        }

        return result;
    }

    internal Impacts GetImpacts()
    {
        return impacts;
    }

    protected override void ReadImpacts(int level, IndexInput skipStream)
    {
        int length = skipStream.ReadVInt();
        if (impactData[level].Length < length)
        {
            impactData[level] = new byte[ArrayUtil.Oversize(length, sizeof(byte))];
        }

        skipStream.ReadBytes(impactData[level], 0, length);
        impactDataLength[level] = length;
    }

    internal static MutableImpactList ReadImpacts(ByteArrayDataInput @in, MutableImpactList reuse)
    {
        // at most one impact per byte
        int maxNumImpacts = @in.Length();
        if (reuse.impacts.Length < maxNumImpacts)
        {
            int oldLength = reuse.impacts.Length;
            reuse.impacts = ArrayUtil.Grow(reuse.impacts, maxNumImpacts);
            for (int i = oldLength; i < reuse.impacts.Length; ++i)
            {
                reuse.impacts[i] = new Org.Apache.Lucene.Index.Impact(int.MaxValue, 1);
            }
        }

        int freq = 0;
        long norm = 0;
        int length = 0;
        while (@in.GetPosition() < @in.Length())
        {
            int freqDelta = @in.ReadVInt();
            if ((freqDelta & 0x01) != 0)
            {
                freq += 1 + (freqDelta >>> 1);
                try
                {
                    norm += 1 + @in.ReadZLong();
                }
                catch (System.IO.IOException e)
                {
                    // cannot happen on a BADI
                    throw new Exception(e);
                }
            }
            else
            {
                freq += 1 + (freqDelta >>> 1);
                norm++;
            }

            Org.Apache.Lucene.Index.Impact impact = reuse.impacts[length];
            impact.freq = freq;
            impact.norm = norm;
            length++;
        }

        reuse.length = length;
        return reuse;
    }

    internal class MutableImpactList : AbstractList<Org.Apache.Lucene.Index.Impact>, RandomAccess
    {
        internal int length = 1;
        internal Org.Apache.Lucene.Index.Impact[] impacts = new Org.Apache.Lucene.Index.Impact[]
        {
            new Org.Apache.Lucene.Index.Impact(int.MaxValue, 1)
        };
        public virtual Org.Apache.Lucene.Index.Impact Get(int index)
        {
            return impacts[index];
        }

        public virtual int Size()
        {
            return length;
        }
    }
}