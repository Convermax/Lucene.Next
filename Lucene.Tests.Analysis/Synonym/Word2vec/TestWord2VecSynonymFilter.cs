using Lucene.Analysis;
using Lucene.Tests.Analysis;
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
public class TestWord2VecSynonymFilter : BaseTokenStreamTestCase
{
    [Test]
    public virtual void SynonymExpansion_oneCandidate_shouldBeExpandedWithinThreshold()
    {
        int maxSynonymPerTerm = 10;
        float minAcceptedSimilarity = 0.9F;
        Word2VecModel model = new Word2VecModel(6, 2);
        model.AddTermAndVector(new TermAndVector(new BytesRef("a"), new float[] { 10, 10 }));
        model.AddTermAndVector(new TermAndVector(new BytesRef("b"), new float[] { 10, 8 }));
        model.AddTermAndVector(new TermAndVector(new BytesRef("c"), new float[] { 9, 10 }));
        model.AddTermAndVector(new TermAndVector(new BytesRef("d"), new float[] { 1, 1 }));
        model.AddTermAndVector(new TermAndVector(new BytesRef("e"), new float[] { 99, 101 }));
        model.AddTermAndVector(new TermAndVector(new BytesRef("f"), new float[] { -1, 10 }));
        Word2VecSynonymProvider synonymProvider = new Word2VecSynonymProvider(model);
        Analyzer a = GetAnalyzer(synonymProvider, maxSynonymPerTerm, minAcceptedSimilarity);
        AssertAnalyzesTo(a, "pre a post", new string[] { "pre", "a", "d", "e", "c", "b", "post" }, new int[] { 0, 4, 4, 4, 4, 4, 6 }, new int[] { 3, 5, 5, 5, 5, 5, 10 }, new string[] { "word", "word", "SYNONYM", "SYNONYM", "SYNONYM", "SYNONYM", "word" }, new int[] { 1, 1, 0, 0, 0, 0, 1 }, new int[] { 1, 1, 1, 1, 1, 1, 1 }); // posLenghts
        a.Dispose();
    }

    [Test]
    public virtual void SynonymExpansion_oneCandidate_shouldBeExpandedWithTopKSynonyms()
    {
        int maxSynonymPerTerm = 2;
        float minAcceptedSimilarity = 0.9F;
        Word2VecModel model = new Word2VecModel(5, 2);
        model.AddTermAndVector(new TermAndVector(new BytesRef("a"), new float[] { 10, 10 }));
        model.AddTermAndVector(new TermAndVector(new BytesRef("b"), new float[] { 10, 8 }));
        model.AddTermAndVector(new TermAndVector(new BytesRef("c"), new float[] { 9, 10 }));
        model.AddTermAndVector(new TermAndVector(new BytesRef("d"), new float[] { 1, 1 }));
        model.AddTermAndVector(new TermAndVector(new BytesRef("e"), new float[] { 99, 101 }));
        Word2VecSynonymProvider synonymProvider = new Word2VecSynonymProvider(model);
        Analyzer a = GetAnalyzer(synonymProvider, maxSynonymPerTerm, minAcceptedSimilarity);
        AssertAnalyzesTo(a, "pre a post", new string[] { "pre", "a", "d", "e", "post" }, new int[] { 0, 4, 4, 4, 6 }, new int[] { 3, 5, 5, 5, 10 }, new string[] { "word", "word", "SYNONYM", "SYNONYM", "word" }, new int[] { 1, 1, 0, 0, 1 }, new int[] { 1, 1, 1, 1, 1 }); // posLenghts
        a.Dispose();
    }

    [Test]
    public virtual void SynonymExpansion_twoCandidates_shouldBothBeExpanded()
    {
        Word2VecModel model = new Word2VecModel(8, 2);
        model.AddTermAndVector(new TermAndVector(new BytesRef("a"), new float[] { 10, 10 }));
        model.AddTermAndVector(new TermAndVector(new BytesRef("b"), new float[] { 10, 8 }));
        model.AddTermAndVector(new TermAndVector(new BytesRef("c"), new float[] { 9, 10 }));
        model.AddTermAndVector(new TermAndVector(new BytesRef("d"), new float[] { 1, 1 }));
        model.AddTermAndVector(new TermAndVector(new BytesRef("e"), new float[] { 99, 101 }));
        model.AddTermAndVector(new TermAndVector(new BytesRef("f"), new float[] { 1, 10 }));
        model.AddTermAndVector(new TermAndVector(new BytesRef("post"), new float[] { -10, -11 }));
        model.AddTermAndVector(new TermAndVector(new BytesRef("after"), new float[] { -8, -10 }));
        Word2VecSynonymProvider synonymProvider = new Word2VecSynonymProvider(model);
        Analyzer a = GetAnalyzer(synonymProvider, 10, 0.9F);
        AssertAnalyzesTo(a, "pre a post", new string[] { "pre", "a", "d", "e", "c", "b", "post", "after" }, new int[] { 0, 4, 4, 4, 4, 4, 6, 6 }, new int[] { 3, 5, 5, 5, 5, 5, 10, 10 }, new string[] { "word", "word", "SYNONYM", "SYNONYM", "SYNONYM", "SYNONYM", "word", "SYNONYM" }, new int[] { 1, 1, 0, 0, 0, 0, 1, 0 }, new int[] { 1, 1, 1, 1, 1, 1, 1, 1 }); // posLengths
        a.Dispose();
    }

    [Test]
    public virtual void SynonymExpansion_forMinAcceptedSimilarity_shouldExpandToNoneSynonyms()
    {
        Word2VecModel model = new Word2VecModel(4, 2);
        model.AddTermAndVector(new TermAndVector(new BytesRef("a"), new float[] { 10, 10 }));
        model.AddTermAndVector(new TermAndVector(new BytesRef("b"), new float[] { -10, -8 }));
        model.AddTermAndVector(new TermAndVector(new BytesRef("c"), new float[] { -9, -10 }));
        model.AddTermAndVector(new TermAndVector(new BytesRef("f"), new float[] { -1, -10 }));
        Word2VecSynonymProvider synonymProvider = new Word2VecSynonymProvider(model);
        Analyzer a = GetAnalyzer(synonymProvider, 10, 0.8F);
        AssertAnalyzesTo(a, "pre a post", new string[] { "pre", "a", "post" }, new int[] { 0, 4, 6 }, new int[] { 3, 5, 10 }, new string[] { "word", "word", "word" }, new int[] { 1, 1, 1 }, new int[] { 1, 1, 1 }); // posLengths
        a.Dispose();
    }

    private Analyzer GetAnalyzer(Word2VecSynonymProvider synonymProvider, int maxSynonymsPerTerm, float minAcceptedSimilarity)
    {
        return new AnonymousAnalyzer(synonymProvider, maxSynonymsPerTerm, minAcceptedSimilarity);
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            // Make a local variable so testRandomHuge doesn't share it across threads!
            Word2VecSynonymFilter synFilter = new Word2VecSynonymFilter(tokenizer, synonymProvider, maxSynonymsPerTerm, minAcceptedSimilarity);
            return new TokenStreamComponents(tokenizer, synFilter);
        }

        private readonly Word2VecSynonymProvider synonymProvider;
        private readonly int maxSynonymsPerTerm;
        private readonly float minAcceptedSimilarity;
        public AnonymousAnalyzer(Word2VecSynonymProvider synonymProvider, int maxSynonymsPerTerm, float minAcceptedSimilarity)
        {
            this.synonymProvider = synonymProvider;
            this.maxSynonymsPerTerm = maxSynonymsPerTerm;
            this.minAcceptedSimilarity = minAcceptedSimilarity;
        }
    }
}