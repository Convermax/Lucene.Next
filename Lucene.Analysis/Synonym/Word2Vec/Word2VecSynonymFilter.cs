using Lucene.Analysis.TokenAttributes;
using Lucene.Util;

namespace Lucene.Analysis.Synonym.Word2Vec;

/// <summary>
/// Applies single-token synonyms from a Word2Vec trained network to an incoming <see cref="Lucene.Analysis.TokenStream"/>.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class Word2VecSynonymFilter : TokenFilter
{
    private readonly ICharTermAttribute termAtt;
    private readonly IPositionIncrementAttribute posIncrementAtt;
    private readonly IPositionLengthAttribute posLenAtt;
    private readonly ITypeAttribute typeAtt;
    private readonly Word2VecSynonymProvider synonymProvider;
    private readonly int maxSynonymsPerTerm;
    private readonly float minAcceptedSimilarity;
    private readonly ArrayDeque<TermAndBoost> synonymBuffer = new ArrayDeque<TermAndBoost>();
    private State lastState;
    /// <summary>
    /// Apply previously built synonymProvider to incoming tokens.
    /// </summary>
    /// <param name = "input">input tokenstream</param>
    /// <param name = "synonymProvider">synonym provider</param>
    /// <param name = "maxSynonymsPerTerm">maximum number of result returned by the synonym search</param>
    /// <param name = "minAcceptedSimilarity">minimal value of cosine similarity between the searched vector and
    ///     the retrieved ones</param>
    public Word2VecSynonymFilter(TokenStream input, Word2VecSynonymProvider synonymProvider, int maxSynonymsPerTerm, float minAcceptedSimilarity) : base(input)
    {
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        posIncrementAtt = AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
        posLenAtt = AddAttribute<IPositionLengthAttribute>(typeof(IPositionLengthAttribute));
        typeAtt = AddAttribute<ITypeAttribute>(typeof(ITypeAttribute));
        if (synonymProvider == null)
        {
            throw new ArgumentException("The SynonymProvider must be non-null");
        }

        this.synonymProvider = synonymProvider;
        this.maxSynonymsPerTerm = maxSynonymsPerTerm;
        this.minAcceptedSimilarity = minAcceptedSimilarity;
    }

    public override bool IncrementToken()
    {
        if (!synonymBuffer.IsEmpty())
        {
            TermAndBoost synonym = synonymBuffer.PollFirst();
            ClearAttributes();
            RestoreState(this.lastState);
            termAtt.SetEmpty();
            termAtt.Append(synonym.term.Utf8ToString());
            typeAtt.SetType(SynonymGraphFilter.TYPE_SYNONYM);
            posLenAtt.SetPositionLength(1);
            posIncrementAtt.SetPositionIncrement(0);
            return true;
        }

        if (input.IncrementToken())
        {
            BytesRefBuilder bytesRefBuilder = new BytesRefBuilder();
            bytesRefBuilder.CopyChars(termAtt.Buffer, 0, termAtt.Length);
            BytesRef term = bytesRefBuilder.Get();
            ICollection<TermAndBoost> synonyms = this.synonymProvider.GetSynonyms(term, maxSynonymsPerTerm, minAcceptedSimilarity);
            if (synonyms.Count > 0)
            {
                this.lastState = CaptureState();
                this.synonymBuffer.AddAll(synonyms);
            }

            return true;
        }

        return false;
    }

    public override void Reset()
    {
        base.Reset();
        synonymBuffer.Clear();
    }
}
