using Lucene.Analysis.Core;
using Lucene.Analysis.TokenAttributes;
using Lucene.Index;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Shingle;

public class TestShingleFilter : BaseTokenStreamTestCase
{
    public static readonly Token[] testToken = new Token[]
    {
        CreateToken("please", 0, 6),
        CreateToken("divide", 7, 13),
        CreateToken("this", 14, 18),
        CreateToken("sentence", 19, 27),
        CreateToken("into", 28, 32),
        CreateToken("shingles", 33, 39)
    };
    public static readonly int[] UnigramOnlyPositionIncrements = new int[]
    {
        1,
        1,
        1,
        1,
        1,
        1
    };
    public static readonly string[] UnigramOnlyTypes = new string[]
    {
        "word",
        "word",
        "word",
        "word",
        "word",
        "word"
    };
    public static readonly Token[] testTokenWithHoles = new Token[]
    {
        CreateToken("please", 0, 6),
        CreateToken("divide", 7, 13),
        CreateToken("sentence", 19, 27, 2),
        CreateToken("shingles", 33, 39, 2)
    };
    public static readonly Token[] BiGramTokens = new Token[]
    {
        CreateToken("please", 0, 6),
        CreateToken("please divide", 0, 13),
        CreateToken("divide", 7, 13),
        CreateToken("divide this", 7, 18),
        CreateToken("this", 14, 18),
        CreateToken("this sentence", 14, 27),
        CreateToken("sentence", 19, 27),
        CreateToken("sentence into", 19, 32),
        CreateToken("into", 28, 32),
        CreateToken("into shingles", 28, 39),
        CreateToken("shingles", 33, 39)
    };
    public static readonly int[] BiGramPositionIncrements = new int[]
    {
        1,
        0,
        1,
        0,
        1,
        0,
        1,
        0,
        1,
        0,
        1
    };
    public static readonly string[] BiGramTypes = new string[]
    {
        "word",
        "shingle",
        "word",
        "shingle",
        "word",
        "shingle",
        "word",
        "shingle",
        "word",
        "shingle",
        "word"
    };
    public static readonly Token[] BiGramTokensWithHoles = new Token[]
    {
        CreateToken("please", 0, 6),
        CreateToken("please divide", 0, 13),
        CreateToken("divide", 7, 13),
        CreateToken("divide _", 7, 19),
        CreateToken("_ sentence", 19, 27),
        CreateToken("sentence", 19, 27),
        CreateToken("sentence _", 19, 33),
        CreateToken("_ shingles", 33, 39),
        CreateToken("shingles", 33, 39)
    };
    public static readonly int[] BiGramPositionIncrementsWithHoles = new int[]
    {
        1,
        0,
        1,
        0,
        1,
        1,
        0,
        1,
        1
    };
    private static readonly string[] BiGramTypesWithHoles = new[]
    {
        "word",
        "shingle",
        "word",
        "shingle",
        "shingle",
        "word",
        "shingle",
        "shingle",
        "word"
    };
    public static readonly Token[] BiGramTokensWithoutUnigrams = new Token[]
    {
        CreateToken("please divide", 0, 13),
        CreateToken("divide this", 7, 18),
        CreateToken("this sentence", 14, 27),
        CreateToken("sentence into", 19, 32),
        CreateToken("into shingles", 28, 39)
    };
    public static readonly int[] BiGramPositionIncrementsWithoutUnigrams = new int[]
    {
        1,
        1,
        1,
        1,
        1
    };
    public static readonly string[] BiGramTypesWithoutUnigrams = new string[]
    {
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle"
    };
    public static readonly Token[] BiGramTokensWithHolesWithoutUnigrams = new Token[]
    {
        CreateToken("please divide", 0, 13),
        CreateToken("divide _", 7, 19),
        CreateToken("_ sentence", 19, 27),
        CreateToken("sentence _", 19, 33),
        CreateToken("_ shingles", 33, 39)
    };
    public static readonly int[] BiGramPositionIncrementsWithHolesWithoutUnigrams = new int[]
    {
        1,
        1,
        1,
        1,
        1,
        1
    };
    public static readonly Token[] TestSingleToken = new Token[]
    {
        CreateToken("please", 0, 6)
    };
    public static readonly Token[] SingleToken = new Token[]
    {
        CreateToken("please", 0, 6)
    };
    public static readonly int[] SingleTokenIncrements = new int[]
    {
        1
    };
    public static readonly string[] SingleTokenTypes = new string[]
    {
        "word"
    };
    public static readonly Token[] EmptyTokenArray = new Token[]
    {
    };
    public static readonly int[] EmptyTokenIncrementsArray = new int[]
    {
    };
    public static readonly string[] EmptyTokenTypesArray = new string[]
    {
    };
    public static readonly Token[] TriGramTokens = new Token[]
    {
        CreateToken("please", 0, 6),
        CreateToken("please divide", 0, 13),
        CreateToken("please divide this", 0, 18),
        CreateToken("divide", 7, 13),
        CreateToken("divide this", 7, 18),
        CreateToken("divide this sentence", 7, 27),
        CreateToken("this", 14, 18),
        CreateToken("this sentence", 14, 27),
        CreateToken("this sentence into", 14, 32),
        CreateToken("sentence", 19, 27),
        CreateToken("sentence into", 19, 32),
        CreateToken("sentence into shingles", 19, 39),
        CreateToken("into", 28, 32),
        CreateToken("into shingles", 28, 39),
        CreateToken("shingles", 33, 39)
    };
    public static readonly int[] TriGramPositionIncrements = new int[]
    {
        1,
        0,
        0,
        1,
        0,
        0,
        1,
        0,
        0,
        1,
        0,
        0,
        1,
        0,
        1
    };
    public static readonly string[] TriGramTypes = new string[]
    {
        "word",
        "shingle",
        "shingle",
        "word",
        "shingle",
        "shingle",
        "word",
        "shingle",
        "shingle",
        "word",
        "shingle",
        "shingle",
        "word",
        "shingle",
        "word"
    };
    public static readonly Token[] TriGramTokensWithoutUnigrams = new Token[]
    {
        CreateToken("please divide", 0, 13),
        CreateToken("please divide this", 0, 18),
        CreateToken("divide this", 7, 18),
        CreateToken("divide this sentence", 7, 27),
        CreateToken("this sentence", 14, 27),
        CreateToken("this sentence into", 14, 32),
        CreateToken("sentence into", 19, 32),
        CreateToken("sentence into shingles", 19, 39),
        CreateToken("into shingles", 28, 39)
    };
    public static readonly int[] TriGramPositionIncrementsWithoutUnigrams = new int[]
    {
        1,
        0,
        1,
        0,
        1,
        0,
        1,
        0,
        1
    };
    public static readonly string[] TriGramTypesWithoutUnigrams = new string[]
    {
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle"
    };
    public static readonly Token[] FourGramTokens = new Token[]
    {
        CreateToken("please", 0, 6),
        CreateToken("please divide", 0, 13),
        CreateToken("please divide this", 0, 18),
        CreateToken("please divide this sentence", 0, 27),
        CreateToken("divide", 7, 13),
        CreateToken("divide this", 7, 18),
        CreateToken("divide this sentence", 7, 27),
        CreateToken("divide this sentence into", 7, 32),
        CreateToken("this", 14, 18),
        CreateToken("this sentence", 14, 27),
        CreateToken("this sentence into", 14, 32),
        CreateToken("this sentence into shingles", 14, 39),
        CreateToken("sentence", 19, 27),
        CreateToken("sentence into", 19, 32),
        CreateToken("sentence into shingles", 19, 39),
        CreateToken("into", 28, 32),
        CreateToken("into shingles", 28, 39),
        CreateToken("shingles", 33, 39)
    };
    public static readonly int[] FourGramPositionIncrements = new int[]
    {
        1,
        0,
        0,
        0,
        1,
        0,
        0,
        0,
        1,
        0,
        0,
        0,
        1,
        0,
        0,
        1,
        0,
        1
    };
    public static readonly string[] FourGramTypes = new string[]
    {
        "word",
        "shingle",
        "shingle",
        "shingle",
        "word",
        "shingle",
        "shingle",
        "shingle",
        "word",
        "shingle",
        "shingle",
        "shingle",
        "word",
        "shingle",
        "shingle",
        "word",
        "shingle",
        "word"
    };
    public static readonly Token[] FourGramTokensWithoutUnigrams = new Token[]
    {
        CreateToken("please divide", 0, 13),
        CreateToken("please divide this", 0, 18),
        CreateToken("please divide this sentence", 0, 27),
        CreateToken("divide this", 7, 18),
        CreateToken("divide this sentence", 7, 27),
        CreateToken("divide this sentence into", 7, 32),
        CreateToken("this sentence", 14, 27),
        CreateToken("this sentence into", 14, 32),
        CreateToken("this sentence into shingles", 14, 39),
        CreateToken("sentence into", 19, 32),
        CreateToken("sentence into shingles", 19, 39),
        CreateToken("into shingles", 28, 39)
    };
    public static readonly int[] FourGramPositionIncrementsWithoutUnigrams = new int[]
    {
        1,
        0,
        0,
        1,
        0,
        0,
        1,
        0,
        0,
        1,
        0,
        1
    };
    public static readonly string[] FourGramTypesWithoutUnigrams = new string[]
    {
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle"
    };
    public static readonly Token[] TriGramTokensMinTriGram = new Token[]
    {
        CreateToken("please", 0, 6),
        CreateToken("please divide this", 0, 18),
        CreateToken("divide", 7, 13),
        CreateToken("divide this sentence", 7, 27),
        CreateToken("this", 14, 18),
        CreateToken("this sentence into", 14, 32),
        CreateToken("sentence", 19, 27),
        CreateToken("sentence into shingles", 19, 39),
        CreateToken("into", 28, 32),
        CreateToken("shingles", 33, 39)
    };
    public static readonly int[] TriGramPositionIncrementsMinTriGram = new int[]
    {
        1,
        0,
        1,
        0,
        1,
        0,
        1,
        0,
        1,
        1
    };
    public static readonly string[] TriGramTypesMinTriGram = new string[]
    {
        "word",
        "shingle",
        "word",
        "shingle",
        "word",
        "shingle",
        "word",
        "shingle",
        "word",
        "word"
    };
    public static readonly Token[] TriGramTokensWithoutUnigramsMinTriGram = new Token[]
    {
        CreateToken("please divide this", 0, 18),
        CreateToken("divide this sentence", 7, 27),
        CreateToken("this sentence into", 14, 32),
        CreateToken("sentence into shingles", 19, 39)
    };
    public static readonly int[] TriGramPositionIncrementsWithoutUnigramsMinTriGram = new int[]
    {
        1,
        1,
        1,
        1
    };
    public static readonly string[] TriGramTypesWithoutUnigramsMinTriGram = new string[]
    {
        "shingle",
        "shingle",
        "shingle",
        "shingle"
    };
    public static readonly Token[] FourGramTokensMinTriGram = new Token[]
    {
        CreateToken("please", 0, 6),
        CreateToken("please divide this", 0, 18),
        CreateToken("please divide this sentence", 0, 27),
        CreateToken("divide", 7, 13),
        CreateToken("divide this sentence", 7, 27),
        CreateToken("divide this sentence into", 7, 32),
        CreateToken("this", 14, 18),
        CreateToken("this sentence into", 14, 32),
        CreateToken("this sentence into shingles", 14, 39),
        CreateToken("sentence", 19, 27),
        CreateToken("sentence into shingles", 19, 39),
        CreateToken("into", 28, 32),
        CreateToken("shingles", 33, 39)
    };
    public static readonly int[] FourGramPositionIncrementsMinTriGram = new int[]
    {
        1,
        0,
        0,
        1,
        0,
        0,
        1,
        0,
        0,
        1,
        0,
        1,
        1
    };
    public static readonly string[] FourGramTypesMinTriGram = new string[]
    {
        "word",
        "shingle",
        "shingle",
        "word",
        "shingle",
        "shingle",
        "word",
        "shingle",
        "shingle",
        "word",
        "shingle",
        "word",
        "word"
    };
    public static readonly Token[] FourGramTokensWithoutUnigramsMinTriGram = new Token[]
    {
        CreateToken("please divide this", 0, 18),
        CreateToken("please divide this sentence", 0, 27),
        CreateToken("divide this sentence", 7, 27),
        CreateToken("divide this sentence into", 7, 32),
        CreateToken("this sentence into", 14, 32),
        CreateToken("this sentence into shingles", 14, 39),
        CreateToken("sentence into shingles", 19, 39)
    };
    public static readonly int[] FourGramPositionIncrementsWithoutUnigramsMinTriGram = new int[]
    {
        1,
        0,
        1,
        0,
        1,
        0,
        1
    };
    public static readonly string[] FourGramTypesWithoutUnigramsMinTriGram = new string[]
    {
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle"
    };
    public static readonly Token[] FourGramTokensMinFourGram = new Token[]
    {
        CreateToken("please", 0, 6),
        CreateToken("please divide this sentence", 0, 27),
        CreateToken("divide", 7, 13),
        CreateToken("divide this sentence into", 7, 32),
        CreateToken("this", 14, 18),
        CreateToken("this sentence into shingles", 14, 39),
        CreateToken("sentence", 19, 27),
        CreateToken("into", 28, 32),
        CreateToken("shingles", 33, 39)
    };
    public static readonly int[] FourGramPositionIncrementsMinFourGram = new int[]
    {
        1,
        0,
        1,
        0,
        1,
        0,
        1,
        1,
        1
    };
    public static readonly string[] FourGramTypesMinFourGram = new string[]
    {
        "word",
        "shingle",
        "word",
        "shingle",
        "word",
        "shingle",
        "word",
        "word",
        "word"
    };
    public static readonly Token[] FourGramTokensWithoutUnigramsMinFourGram = new Token[]
    {
        CreateToken("please divide this sentence", 0, 27),
        CreateToken("divide this sentence into", 7, 32),
        CreateToken("this sentence into shingles", 14, 39)
    };
    public static readonly int[] FourGramPositionIncrementsWithoutUnigramsMinFourGram = new int[]
    {
        1,
        1,
        1
    };
    public static readonly string[] FourGramTypesWithoutUnigramsMinFourGram = new string[]
    {
        "shingle",
        "shingle",
        "shingle"
    };
    public static readonly Token[] BiGramTokensNoSeparator = new Token[]
    {
        CreateToken("please", 0, 6),
        CreateToken("pleasedivide", 0, 13),
        CreateToken("divide", 7, 13),
        CreateToken("dividethis", 7, 18),
        CreateToken("this", 14, 18),
        CreateToken("thissentence", 14, 27),
        CreateToken("sentence", 19, 27),
        CreateToken("sentenceinto", 19, 32),
        CreateToken("into", 28, 32),
        CreateToken("intoshingles", 28, 39),
        CreateToken("shingles", 33, 39)
    };
    public static readonly int[] BiGramPositionIncrementsNoSeparator = new int[]
    {
        1,
        0,
        1,
        0,
        1,
        0,
        1,
        0,
        1,
        0,
        1
    };
    public static readonly string[] BiGramTypesNoSeparator = new string[]
    {
        "word",
        "shingle",
        "word",
        "shingle",
        "word",
        "shingle",
        "word",
        "shingle",
        "word",
        "shingle",
        "word"
    };
    public static readonly Token[] BiGramTokensWithoutUnigramsNoSeparator = new Token[]
    {
        CreateToken("pleasedivide", 0, 13),
        CreateToken("dividethis", 7, 18),
        CreateToken("thissentence", 14, 27),
        CreateToken("sentenceinto", 19, 32),
        CreateToken("intoshingles", 28, 39)
    };
    public static readonly int[] BiGramPositionIncrementsWithoutUnigramsNoSeparator = new int[]
    {
        1,
        1,
        1,
        1,
        1
    };
    public static readonly string[] BiGramTypesWithoutUnigramsNoSeparator = new string[]
    {
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle"
    };
    public static readonly Token[] TriGramTokensNoSeparator = new Token[]
    {
        CreateToken("please", 0, 6),
        CreateToken("pleasedivide", 0, 13),
        CreateToken("pleasedividethis", 0, 18),
        CreateToken("divide", 7, 13),
        CreateToken("dividethis", 7, 18),
        CreateToken("dividethissentence", 7, 27),
        CreateToken("this", 14, 18),
        CreateToken("thissentence", 14, 27),
        CreateToken("thissentenceinto", 14, 32),
        CreateToken("sentence", 19, 27),
        CreateToken("sentenceinto", 19, 32),
        CreateToken("sentenceintoshingles", 19, 39),
        CreateToken("into", 28, 32),
        CreateToken("intoshingles", 28, 39),
        CreateToken("shingles", 33, 39)
    };
    public static readonly int[] TriGramPositionIncrementsNoSeparator = new int[]
    {
        1,
        0,
        0,
        1,
        0,
        0,
        1,
        0,
        0,
        1,
        0,
        0,
        1,
        0,
        1
    };
    public static readonly string[] TriGramTypesNoSeparator = new string[]
    {
        "word",
        "shingle",
        "shingle",
        "word",
        "shingle",
        "shingle",
        "word",
        "shingle",
        "shingle",
        "word",
        "shingle",
        "shingle",
        "word",
        "shingle",
        "word"
    };
    public static readonly Token[] TriGramTokensWithoutUnigramsNoSeparator = new Token[]
    {
        CreateToken("pleasedivide", 0, 13),
        CreateToken("pleasedividethis", 0, 18),
        CreateToken("dividethis", 7, 18),
        CreateToken("dividethissentence", 7, 27),
        CreateToken("thissentence", 14, 27),
        CreateToken("thissentenceinto", 14, 32),
        CreateToken("sentenceinto", 19, 32),
        CreateToken("sentenceintoshingles", 19, 39),
        CreateToken("intoshingles", 28, 39)
    };
    public static readonly int[] TriGramPositionIncrementsWithoutUnigramsNoSeparator = new int[]
    {
        1,
        0,
        1,
        0,
        1,
        0,
        1,
        0,
        1
    };
    public static readonly string[] TriGramTypesWithoutUnigramsNoSeparator = new string[]
    {
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle"
    };
    public static readonly Token[] BiGramTokensAltSeparator = new Token[]
    {
        CreateToken("please", 0, 6),
        CreateToken("please<SEP>divide", 0, 13),
        CreateToken("divide", 7, 13),
        CreateToken("divide<SEP>this", 7, 18),
        CreateToken("this", 14, 18),
        CreateToken("this<SEP>sentence", 14, 27),
        CreateToken("sentence", 19, 27),
        CreateToken("sentence<SEP>into", 19, 32),
        CreateToken("into", 28, 32),
        CreateToken("into<SEP>shingles", 28, 39),
        CreateToken("shingles", 33, 39)
    };
    public static readonly int[] BiGramPositionIncrementsAltSeparator = new int[]
    {
        1,
        0,
        1,
        0,
        1,
        0,
        1,
        0,
        1,
        0,
        1
    };
    public static readonly string[] BiGramTypesAltSeparator = new string[]
    {
        "word",
        "shingle",
        "word",
        "shingle",
        "word",
        "shingle",
        "word",
        "shingle",
        "word",
        "shingle",
        "word"
    };
    public static readonly Token[] BiGramTokensWithoutUnigramsAltSeparator = new Token[]
    {
        CreateToken("please<SEP>divide", 0, 13),
        CreateToken("divide<SEP>this", 7, 18),
        CreateToken("this<SEP>sentence", 14, 27),
        CreateToken("sentence<SEP>into", 19, 32),
        CreateToken("into<SEP>shingles", 28, 39)
    };
    public static readonly int[] BiGramPositionIncrementsWithoutUnigramsAltSeparator = new int[]
    {
        1,
        1,
        1,
        1,
        1
    };
    public static readonly string[] BiGramTypesWithoutUnigramsAltSeparator = new string[]
    {
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle"
    };
    public static readonly Token[] TriGramTokensAltSeparator = new Token[]
    {
        CreateToken("please", 0, 6),
        CreateToken("please<SEP>divide", 0, 13),
        CreateToken("please<SEP>divide<SEP>this", 0, 18),
        CreateToken("divide", 7, 13),
        CreateToken("divide<SEP>this", 7, 18),
        CreateToken("divide<SEP>this<SEP>sentence", 7, 27),
        CreateToken("this", 14, 18),
        CreateToken("this<SEP>sentence", 14, 27),
        CreateToken("this<SEP>sentence<SEP>into", 14, 32),
        CreateToken("sentence", 19, 27),
        CreateToken("sentence<SEP>into", 19, 32),
        CreateToken("sentence<SEP>into<SEP>shingles", 19, 39),
        CreateToken("into", 28, 32),
        CreateToken("into<SEP>shingles", 28, 39),
        CreateToken("shingles", 33, 39)
    };
    public static readonly int[] TriGramPositionIncrementsAltSeparator = new int[]
    {
        1,
        0,
        0,
        1,
        0,
        0,
        1,
        0,
        0,
        1,
        0,
        0,
        1,
        0,
        1
    };
    public static readonly string[] TriGramTypesAltSeparator = new string[]
    {
        "word",
        "shingle",
        "shingle",
        "word",
        "shingle",
        "shingle",
        "word",
        "shingle",
        "shingle",
        "word",
        "shingle",
        "shingle",
        "word",
        "shingle",
        "word"
    };
    public static readonly Token[] TriGramTokensWithoutUnigramsAltSeparator = new Token[]
    {
        CreateToken("please<SEP>divide", 0, 13),
        CreateToken("please<SEP>divide<SEP>this", 0, 18),
        CreateToken("divide<SEP>this", 7, 18),
        CreateToken("divide<SEP>this<SEP>sentence", 7, 27),
        CreateToken("this<SEP>sentence", 14, 27),
        CreateToken("this<SEP>sentence<SEP>into", 14, 32),
        CreateToken("sentence<SEP>into", 19, 32),
        CreateToken("sentence<SEP>into<SEP>shingles", 19, 39),
        CreateToken("into<SEP>shingles", 28, 39)
    };
    public static readonly int[] TriGramPositionIncrementsWithoutUnigramsAltSeparator = new int[]
    {
        1,
        0,
        1,
        0,
        1,
        0,
        1,
        0,
        1
    };
    public static readonly string[] TriGramTypesWithoutUnigramsAltSeparator = new string[]
    {
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle"
    };
    public static readonly Token[] TriGramTokensNullSeparator = new Token[]
    {
        CreateToken("please", 0, 6),
        CreateToken("pleasedivide", 0, 13),
        CreateToken("pleasedividethis", 0, 18),
        CreateToken("divide", 7, 13),
        CreateToken("dividethis", 7, 18),
        CreateToken("dividethissentence", 7, 27),
        CreateToken("this", 14, 18),
        CreateToken("thissentence", 14, 27),
        CreateToken("thissentenceinto", 14, 32),
        CreateToken("sentence", 19, 27),
        CreateToken("sentenceinto", 19, 32),
        CreateToken("sentenceintoshingles", 19, 39),
        CreateToken("into", 28, 32),
        CreateToken("intoshingles", 28, 39),
        CreateToken("shingles", 33, 39)
    };
    public static readonly int[] TriGramPositionIncrementsNullSeparator = new int[]
    {
        1,
        0,
        0,
        1,
        0,
        0,
        1,
        0,
        0,
        1,
        0,
        0,
        1,
        0,
        1
    };
    public static readonly string[] TriGramTypesNullSeparator = new string[]
    {
        "word",
        "shingle",
        "shingle",
        "word",
        "shingle",
        "shingle",
        "word",
        "shingle",
        "shingle",
        "word",
        "shingle",
        "shingle",
        "word",
        "shingle",
        "word"
    };
    public static readonly Token[] TestTokenPosIncrEqualToN = new Token[]
    {
        CreateToken("please", 0, 6),
        CreateToken("divide", 7, 13),
        CreateToken("this", 14, 18),
        CreateToken("sentence", 29, 37, 3),
        CreateToken("into", 38, 42),
        CreateToken("shingles", 43, 49)
    };
    public static readonly Token[] TriGramTokensPosIncrEqualToN = new Token[]
    {
        CreateToken("please", 0, 6),
        CreateToken("please divide", 0, 13),
        CreateToken("please divide this", 0, 18),
        CreateToken("divide", 7, 13),
        CreateToken("divide this", 7, 18),
        CreateToken("divide this _", 7, 29),
        CreateToken("this", 14, 18),
        CreateToken("this _", 14, 29),
        CreateToken("this _ _", 14, 29),
        CreateToken("_ _ sentence", 29, 37),
        CreateToken("_ sentence", 29, 37),
        CreateToken("_ sentence into", 29, 42),
        CreateToken("sentence", 29, 37),
        CreateToken("sentence into", 29, 42),
        CreateToken("sentence into shingles", 29, 49),
        CreateToken("into", 38, 42),
        CreateToken("into shingles", 38, 49),
        CreateToken("shingles", 43, 49)
    };
    public static readonly int[] TriGramPositionIncrementsPosIncrEqualToN = new int[]
    {
        1,
        0,
        0,
        1,
        0,
        0,
        1,
        0,
        0,
        1,
        1,
        0,
        1,
        0,
        0,
        1,
        0,
        1
    };
    public static readonly string[] TriGramTypesPosIncrEqualToN = new string[]
    {
        "word",
        "shingle",
        "shingle",
        "word",
        "shingle",
        "shingle",
        "word",
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "word",
        "shingle",
        "shingle",
        "word",
        "shingle",
        "word"
    };
    public static readonly Token[] TriGramTokensPosIncrEqualToNWithoutUnigrams = new Token[]
    {
        CreateToken("please divide", 0, 13),
        CreateToken("please divide this", 0, 18),
        CreateToken("divide this", 7, 18),
        CreateToken("divide this _", 7, 29),
        CreateToken("this _", 14, 29),
        CreateToken("this _ _", 14, 29),
        CreateToken("_ _ sentence", 29, 37),
        CreateToken("_ sentence", 29, 37),
        CreateToken("_ sentence into", 29, 42),
        CreateToken("sentence into", 29, 42),
        CreateToken("sentence into shingles", 29, 49),
        CreateToken("into shingles", 38, 49)
    };
    public static readonly int[] TriGramPositionIncrementsPosIncrEqualToNWithoutUnigrams = new int[]
    {
        1,
        0,
        1,
        0,
        1,
        0,
        1,
        1,
        0,
        1,
        0,
        1,
        1
    };
    public static readonly string[] TriGramTypesPosIncrEqualToNWithoutUnigrams = new string[]
    {
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle"
    };
    public static readonly Token[] TestTokenPosIncrGreaterThanN = new Token[]
    {
        CreateToken("please", 0, 6),
        CreateToken("divide", 57, 63, 8),
        CreateToken("this", 64, 68),
        CreateToken("sentence", 69, 77),
        CreateToken("into", 78, 82),
        CreateToken("shingles", 83, 89)
    };
    public static readonly Token[] TriGramTokensPosIncrGreaterThanN = new Token[]
    {
        CreateToken("please", 0, 6),
        CreateToken("please _", 0, 57),
        CreateToken("please _ _", 0, 57),
        CreateToken("_ _ divide", 57, 63),
        CreateToken("_ divide", 57, 63),
        CreateToken("_ divide this", 57, 68),
        CreateToken("divide", 57, 63),
        CreateToken("divide this", 57, 68),
        CreateToken("divide this sentence", 57, 77),
        CreateToken("this", 64, 68),
        CreateToken("this sentence", 64, 77),
        CreateToken("this sentence into", 64, 82),
        CreateToken("sentence", 69, 77),
        CreateToken("sentence into", 69, 82),
        CreateToken("sentence into shingles", 69, 89),
        CreateToken("into", 78, 82),
        CreateToken("into shingles", 78, 89),
        CreateToken("shingles", 83, 89)
    };
    public static readonly int[] TriGramPositionIncrementsPosIncrGreaterThanN = new int[]
    {
        1,
        0,
        0,
        1,
        1,
        0,
        1,
        0,
        0,
        1,
        0,
        0,
        1,
        0,
        0,
        1,
        0,
        1
    };
    public static readonly string[] TriGramTypesPosIncrGreaterThanN = new string[]
    {
        "word",
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "word",
        "shingle",
        "shingle",
        "word",
        "shingle",
        "shingle",
        "word",
        "shingle",
        "shingle",
        "word",
        "shingle",
        "word"
    };
    public static readonly Token[] TriGramTokensPosIncrGreaterThanNWithoutUnigrams = new Token[]
    {
        CreateToken("please _", 0, 57),
        CreateToken("please _ _", 0, 57),
        CreateToken("_ _ divide", 57, 63),
        CreateToken("_ divide", 57, 63),
        CreateToken("_ divide this", 57, 68),
        CreateToken("divide this", 57, 68),
        CreateToken("divide this sentence", 57, 77),
        CreateToken("this sentence", 64, 77),
        CreateToken("this sentence into", 64, 82),
        CreateToken("sentence into", 69, 82),
        CreateToken("sentence into shingles", 69, 89),
        CreateToken("into shingles", 78, 89)
    };
    public static readonly int[] TriGramPositionIncrementsPosIncrGreaterThanNWithoutUnigrams = new int[]
    {
        1,
        0,
        1,
        1,
        0,
        1,
        0,
        1,
        0,
        1,
        0,
        1
    };
    public static readonly string[] TriGramTypesPosIncrGreaterThanNWithoutUnigrams = new string[]
    {
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle",
        "shingle"
    };
    /*
     * Class under test for void ShingleFilter(TokenStream, int)
     */
    public virtual void TestBiGramFilter()
    {
        this.ShingleFilterTest(2, testToken, BiGramTokens, BiGramPositionIncrements, BiGramTypes, true);
    }

    public virtual void TestBiGramFilterWithHoles()
    {
        this.ShingleFilterTest(2, testTokenWithHoles, BiGramTokensWithHoles, BiGramPositionIncrementsWithHoles, BiGramTypesWithHoles, true);
    }

    public virtual void TestBiGramFilterWithoutUnigrams()
    {
        this.ShingleFilterTest(2, testToken, BiGramTokensWithoutUnigrams, BiGramPositionIncrementsWithoutUnigrams, BiGramTypesWithoutUnigrams, false);
    }

    public virtual void TestBiGramFilterWithHolesWithoutUnigrams()
    {
        this.ShingleFilterTest(2, testTokenWithHoles, BiGramTokensWithHolesWithoutUnigrams, BiGramPositionIncrementsWithHolesWithoutUnigrams, BiGramTypesWithoutUnigrams, false);
    }

    public virtual void TestBiGramFilterWithSingleToken()
    {
        this.ShingleFilterTest(2, TestSingleToken, SingleToken, SingleTokenIncrements, SingleTokenTypes, true);
    }

    public virtual void TestBiGramFilterWithSingleTokenWithoutUnigrams()
    {
        this.ShingleFilterTest(2, TestSingleToken, EmptyTokenArray, EmptyTokenIncrementsArray, EmptyTokenTypesArray, false);
    }

    public virtual void TestBiGramFilterWithEmptyTokenStream()
    {
        this.ShingleFilterTest(2, EmptyTokenArray, EmptyTokenArray, EmptyTokenIncrementsArray, EmptyTokenTypesArray, true);
    }

    public virtual void TestBiGramFilterWithEmptyTokenStreamWithoutUnigrams()
    {
        this.ShingleFilterTest(2, EmptyTokenArray, EmptyTokenArray, EmptyTokenIncrementsArray, EmptyTokenTypesArray, false);
    }

    public virtual void TestTriGramFilter()
    {
        this.ShingleFilterTest(3, testToken, TriGramTokens, TriGramPositionIncrements, TriGramTypes, true);
    }

    public virtual void TestTriGramFilterWithoutUnigrams()
    {
        this.ShingleFilterTest(3, testToken, TriGramTokensWithoutUnigrams, TriGramPositionIncrementsWithoutUnigrams, TriGramTypesWithoutUnigrams, false);
    }

    public virtual void TestFourGramFilter()
    {
        this.ShingleFilterTest(4, testToken, FourGramTokens, FourGramPositionIncrements, FourGramTypes, true);
    }

    public virtual void TestFourGramFilterWithoutUnigrams()
    {
        this.ShingleFilterTest(4, testToken, FourGramTokensWithoutUnigrams, FourGramPositionIncrementsWithoutUnigrams, FourGramTypesWithoutUnigrams, false);
    }

    public virtual void TestTriGramFilterMinTriGram()
    {
        this.ShingleFilterTest(3, 3, testToken, TriGramTokensMinTriGram, TriGramPositionIncrementsMinTriGram, TriGramTypesMinTriGram, true);
    }

    public virtual void TestTriGramFilterWithoutUnigramsMinTriGram()
    {
        this.ShingleFilterTest(3, 3, testToken, TriGramTokensWithoutUnigramsMinTriGram, TriGramPositionIncrementsWithoutUnigramsMinTriGram, TriGramTypesWithoutUnigramsMinTriGram, false);
    }

    public virtual void TestFourGramFilterMinTriGram()
    {
        this.ShingleFilterTest(3, 4, testToken, FourGramTokensMinTriGram, FourGramPositionIncrementsMinTriGram, FourGramTypesMinTriGram, true);
    }

    public virtual void TestFourGramFilterWithoutUnigramsMinTriGram()
    {
        this.ShingleFilterTest(3, 4, testToken, FourGramTokensWithoutUnigramsMinTriGram, FourGramPositionIncrementsWithoutUnigramsMinTriGram, FourGramTypesWithoutUnigramsMinTriGram, false);
    }

    public virtual void TestFourGramFilterMinFourGram()
    {
        this.ShingleFilterTest(4, 4, testToken, FourGramTokensMinFourGram, FourGramPositionIncrementsMinFourGram, FourGramTypesMinFourGram, true);
    }

    public virtual void TestFourGramFilterWithoutUnigramsMinFourGram()
    {
        this.ShingleFilterTest(4, 4, testToken, FourGramTokensWithoutUnigramsMinFourGram, FourGramPositionIncrementsWithoutUnigramsMinFourGram, FourGramTypesWithoutUnigramsMinFourGram, false);
    }

    public virtual void TestBiGramFilterNoSeparator()
    {
        this.ShingleFilterTest("", 2, 2, testToken, BiGramTokensNoSeparator, BiGramPositionIncrementsNoSeparator, BiGramTypesNoSeparator, true);
    }

    public virtual void TestBiGramFilterWithoutUnigramsNoSeparator()
    {
        this.ShingleFilterTest("", 2, 2, testToken, BiGramTokensWithoutUnigramsNoSeparator, BiGramPositionIncrementsWithoutUnigramsNoSeparator, BiGramTypesWithoutUnigramsNoSeparator, false);
    }

    public virtual void TestTriGramFilterNoSeparator()
    {
        this.ShingleFilterTest("", 2, 3, testToken, TriGramTokensNoSeparator, TriGramPositionIncrementsNoSeparator, TriGramTypesNoSeparator, true);
    }

    public virtual void TestTriGramFilterWithoutUnigramsNoSeparator()
    {
        this.ShingleFilterTest("", 2, 3, testToken, TriGramTokensWithoutUnigramsNoSeparator, TriGramPositionIncrementsWithoutUnigramsNoSeparator, TriGramTypesWithoutUnigramsNoSeparator, false);
    }

    public virtual void TestBiGramFilterAltSeparator()
    {
        this.ShingleFilterTest("<SEP>", 2, 2, testToken, BiGramTokensAltSeparator, BiGramPositionIncrementsAltSeparator, BiGramTypesAltSeparator, true);
    }

    public virtual void TestBiGramFilterWithoutUnigramsAltSeparator()
    {
        this.ShingleFilterTest("<SEP>", 2, 2, testToken, BiGramTokensWithoutUnigramsAltSeparator, BiGramPositionIncrementsWithoutUnigramsAltSeparator, BiGramTypesWithoutUnigramsAltSeparator, false);
    }

    public virtual void TestTriGramFilterAltSeparator()
    {
        this.ShingleFilterTest("<SEP>", 2, 3, testToken, TriGramTokensAltSeparator, TriGramPositionIncrementsAltSeparator, TriGramTypesAltSeparator, true);
    }

    public virtual void TestTriGramFilterWithoutUnigramsAltSeparator()
    {
        this.ShingleFilterTest("<SEP>", 2, 3, testToken, TriGramTokensWithoutUnigramsAltSeparator, TriGramPositionIncrementsWithoutUnigramsAltSeparator, TriGramTypesWithoutUnigramsAltSeparator, false);
    }

    public virtual void TestTriGramFilterNullSeparator()
    {
        this.ShingleFilterTest(null, 2, 3, testToken, TriGramTokensNullSeparator, TriGramPositionIncrementsNullSeparator, TriGramTypesNullSeparator, true);
    }

    public virtual void TestPositionIncrementEqualToN()
    {
        this.ShingleFilterTest(2, 3, TestTokenPosIncrEqualToN, TriGramTokensPosIncrEqualToN, TriGramPositionIncrementsPosIncrEqualToN, TriGramTypesPosIncrEqualToN, true);
    }

    public virtual void TestPositionIncrementEqualToNWithoutUnigrams()
    {
        this.ShingleFilterTest(2, 3, TestTokenPosIncrEqualToN, TriGramTokensPosIncrEqualToNWithoutUnigrams, TriGramPositionIncrementsPosIncrEqualToNWithoutUnigrams, TriGramTypesPosIncrEqualToNWithoutUnigrams, false);
    }

    public virtual void TestPositionIncrementGreaterThanN()
    {
        this.ShingleFilterTest(2, 3, TestTokenPosIncrGreaterThanN, TriGramTokensPosIncrGreaterThanN, TriGramPositionIncrementsPosIncrGreaterThanN, TriGramTypesPosIncrGreaterThanN, true);
    }

    public virtual void TestPositionIncrementGreaterThanNWithoutUnigrams()
    {
        this.ShingleFilterTest(2, 3, TestTokenPosIncrGreaterThanN, TriGramTokensPosIncrGreaterThanNWithoutUnigrams, TriGramPositionIncrementsPosIncrGreaterThanNWithoutUnigrams, TriGramTypesPosIncrGreaterThanNWithoutUnigrams, false);
    }

    public virtual void TestReset()
    {
        Tokenizer wsTokenizer = new WhitespaceTokenizer();
        wsTokenizer.SetReader(new StringReader("please divide this sentence"));
        TokenStream filter = new ShingleFilter(wsTokenizer, 2);
        AssertTokenStreamContents(filter, new string[] { "please", "please divide", "divide", "divide this", "this", "this sentence", "sentence" }, new int[] { 0, 0, 7, 7, 14, 14, 19 }, new int[] { 6, 13, 13, 18, 18, 27, 27 }, new string[] { ITypeAttribute.DefaultType, "shingle", ITypeAttribute.DefaultType, "shingle", ITypeAttribute.DefaultType, "shingle", ITypeAttribute.DefaultType }, new int[] { 1, 0, 1, 0, 1, 0, 1 });
        wsTokenizer.SetReader(new StringReader("please divide this sentence"));
        AssertTokenStreamContents(filter, new string[] { "please", "please divide", "divide", "divide this", "this", "this sentence", "sentence" }, new int[] { 0, 0, 7, 7, 14, 14, 19 }, new int[] { 6, 13, 13, 18, 18, 27, 27 }, new string[] { ITypeAttribute.DefaultType, "shingle", ITypeAttribute.DefaultType, "shingle", ITypeAttribute.DefaultType, "shingle", ITypeAttribute.DefaultType }, new int[] { 1, 0, 1, 0, 1, 0, 1 });
    }

    public virtual void TestOutputUnigramsIfNoShinglesSingleTokenCase()
    {
        // Single token input with outputUnigrams==false is the primary case where
        // enabling this option should alter program behavior.
        this.ShingleFilterTest(2, 2, TestSingleToken, SingleToken, SingleTokenIncrements, SingleTokenTypes, false, true);
    }

    public virtual void TestOutputUnigramsIfNoShinglesWithSimpleBigram()
    {
        // Here we expect the same result as with testBiGramFilter().
        this.ShingleFilterTest(2, 2, testToken, BiGramTokens, BiGramPositionIncrements, BiGramTypes, true, true);
    }

    public virtual void TestOutputUnigramsIfNoShinglesWithSimpleUnigramlessBigram()
    {
        // Here we expect the same result as with testBiGramFilterWithoutUnigrams().
        this.ShingleFilterTest(2, 2, testToken, BiGramTokensWithoutUnigrams, BiGramPositionIncrementsWithoutUnigrams, BiGramTypesWithoutUnigrams, false, true);
    }

    public virtual void TestOutputUnigramsIfNoShinglesWithMultipleInputTokens()
    {
        // Test when the minimum shingle size is greater than the number of input tokens
        this.ShingleFilterTest(7, 7, testToken, testToken, UnigramOnlyPositionIncrements, UnigramOnlyTypes, false, true);
    }

    protected virtual void ShingleFilterTest(int maxSize, Token[] tokensToShingle, Token[] tokensToCompare, int[] positionIncrements, string[] types, bool outputUnigrams)
    {
        ShingleFilter filter = new ShingleFilter(new CannedTokenStream(tokensToShingle), maxSize);
        filter.SetOutputUnigrams(outputUnigrams);
        ShingleFilterTestCommon(filter, tokensToCompare, positionIncrements, types);
    }

    protected virtual void ShingleFilterTest(int minSize, int maxSize, Token[] tokensToShingle, Token[] tokensToCompare, int[] positionIncrements, string[] types, bool outputUnigrams)
    {
        ShingleFilter filter = new ShingleFilter(new CannedTokenStream(tokensToShingle), minSize, maxSize);
        filter.SetOutputUnigrams(outputUnigrams);
        ShingleFilterTestCommon(filter, tokensToCompare, positionIncrements, types);
    }

    protected virtual void ShingleFilterTest(int minSize, int maxSize, Token[] tokensToShingle, Token[] tokensToCompare, int[] positionIncrements, string[] types, bool outputUnigrams, bool outputUnigramsIfNoShingles)
    {
        ShingleFilter filter = new ShingleFilter(new CannedTokenStream(tokensToShingle), minSize, maxSize);
        filter.SetOutputUnigrams(outputUnigrams);
        filter.SetOutputUnigramsIfNoShingles(outputUnigramsIfNoShingles);
        ShingleFilterTestCommon(filter, tokensToCompare, positionIncrements, types);
    }

    protected virtual void ShingleFilterTest(string tokenSeparator, int minSize, int maxSize, Token[] tokensToShingle, Token[] tokensToCompare, int[] positionIncrements, string[] types, bool outputUnigrams)
    {
        ShingleFilter filter = new ShingleFilter(new CannedTokenStream(tokensToShingle), minSize, maxSize);
        filter.SetTokenSeparator(tokenSeparator);
        filter.SetOutputUnigrams(outputUnigrams);
        ShingleFilterTestCommon(filter, tokensToCompare, positionIncrements, types);
    }

    protected virtual void ShingleFilterTestCommon(ShingleFilter filter, Token[] tokensToCompare, int[] positionIncrements, string[] types)
    {
        string[] text = new string[tokensToCompare.Length];
        int[] startOffsets = new int[tokensToCompare.Length];
        int[] endOffsets = new int[tokensToCompare.Length];
        for (int i = 0; i < tokensToCompare.Length; i++)
        {
            text[i] = new string(tokensToCompare[i].Buffer, 0, tokensToCompare[i].Length);
            startOffsets[i] = tokensToCompare[i].StartOffset;
            endOffsets[i] = tokensToCompare[i].EndOffset;
        }

        AssertTokenStreamContents(filter, text, startOffsets, endOffsets, types, positionIncrements);
    }

    private static Token CreateToken(string term, int start, int offset)
    {
        return CreateToken(term, start, offset, 1);
    }

    private static Token CreateToken(string term, int start, int offset, int positionIncrement)
    {
        Token token = new Token();
        token.SetOffset(start, offset);
        token.CopyBuffer(term.ToCharArray(), 0, term.Length);
        token.PositionIncrement = positionIncrement;
        return token;
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Analyzer a = new AnonymousAnalyzer();
        CheckRandomData(Random(), a, 200 * RandomMultiplier);
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.Whitespace, false);
            return new TokenStreamComponents(tokenizer, new ShingleFilter(tokenizer));
        }
    }

    /// <summary>
    /// blast some random large strings through the analyzer
    /// </summary>
    public virtual void TestRandomHugeStrings()
    {
        Random random = Random();
        Analyzer a = new AnonymousAnalyzer1();
        CheckRandomData(random, a, 3 * RandomMultiplier, 8192);
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.Whitespace, false, IndexWriter.MaxTermLength / 2);
            return new TokenStreamComponents(tokenizer, new ShingleFilter(tokenizer));
        }
    }

    public virtual void TestEmptyTerm()
    {
        Analyzer a = new AnonymousAnalyzer2();
        CheckOneTerm(a, "", "");
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer2 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new KeywordTokenizer();
            return new TokenStreamComponents(tokenizer, new ShingleFilter(tokenizer));
        }
    }

    public virtual void TestTrailingHole1()
    {
        // Analyzing "wizard of", where of is removed as a
        // stopword leaving a trailing hole:
        Token[] inputTokens = new Token[]
        {
            CreateToken("wizard", 0, 6)
        };
        ShingleFilter filter = new ShingleFilter(new CannedTokenStream(1, 9, inputTokens), 2, 2);
        AssertTokenStreamContents(filter, new string[] { "wizard", "wizard _" }, new int[] { 0, 0 }, new int[] { 6, 9 }, new int[] { 1, 0 }, 9);
    }

    public virtual void TestTrailingHole2()
    {
        // Analyzing "purple wizard of", where of is removed as a
        // stopword leaving a trailing hole:
        Token[] inputTokens = new Token[]
        {
            CreateToken("purple", 0, 6),
            CreateToken("wizard", 7, 13)
        };
        ShingleFilter filter = new ShingleFilter(new CannedTokenStream(1, 16, inputTokens), 2, 2);
        AssertTokenStreamContents(filter, new string[] { "purple", "purple wizard", "wizard", "wizard _" }, new int[] { 0, 0, 7, 7 }, new int[] { 6, 13, 13, 16 }, new int[] { 1, 0, 1, 0 }, 16);
    }

    public virtual void TestTwoTrailingHoles()
    {
        // Analyzing "purple wizard of the", where of and the are removed as a
        // stopwords, leaving two trailing holes:
        Token[] inputTokens = new Token[]
        {
            CreateToken("purple", 0, 6),
            CreateToken("wizard", 7, 13)
        };
        ShingleFilter filter = new ShingleFilter(new CannedTokenStream(2, 20, inputTokens), 2, 2);
        AssertTokenStreamContents(filter, new string[] { "purple", "purple wizard", "wizard", "wizard _" }, new int[] { 0, 0, 7, 7 }, new int[] { 6, 13, 13, 20 }, new int[] { 1, 0, 1, 0 }, 20);
    }

    public virtual void TestTwoTrailingHolesTriShingle()
    {
        // Analyzing "purple wizard of the", where of and the are removed as a
        // stopwords, leaving two trailing holes:
        Token[] inputTokens = new Token[]
        {
            CreateToken("purple", 0, 6),
            CreateToken("wizard", 7, 13)
        };
        ShingleFilter filter = new ShingleFilter(new CannedTokenStream(2, 20, inputTokens), 2, 3);
        AssertTokenStreamContents(filter, new string[] { "purple", "purple wizard", "purple wizard _", "wizard", "wizard _", "wizard _ _" }, new int[] { 0, 0, 0, 7, 7, 7 }, new int[] { 6, 13, 20, 13, 20, 20 }, new int[] { 1, 0, 0, 1, 0, 0 }, 20);
    }

    public virtual void TestTwoTrailingHolesTriShingleWithTokenFiller()
    {
        // Analyzing "purple wizard of the", where of and the are removed as a
        // stopwords, leaving two trailing holes:
        Token[] inputTokens = new Token[]
        {
            CreateToken("purple", 0, 6),
            CreateToken("wizard", 7, 13)
        };
        ShingleFilter filter = new ShingleFilter(new CannedTokenStream(2, 20, inputTokens), 2, 3);
        filter.SetFillerToken("--");
        AssertTokenStreamContents(filter, new string[] { "purple", "purple wizard", "purple wizard --", "wizard", "wizard --", "wizard -- --" }, new int[] { 0, 0, 0, 7, 7, 7 }, new int[] { 6, 13, 20, 13, 20, 20 }, new int[] { 1, 0, 0, 1, 0, 0 }, 20);
        filter = new ShingleFilter(new CannedTokenStream(2, 20, inputTokens), 2, 3);
        filter.SetFillerToken("");
        AssertTokenStreamContents(filter, new string[] { "purple", "purple wizard", "purple wizard ", "wizard", "wizard ", "wizard  " }, new int[] { 0, 0, 0, 7, 7, 7 }, new int[] { 6, 13, 20, 13, 20, 20 }, new int[] { 1, 0, 0, 1, 0, 0 }, 20);
        filter = new ShingleFilter(new CannedTokenStream(2, 20, inputTokens), 2, 3);
        filter.SetFillerToken(null);
        AssertTokenStreamContents(filter, new string[] { "purple", "purple wizard", "purple wizard ", "wizard", "wizard ", "wizard  " }, new int[] { 0, 0, 0, 7, 7, 7 }, new int[] { 6, 13, 20, 13, 20, 20 }, new int[] { 1, 0, 0, 1, 0, 0 }, 20);
        filter = new ShingleFilter(new CannedTokenStream(2, 20, inputTokens), 2, 3);
        filter.SetFillerToken(null);
        filter.SetTokenSeparator(null);
        AssertTokenStreamContents(filter, new string[] { "purple", "purplewizard", "purplewizard", "wizard", "wizard", "wizard" }, new int[] { 0, 0, 0, 7, 7, 7 }, new int[] { 6, 13, 20, 13, 20, 20 }, new int[] { 1, 0, 0, 1, 0, 0 }, 20);
    }

    public virtual void TestPositionLength()
    {
        Analyzer a = new AnonymousAnalyzer3();
        AssertTokenStreamContents(a.GetTokenStream("", "to be or not to be"), new string[] { "to be or not", "be or not to", "or not to be" }, new int[] { 0, 3, 6 }, new int[] { 12, 15, 18 }, null, new int[] { 1, 1, 1 }, new int[] { 1, 1, 1 }, 18, false);
        a = new AnonymousAnalyzer4();
        AssertTokenStreamContents(a.GetTokenStream("", "to be or not to be"), new string[] { "to be", "to be or", "to be or not", "be or", "be or not", "be or not to", "or not", "or not to", "or not to be", "not to", "not to be", "to be" }, new int[] { 0, 0, 0, 3, 3, 3, 6, 6, 6, 9, 9, 13 }, new int[] { 5, 8, 12, 8, 12, 15, 12, 15, 18, 15, 18, 18 }, null, new int[] { 1, 0, 0, 1, 0, 0, 1, 0, 0, 1, 0, 1 }, new int[] { 1, 2, 3, 1, 2, 3, 1, 2, 3, 1, 2, 1 }, 18, false);
        a = new AnonymousAnalyzer5();
        AssertTokenStreamContents(a.GetTokenStream("", "to be or not to be"), new string[] { "to be or", "to be or not", "be or not", "be or not to", "or not to", "or not to be", "not to be" }, new int[] { 0, 0, 3, 3, 6, 6, 9 }, new int[] { 8, 12, 12, 15, 15, 18, 18 }, null, new int[] { 1, 0, 1, 0, 1, 0, 1, 0 }, new int[] { 1, 2, 1, 2, 1, 2, 1, 2 }, 18, false);
        a = new AnonymousAnalyzer6();
        AssertTokenStreamContents(a.GetTokenStream("", "to be or not to be"), new string[] { "to be or", "to be or not", "to be or not to", "be or not", "be or not to", "be or not to be", "or not to", "or not to be", "not to be" }, new int[] { 0, 0, 0, 3, 3, 3, 6, 6, 9, 9 }, new int[] { 8, 12, 15, 12, 15, 18, 15, 18, 18 }, null, new int[] { 1, 0, 0, 1, 0, 0, 1, 0, 1, 0 }, new int[] { 1, 2, 3, 1, 2, 3, 1, 2, 1 }, 18, false);
    }

    private sealed class AnonymousAnalyzer3 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.Whitespace, false);
            ShingleFilter filter = new ShingleFilter(tokenizer, 4, 4);
            filter.SetOutputUnigrams(false);
            return new TokenStreamComponents(tokenizer, filter);
        }
    }

    private sealed class AnonymousAnalyzer4 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.Whitespace, false);
            ShingleFilter filter = new ShingleFilter(tokenizer, 2, 4);
            filter.SetOutputUnigrams(false);
            return new TokenStreamComponents(tokenizer, filter);
        }
    }

    private sealed class AnonymousAnalyzer5 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.Whitespace, false);
            ShingleFilter filter = new ShingleFilter(tokenizer, 3, 4);
            filter.SetOutputUnigrams(false);
            return new TokenStreamComponents(tokenizer, filter);
        }
    }

    private sealed class AnonymousAnalyzer6 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.Whitespace, false);
            ShingleFilter filter = new ShingleFilter(tokenizer, 3, 5);
            filter.SetOutputUnigrams(false);
            return new TokenStreamComponents(tokenizer, filter);
        }
    }
}
