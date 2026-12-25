using System.Text;
using Lucene.Analysis.Core;
using Lucene.Analysis.TokenAttributes;
using Lucene.Tests.Analysis;
using Lucene.Util;

namespace Lucene.Analysis.Snowball;

public class TestSnowball : BaseTokenStreamTestCase
{
    public virtual void TestEnglish()
    {
        Analyzer a = new AnonymousAnalyzer();
        AssertAnalyzesTo(a, "he abhorred accents", new string[] { "he", "abhor", "accent" });
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer();
            return new TokenStreamComponents(tokenizer, new SnowballFilter(tokenizer, "English"));
        }
    }

    public virtual void TestFilterTokens()
    {
        SnowballFilter filter = new SnowballFilter(new TestTokenStream(), "English");
        ICharTermAttribute termAtt = filter.GetAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        IOffsetAttribute offsetAtt = filter.GetAttribute<IOffsetAttribute>(typeof(IOffsetAttribute));
        ITypeAttribute typeAtt = filter.GetAttribute<ITypeAttribute>(typeof(ITypeAttribute));
        IPayloadAttribute payloadAtt = filter.GetAttribute<IPayloadAttribute>(typeof(IPayloadAttribute));
        IPositionIncrementAttribute posIncAtt = filter.GetAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
        Lucene.Analysis.TokenAttributes.IFlagsAttribute flagsAtt = filter.GetAttribute<TokenAttributes.IFlagsAttribute>(typeof(Lucene.Analysis.TokenAttributes.IFlagsAttribute));
        filter.IncrementToken();
        AssertEquals("accent", termAtt.ToString());
        AssertEquals(2, offsetAtt.StartOffset());
        AssertEquals(7, offsetAtt.EndOffset());
        AssertEquals("wrd", typeAtt.Type());
        AssertEquals(3, posIncAtt.GetPositionIncrement());
        AssertEquals(77, flagsAtt.GetFlags());
        AssertEquals(new BytesRef(new byte[] { 0, 1, 2, 3 }), payloadAtt.GetPayload());
    }

    private sealed class TestTokenStream : TokenStream
    {
        private readonly ICharTermAttribute termAtt;
        private readonly IOffsetAttribute offsetAtt;
        private readonly ITypeAttribute typeAtt;
        private readonly IPayloadAttribute payloadAtt;
        private readonly IPositionIncrementAttribute posIncAtt;
        private readonly Lucene.Analysis.TokenAttributes.IFlagsAttribute flagsAtt;
        internal TestTokenStream() : base()
        {
            termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
            offsetAtt = AddAttribute<IOffsetAttribute>(typeof(IOffsetAttribute));
            typeAtt = AddAttribute<ITypeAttribute>(typeof(ITypeAttribute));
            payloadAtt = AddAttribute<IPayloadAttribute>(typeof(IPayloadAttribute));
            posIncAtt = AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
            flagsAtt = AddAttribute<TokenAttributes.IFlagsAttribute>(typeof(Lucene.Analysis.TokenAttributes.IFlagsAttribute));
        }

        public override bool IncrementToken()
        {
            ClearAttributes();
            termAtt.SetEmpty().Append("accents");
            offsetAtt.SetOffset(2, 7);
            typeAtt.SetType("wrd");
            posIncAtt.SetPositionIncrement(3);
            payloadAtt.SetPayload(new BytesRef(new byte[] { 0, 1, 2, 3 }));
            flagsAtt.SetFlags(77);
            return true;
        }
    }

    /// <summary>
    /// for testing purposes ONLY
    /// </summary>
    public static readonly IList<string> SNOWBALL_LANGS;
    static TestSnowball()
    {
        try
        {
            using (Stream @in = typeof(TestSnowball).GetResourceAsStream("languages.txt"))
            {
                SNOWBALL_LANGS = WordlistLoader.GetLines(@in, Encoding.UTF8);
            }
        }
        catch (IOException e)
        {
            throw new IOException(nameof(IOException), e);
        }
    }

    public virtual void TestEmptyTerm()
    {
        foreach (string lang in SNOWBALL_LANGS)
        {
            Analyzer a = new AnonymousAnalyzer1(lang);
            CheckOneTerm(a, "", "");
            a.Dispose();
        }
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        private string lang;

        public AnonymousAnalyzer1(string lang)
        {
            this.lang = lang;
        }

        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new KeywordTokenizer();
            return new TokenStreamComponents(tokenizer, new SnowballFilter(tokenizer, lang));
        }
    }

    public virtual void TestRandomStrings()
    {
        foreach (string lang in SNOWBALL_LANGS)
        {
            CheckRandomStrings(lang);
        }
    }

    public virtual void CheckRandomStrings(string snowballLanguage)
    {
        Analyzer a = new AnonymousAnalyzer2(snowballLanguage);
        CheckRandomData(Random(), a, 20 * RANDOM_MULTIPLIER);
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer2 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer t = new MockTokenizer();
            return new TokenStreamComponents(t, new SnowballFilter(t, snowballLanguage));
        }

        private readonly string snowballLanguage;
        public AnonymousAnalyzer2(string snowballLanguage)
        {
            this.snowballLanguage = snowballLanguage;
        }
    }
}
