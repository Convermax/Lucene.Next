using static Lucene.Analysis.Hunspell.Dictionary;
using Lucene.Store;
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

namespace Lucene.Analysis.Hunspell;
public class TestSpellChecking : LuceneTestCase
{
    public virtual void TestEmpty()
    {
        DoTest("empty");
    }

    public virtual void TestBase()
    {
        DoTest("base");
    }

    public virtual void TestBaseUtf()
    {
        DoTest("base_utf");
    }

    public virtual void TestKeepcase()
    {
        DoTest("keepcase");
    }

    public virtual void TestAllcaps()
    {
        DoTest("allcaps");
    }

    public virtual void TestRepSuggestions()
    {
        DoTest("rep");
        //noinspection DataFlowIssue
        System.IO.DirectoryInfo aff = new DirectoryInfo(GetType().GetResource("rep.aff").ToString());
        Dictionary dictionary = TestAllDictionaries.LoadDictionary(aff);
        Suggester suggester = new Suggester(dictionary);
        AssertEquals(new List<string> { "auto's" }, suggester.SuggestNoTimeout("autos", (() =>
        {
        })));
        AssertEquals(new List<string> { "auto's", "auto" }, suggester.ProceedPastRep().SuggestNoTimeout("autos", (() =>
        {
        })));
    }

    public virtual void TestPhSuggestions()
    {
        DoTest("ph");
    }

    public virtual void TestPhSuggestions2()
    {
        DoTest("ph2");
    }

    public virtual void TestForceUCase()
    {
        DoTest("forceucase");
    }

    public virtual void TestCheckSharpS()
    {
        DoTest("checksharps");
    }

    public virtual void TestIJ()
    {
        DoTest("IJ");
    }

    public virtual void TestI53643_numbersWithSeparators()
    {
        DoTest("i53643");
    }

    public virtual void TestCheckCompoundPattern()
    {
        DoTest("checkcompoundpattern");
    }

    public virtual void TestCheckCompoundPattern2()
    {
        DoTest("checkcompoundpattern2");
    }

    public virtual void TestCheckCompoundPattern3()
    {
        DoTest("checkcompoundpattern3");
    }

    public virtual void TestDotless_i()
    {
        DoTest("dotless_i");
    }

    public virtual void TestNeedAffixOnAffixes()
    {
        DoTest("needaffix5");
    }

    public virtual void TestCompoundFlag()
    {
        DoTest("compoundflag");
    }

    public virtual void TestFlagUtf8()
    {
        DoTest("flagutf8");
    }

    public virtual void TestCheckCompoundCase()
    {
        DoTest("checkcompoundcase");
    }

    public virtual void TestCheckCompoundDup()
    {
        DoTest("checkcompounddup");
    }

    public virtual void TestCheckCompoundTriple()
    {
        DoTest("checkcompoundtriple");
    }

    public virtual void TestSimplifiedTriple()
    {
        DoTest("simplifiedtriple");
    }

    public virtual void TestCompoundForbid()
    {
        DoTest("compoundforbid");
    }

    public virtual void TestBreak()
    {
        DoTest("break");
    }

    public virtual void TestBreakDefault()
    {
        DoTest("breakdefault");
    }

    public virtual void TestBreakOff()
    {
        DoTest("breakoff");
    }

    public virtual void TestCheckCompoundRep()
    {
        DoTest("checkcompoundrep");
    }

    public virtual void TestDisallowCompoundsWhenDictionaryContainsSeparatedWordPair()
    {
        DoTest("wordpair");
    }

    public virtual void TestCompoundrule()
    {
        DoTest("compoundrule");
    }

    public virtual void TestCompoundrule2()
    {
        DoTest("compoundrule2");
    }

    public virtual void TestCompoundrule3()
    {
        DoTest("compoundrule3");
    }

    public virtual void TestCompoundrule4()
    {
        DoTest("compoundrule4");
    }

    public virtual void TestCompoundrule5()
    {
        DoTest("compoundrule5");
    }

    public virtual void TestCompoundrule6()
    {
        DoTest("compoundrule6");
    }

    public virtual void TestCompoundrule7()
    {
        DoTest("compoundrule7");
    }

    public virtual void TestCompoundrule8()
    {
        DoTest("compoundrule8");
    }

    public virtual void TestDisallowCompoundOnlySuffixesAtTheVeryEnd()
    {
        DoTest("onlyincompound2");
    }

    public virtual void TestForbiddenWord()
    {
        DoTest("forbiddenword");
    }

    public virtual void TestForbiddenWord1()
    {
        DoTest("opentaal_forbiddenword1");
    }

    public virtual void TestForbiddenWord2()
    {
        DoTest("opentaal_forbiddenword2");
    }

    public virtual void TestGermanCompounding()
    {
        DoTest("germancompounding");
    }

    public virtual void TestGermanManualCase()
    {
        DoTest("germanManualCase");
    }

    public virtual void TestApplyOconvToSuggestions()
    {
        DoTest("oconv");
    }

    public virtual void TestModifyingSuggestions()
    {
        DoTest("sug");
    }

    public virtual void TestModifyingSuggestions2()
    {
        DoTest("sug2");
    }

    public virtual void TestGeneratedSuggestions()
    {
        DoTest("ngram");
    }

    public virtual void TestMaxNGramSugsDefaultIsNotUnlimited()
    {
        DoTest("maxNGramSugsDefault");
    }

    public virtual void TestMixedCaseSuggestionHeuristics()
    {
        DoTest("i58202");
    }

    public virtual void TestMapSuggestions()
    {
        DoTest("map");
    }

    public virtual void TestNoSuggest()
    {
        DoTest("nosuggest");
    }

    public virtual void TestUseUSKeyboardAsDefaultKeyValue()
    {
        DoTest("keyDefault");
    }

    public virtual void TestDoNotFailWhenExpandingRootWithLongerStrippingAffix()
    {
        DoTest("longStrip");
    }

    protected virtual void DoTest(string name)
    {
        //noinspection ConstantConditions
        CheckSpellCheckerExpectations(new DirectoryInfo(GetType().GetResource(name + ".aff").ToString()).GetParent().Resolve(name));
    }

    internal static void CheckSpellCheckerExpectations(System.IO.FileSystemInfo basePath)
    {
        CheckSpellCheckerExpectations(basePath, SortingStrategy.Offline(new ByteBuffersDirectory(), "dictionary"));
        CheckSpellCheckerExpectations(basePath, SortingStrategy.InMemory());
    }

    private static void CheckSpellCheckerExpectations(System.IO.FileSystemInfo basePath, SortingStrategy strategy)
    {
        System.IO.DirectoryInfo affFile = new DirectoryInfo(basePath + ".aff");
        System.IO.DirectoryInfo dicFile = new DirectoryInfo(basePath + ".dic");
        System.IO.Stream affixStream = Files.NewInputStream(affFile);
        System.IO.Stream dictStream = Files.NewInputStream(dicFile);
        Hunspell speller;
        Dictionary<string, Suggester> suggesters = new LinkedHashMap<string, Suggester>();
        try
        {
            Dictionary dictionary = new Dictionary(affixStream, new List<Stream> { dictStream }, false, strategy);
            speller = new Hunspell(dictionary, TimeoutPolicy.NO_TIMEOUT, (() =>
            {
            }));
            Suggester suggester = new Suggester(dictionary);
            suggesters.Put("default", suggester);
            suggesters.Put("caching", suggester.WithSuggestibleEntryCache());
            if (dictionary.compoundRules == null && dictionary.compoundBegin == FLAG_UNSET && dictionary.compoundFlag == FLAG_UNSET)
            {
                for (int n = 2; n <= 4; n++)
                {
                    var checker = NGramFragmentChecker.FromAllSimpleWords(n, dictionary, (() =>
                    {
                    }));
                    suggesters.Put("ngram" + n, suggester.WithFragmentChecker(checker.HasImpossibleFragmentAround));
                }
            }
        }
        finally
        {
            IOUtils.CloseWhileHandlingException(affixStream);
            IOUtils.CloseWhileHandlingException(dictStream);
        }

        System.IO.DirectoryInfo good = new DirectoryInfo(basePath + ".good");
        if (Files.Exists(good))
        {
            foreach (string word in Files.ReadAllLines(good))
            {
                AssertTrue("Unexpectedly considered misspelled: " + word, speller.Spell(word.Trim()));
            }
        }

        System.IO.DirectoryInfo wrong = new DirectoryInfo(basePath + ".wrong");
        System.IO.DirectoryInfo sug = new DirectoryInfo(basePath + ".sug");
        if (Files.Exists(wrong))
        {
            IList<string> wrongWords = Files.ReadAllLines(wrong);
            foreach (string word in wrongWords)
            {
                AssertFalse("Unexpectedly considered correct: " + word, speller.Spell(word.Trim()));
            }

            if (Files.Exists(sug))
            {
                string sugLines = Files.ReadString(sug).Trim();
                foreach (KeyValuePair<string, Suggester> e in suggesters.EntrySet())
                {
                    AssertEquals("Suggester=" + e.GetKey(), sugLines, Suggest(e.GetValue(), wrongWords));
                }
            }
        }
        else
        {
            AssertFalse(".sug file without .wrong file!", Files.Exists(sug));
        }

        HashSet<string> everythingGenerated = ExpandWholeDictionary(dicFile, speller);
        if (everythingGenerated != null && !speller.dictionary.MayNeedInputCleaning())
        {
            CheckGoodSugWordsAreGenerated(speller, good, sug, everythingGenerated);
        }
    }

    private static string Suggest(Suggester suggester, IList<string> wrongWords)
    {
        return wrongWords.Stream().Map(((s) => String.Join(", ", suggester.SuggestNoTimeout(s, (() =>
        {
        }))))).Filter(((s) => !s.IsEmpty())).Collect(Collectors.Joining("\n"));
    }

    private static HashSet<string> ExpandWholeDictionary(System.IO.DirectoryInfo dic, Hunspell speller)
    {
        HashSet<string> everythingGenerated = new HashSet<string>();
        bool generatedEverything = true;
        using (Stream<string> lines = Files.Lines(dic, speller.dictionary.decoder.Charset()))
        {
            foreach (string line in lines.Skip(1).ToList())
            {
                int len = (int)(line.TakeWhile(((c) => !char.IsWhiteSpace(c) && c != '/')).Count());
                string word = line.Substring(0, len).Trim();
                if (word.IsEmpty() || word.Contains("\\"))
                {
                    generatedEverything = false;
                    continue;
                }

                IList<AffixedWord> expanded = CheckExpansionGeneratesCorrectWords(speller, word, dic.ToString());
                expanded.ForEach(((w) => everythingGenerated.Add(w.GetWord().ToLowerCase(Locale.ROOT))));
            }
        }

        return generatedEverything ? everythingGenerated : null;
    }

    private static void CheckGoodSugWordsAreGenerated(Hunspell speller, System.IO.DirectoryInfo good, System.IO.DirectoryInfo sug, HashSet<string> everythingGenerated)
    {
        HashSet<string> goodWords = new HashSet<string>();
        if (Files.Exists(good))
        {
            Files.ReadAllLines(good).Stream().Map(v=>v.Trim()).ForEach((v) =>goodWords.Add(v));
        }

        if (Files.Exists(sug))
        {
            Files.ReadAllLines(sug).Stream().FlatMap(((line) => Stream<string>.Of(line.Split(", ")))).Map(v=>v.Trim()).Filter(((s) => !s.Contains(" "))).ForEach((v) => goodWords.Add(v));
        }

        goodWords.RemoveAll(everythingGenerated);
        goodWords.RemoveIf(((s) => !s.Equals(s.ToLowerCase(Locale.ROOT))));
        goodWords.RemoveIf(((s) => speller.AnalyzeSimpleWord(s).IsEmpty()));
        AssertTrue("Some *.good/sug words weren't generated: " + goodWords, goodWords.IsEmpty());
    }

    internal static IList<AffixedWord> CheckExpansionGeneratesCorrectWords(Hunspell hunspell, string stem, string baseName)
    {
        IList<AffixedWord> expanded = hunspell.GetAllWordForms(stem);
        HashSet<AffixedWord> misspelled = new HashSet<AffixedWord>();
        foreach (AffixedWord word in expanded)
        {
            if (!hunspell.Spell(word.GetWord()) || hunspell.AnalyzeSimpleWord(word.GetWord()).IsEmpty())
            {
                misspelled.Add(word);
            }
        }

        if (!misspelled.IsEmpty())
        {
            Fail("Misspelled words generated in " + baseName + ": " + misspelled);
        }

        if (expanded.Stream().AnyMatch(((e) => e.GetWord().Equals(stem))))
        {
            EntrySuggestion suggestion = hunspell.Compress(expanded.Stream().Map(v=>v.GetWord()).ToList());
            if (suggestion != null)
            {
                string message = ("Compression suggests a different stem from the original " + stem) + (" in " + baseName + ":" + suggestion);
                AssertTrue(message, suggestion.GetEntriesToEdit().Stream().AnyMatch(((e) => e.GetStem().Equals(stem))));
            }
        }

        return expanded;
    }
}