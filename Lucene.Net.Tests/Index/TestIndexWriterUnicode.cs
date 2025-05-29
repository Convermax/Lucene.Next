using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Index;
public class TestIndexWriterUnicode : LuceneTestCase
{
    internal readonly string[] utf8Data = new string[]
    {
        "ab\udc17cd",
        "ab�cd",
        "\udc17abcd",
        "�abcd",
        "\udc17",
        "�",
        "ab\udc17\udc17cd",
        "ab��cd",
        "\udc17\udc17abcd",
        "��abcd",
        "\udc17\udc17",
        "��",
        "ab\ud917cd",
        "ab�cd",
        "\ud917abcd",
        "�abcd",
        "\ud917",
        "�",
        "ab\ud917\ud917cd",
        "ab��cd",
        "\ud917\ud917abcd",
        "��abcd",
        "\ud917\ud917",
        "��",
        "ab\udc17\ud917cd",
        "ab��cd",
        "\udc17\ud917abcd",
        "��abcd",
        "\udc17\ud917",
        "��",
        "ab\udc17\U00055c17\ud917cd",
        "ab�\U00055c17�cd",
        "\udc17\U00055c17\ud917abcd",
        "�\U00055c17�abcd",
        "\udc17\U00055c17\ud917",
        "�\U00055c17�"
    };
    private int NextInt(int lim)
    {
        return Random().NextInt(lim);
    }

    private int NextInt(int start, int end)
    {
        return start + NextInt(end - start);
    }

    private bool FillUnicode(char[] buffer, char[] expected, int offset, int count)
    {
        int len = offset + count;
        bool hasIllegal = false;
        if (offset > 0 && buffer[offset] >= 0xdc00 && buffer[offset] < 0xe000)
            // Don't start in the middle of a valid surrogate pair
            offset--;
        for (int i = offset; i < len; i++)
        {
            int t = NextInt(6);
            if (0 == t && i < len - 1)
            {
                // Make a surrogate pair
                // High surrogate
                expected[i] = buffer[i++] = (char)(NextInt(0xd800, 0xdc00));
                // Low surrogate
                expected[i] = buffer[i] = (char)(NextInt(0xdc00, 0xe000));
            }
            else if (t <= 1)
                expected[i] = buffer[i] = (char)(NextInt(0x80));
            else if (2 == t)
                expected[i] = buffer[i] = (char)(NextInt(0x80, 0x800));
            else if (3 == t)
                expected[i] = buffer[i] = (char)(NextInt(0x800, 0xd800));
            else if (4 == t)
                expected[i] = buffer[i] = (char)(NextInt(0xe000, 0xffff));
            else if (5 == t && i < len - 1)
            {
                // Illegal unpaired surrogate
                if (NextInt(10) == 7)
                {
                    if (Random().NextBoolean())
                        buffer[i] = (char)(NextInt(0xd800, 0xdc00));
                    else
                        buffer[i] = (char)(NextInt(0xdc00, 0xe000));
                    expected[i++] = 0xfffd;
                    expected[i] = buffer[i] = (char)(NextInt(0x800, 0xd800));
                    hasIllegal = true;
                }
                else
                    expected[i] = buffer[i] = (char)(NextInt(0x800, 0xd800));
            }
            else
            {
                expected[i] = buffer[i] = ' ';
            }
        }

        return hasIllegal;
    }

    // both start & end are inclusive
    private int GetInt(Random r, int start, int end)
    {
        return start + r.NextInt(1 + end - start);
    }

    private string AsUnicodeChar(char c)
    {
        return "U+" + Integer.ToHexString(c);
    }

    private string TermDesc(string s)
    {
        string s0;
        AssertTrue(s.Length() <= 2);
        if (s.Length() == 1)
        {
            s0 = AsUnicodeChar(s.CharAt(0));
        }
        else
        {
            s0 = AsUnicodeChar(s.CharAt(0)) + "," + AsUnicodeChar(s.CharAt(1));
        }

        return s0;
    }

    private void CheckTermsOrder(IndexReader r, HashSet<string> allTerms, bool isTop)
    {
        Org.Apache.Lucene.Index.TermsEnum terms = MultiTerms.GetTerms(r, "f").GetEnumerator();
        BytesRefBuilder last = new BytesRefBuilder();
        HashSet<string> seenTerms = new HashSet();
        while (true)
        {
            BytesRef term = terms.Next();
            if (term == null)
            {
                break;
            }

            AssertTrue(last.Get().CompareTo(term) < 0);
            last.CopyBytes(term);
            string s = term.Utf8ToString();
            AssertTrue("term " + TermDesc(s) + " was not added to index (count=" + allTerms.Count + ")", allTerms.Contains(s));
            seenTerms.Add(s);
        }

        if (isTop)
        {
            AssertTrue(allTerms.Equals(seenTerms));
        }

        // Test seeking:
        IEnumerator<string> it = seenTerms.GetEnumerator();
        while (it.HasNext())
        {
            BytesRef tr = new BytesRef(it.Next());
            AssertEquals("seek failed for term=" + TermDesc(tr.Utf8ToString()), TermsEnum.SeekStatus.FOUND, terms.SeekCeil(tr));
        }
    }

    // LUCENE-510
    public virtual void TestRandomUnicodeStrings()
    {
        char[] buffer = new char[20];
        char[] expected = new char[20];
        CharsRefBuilder utf16 = new CharsRefBuilder();
        int num = AtLeast(10000);
        for (int iter = 0; iter < num; iter++)
        {
            bool hasIllegal = FillUnicode(buffer, expected, 0, 20);
            BytesRef utf8 = new BytesRef(CharBuffer.Wrap(buffer, 0, 20));
            if (!hasIllegal)
            {
                byte[] b = new string (buffer, 0, 20).GetBytes(StandardCharsets.UTF_8);
                AssertEquals(b.Length, utf8.length);
                for (int i = 0; i < b.Length; i++)
                    AssertEquals(b[i], utf8.bytes[i]);
            }

            utf16.CopyUTF8Bytes(utf8.bytes, 0, utf8.length);
            AssertEquals(utf16.Length(), 20);
            for (int i = 0; i < 20; i++)
                AssertEquals(expected[i], utf16.CharAt(i));
        }
    }

    // LUCENE-510
    public virtual void TestAllUnicodeChars()
    {
        CharsRefBuilder utf16 = new CharsRefBuilder();
        char[] chars = new char[2];
        for (int ch = 0; ch < 0x0010FFFF; ch++)
        {
            if (ch == 0xd800)
                // Skip invalid code points
                ch = 0xe000;
            int len = 0;
            if (ch <= 0xffff)
            {
                chars[len++] = (char)(ch);
            }
            else
            {
                chars[len++] = (char)((((ch - 0x0010000) >> 10) + UnicodeUtil.UNI_SUR_HIGH_START));
                chars[len++] = (char)((((ch - 0x0010000) & 0x3FFL) + UnicodeUtil.UNI_SUR_LOW_START));
            }

            BytesRef utf8 = new BytesRef(CharBuffer.Wrap(chars, 0, len));
            string s1 = new string (chars, 0, len);
            string s2 = new string (utf8.bytes, 0, utf8.length, StandardCharsets.UTF_8);
            AssertEquals("codepoint " + ch, s1, s2);
            utf16.CopyUTF8Bytes(utf8.bytes, 0, utf8.length);
            AssertEquals("codepoint " + ch, s1, utf16.ToString());
            byte[] b = s1.GetBytes(StandardCharsets.UTF_8);
            AssertEquals(utf8.length, b.Length);
            for (int j = 0; j < utf8.length; j++)
                AssertEquals(utf8.bytes[j], b[j]);
        }
    }

    public virtual void TestEmbeddedFFFF()
    {
        Org.Apache.Lucene.Store.Directory d = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(d, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("field", "a a\uffffb", Field.Store.NO));
        w.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("field", "a", Field.Store.NO));
        w.AddDocument(doc);
        IndexReader r = DirectoryReader.Open(w);
        AssertEquals(1, r.DocFreq(new Term("field", "a\uffffb")));
        r.Dispose();
        w.Dispose();
        d.Dispose();
    }

    // LUCENE-510
    public virtual void TestInvalidUTF16()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new TestIndexWriter.StringSplitAnalyzer()));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        int count = utf8Data.Length / 2;
        for (int i = 0; i < count; i++)
            doc.Add(NewTextField("f" + i, utf8Data[2 * i], Field.Store.YES));
        w.AddDocument(doc);
        w.Dispose();
        IndexReader ir = DirectoryReader.Open(dir);
        Org.Apache.Lucene.Document.Document doc2 = ir.StoredFields().Document(0);
        for (int i = 0; i < count; i++)
        {
            AssertEquals("field " + i + " was not indexed correctly", 1, ir.DocFreq(new Term("f" + i, utf8Data[2 * i + 1])));
            AssertEquals("field " + i + " is incorrect", utf8Data[2 * i + 1], doc2.GetField("f" + i).StringValue());
        }

        ir.Dispose();
        dir.Dispose();
    }

    // Make sure terms, including ones with surrogate pairs,
    // sort in codepoint sort order by default
    public virtual void TestTermUTF16SortOrder()
    {
        Random rnd = Random();
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(rnd, dir);
        Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
        // Single segment
        Org.Apache.Lucene.Document.Field f = NewStringField("f", "", Field.Store.NO);
        d.Add(f);
        char[] chars = new char[2];
        HashSet<string> allTerms = new HashSet();
        int num = AtLeast(200);
        for (int i = 0; i < num; i++)
        {
            string s;
            if (rnd.NextBoolean())
            {
                // Single char
                if (rnd.NextBoolean())
                {
                    // Above surrogates
                    chars[0] = (char)(GetInt(rnd, 1 + UnicodeUtil.UNI_SUR_LOW_END, 0xffff));
                }
                else
                {
                    // Below surrogates
                    chars[0] = (char)(GetInt(rnd, 0, UnicodeUtil.UNI_SUR_HIGH_START - 1));
                }

                s = new string (chars, 0, 1);
            }
            else
            {
                // Surrogate pair
                chars[0] = (char)(GetInt(rnd, UnicodeUtil.UNI_SUR_HIGH_START, UnicodeUtil.UNI_SUR_HIGH_END));
                AssertTrue(((int)(chars[0])) >= UnicodeUtil.UNI_SUR_HIGH_START && ((int)(chars[0])) <= UnicodeUtil.UNI_SUR_HIGH_END);
                chars[1] = (char)(GetInt(rnd, UnicodeUtil.UNI_SUR_LOW_START, UnicodeUtil.UNI_SUR_LOW_END));
                s = new string (chars, 0, 2);
            }

            allTerms.Add(s);
            f.SetStringValue(s);
            writer.AddDocument(d);
            if ((1 + i) % 42 == 0)
            {
                writer.Commit();
            }
        }

        IndexReader r = writer.GetReader();
        // Test each sub-segment
        foreach (LeafReaderContext ctx in r.Leaves())
        {
            CheckTermsOrder(ctx.Reader(), allTerms, false);
        }

        CheckTermsOrder(r, allTerms, true);
        // Test multi segment
        r.Dispose();
        writer.ForceMerge(1);
        // Test single segment
        r = writer.GetReader();
        CheckTermsOrder(r, allTerms, true);
        r.Dispose();
        writer.Dispose();
        dir.Dispose();
    }
}