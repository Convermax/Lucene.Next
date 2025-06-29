using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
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

namespace Lucene.Analysis.Miscellaneous;
public sealed class ConcatenatingTokenStream : TokenStream
{
    private readonly TokenStream[] sources;
    private readonly OffsetAttribute[] sourceOffsets;
    private readonly PositionIncrementAttribute[] sourceIncrements;
    private readonly OffsetAttribute offsetAtt;
    private readonly PositionIncrementAttribute posIncAtt;
    private int currentSource;
    private int offsetIncrement;
    private int initialPositionIncrement = 1;
    /// <summary>
    /// Create a new ConcatenatingTokenStream from a set of inputs
    /// </summary>
    /// <param name = "sources">an array of TokenStream inputs to concatenate</param>
    public ConcatenatingTokenStream(params TokenStream[] sources) : base(CombineSources(sources))
    {
        this.sources = sources;
        this.offsetAtt = AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
        this.posIncAtt = AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        this.sourceOffsets = new OffsetAttribute[sources.Length];
        this.sourceIncrements = new PositionIncrementAttribute[sources.Length];
        for (int i = 0; i < sources.Length; i++)
        {
            this.sourceOffsets[i] = sources[i].AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
            this.sourceIncrements[i] = sources[i].AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        }
    }

    private static AttributeSource CombineSources(params TokenStream[] sources)
    {
        AttributeSource @base = sources[0].CloneAttributes();
        try
        {
            for (int i = 1; i < sources.Length; i++)
            {
                IEnumerator<Type> it = sources[i].GetAttributeClassesIterator();
                while (it.MoveNext())
                {
                    @base.AddAttribute<Lucene.Util.Attribute>(it.Current);
                }

                // check attributes can be captured
                sources[i].CopyTo(@base);
            }

            return @base;
        }
        catch (ArgumentException e)
        {
            throw new ArgumentException("Attempted to concatenate TokenStreams with different attribute types", e);
        }
    }

    public override bool IncrementToken()
    {
        bool newSource = false;
        while (sources[currentSource].IncrementToken() == false)
        {
            if (currentSource >= sources.Length - 1)
                return false;
            sources[currentSource].End();
            initialPositionIncrement = sourceIncrements[currentSource].GetPositionIncrement();
            OffsetAttribute att = sourceOffsets[currentSource];
            if (att != null)
                offsetIncrement += att.EndOffset();
            currentSource++;
            newSource = true;
        }

        ClearAttributes();
        sources[currentSource].CopyTo(this);
        offsetAtt.SetOffset(offsetAtt.StartOffset() + offsetIncrement, offsetAtt.EndOffset() + offsetIncrement);
        if (newSource)
        {
            int posInc = posIncAtt.GetPositionIncrement();
            posIncAtt.SetPositionIncrement(posInc + initialPositionIncrement);
        }

        return true;
    }

    public override void End()
    {
        sources[currentSource].End();
        int finalOffset = sourceOffsets[currentSource].EndOffset() + offsetIncrement;
        int finalPosInc = sourceIncrements[currentSource].GetPositionIncrement();
        base.End();
        offsetAtt.SetOffset(finalOffset, finalOffset);
        posIncAtt.SetPositionIncrement(finalPosInc);
    }

    public override void Reset()
    {
        foreach (TokenStream source in sources)
        {
            source.Reset();
        }

        base.Reset();
        currentSource = 0;
        offsetIncrement = 0;
    }

    public override void Dispose()
    {
        try
        {
            IOUtils.Dispose(sources);
        }
        finally
        {
            base.Dispose();
        }
    }
}