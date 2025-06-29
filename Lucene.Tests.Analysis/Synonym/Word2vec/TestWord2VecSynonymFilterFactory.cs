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
public class TestWord2VecSynonymFilterFactory : BaseTokenStreamFactoryTestCase
{
    public static readonly string FACTORY_NAME = "Word2VecSynonym";
    private static readonly string WORD2VEC_MODEL_FILE = "word2vec-model.zip";
    public virtual void TestInform()
    {
        ResourceLoader loader = new ClasspathResourceLoader(GetType());
        AssertTrue("loader is null and it shouldn't be", loader != null);
        Word2VecSynonymFilterFactory factory = (Word2VecSynonymFilterFactory)(TokenFilterFactory(FACTORY_NAME, "model", WORD2VEC_MODEL_FILE, "minAcceptedSimilarity", "0.7"));
        Word2VecSynonymProvider synonymProvider = factory.GetSynonymProvider();
        AssertNotEquals(null, synonymProvider);
    }

    [Fact]
    public virtual void MissingRequiredArgument_shouldThrowException()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory(FACTORY_NAME, "format", "dl4j", "minAcceptedSimilarity", "0.7", "maxSynonymsPerTerm", "10");
        }));
        AssertTrue(expected.GetMessage().Contains("Configuration Error: missing parameter 'model'"));
    }

    [Fact]
    public virtual void UnsupportedModelFormat_shouldThrowException()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory(FACTORY_NAME, "model", WORD2VEC_MODEL_FILE, "format", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Model format 'BOGUSVALUE' not supported"));
    }

    [Fact]
    public virtual void BogusArgument_shouldThrowException()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory(FACTORY_NAME, "model", WORD2VEC_MODEL_FILE, "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }

    [Fact]
    public virtual void IllegalArguments_shouldThrowException()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory(FACTORY_NAME, "model", WORD2VEC_MODEL_FILE, "minAcceptedSimilarity", "2", "maxSynonymsPerTerm", "10");
        }));
        AssertTrue(expected.GetMessage().Contains("minAcceptedSimilarity must be in the range (0, 1]. Found: 2"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory(FACTORY_NAME, "model", WORD2VEC_MODEL_FILE, "minAcceptedSimilarity", "0", "maxSynonymsPerTerm", "10");
        }));
        AssertTrue(expected.GetMessage().Contains("minAcceptedSimilarity must be in the range (0, 1]. Found: 0"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory(FACTORY_NAME, "model", WORD2VEC_MODEL_FILE, "minAcceptedSimilarity", "0.7", "maxSynonymsPerTerm", "-1");
        }));
        AssertTrue(expected.GetMessage().Contains("maxSynonymsPerTerm must be a positive integer greater than 0. Found: -1"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory(FACTORY_NAME, "model", WORD2VEC_MODEL_FILE, "minAcceptedSimilarity", "0.7", "maxSynonymsPerTerm", "0");
        }));
        AssertTrue(expected.GetMessage().Contains("maxSynonymsPerTerm must be a positive integer greater than 0. Found: 0"));
    }
}