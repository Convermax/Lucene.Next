using Lucene.Analysis;
using Lucene.Analysis.Core;
using Lucene.Analysis.En;
using static Lucene.Analysis.Miscellaneous.StemmerOverrideFilter;
using Lucene.Tests.Analysis;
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

namespace Lucene.Analysis.Miscellaneous;
public class TestStemmerOverrideFilter : BaseTokenStreamTestCase
{
    private KeywordTokenizer KeywordTokenizer(string data)
    {
        KeywordTokenizer tokenizer = new KeywordTokenizer();
        tokenizer.SetReader(new System.IO.StringReader(data));
        return tokenizer;
    }

    public virtual void TestOverride()
    {
        // lets make booked stem to books
        // the override filter will convert "booked" to "books",
        // but also mark it with KeywordAttribute so Porter will not change it.
        StemmerOverrideFilter.Builder builder = new StemmerOverrideFilter.Builder();
        builder.Add(CharBuffer.Wrap("booked"), CharBuffer.Wrap("books"));
        Tokenizer tokenizer = KeywordTokenizer("booked");
        TokenStream stream = new PorterStemFilter(new StemmerOverrideFilter(tokenizer, builder.Build()));
        AssertTokenStreamContents(stream, new string[] { "books" });
    }

    public virtual void TestIgnoreCase()
    {
        // lets make booked stem to books
        // the override filter will convert "booked" to "books",
        // but also mark it with KeywordAttribute so Porter will not change it.
        StemmerOverrideFilter.Builder builder = new StemmerOverrideFilter.Builder(true);
        builder.Add(CharBuffer.Wrap("boOkEd"), CharBuffer.Wrap("books"));
        Tokenizer tokenizer = KeywordTokenizer("BooKeD");
        TokenStream stream = new PorterStemFilter(new StemmerOverrideFilter(tokenizer, builder.Build()));
        AssertTokenStreamContents(stream, new string[] { "books" });
    }

    public virtual void TestNoOverrides()
    {
        StemmerOverrideFilter.Builder builder = new StemmerOverrideFilter.Builder(true);
        Tokenizer tokenizer = KeywordTokenizer("book");
        TokenStream stream = new PorterStemFilter(new StemmerOverrideFilter(tokenizer, builder.Build()));
        AssertTokenStreamContents(stream, new string[] { "book" });
    }

    public virtual void TestRandomRealisticWhiteSpace()
    {
        Dictionary<string, string> map = new Dictionary<string, string>();
        HashSet<string> seen = new HashSet<string>();
        int numTerms = AtLeast(50);
        bool ignoreCase = Random().NextBoolean();
        for (int i = 0; i < numTerms; i++)
        {
            string randomRealisticUnicodeString = TestUtil.RandomRealisticUnicodeString(Random());
            char[] charArray = randomRealisticUnicodeString.ToCharArray();
            StringBuilder subbuilder = new StringBuilder();
            for (int j = 0; j < charArray.Length;)
            {
                int cp = Character.CodePointAt(charArray, j, charArray.Length);
                if (!Character.IsWhiteSpace(cp))
                {
                    subbuilder.AppendCodePoint(cp);
                }

                j += Character.CharCount(cp);
            }

            if (subbuilder.Length > 0)
            {
                string inputValue = subbuilder.ToString();
                // Make sure we don't try to add two inputs that vary only by case:
                string seenInputValue;
                if (ignoreCase)
                {
                    // TODO: can we simply use inputValue.toLowerCase(Locale.ROOT)???
                    char[] buffer = inputValue.ToCharArray();
                    CharacterUtils.ToLowerCase(buffer, 0, buffer.Length);
                    seenInputValue = new string (buffer);
                }
                else
                {
                    seenInputValue = inputValue;
                }

                if (seen.Contains(seenInputValue) == false)
                {
                    seen.Add(seenInputValue);
                    string value = TestUtil.RandomSimpleString(Random());
                    map.Put(inputValue, value.IsEmpty() ? "a" : value);
                }
            }
        }

        if (map.IsEmpty())
        {
            map.Put("booked", "books");
        }

        StemmerOverrideFilter.Builder builder = new StemmerOverrideFilter.Builder(ignoreCase);
        IEnumerable<KeyValuePair<string, string>> entrySet = map.EntrySet();
        StringBuilder input = new StringBuilder();
        IList<string> output = new List<string>();
        foreach (KeyValuePair<string, string> entry in entrySet)
        {
            builder.Add(CharBuffer.Wrap(entry.GetKey()), CharBuffer.Wrap(entry.GetValue()));
            if (Random().NextBoolean() || output.IsEmpty())
            {
                input.Append(entry.GetKey()).Append(" ");
                output.Add(entry.GetValue());
            }
        }

        Tokenizer tokenizer = new WhitespaceTokenizer();
        tokenizer.SetReader(new System.IO.StringReader(input.ToString()));
        TokenStream stream = new PorterStemFilter(new StemmerOverrideFilter(tokenizer, builder.Build()));
        AssertTokenStreamContents(stream, output.ToArray<String[]>());
    }

    public virtual void TestRandomRealisticKeyword()
    {
        Dictionary<string, string> map = new Dictionary<string, string>();
        int numTerms = AtLeast(50);
        for (int i = 0; i < numTerms; i++)
        {
            string randomRealisticUnicodeString = TestUtil.RandomRealisticUnicodeString(Random());
            if (randomRealisticUnicodeString.Length > 0)
            {
                string value = TestUtil.RandomSimpleString(Random());
                map.Put(randomRealisticUnicodeString, value.IsEmpty() ? "a" : value);
            }
        }

        if (map.IsEmpty())
        {
            map.Put("booked", "books");
        }

        // This test might fail if ignoreCase is true since the map might have twice the same key, once
        // lowercased and once uppercased
        StemmerOverrideFilter.Builder builder = new StemmerOverrideFilter.Builder(false);
        IEnumerable<KeyValuePair<string, string>> entrySet = map.EntrySet();
        foreach (KeyValuePair<string, string> entry in entrySet)
        {
            builder.Add(CharBuffer.Wrap(entry.GetKey()), CharBuffer.Wrap(entry.GetValue()));
        }

        StemmerOverrideMap build = builder.Build();
        foreach (KeyValuePair<string, string> entry in entrySet)
        {
            if (Random().NextBoolean())
            {
                Tokenizer tokenizer = new KeywordTokenizer();
                tokenizer.SetReader(new System.IO.StringReader(entry.GetKey()));
                TokenStream stream = new PorterStemFilter(new StemmerOverrideFilter(tokenizer, build));
                AssertTokenStreamContents(stream, new string[] { entry.GetValue() });
            }
        }
    }
}