using Lucene.Analysis;
using static Lucene.Analysis.Minhash.MinHashFilter;
using Lucene.Analysis.Tokenattributes;
using Lucene.Tests.Analysis;
using Lucene.Util.Automaton;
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

namespace Lucene.Analysis.Minhash;
public class TestMinHashFilter : BaseTokenStreamTestCase
{
    public virtual void TestIntHash()
    {
        LongPair hash = new LongPair();
        MinHashFilter.Murmurhash3_x64_128(MinHashFilter.GetBytes(0), 0, 4, 0, hash);
        AssertEquals(-3485513579396041028L, hash.val1);
        AssertEquals(6383328099726337777L, hash.val2);
    }

    public virtual void TestStringHash()
    {
        LongPair hash = new LongPair();
        byte[] bytes = "woof woof woof woof woof".GetBytes(StandardCharsets.UTF_16LE);
        MinHashFilter.Murmurhash3_x64_128(bytes, 0, bytes.Length, 0, hash);
        AssertEquals(7638079586852243959L, hash.val1);
        AssertEquals(4378804943379391304L, hash.val2);
    }

    public virtual void TestSimpleOrder()
    {
        LongPair hash1 = new LongPair();
        hash1.val1 = 1;
        hash1.val2 = 2;
        LongPair hash2 = new LongPair();
        hash2.val1 = 2;
        hash2.val2 = 1;
        if (Asserts.Enabled && !((hash1.CompareTo(hash2) > 0)))
            throw new InvalidOperationException("(hash1.CompareTo(hash2)>0)");
    }

    public virtual void TestHashOrder()
    {
        AssertTrue(!MinHashFilter.IsLessThanUnsigned(0L, 0L));
        AssertTrue(MinHashFilter.IsLessThanUnsigned(0L, -1L));
        AssertTrue(MinHashFilter.IsLessThanUnsigned(1L, -1L));
        AssertTrue(MinHashFilter.IsLessThanUnsigned(-2L, -1L));
        AssertTrue(MinHashFilter.IsLessThanUnsigned(1L, 2L));
        AssertTrue(MinHashFilter.IsLessThanUnsigned(long.MaxValue, long.MinValue));
        FixedSizeTreeSet<LongPair> minSet = new FixedSizeTreeSet<LongPair>(500);
        HashSet<LongPair> unadded = new HashSet<LongPair>();
        for (int i = 0; i < 100; i++)
        {
            LongPair hash = new LongPair();
            MinHashFilter.Murmurhash3_x64_128(MinHashFilter.GetBytes(i), 0, 4, 0, hash);
            LongPair peek = null;
            if (minSet.Count() > 0)
            {
                peek = minSet.Last();
            }

            if (!minSet.Add(hash))
            {
                unadded.Add(hash);
            }
            else
            {
                if (peek != null)
                {
                    if ((minSet.Count() == 500) && !peek.Equals(minSet.Last()))
                    {
                        unadded.Add(peek);
                    }
                }
            }
        }

        AssertEquals(100, minSet.Count);
        AssertEquals(0, unadded.Count);
    }

    public virtual void TestCollisions()
    {
        HashSet<LongPair> collisionDetection = new HashSet<LongPair>();
        HashSet<LongPair> unadded = new HashSet<LongPair>();
        FixedSizeTreeSet<LongPair> minSet = new FixedSizeTreeSet<LongPair>(500);
        int numElements = TEST_NIGHTLY ? 1000000 : 10000;
        for (int i = 0; i < numElements; i++)
        {
            LongPair hash = new LongPair();
            MinHashFilter.Murmurhash3_x64_128(MinHashFilter.GetBytes(i), 0, 4, 0, hash);
            collisionDetection.Add(hash);
            LongPair peek = null;
            if (minSet.Count() > 0)
            {
                peek = minSet.Last();
            }

            if (!minSet.Add(hash))
            {
                unadded.Add(hash);
            }
            else
            {
                if (peek != null)
                {
                    if ((minSet.Count() == 500) && !peek.Equals(minSet.Last()))
                    {
                        unadded.Add(peek);
                    }
                }
            }
        }

        AssertEquals(numElements, collisionDetection.Count);
        AssertEquals(500, minSet.Count);
        AssertEquals(numElements - 500, unadded.Count);
        LongPair last = null;
        LongPair current = null;
        while ((current = minSet.PollLast()) != null)
        {
            if (last != null)
            {
                AssertTrue(IsLessThan(current, last));
            }

            last = current;
        }
    }

    public virtual void TestHashNotRepeated()
    {
        FixedSizeTreeSet<LongPair> minSet = new FixedSizeTreeSet<LongPair>(500);
        HashSet<LongPair> unadded = new HashSet<LongPair>();
        for (int i = 0; i < 10000; i++)
        {
            LongPair hash = new LongPair();
            MinHashFilter.Murmurhash3_x64_128(MinHashFilter.GetBytes(i), 0, 4, 0, hash);
            LongPair peek = null;
            if (minSet.Count() > 0)
            {
                peek = minSet.Last();
            }

            if (!minSet.Add(hash))
            {
                unadded.Add(hash);
            }
            else
            {
                if (peek != null)
                {
                    if ((minSet.Count() == 500) && !peek.Equals(minSet.Last()))
                    {
                        unadded.Add(peek);
                    }
                }
            }
        }

        AssertEquals(500, minSet.Count);
        LongPair last = null;
        LongPair current = null;
        while ((current = minSet.PollLast()) != null)
        {
            if (last != null)
            {
                AssertTrue(IsLessThan(current, last));
            }

            last = current;
        }
    }

    public virtual void TestMockShingleTokenizer()
    {
        Tokenizer mockShingleTokenizer = CreateMockShingleTokenizer(5, "woof woof woof woof woof" + " " + "woof woof woof woof puff");
        AssertTokenStreamContents(mockShingleTokenizer, new string[] { "woof woof woof woof woof", "woof woof woof woof puff" });
    }

    public virtual void TestTokenStreamSingleInput()
    {
        string[] hashes = new string[]
        {
            "℁팽徭聙↝ꇁ홱杯"
        };
        TokenStream ts = CreateTokenStream(5, "woof woof woof woof woof", 1, 1, 100, false);
        AssertTokenStreamContents(ts, hashes, new int[] { 0 }, new int[] { 24 }, new string[] { MinHashFilter.MIN_HASH_TYPE }, new int[] { 1 }, new int[] { 1 }, 24, 0, null, true, null);
        ts = CreateTokenStream(5, "woof woof woof woof woof", 2, 1, 1, false);
        AssertTokenStreamContents(ts, new string[] { new string (new char[] { (char)0, (char)0, (char)8449, (char)54077, (char)64133, (char)32857, (char)8605, (char)41409 }), new string (new char[] { (char)0, (char)1, (char)16887, (char)58164, (char)39536, (char)14926, (char)6529, (char)17276 }) }, new int[] { 0, 0 }, new int[] { 24, 24 }, new string[] { MinHashFilter.MIN_HASH_TYPE, MinHashFilter.MIN_HASH_TYPE }, new int[] { 1, 0 }, new int[] { 1, 1 }, 24, 0, null, true, null);
    }

    public virtual void TestTokenStream1()
    {
        string[] hashes = new string[]
        {
            "℁팽徭聙↝ꇁ홱杯",
            new string (new char[] { (char)36347, (char)63457, (char)43013, (char)56843, (char)52284, (char)34231, (char)57934, (char)42302 })
        };
        TokenStream ts = CreateTokenStream(5, "woof woof woof woof woof" + " " + "woof woof woof woof puff", 1, 1, 100, false);
        AssertTokenStreamContents(ts, hashes, new int[] { 0, 0 }, new int[] { 49, 49 }, new string[] { MinHashFilter.MIN_HASH_TYPE, MinHashFilter.MIN_HASH_TYPE }, new int[] { 1, 0 }, new int[] { 1, 1 }, 49, 0, null, true, null);
    }

    private List<string> GetTokens(TokenStream ts)
    {
        List<string> tokens = new List<string>();
        ts.Reset();
        while (ts.IncrementToken())
        {
            CharTermAttribute termAttribute = ts.GetAttribute<CharTermAttribute>(typeof(CharTermAttribute));
            string token = new string (termAttribute.Buffer, 0, termAttribute.Length);
            tokens.Add(token);
        }

        ts.End();
        ts.Dispose();
        return tokens;
    }

    public virtual void TestTokenStream2()
    {
        TokenStream ts = CreateTokenStream(5, "woof woof woof woof woof" + " " + "woof woof woof woof puff", 100, 1, 1, false);
        List<string> tokens = GetTokens(ts);
        ts.Dispose();
        AssertEquals(100, tokens.Count);
    }

    public virtual void TestTokenStream3()
    {
        TokenStream ts = CreateTokenStream(5, "woof woof woof woof woof" + " " + "woof woof woof woof puff", 10, 1, 10, false);
        List<string> tokens = GetTokens(ts);
        ts.Dispose();
        AssertEquals(20, tokens.Count);
    }

    public virtual void TestTokenStream4()
    {
        TokenStream ts = CreateTokenStream(5, "woof woof woof woof woof" + " " + "woof woof woof woof puff", 10, 10, 1, false);
        List<string> tokens = GetTokens(ts);
        ts.Dispose();
        AssertEquals(20, tokens.Count);
        ts = CreateTokenStream(5, "woof woof woof woof woof" + " " + "woof woof woof woof puff", 10, 10, 1, true);
        tokens = GetTokens(ts);
        ts.Dispose();
        AssertEquals(100, tokens.Count);
    }

    public virtual void TestTokenStream5()
    {
        TokenStream ts = CreateTokenStream(5, "woof woof woof woof woof" + " " + "woof woof woof woof puff", 1, 100, 1, false);
        List<string> tokens = GetTokens(ts);
        ts.Dispose();
        AssertEquals(2, tokens.Count);
        ts = CreateTokenStream(5, "woof woof woof woof woof" + " " + "woof woof woof woof puff", 1, 100, 1, true);
        tokens = GetTokens(ts);
        ts.Dispose();
        AssertEquals(100, tokens.Count);
        HashSet<string> set = new HashSet<string>(tokens);
        AssertEquals(2, set.Count);
        bool rolled = false;
        string first = null;
        string last = null;
        foreach (string current in tokens)
        {
            if (first == null)
            {
                first = current;
            }

            if (last != null)
            {
                if (!rolled)
                {
                    if (current.CompareTo(last) >= 0)
                    {
                    }
                    else if (current.Equals(first))
                    {
                        rolled = true;
                    }
                    else
                    {
                        Fail("Incorrect hash order");
                    }
                }
                else
                {
                    if (!current.Equals(first))
                    {
                        Fail("Incorrect hash order");
                    }
                }
            }

            last = current;
        }
    }

    public static TokenStream CreateTokenStream(int shingleSize, string shingles, int hashCount, int bucketCount, int hashSetSize, bool withRotation)
    {
        Tokenizer tokenizer = CreateMockShingleTokenizer(shingleSize, shingles);
        Dictionary<string, string> lshffargs = new Dictionary<string, string>();
        lshffargs.Put("hashCount", "" + hashCount);
        lshffargs.Put("bucketCount", "" + bucketCount);
        lshffargs.Put("hashSetSize", "" + hashSetSize);
        lshffargs.Put("withRotation", "" + withRotation);
        MinHashFilterFactory lshff = new MinHashFilterFactory(lshffargs);
        return lshff.Create(tokenizer);
    }

    private static Tokenizer CreateMockShingleTokenizer(int shingleSize, string shingles)
    {
        MockTokenizer tokenizer = new MockTokenizer(new CharacterRunAutomaton(Operations.Determinize(new RegExp("[^ \t\r\n]+([ \t\r\n]+[^ \t\r\n]+){" + (shingleSize - 1) + "}").ToAutomaton(), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT)), true);
        tokenizer.SetEnableChecks(true);
        if (shingles != null)
        {
            tokenizer.SetReader(new System.IO.StringReader(shingles));
        }

        return tokenizer;
    }

    private bool IsLessThan(LongPair hash1, LongPair hash2)
    {
        return MinHashFilter.IsLessThanUnsigned(hash1.val2, hash2.val2) || hash1.val2 == hash2.val2 && (MinHashFilter.IsLessThanUnsigned(hash1.val1, hash2.val1));
    }
}
