using Lucene.Tests.Util;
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
public class TestWord2VecSynonymProvider : LuceneTestCase
{
    private static readonly int MAX_SYNONYMS_PER_TERM = 10;
    private static readonly float MIN_ACCEPTED_SIMILARITY = 0.85F;
    private readonly Word2VecSynonymProvider unit;
    public TestWord2VecSynonymProvider()
    {
        Word2VecModel model = new Word2VecModel(2, 3);
        model.AddTermAndVector(new TermAndVector(new BytesRef("a"), new float[] { 0.24F, 0.78F, 0.28F }));
        model.AddTermAndVector(new TermAndVector(new BytesRef("b"), new float[] { 0.44F, 0.01F, 0.81F }));
        unit = new Word2VecSynonymProvider(model);
    }

    [Fact]
    public virtual void GetSynonyms_nullToken_shouldThrowException()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => unit.GetSynonyms(null, MAX_SYNONYMS_PER_TERM, MIN_ACCEPTED_SIMILARITY)));
    }

    [Fact]
    public virtual void GetSynonyms_shouldReturnSynonymsBasedOnMinAcceptedSimilarity()
    {
        Word2VecModel model = new Word2VecModel(6, 2);
        model.AddTermAndVector(new TermAndVector(new BytesRef("a"), new float[] { 10, 10 }));
        model.AddTermAndVector(new TermAndVector(new BytesRef("b"), new float[] { 10, 8 }));
        model.AddTermAndVector(new TermAndVector(new BytesRef("c"), new float[] { 9, 10 }));
        model.AddTermAndVector(new TermAndVector(new BytesRef("d"), new float[] { 1, 1 }));
        model.AddTermAndVector(new TermAndVector(new BytesRef("e"), new float[] { 99, 101 }));
        model.AddTermAndVector(new TermAndVector(new BytesRef("f"), new float[] { -1, 10 }));
        Word2VecSynonymProvider unit = new Word2VecSynonymProvider(model);
        BytesRef inputTerm = new BytesRef("a");
        string[] expectedSynonyms = new[]
        {
            "d",
            "e",
            "c",
            "b"
        };
        Collection<TermAndBoost> actualSynonymsResults = unit.GetSynonyms(inputTerm, MAX_SYNONYMS_PER_TERM, MIN_ACCEPTED_SIMILARITY);
        AssertEquals(4, actualSynonymsResults.Count);
        int i = 0;
        foreach (TermAndBoost actualSynonymsResult in actualSynonymsResults)
        {
            AssertEquals(new BytesRef(expectedSynonyms[i]), actualSynonymsResult.Term());
            i++;
        }
    }

    [Fact]
    public virtual void GetSynonyms_shouldReturnSynonymsBoost()
    {
        Word2VecModel model = new Word2VecModel(3, 2);
        model.AddTermAndVector(new TermAndVector(new BytesRef("a"), new float[] { 10, 10 }));
        model.AddTermAndVector(new TermAndVector(new BytesRef("b"), new float[] { 1, 1 }));
        model.AddTermAndVector(new TermAndVector(new BytesRef("c"), new float[] { 99, 101 }));
        Word2VecSynonymProvider unit = new Word2VecSynonymProvider(model);
        BytesRef inputTerm = new BytesRef("a");
        Collection<TermAndBoost> actualSynonymsResults = unit.GetSynonyms(inputTerm, MAX_SYNONYMS_PER_TERM, MIN_ACCEPTED_SIMILARITY);
        BytesRef expectedFirstSynonymTerm = new BytesRef("b");
        double expectedFirstSynonymBoost = 1.0;
        TermAndBoost first = actualSynonymsResults.GetEnumerator().Next();
        AssertEquals(expectedFirstSynonymTerm, first.Term());
        AssertEquals(expectedFirstSynonymBoost, first.Boost(), 0.001F);
    }

    [Fact]
    public virtual void NoSynonymsWithinAcceptedSimilarity_shouldReturnNoSynonyms()
    {
        Word2VecModel model = new Word2VecModel(4, 2);
        model.AddTermAndVector(new TermAndVector(new BytesRef("a"), new float[] { 10, 10 }));
        model.AddTermAndVector(new TermAndVector(new BytesRef("b"), new float[] { -10, -8 }));
        model.AddTermAndVector(new TermAndVector(new BytesRef("c"), new float[] { -9, -10 }));
        model.AddTermAndVector(new TermAndVector(new BytesRef("d"), new float[] { 6, -6 }));
        Word2VecSynonymProvider unit = new Word2VecSynonymProvider(model);
        BytesRef inputTerm = NewBytesRef("a");
        Collection<TermAndBoost> actualSynonymsResults = unit.GetSynonyms(inputTerm, MAX_SYNONYMS_PER_TERM, MIN_ACCEPTED_SIMILARITY);
        AssertEquals(0, actualSynonymsResults.Count);
    }

    public virtual void TestModel_shouldReturnNormalizedVectors()
    {
        Word2VecModel model = new Word2VecModel(4, 2);
        model.AddTermAndVector(new TermAndVector(new BytesRef("a"), new float[] { 10, 10 }));
        model.AddTermAndVector(new TermAndVector(new BytesRef("b"), new float[] { 10, 8 }));
        model.AddTermAndVector(new TermAndVector(new BytesRef("c"), new float[] { 9, 10 }));
        model.AddTermAndVector(new TermAndVector(new BytesRef("f"), new float[] { -1, 10 }));
        float[] vectorIdA = model.VectorValue(new BytesRef("a"));
        float[] vectorIdF = model.VectorValue(new BytesRef("f"));
        AssertArrayEquals(new float[] { 0.70710F, 0.70710F }, vectorIdA, 0.001F);
        AssertArrayEquals(new float[] { -0.0995F, 0.99503F }, vectorIdF, 0.001F);
    }

    [Fact]
    public virtual void NormalizedVector_shouldReturnModule1()
    {
        TermAndVector synonymTerm = new TermAndVector(new BytesRef("a"), new float[] { 10, 10 });
        synonymTerm = synonymTerm.NormalizeVector();
        float[] vector = synonymTerm.vector;
        float len = 0;
        for (int i = 0; i < vector.Length; i++)
        {
            len += vector[i] * vector[i];
        }

        AssertEquals(1, Math.Sqrt(len), 0.0001F);
    }
}