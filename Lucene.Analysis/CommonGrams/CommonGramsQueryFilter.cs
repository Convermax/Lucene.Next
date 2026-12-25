using Lucene.Analysis.TokenAttributes;
using Lucene.Util;
using static Lucene.Analysis.CommonGrams.CommonGramsFilter;

namespace Lucene.Analysis.CommonGrams;

/// <summary>
/// <para>
/// Wrap a CommonGramsFilter optimizing phrase queries by only returning single words when they are
/// not a member of a bigram.
/// </para>
/// <para>
/// Example:
/// </para>
/// <list type="bullet">
/// <item><description>query input to CommonGramsFilter: "the rain in spain falls mainly"</description></item>
/// <item><description>output of CommomGramsFilter/input to CommonGramsQueryFilter: |"the, "the-rain"|"rain"
///       "rain-in"|"in, "in-spain"|"spain"|"falls"|"mainly"</description></item>
/// <item><description>output of CommonGramsQueryFilter:"the-rain", "rain-in" ,"in-spain", "falls", "mainly"</description></item>
/// </list>
/// </summary>
[IgnoreRandomChains(reason: "TODO: doesn't handle graph inputs")]
public sealed class CommonGramsQueryFilter : TokenFilter
{
    private readonly ITypeAttribute typeAttribute;
    private readonly IPositionIncrementAttribute posIncAttribute;
    private readonly IPositionLengthAttribute posLengthAttribute;
    private State previous;
    private string previousType;
    private bool exhausted;
    /// <summary>
    /// Constructs a new CommonGramsQueryFilter based on the provided CommonGramsFilter
    /// </summary>
    /// <param name = "input">CommonGramsFilter the QueryFilter will use</param>
    public CommonGramsQueryFilter(CommonGramsFilter input) : base(input)
    {
        typeAttribute = AddAttribute<ITypeAttribute>(typeof(ITypeAttribute));
        posIncAttribute = AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
        posLengthAttribute = AddAttribute<IPositionLengthAttribute>(typeof(IPositionLengthAttribute));
    }

    public override void Reset()
    {
        base.Reset();
        previous = null;
        previousType = null;
        exhausted = false;
    }

    /// <summary>
    /// Output bigrams whenever possible to optimize queries. Only output unigrams when they are not a
    /// member of a bigram. Example:
    ///
    /// <list type="bullet">
    /// <item><description>input: "the rain in spain falls mainly"</description></item>
    /// <item><description>output:"the-rain", "rain-in" ,"in-spain", "falls", "mainly"</description></item>
    /// </list>
    /// </summary>
    public override bool IncrementToken()
    {
        while (!exhausted && input.IncrementToken())
        {
            State current = CaptureState();
            if (previous != null && !IsGramType())
            {
                RestoreState(previous);
                previous = current;
                previousType = typeAttribute.Type();
                if (IsGramType())
                {
                    posIncAttribute.SetPositionIncrement(1);
                    // We must set this back to 1 (from e.g. 2 or higher) otherwise the token graph is
                    // disconnected:
                    posLengthAttribute.SetPositionLength(1);
                }

                return true;
            }

            previous = current;
        }

        exhausted = true;
        if (previous == null || GRAM_TYPE.Equals(previousType))
        {
            return false;
        }

        RestoreState(previous);
        previous = null;
        if (IsGramType())
        {
            posIncAttribute.SetPositionIncrement(1);
            // We must set this back to 1 (from e.g. 2 or higher) otherwise the token graph is
            // disconnected:
            posLengthAttribute.SetPositionLength(1);
        }

        return true;
    }

    /// <summary>
    /// Convenience method to check if the current type is a gram type
    /// </summary>
    /// <returns><c>true</c> if the current type is a gram type, <c>false</c> otherwise</returns>
    public bool IsGramType()
    {
        return GRAM_TYPE.Equals(typeAttribute.Type());
    }
}
