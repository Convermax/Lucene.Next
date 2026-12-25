using Lucene.Analysis.TokenAttributes;
using Lucene.Util;

namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// <para>
/// A TokenStream that takes an array of input TokenStreams as sources, and concatenates them
/// together.
/// </para>
/// <para>
/// Offsets from the second and subsequent sources are incremented to behave as if all the inputs
/// were from a single source.
/// </para>
/// <para>
/// All of the input TokenStreams must have the same attribute implementations
/// </para>
/// </summary>
public sealed class ConcatenatingTokenStream : TokenStream
{
    private readonly TokenStream[] sources;
    private readonly IOffsetAttribute[] sourceOffsets;
    private readonly IPositionIncrementAttribute[] sourceIncrements;
    private readonly IOffsetAttribute offsetAtt;
    private readonly IPositionIncrementAttribute posIncAtt;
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
        this.offsetAtt = AddAttribute<IOffsetAttribute>(typeof(IOffsetAttribute));
        this.posIncAtt = AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
        this.sourceOffsets = new IOffsetAttribute[sources.Length];
        this.sourceIncrements = new IPositionIncrementAttribute[sources.Length];
        for (int i = 0; i < sources.Length; i++)
        {
            this.sourceOffsets[i] = sources[i].AddAttribute<IOffsetAttribute>(typeof(IOffsetAttribute));
            this.sourceIncrements[i] = sources[i].AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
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
                    @base.AddAttribute<Lucene.Util.IAttribute>(it.Current);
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
            IOffsetAttribute att = sourceOffsets[currentSource];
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
