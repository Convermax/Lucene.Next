using static Lucene.Analysis.Hunspell.StemmerTestBase;
using static Lucene.Analysis.Hunspell.TimeoutPolicy;
using Lucene.Tests.Util;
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
public class TestHunspell : StemmerTestBase /* LuceneTestCase */
{
    public virtual void TestCheckCanceled()
    {
        AtomicBoolean canceled = new AtomicBoolean();
        Runnable checkCanceled = (() =>
        {
            if (canceled.Get())
            {
                throw new OperationCanceledException();
            }
        });
        Dictionary dictionary = LoadDictionary(false, "simple.aff", "simple.dic");
        Hunspell hunspell = new Hunspell(dictionary, NO_TIMEOUT, checkCanceled);
        AssertTrue(hunspell.Spell("apache"));
        AssertEquals(Collections.SingletonList("apach"), hunspell.Suggest("apac"));
        canceled.Set(true);
        AssertThrows(typeof(OperationCanceledException), (() => hunspell.Spell("apache")));
        AssertThrows(typeof(OperationCanceledException), (() => hunspell.Suggest("apac")));
    }

    public virtual void TestCustomCheckCanceledGivesPartialResult()
    {
        Dictionary dictionary = LoadDictionary(false, "simple.aff", "simple.dic");
        IList<string> expected = new List<string> { "apach" };
        AssertEquals(expected, new Hunspell(dictionary, NO_TIMEOUT, (() =>
        {
        })).Suggest("apac"));
        AtomicInt32 counter = new AtomicInt32();
        string msg = "msg";
        Runnable checkCanceled = (() =>
        {
            if (counter.IncrementAndGet() > 400)
            {
                throw new SuggestionTimeoutException(msg, null);
            }
        });
        Hunspell hunspell = new Hunspell(dictionary, RETURN_PARTIAL_RESULT, checkCanceled);
        // pass a long timeout so that slower CI servers are more predictable.
        AssertEquals(expected, hunspell.Suggest("apac", TimeUnit.DAYS.ToMillis(1)));
        counter.Set(0);
        var e = AssertThrows<SuggestionTimeoutException>(typeof(SuggestionTimeoutException), (() => new Suggester(dictionary).SuggestNoTimeout("apac", checkCanceled)));
        AssertEquals(expected, e.GetPartialResult());
        AssertEquals("msg", e.GetMessage());
    }

    public virtual void TestSuggestionTimeLimit()
    {
        int timeLimitMs = 10;
        Dictionary dictionary = LoadDictionary(false, "timelimit.aff", "simple.dic");
        string word = "qazwsxedcrfvtgbyhnujm";
        Hunspell incomplete = new Hunspell(dictionary, RETURN_PARTIAL_RESULT, (() =>
        {
        }));
        AssertFalse(incomplete.Spell(word));
        AssertEquals(Collections.EmptyList<string>(), incomplete.Suggest(word, timeLimitMs));
        Hunspell throwing = new Hunspell(dictionary, THROW_EXCEPTION, (() =>
        {
        }));
        AssertFalse(throwing.Spell(word));
        SuggestionTimeoutException exception = AssertThrows<SuggestionTimeoutException>(typeof(SuggestionTimeoutException), (() => throwing.Suggest(word, timeLimitMs)));
        AssertEquals(Collections.EmptyList<string>(), exception.GetPartialResult());
        Hunspell noLimit = new Hunspell(dictionary, NO_TIMEOUT, (() =>
        {
        }));
        AssertEquals(Collections.EmptyList<string>(), noLimit.Suggest(word.Substring(0, 5), timeLimitMs));
    }

    public virtual void TestStemmingApi()
    {
        Hunspell hunspell = LoadNoTimeout("simple");
        AssertEquals(Collections.SingletonList("apach"), hunspell.GetRoots("apache"));
        AssertEquals(Collections.SingletonList("foo"), hunspell.GetRoots("foo"));
    }

    public virtual void TestAnalysisApi()
    {
        Hunspell hunspell = LoadNoTimeout("base");
        AssertEquals(hunspell.AnalyzeSimpleWord("nonexistent"), new List<AffixedWord> { });
        AffixedWord word = hunspell.AnalyzeSimpleWord("recreated")[0];
        CheckAffixedWord(word, "create", new List<string> { "A" }, new List<string> { "D" });
    }

    public virtual void TestAnalysisSeveralSuffixes()
    {
        Hunspell hunspell = LoadNoTimeout("needaffix5");
        AffixedWord word = hunspell.AnalyzeSimpleWord("pseudoprefoopseudosufbar")[0];
        CheckAffixedWord(word, "foo", new List<string> { "C" }, new List<string> { "B", "A" });
    }

    public virtual void TestAnalysisFlagLong()
    {
        AffixedWord word = LoadNoTimeout("flaglong").AnalyzeSimpleWord("foos")[0];
        CheckAffixedWord(word, "foo", new List<string> { }, new List<string> { "Y1" });
    }

    public virtual void TestAnalysisFlagNum()
    {
        AffixedWord word = LoadNoTimeout("flagnum").AnalyzeSimpleWord("foos")[0];
        CheckAffixedWord(word, "foo", new List<string> { }, new List<string> { "65000" });
    }

    public virtual void TestAnalysisMorphData()
    {
        IList<AffixedWord> words = LoadNoTimeout("morphdata").AnalyzeSimpleWord("works");
        AssertEquals(2, words.Count);
        AffixedWord verb = words[words[0].GetDictEntry().GetMorphologicalData().Contains("verb") ? 0 : 1];
        AffixedWord noun = words[words[0] != verb ? 0 : 1];
        AssertNotNull(verb);
        AssertNotNull(noun);
        CheckAffixedWord(verb, "work", new List<string> { }, new List<string> { "A" });
        CheckAffixedWord(noun, "work", new List<string> { }, new List<string> { "B" });
        AssertEquals(new List<string> { "worknoun" }, noun.GetDictEntry().GetMorphologicalValues("st:"));
        AssertEquals(new List<string> { "workverb" }, verb.GetDictEntry().GetMorphologicalValues("st:"));
        AssertEquals("st:worknoun", noun.GetDictEntry().GetMorphologicalData());
        AssertEquals("st:workverb", verb.GetDictEntry().GetMorphologicalData());
    }

    private void CheckAffixedWord(AffixedWord word, string stem, IList<string> prefixFlags, IList<string> suffixFlags)
    {
        AssertEquals(stem, word.GetDictEntry().GetStem());
        AssertEquals(prefixFlags, word.GetPrefixes().Stream().Map(v=>v.GetFlag()).ToList());
        AssertEquals(suffixFlags, word.GetSuffixes().Stream().Map(v=>v.GetFlag()).ToList());
    }

    private Hunspell LoadNoTimeout(string name)
    {
        return LoadNoTimeout(LoadDictionary(false, name + ".aff", name + ".dic"));
    }

    private static Hunspell LoadNoTimeout(Dictionary dictionary)
    {
        return new Hunspell(dictionary, TimeoutPolicy.NO_TIMEOUT, (() =>
        {
        }));
    }

    public virtual void TestExpandRootApi()
    {
        Hunspell h = LoadNoTimeout("base");
        string[] createFormsBase = new[]
        {
            "create",
            "created",
            "creates",
            "creating",
            "creation",
            "creations"
        };
        IList<string> expected = Stream<string>.Concat(Stream<string>.Of(createFormsBase).FlatMap(((s) => Stream<string>.Of(s, "pro" + s, "re" + s))), new Stream<string>(new List<string> { "creative" })).Sorted().ToList();
        Dictionary<string, AffixedWord> expanded = TestSpellChecking.CheckExpansionGeneratesCorrectWords(h, "create", "base").Stream().Collect(Collectors.ToMap(((AffixedWord w) => w.GetWord()), ((w) => w)));
        AssertEquals(expected, expanded.KeySet().Stream().Sorted().ToList());
        CheckAffixedWord(expanded["created"], "create", new List<string> { }, new List<string> { "D" });
        CheckAffixedWord(expanded["recreated"], "create", new List<string> { "A" }, new List<string> { "D" });
        WordFormGenerator generator = new WordFormGenerator(h.dictionary);
        IList<AffixedWord> overrideFlag = generator.GetAllWordForms("create", "U", (() =>
        {
        }));
        AssertEquals(Set.Of("create", "uncreate"), overrideFlag.Stream().Map(((w) => w.GetWord())).Collect(Collectors.ToSet<string>()));
        IList<AffixedWord> nonExistentRoot = generator.GetAllWordForms("form", "S", (() =>
        {
        }));
        AssertEquals(Set.Of("form", "forms"), nonExistentRoot.Stream().Map(((w) => w.GetWord())).Collect(Collectors.ToSet<string>()));
    }

    public virtual void TestCompressingApi()
    {
        Hunspell h = LoadNoTimeout("base");
        string[] createQuery = new[]
        {
            "create",
            "created",
            "creates",
            "creating",
            "creation"
        };
        CheckCompression(h, "toEdit=[create/DGNS], toAdd=[], extra=[]", createQuery);
        CheckCompression(h, "toEdit=[create/DS], toAdd=[], extra=[]", "creates", "created");
        CheckCompression(h, "toEdit=[], toAdd=[creation/S], extra=[]", "creation", "creations");
        CheckCompression(h, "toEdit=[], toAdd=[abc, def], extra=[]", "abc", "def");
        CheckCompression(h, "toEdit=[], toAdd=[form/S], extra=[]", "form", "forms");
        CheckCompression(LoadNoTimeout("compress"), "toEdit=[], toAdd=[form/X], extra=[forms]", "form", "formx");
    }

    public virtual void TestCompressingIsMinimal()
    {
        Hunspell h = LoadNoTimeout("compress");
        CheckCompression(h, "toEdit=[], toAdd=[form/GS], extra=[]", "formings", "forming", "form", "forms");
        CheckCompression(h, "toEdit=[], toAdd=[f/def], extra=[]", "f", "fd", "fe", "ff");
        WordFormGenerator gen = new WordFormGenerator(h.dictionary);
        EntrySuggestion fAbc = gen.Compress(new List<string> { "f", "fa", "fb", "fc" }, new HashSet<string> { "fyy", "fxx" }, (() =>
        {
        }));
        AssertEquals("toEdit=[], toAdd=[f/abc], extra=[]", fAbc.InternalsToString());
    }

    public virtual void TestCompressingIsFastOnLargeUnrelatedWordSets()
    {
        Hunspell h = LoadNoTimeout("compress");
        string[] letters = new[]
        {
            "a",
            "b",
            "c",
            "d",
            "e",
            "f",
            "g",
            "h",
            "i",
            "j",
            "k",
            "l"
        };
        CheckCompression(h, "toEdit=[], toAdd=[a, b, c, d, e, f, g, h, i, j, k, l], extra=[]", letters);
    }

    public virtual void TestCompressingWithProhibition()
    {
        WordFormGenerator gen = new WordFormGenerator(LoadNoTimeout("compress").dictionary);
        AssertEquals("toEdit=[], toAdd=[form/S], extra=[]", gen.Compress(new List<string> { "form", "forms" }, Set.Of("formx"), (() =>
        {
        })).InternalsToString());
        AssertEquals("toEdit=[], toAdd=[form, formx], extra=[]", gen.Compress(new List<string> { "form", "formx" }, Set.Of("forms"), (() =>
        {
        })).InternalsToString());
    }

    private void CheckCompression(Hunspell h, string expected, params string[] words)
    {
        AssertEquals(expected, h.Compress(words).InternalsToString());
    }

    public virtual void TestSuggestionOrderStabilityOnDictionaryEditing()
    {
        string original = "some_word";
        IList<string> words = new List<string>();
        for (char c = (char)0; c < 65535; c++)
        {
            if (Character.IsLetter(c))
            {
                words.Add(original + c);
            }
        }

        string smallDict = "1\n" + String.Join("\n", words.SubList(0, words.Count / 4));
        string largerDict = "1\n" + String.Join("\n", words);
        Dictionary small = LoadDictionary(false, new System.IO.MemoryStream(new byte[0]), new System.IO.MemoryStream(smallDict.GetBytes(Encoding.UTF8)));
        Dictionary larger = LoadDictionary(false, new System.IO.MemoryStream(new byte[0]), new System.IO.MemoryStream(largerDict.GetBytes(Encoding.UTF8)));
        AssertFalse(new Hunspell(small).Spell(original));
        IList<string> smallSug = LoadNoTimeout(small).Suggest(original);
        IList<string> largerSug = LoadNoTimeout(larger).Suggest(original);
        AssertEquals(smallSug.ToString(), 4, smallSug.Count);
        AssertEquals(smallSug, largerSug);
    }
}