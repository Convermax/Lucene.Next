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
public class TestDl4jModelReader : LuceneTestCase
{
    private static readonly string MODEL_FILE = "word2vec-model.zip";
    private static readonly string MODEL_EMPTY_FILE = "word2vec-empty-model.zip";
    private static readonly string CORRUPTED_VECTOR_DIMENSION_MODEL_FILE = "word2vec-corrupted-vector-dimension-model.zip";
    internal System.IO.Stream stream = typeof(TestDl4jModelReader).GetResourceAsStream(MODEL_FILE);
    internal Dl4jModelReader unit;
    public TestDl4jModelReader()
    {
        unit = new Dl4jModelReader(stream);
    }
    [Fact]
    public virtual void Read_zipFileWithMetadata_shouldReturnDictionarySize()
    {
        Word2VecModel model = unit.Read();
        long expectedDictionarySize = 235;
        AssertEquals(expectedDictionarySize, model.Size());
    }

    [Fact]
    public virtual void Read_zipFileWithMetadata_shouldReturnVectorLength()
    {
        Word2VecModel model = unit.Read();
        int expectedVectorDimension = 100;
        AssertEquals(expectedVectorDimension, model.Dimension());
    }

    [Fact]
    public virtual void Read_zipFile_shouldReturnDecodedTerm()
    {
        Word2VecModel model = unit.Read();
        BytesRef expectedDecodedFirstTerm = new BytesRef("it");
        AssertEquals(expectedDecodedFirstTerm, model.TermValue(0));
    }

    [Fact]
    public virtual void DecodeTerm_encodedTerm_shouldReturnDecodedTerm()
    {
        byte[] originalInput = "lucene".GetBytes(Encoding.UTF8);
        string B64encodedLuceneTerm = Convert.ToBase64String(originalInput);
        string word2vecEncodedLuceneTerm = "B64:" + B64encodedLuceneTerm;
        AssertEquals(new BytesRef("lucene"), Dl4jModelReader.DecodeB64Term(word2vecEncodedLuceneTerm));
    }

    [Fact]
    public virtual void Read_EmptyZipFile_shouldThrowException()
    {
        using (System.IO.Stream stream = typeof(TestDl4jModelReader).GetResourceAsStream(MODEL_EMPTY_FILE))
        {
            Dl4jModelReader unit = new Dl4jModelReader(stream);
            ExpectThrows<ArgumentException>(typeof(ArgumentException), () => unit.Read());
        }
    }

    [Fact]
    public virtual void Read_corruptedVectorDimensionModelFile_shouldThrowException()
    {
        using (System.IO.Stream stream = typeof(TestDl4jModelReader).GetResourceAsStream(CORRUPTED_VECTOR_DIMENSION_MODEL_FILE))
        {
            Dl4jModelReader unit = new Dl4jModelReader(stream);
            ExpectThrows<Exception>(typeof(Exception), () => unit.Read());
        }
    }
}