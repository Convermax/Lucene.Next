using Lucene.Analysis;
using Lucene.Analysis.Synonym;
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

namespace Lucene.Analysis.Synonym.Word2vec;
public sealed class Word2VecSynonymFilter : TokenFilter
{
    private readonly CharTermAttribute termAtt = AddAttribute(typeof(CharTermAttribute));
    private readonly PositionIncrementAttribute posIncrementAtt = AddAttribute(typeof(PositionIncrementAttribute));
    private readonly PositionLengthAttribute posLenAtt = AddAttribute(typeof(PositionLengthAttribute));
    private readonly TypeAttribute typeAtt = AddAttribute(typeof(TypeAttribute));
    private readonly Word2VecSynonymProvider synonymProvider;
    private readonly int maxSynonymsPerTerm;
    private readonly float minAcceptedSimilarity;
    private readonly LinkedList<TermAndBoost> synonymBuffer = new LinkedList();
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
            termAtt.Append(synonym.Term().Utf8ToString());
            typeAtt.SetType(SynonymGraphFilter.TYPE_SYNONYM);
            posLenAtt.SetPositionLength(1);
            posIncrementAtt.SetPositionIncrement(0);
            return true;
        }

        if (input.IncrementToken())
        {
            BytesRefBuilder bytesRefBuilder = new BytesRefBuilder();
            bytesRefBuilder.CopyChars(termAtt.Buffer(), 0, termAtt.length());
            BytesRef term = bytesRefBuilder.Get();
            IList<TermAndBoost> synonyms = this.synonymProvider.GetSynonyms(term, maxSynonymsPerTerm, minAcceptedSimilarity);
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