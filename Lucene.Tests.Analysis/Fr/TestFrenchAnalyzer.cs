using Lucene.Analysis;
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

namespace Lucene.Analysis.Fr;
public class TestFrenchAnalyzer : BaseTokenStreamTestCase
{
    public virtual void TestAnalyzer()
    {
        FrenchAnalyzer fa = new FrenchAnalyzer();
        AssertAnalyzesTo(fa, "", new string[] { });
        AssertAnalyzesTo(fa, "chien chat cheval", new string[] { "chien", "chat", "cheval" });
        AssertAnalyzesTo(fa, "chien CHAT CHEVAL", new string[] { "chien", "chat", "cheval" });
        AssertAnalyzesTo(fa, "  chien  ,? + = -  CHAT /: > CHEVAL", new string[] { "chien", "chat", "cheval" });
        AssertAnalyzesTo(fa, "chien++", new string[] { "chien" });
        AssertAnalyzesTo(fa, "mot \"entreguillemet\"", new string[] { "mot", "entreguilemet" });
        // let's do some french specific tests now
        /* 1. couldn't resist
         I would expect this to stay one term as in French the minus
         sign is often used for composing words */
        AssertAnalyzesTo(fa, "Jean-François", new string[] { "jean", "francoi" });
        // 2. stopwords
        AssertAnalyzesTo(fa, "le la chien les aux chat du des à cheval", new string[] { "chien", "chat", "cheval" });
        // some nouns and adjectives
        AssertAnalyzesTo(fa, "lances chismes habitable chiste éléments captifs", new string[] { "lanc", "chism", "habitabl", "chist", "element", "captif" });
        // some verbs
        AssertAnalyzesTo(fa, "finissions souffrirent rugissante", new string[] { "finision", "soufrirent", "rugisant" });
        // some everything else
        // aujourd'hui stays one term which is OK
        AssertAnalyzesTo(fa, "C3PO aujourd'hui oeuf ïâöûàä anticonstitutionnellement Java++ ", new string[] { "c3po", "aujourd'hui", "oeuf", "ïaöuaä", "anticonstitutionel", "java" });
        // some more everything else
        // here 1940-1945 stays as one term, 1940:1945 not ?
        AssertAnalyzesTo(fa, "33Bis 1940-1945 1940:1945 (---i+++)*", new string[] { "33bi", "1940", "1945", "1940", "1945", "i" });
        fa.Dispose();
    }

    public virtual void TestReusableTokenStream()
    {
        FrenchAnalyzer fa = new FrenchAnalyzer();
        // stopwords
        AssertAnalyzesTo(fa, "le la chien les aux chat du des à cheval", new string[] { "chien", "chat", "cheval" });
        // some nouns and adjectives
        AssertAnalyzesTo(fa, "lances chismes habitable chiste éléments captifs", new string[] { "lanc", "chism", "habitabl", "chist", "element", "captif" });
        fa.Dispose();
    }

    public virtual void TestExclusionTableViaCtor()
    {
        CharArraySet set = new CharArraySet(1, true);
        set.Add("habitable");
        FrenchAnalyzer fa = new FrenchAnalyzer(CharArraySet.EMPTY_SET, set);
        AssertAnalyzesTo(fa, "habitable chiste", new string[] { "habitable", "chist" });
        fa.Dispose();
        fa = new FrenchAnalyzer(CharArraySet.EMPTY_SET, set);
        AssertAnalyzesTo(fa, "habitable chiste", new string[] { "habitable", "chist" });
        fa.Dispose();
    }

    public virtual void TestElision()
    {
        FrenchAnalyzer fa = new FrenchAnalyzer();
        AssertAnalyzesTo(fa, "voir l'embrouille", new string[] { "voir", "embrouil" });
        fa.Dispose();
    }

    /// <summary>
    /// Test that stopwords are not case sensitive
    /// </summary>
    public virtual void TestStopwordsCasing()
    {
        FrenchAnalyzer a = new FrenchAnalyzer();
        AssertAnalyzesTo(a, "Votre", new string[] { });
        a.Dispose();
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Analyzer a = new FrenchAnalyzer();
        CheckRandomData(Random(), a, 200 * RANDOM_MULTIPLIER);
        a.Dispose();
    }

    /// <summary>
    /// test accent-insensitive
    /// </summary>
    public virtual void TestAccentInsensitive()
    {
        Analyzer a = new FrenchAnalyzer();
        CheckOneTerm(a, "sécuritaires", "securitair");
        CheckOneTerm(a, "securitaires", "securitair");
        a.Dispose();
    }
}