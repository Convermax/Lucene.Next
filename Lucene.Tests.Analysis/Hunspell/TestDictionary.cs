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
using static System.Text.Encoding;

namespace Lucene.Analysis.Hunspell;
public class TestDictionary : LuceneTestCase
{
    public virtual void TestSimpleDictionary()
    {
        Dictionary dictionary = LoadDictionary("simple.aff", "simple.dic");
        AssertEquals(3, dictionary.LookupSuffix(new char[] { 'e' }).length);
        AssertEquals(1, dictionary.LookupPrefix(new char[] { 's' }).length);
        IntsRef ordList = dictionary.LookupWord(new char[] { 'o', 'l', 'r' }, 0, 3);
        AssertNotNull(ordList);
        AssertEquals(1, ordList.length);
        AssertEquals('B', AssertSingleFlag(dictionary, ordList));
        int offset = Random().NextInt(10);
        ordList = dictionary.LookupWord((" ".Repeat(offset) + "lucen").ToCharArray(), offset, 5);
        AssertNotNull(ordList);
        AssertEquals(1, ordList.length);
        AssertEquals('A', AssertSingleFlag(dictionary, ordList));
        AssertNotNull(dictionary.LookupWord(new char[] { 'a', 'b' }, 0, 2));
        AssertNotNull(dictionary.LookupWord(new char[] { 'd', 'b' }, 0, 2));
        AssertNull(dictionary.LookupWord(new char[] { 'b' }, 0, 1));
    }

    private static char AssertSingleFlag(Dictionary dictionary, IntsRef ordList)
    {
        int entryId = ordList.ints[0];
        char[] flags = dictionary.flagLookup.GetFlags(entryId);
        AssertEquals(1, flags.Length);
        return flags[0];
    }

    public virtual void TestProcessAllWords()
    {
        Dictionary dictionary = LoadDictionary("simple.aff", "simple.dic");
        using (System.IO.Stream stream = GetType().GetResourceAsStream("simple.dic"))
        {
            System.IO.StreamReader reader = new System.IO.StreamReader(stream, UTF8);
            HashSet<string> allWords = new Stream<string>(reader.Lines().Skip(1)).Map(((s) => s.Split("/")[0])).Collect(Collectors.ToSet<string>());
            int maxLength = allWords.Stream().MapToInt(v=>v.Length).Max().OrElseThrow();
            for (int min = 1; min <= maxLength + 1; min++)
            {
                for (int max = min; max <= maxLength + 1; max++)
                {
                    CheckProcessWords(dictionary, allWords, min, max);
                }
            }
        }
    }

    public virtual void TestProcessSuggestibleWords()
    {
        Dictionary dictionary = LoadDictionary("suggestible.aff", "suggestible.dic");
        HashSet<string> processed = ProcessSuggestibleWords(dictionary, 1, 100);
        AssertEquals(Set.Of("normal", "ambiguous"), processed);
    }

    private void CheckProcessWords(Dictionary dictionary, HashSet<string> allWords, int minLength, int maxLength)
    {
        HashSet<string> processed = ProcessSuggestibleWords(dictionary, minLength, maxLength);
        HashSet<string> filtered = allWords.Stream().Filter(((s) => minLength <= s.Length && s.Length <= maxLength)).Collect(Collectors.ToSet<string>());
        AssertEquals("For lengths [" + minLength + "," + maxLength + "]", filtered, processed);
    }

    private static HashSet<string> ProcessSuggestibleWords(Dictionary dictionary, int minLength, int maxLength)
    {
        HashSet<string> processed = new HashSet<string>();
        dictionary.words.ProcessSuggestibleWords(minLength, maxLength, ((e) => processed.Add(e.Root().ToString())));
        HashSet<string> cached = new HashSet<string>();
        SuggestibleEntryCache.BuildCache(dictionary.words, () => { }).ProcessSuggestibleWords(minLength, maxLength, ((e) => cached.Add(e.Root().ToString())));
        AssertEquals(processed, cached);
        return processed;
    }

    public virtual void TestCompressedDictionary()
    {
        Dictionary dictionary = LoadDictionary("compressed.aff", "compressed.dic");
        AssertEquals(3, dictionary.LookupSuffix(new char[] { 'e' }).length);
        AssertEquals(1, dictionary.LookupPrefix(new char[] { 's' }).length);
        IntsRef ordList = dictionary.LookupWord(new char[] { 'o', 'l', 'r' }, 0, 3);
        AssertSingleFlag(dictionary, ordList);
    }

    public virtual void TestCompressedBeforeSetDictionary()
    {
        Dictionary dictionary = LoadDictionary("compressed-before-set.aff", "compressed.dic");
        AssertEquals(3, dictionary.LookupSuffix(new char[] { 'e' }).length);
        AssertEquals(1, dictionary.LookupPrefix(new char[] { 's' }).length);
        IntsRef ordList = dictionary.LookupWord(new char[] { 'o', 'l', 'r' }, 0, 3);
        AssertSingleFlag(dictionary, ordList);
    }

    public virtual void TestCompressedEmptyAliasDictionary()
    {
        Dictionary dictionary = LoadDictionary("compressed-empty-alias.aff", "compressed.dic");
        AssertEquals(3, dictionary.LookupSuffix(new char[] { 'e' }).length);
        AssertEquals(1, dictionary.LookupPrefix(new char[] { 's' }).length);
        IntsRef ordList = dictionary.LookupWord(new char[] { 'o', 'l', 'r' }, 0, 3);
        AssertSingleFlag(dictionary, ordList);
    }

    // malformed rule causes ParseException
    public virtual void TestInvalidData()
    {
        ParseException expected = ExpectThrows<ParseException>(typeof(ParseException), (() => LoadDictionary("broken.aff", "simple.dic")));
        AssertTrue(expected.GetMessage().StartsWith("Invalid syntax"));
        AssertEquals(24, expected.ErrorOffset);
        IList<string> names = new List<string> { "broken_missingAffRule.aff", "broken_extraAffRule.aff", "broken_extraAffRule_last.aff", "broken_extraAffRule_beforeAnother.aff", "broken_mismatchedAffix.aff" };
        foreach (string name in names)
        {
            string msg = "Expected ParseException on " + name;
            ExpectThrows<ParseException>(typeof(ParseException), msg, (() => LoadDictionary(name, "simple.dic")));
        }
    }

    public virtual void TestUsingFlagsBeforeFlagDirective()
    {
        byte[] aff = "KEEPCASE 42\nFLAG num".GetBytes(UTF8);
        byte[] dic = "1\nfoo/42".GetBytes(UTF8);
        Dictionary dictionary = new Dictionary(new ByteBuffersDirectory(), "", new System.IO.MemoryStream(aff), new System.IO.MemoryStream(dic));
        AssertEquals(42, dictionary.keepcase);
    }

    public virtual void TestForgivableErrors()
    {
        Dictionary dictionary = LoadForgivingDictionary("forgivable-errors.aff", "forgivable-errors.dic");
        AssertEquals(1, dictionary.repTable.Count);
        AssertEquals(2, dictionary.compoundMax);
        LoadForgivingDictionary("forgivable-errors-long.aff", "single-word.dic");
        LoadForgivingDictionary("forgivable-errors-num.aff", "single-word.dic");
    }

    /// <summary>
    /// simple tests for dictionary problems seen in the wild
    /// </summary>
    public virtual void TestCommonForgivableErrors()
    {
        Dictionary dictionary = LoadForgivingDictionary("common-errors.aff", "common-errors.dic");
        // try to ensure we still parsed the affixes correctly, despite the problems
        string[] expectedSuffixes = new[]
        {
            "ing",
            "ed"
        };
        foreach (string suffix in expectedSuffixes)
        {
            char[] reversed = new StringBuilder(suffix).Reverse().ToString().ToCharArray();
            AssertNotNull("checking for " + suffix, dictionary.LookupSuffix(reversed));
        }
    }

    private Dictionary LoadDictionary(string aff, string dic)
    {
        using (System.IO.Stream affixStream = GetType().GetResourceAsStream(aff))
        using (System.IO.Stream dicStream = GetType().GetResourceAsStream(dic))
        using (Lucene.Store.Directory tempDir = GetDirectory())
        {
            return new Dictionary(tempDir, "dictionary", affixStream, dicStream);
        }
    }

    private Dictionary LoadForgivingDictionary(string aff, string dic)
    {
        using (System.IO.Stream affixStream = GetType().GetResourceAsStream(aff))
        using (System.IO.Stream dicStream = GetType().GetResourceAsStream(dic))
        using (Lucene.Store.Directory tempDir = GetDirectory())
        {
            return new AnonymousDictionary(tempDir, "dictionary", affixStream, dicStream);
        }
    }

    private sealed class AnonymousDictionary : Dictionary
    {
        public AnonymousDictionary(Store.Directory tempDir, string tempFileNamePrefix, Stream affix, Stream dictionary) : base(tempDir, tempFileNamePrefix, affix, dictionary)
        {
        }

        protected override bool TolerateAffixRuleCountMismatches()
        {
            return true;
        }

        protected override bool TolerateRepRuleCountMismatches()
        {
            return true;
        }

        protected override bool TolerateDuplicateConversionMappings()
        {
            return true;
        }
    }

    private class CloseCheckInputStream : Stream
    {
        private readonly Stream @delegate;
        private bool closed = false;
        public CloseCheckInputStream(System.IO.Stream @delegate)
        {
            this.@delegate = @delegate;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                this.closed = true;
                @delegate.Dispose();
            }
            base.Dispose(disposing);
        }

        public virtual bool IsClosed()
        {
            return this.closed;
        }

        public override bool CanRead => @delegate.CanRead;

        public override bool CanSeek => @delegate.CanSeek;

        public override bool CanWrite => @delegate.CanWrite;

        public override long Length => @delegate.Length;

        public override long Position { get => @delegate.Position; set => @delegate.Position = value; }

        public override void Flush() => @delegate.Flush();

        public override int Read(byte[] buffer, int offset, int count) => @delegate.Read(buffer, offset, count);

        public override long Seek(long offset, SeekOrigin origin) => @delegate.Seek(offset, origin);

        public override void SetLength(long value) => @delegate.SetLength(value);

        public override void Write(byte[] buffer, int offset, int count) => @delegate.Write(buffer, offset, count);
    }

    public virtual void TestResourceCleanup()
    {
        CloseCheckInputStream affixStream = new CloseCheckInputStream(GetType().GetResourceAsStream("compressed.aff"));
        CloseCheckInputStream dictStream = new CloseCheckInputStream(GetType().GetResourceAsStream("compressed.dic"));
        Lucene.Store.Directory tempDir = GetDirectory();
        new Dictionary(tempDir, "dictionary", affixStream, dictStream);
        AssertFalse(affixStream.IsClosed());
        AssertFalse(dictStream.IsClosed());
        affixStream.Dispose();
        dictStream.Dispose();
        tempDir.Dispose();
        AssertTrue(affixStream.IsClosed());
        AssertTrue(dictStream.IsClosed());
    }

    public virtual void TestReplacements()
    {
        TreeMap<string, string> map = new TreeMap<string, string>();
        map.Put("a", "b");
        map.Put("ab", "c");
        map.Put("c", "de");
        map.Put("def", "gh");
        ConvTable table = new ConvTable(map);
        StringBuilder sb = new StringBuilder("atestanother");
        table.ApplyMappings(sb);
        AssertEquals("btestbnother", sb.ToString());
        sb = new StringBuilder("abtestanother");
        table.ApplyMappings(sb);
        AssertEquals("ctestbnother", sb.ToString());
        sb = new StringBuilder("atestabnother");
        table.ApplyMappings(sb);
        AssertEquals("btestcnother", sb.ToString());
        sb = new StringBuilder("abtestabnother");
        table.ApplyMappings(sb);
        AssertEquals("ctestcnother", sb.ToString());
        sb = new StringBuilder("abtestabcnother");
        table.ApplyMappings(sb);
        AssertEquals("ctestcdenother", sb.ToString());
        sb = new StringBuilder("defdefdefc");
        table.ApplyMappings(sb);
        AssertEquals("ghghghde", sb.ToString());
    }

    public virtual void TestIconvKeyStartingWithCommonLetterDoesNotFlagCleanWords()
    {
        Dictionary dictionary = new Dictionary(
            new ByteBuffersDirectory(),
            "",
            new System.IO.MemoryStream("SET UTF-8\nICONV 1\nICONV \u0430\u0301 \u0430\n".GetBytes(UTF8)),
            new System.IO.MemoryStream("1\n\u043C\u0430\u043C\u0430".GetBytes(UTF8)));
        AssertFalse(dictionary.NeedsInputCleaning("\u043C\u0430\u043C\u0430".AsCharSequence()));
        AssertTrue(dictionary.NeedsInputCleaning("\u043C\u0430\u0301\u043C\u0430".AsCharSequence()));
        AssertEquals("\u043C\u0430\u043C\u0430", dictionary.CleanInput("\u043C\u0430\u0301\u043C\u0430".AsCharSequence(), new StringBuilder()).ToString());
    }

    public virtual void TestSetWithCrazyWhitespaceAndBOMs()
    {
        AssertEquals("UTF-8", GetDictionaryEncoding("SET\tUTF-8\n"));
        AssertEquals("UTF-8", GetDictionaryEncoding("SET\t UTF-8\n"));
        AssertEquals("UTF-8", GetDictionaryEncoding("﻿SET\tUTF-8\n"));
        AssertEquals("UTF-8", GetDictionaryEncoding("﻿SET\tUTF-8\r\n"));
        AssertEquals(Dictionary.DEFAULT_CHARSET.Name(), GetDictionaryEncoding(""));
    }

    private static string GetDictionaryEncoding(string affFile)
    {
        Dictionary dictionary = new Dictionary(new ByteBuffersDirectory(), "", new System.IO.MemoryStream(affFile.GetBytes(UTF8)), new System.IO.MemoryStream("1\nmock".GetBytes(UTF8)));
        return dictionary.decoder.Charset().Name();
    }

    public virtual void TestFlagWithCrazyWhitespace()
    {
        AssertNotNull(Dictionary.GetFlagParsingStrategy("FLAG\tUTF-8", UTF8));
        AssertNotNull(Dictionary.GetFlagParsingStrategy("FLAG    UTF-8", UTF8));
    }

    public virtual void TestUtf8Flag()
    {
        Dictionary.FlagParsingStrategy strategy = Dictionary.GetFlagParsingStrategy("FLAG\tUTF-8", Dictionary.DEFAULT_CHARSET);
        string src = "привет";
        string asAscii = Dictionary.DEFAULT_CHARSET.GetString(src.GetBytes(UTF8));
        AssertNotEquals(src, asAscii);
        AssertEquals(src, new string (strategy.ParseFlags(asAscii)));
    }

    public virtual void TestCustomMorphologicalData()
    {
        Dictionary dic = LoadDictionary("morphdata.aff", "morphdata.dic");
        AssertNull(dic.LookupEntries("nonexistent"));
        DictEntries simpleNoun = dic.LookupEntries("simplenoun");
        AssertEquals(1, simpleNoun.Count);
        AssertEquals(Collections.EmptyList<string>(), simpleNoun.GetMorphologicalValues(0, "aa:"));
        AssertEquals(new List<string> { "42" }, simpleNoun.GetMorphologicalValues(0, "fr:"));
        AssertEquals(new List<string> { "42" }, simpleNoun[0].GetMorphologicalValues("fr:"));
        AssertEquals("A", simpleNoun[0].GetFlags());
        DictEntries lay = dic.LookupEntries("lay");
        string actual = IntStream.Range(0, 3).MapToObj(lay.GetMorphologicalData).Sorted().Collect(Collectors.Joining("; "));
        AssertEquals("is:past_2 po:verb st:lie; is:present po:verb; po:noun", actual);
        DictEntries sing = dic.LookupEntries("sing");
        AssertEquals(1, sing.Count);
        AssertEquals(DummyArrays.AsList("sang", "sung"), sing.GetMorphologicalValues(0, "al:"));
        AssertEquals("al:abaléar po:verbo ts:transitiva", dic.LookupEntries("unsupported1").GetMorphologicalData(0));
        AssertEquals("", dic.LookupEntries("unsupported2").GetMorphologicalData(0));
    }

    private Lucene.Store.Directory GetDirectory()
    {
        return NewDirectory();
    }
}