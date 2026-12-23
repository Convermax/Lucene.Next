using Lucene.Analysis;
using Lucene.Analysis.Core;
using Lucene.Analysis.Miscellaneous;
using Lucene.Tests.Analysis;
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

namespace Lucene.Analysis.Br;
public class TestBrazilianAnalyzer : BaseTokenStreamTestCase
{
    public virtual void TestWithSnowballExamples()
    {
        Check("boa", "boa");
        Check("boainain", "boainain");
        Check("boas", "boas");
        // removes diacritic: different from snowball portuguese
        Check("bôas", "boas");
        Check("boassu", "boassu");
        Check("boataria", "boat");
        Check("boate", "boat");
        Check("boates", "boat");
        Check("boatos", "boat");
        Check("bob", "bob");
        Check("boba", "bob");
        Check("bobagem", "bobag");
        Check("bobagens", "bobagens");
        // removes diacritic: different from snowball portuguese
        Check("bobalhões", "bobalho");
        Check("bobear", "bob");
        Check("bobeira", "bobeir");
        Check("bobinho", "bobinh");
        Check("bobinhos", "bobinh");
        Check("bobo", "bob");
        Check("bobs", "bobs");
        Check("boca", "boc");
        Check("bocadas", "boc");
        Check("bocadinho", "bocadinh");
        Check("bocado", "boc");
        // removes diacritic: different from snowball portuguese
        Check("bocaiúva", "bocaiuv");
        // removes diacritic: different from snowball portuguese
        Check("boçal", "bocal");
        Check("bocarra", "bocarr");
        Check("bocas", "boc");
        Check("bode", "bod");
        Check("bodoque", "bodoqu");
        Check("body", "body");
        Check("boeing", "boeing");
        Check("boem", "boem");
        Check("boemia", "boem");
        // removes diacritic: different from snowball portuguese
        Check("boêmio", "boemi");
        Check("bogotá", "bogot");
        Check("boi", "boi");
        // removes diacritic: different from snowball portuguese
        Check("bóia", "boi");
        Check("boiando", "boi");
        Check("quiabo", "quiab");
        Check("quicaram", "quic");
        Check("quickly", "quickly");
        Check("quieto", "quiet");
        Check("quietos", "quiet");
        Check("quilate", "quilat");
        Check("quilates", "quilat");
        Check("quilinhos", "quilinh");
        Check("quilo", "quil");
        Check("quilombo", "quilomb");
        // removes diacritic: different from snowball portuguese
        Check("quilométricas", "quilometr");
        // removes diacritic: different from snowball portuguese
        Check("quilométricos", "quilometr");
        // removes diacritic: different from snowball portuguese
        Check("quilômetro", "quilometr");
        // removes diacritic: different from snowball portuguese
        Check("quilômetros", "quilometr");
        Check("quilos", "quil");
        Check("quimica", "quimic");
        Check("quilos", "quil");
        Check("quimica", "quimic");
        Check("quimicas", "quimic");
        Check("quimico", "quimic");
        Check("quimicos", "quimic");
        Check("quimioterapia", "quimioterap");
        Check("quimioterápicos", "quimioterap"); // removes diacritic: different from snowball portuguese
        Check("quimono", "quimon");
        Check("quincas", "quinc");
        // removes diacritic: different from snowball portuguese
        Check("quinhão", "quinha");
        Check("quinhentos", "quinhent");
        Check("quinn", "quinn");
        Check("quino", "quin");
        Check("quinta", "quint");
        Check("quintal", "quintal");
        Check("quintana", "quintan");
        Check("quintanilha", "quintanilh");
        // removes diacritic: different from snowball portuguese
        Check("quintão", "quinta");
        // versus snowball portuguese 'quintessent'
        Check("quintessência", "quintessente");
        Check("quintino", "quintin");
        Check("quinto", "quint");
        Check("quintos", "quint");
        Check("quintuplicou", "quintuplic");
        Check("quinze", "quinz");
        Check("quinzena", "quinzen");
        Check("quiosque", "quiosqu");
    }

    public virtual void TestLogiaSuffixes()
    {
        Check("metodologia", "metodolog");
        Check("metodologias", "metodolog");
        Check("antropologia", "antropolog");
        Check("antropologias", "antropolog");
        Check("terminologia", "terminolog");
        Check("terminologias", "terminolog");
        Check("biologia", "biolog");
        Check("biologias", "biolog");
    }

    public virtual void TestNormalization()
    {
        // lowercase by default
        Check("Brasil", "brasil");
        // remove diacritics
        Check("Brasília", "brasil");
        Check("quimio5terápicos", "quimio5terapicos"); // contains non-letter, diacritic will still be removed
        // token is too short: diacritics are not removed
        Check("áá", "áá");
        // normally, diacritics are removed
        Check("ááá", "aaa");
    }

    public virtual void TestReusableTokenStream()
    {
        Analyzer a = new BrazilianAnalyzer();
        CheckReuse(a, "boa", "boa");
        CheckReuse(a, "boainain", "boainain");
        CheckReuse(a, "boas", "boas");
        // removes diacritic: different from snowball portuguese
        CheckReuse(a, "bôas", "boas");
        a.Dispose();
    }

    public virtual void TestStemExclusionTable()
    {
        BrazilianAnalyzer a = new BrazilianAnalyzer(CharArraySet.EMPTY_SET, new CharArraySet(AsSet("quintessência"), false));
        // excluded words will be completely unchanged.
        CheckReuse(a, "quintessência", "quintessência");
        a.Dispose();
    }

    public virtual void TestWithKeywordAttribute()
    {
        CharArraySet set = new CharArraySet(1, true);
        set.Add("Brasília");
        Tokenizer tokenizer = new LetterTokenizer();
        tokenizer.SetReader(new System.IO.StringReader("Brasília Brasilia"));
        BrazilianStemFilter filter = new BrazilianStemFilter(new SetKeywordMarkerFilter(new LowerCaseFilter(tokenizer), set));
        AssertTokenStreamContents(filter, new string[] { "brasília", "brasil" });
    }

    private void Check(string input, string expected)
    {
        BrazilianAnalyzer a = new BrazilianAnalyzer();
        CheckOneTerm(a, input, expected);
        a.Dispose();
    }

    private void CheckReuse(Analyzer a, string input, string expected)
    {
        CheckOneTerm(a, input, expected);
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        BrazilianAnalyzer a = new BrazilianAnalyzer();
        CheckRandomData(Random(), a, 200 * RANDOM_MULTIPLIER);
        a.Dispose();
    }

    public virtual void TestEmptyTerm()
    {
        Analyzer a = new AnonymousAnalyzer();
        CheckOneTerm(a, "", "");
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new KeywordTokenizer();
            return new TokenStreamComponents(tokenizer, new BrazilianStemFilter(tokenizer));
        }
    }
}