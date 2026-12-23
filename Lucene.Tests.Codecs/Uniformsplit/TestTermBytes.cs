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

namespace Lucene.Codecs.Uniformsplit;
public class TestTermBytes : LuceneTestCase
{
    public virtual void TestMDPA()
    {
        ValidateExpectedMDP(new string[][] { new[] { "aa", "a" }, new[] { "abbreviator", "ab" }, new[] { "abidingly", "abi" }, new[] { "aboiteaus", "abo" }, new[] { "abranchiates", "abr" }, new[] { "absentminded", "abs" } });
    }

    public virtual void TestIncrementalA()
    {
        ValidateExpectedSuffix(new string[][] { new[] { "aa", "0aa" }, new[] { "abbreviator", "1bbreviator" }, new[] { "abidingly", "2idingly" }, new[] { "aboiteaus", "2oiteaus" }, new[] { "abranchiates", "2ranchiates" }, new[] { "absentminded", "2sentminded" }, new[] { "rodriguez", "0rodriguez" }, new[] { "romero", "2mero" } });
    }

    public virtual void TestMDPMIX2()
    {
        ValidateExpectedMDP(new string[][] { new[] { "abaco", "a" }, new[] { "amigo", "am" }, new[] { "bloom", "b" }, new[] { "break", "br" }, new[] { "can", "c" }, new[] { "car", "car" }, new[] { "carmagedon", "carm" }, new[] { "danger", "d" }, new[] { "lala", "l" }, new[] { "literature", "li" }, new[] { "lucene", "lu" }, new[] { "nature", "n" }, new[] { "naval", "nav" }, new[] { "rico", "r" }, new[] { "weird", "w" }, new[] { "zoo", "z" } });
    }

    public virtual void TestMDP()
    {
        ValidateExpectedMDP(new string[][] { new[] { "abaco", "a" }, new[] { "amigo", "am" }, new[] { "arco", "ar" }, new[] { "bloom", "b" }, new[] { "frien", "f" }, new[] { "frienchies", "frienc" }, new[] { "friend", "friend" }, new[] { "friendalan", "frienda" }, new[] { "friende", "friende" } });
    }

    public virtual void TestIncremental()
    {
        ValidateExpectedSuffix(new string[][] { new[] { "abaco", "0abaco" }, new[] { "amigo", "1migo" }, new[] { "arco", "1rco" }, new[] { "bloom", "0bloom" }, new[] { "frien", "0frien" }, new[] { "frienchies", "5chies" }, new[] { "friend", "5d" }, new[] { "friendalan", "6alan" }, new[] { "friende", "6e" } });
    }

    public virtual void TestIncrementalSimple()
    {
        ValidateExpectedSuffix(new string[][] { new[] { "abaco", "0abaco" }, new[] { "rodriguez", "0rodriguez" }, new[] { "roma", "2ma" }, new[] { "romero", "3ero" } });
    }

    public virtual void TestMDPSimple()
    {
        ValidateExpectedMDP(new string[][] { new[] { "abaco", "a" }, new[] { "rodriguez", "r" }, new[] { "romero", "rom" } });
    }

    public virtual void TestMDPMIX()
    {
        ValidateExpectedMDP(new string[][] { new[] { "aaab", "a" }, new[] { "arco", "ar" }, new[] { "busqueda", "b" }, new[] { "trabajo", "t" }, new[] { "zufix", "z" }, new[] { "zzfix", "zz" } });
    }

    private void ValidateExpectedSuffix(string[][] vocab)
    {
        Dictionary<string, string> vocabMap = ToMap(vocab);
        ValidateExpectedSuffix(vocabMap);
        ValidateIncrementalDecoding(vocabMap);
    }

    private void ValidateExpectedSuffix(Dictionary<string, string> vocab)
    {
        IList<BytesRef> src = vocab.KeySet().Stream().Sorted().Map(v=> new BytesRef(v)).ToList();
        IList<TermBytes> output = CompressPrefixes(src);
        ValidateMapList(vocab, src.Stream().Map(v=>v.Utf8ToString()).ToList(), output.Stream().Map(((e) => e.GetSuffixOffset() + CreateSuffixBytes(e).Utf8ToString())).ToList());
    }

    private BytesRef CreateSuffixBytes(TermBytes termBytes)
    {
        return new BytesRef(termBytes.GetTerm().bytes, termBytes.GetSuffixOffset(), termBytes.GetSuffixLength());
    }

    private void ValidateExpectedMDP(string[][] vocab)
    {
        Dictionary<string, string> vocabMap = ToMap(vocab);
        ValidateExpectedMDP(vocabMap);
        ValidateIncrementalDecoding(vocabMap);
    }

    private void ValidateExpectedMDP(Dictionary<string, string> vocab)
    {
        IList<BytesRef> src = vocab.KeySet().Stream().Sorted().Map(v=>new BytesRef(v)).ToList();
        IList<TermBytes> output = CompressPrefixes(src);
        ValidateMapList(vocab, src.Stream().Map(v=>v.Utf8ToString()).ToList(), output.Stream().Map(((e) => new BytesRef(e.GetTerm().bytes, 0, e.GetMdpLength()).Utf8ToString())).ToList());
    }

    private void ValidateIncrementalDecoding(Dictionary<string, string> vocab)
    {
        BytesRef previous = new BytesRef(80);
        IList<BytesRef> src = vocab.KeySet().Stream().Sorted().Map(v=>new BytesRef(v)).ToList();
        IList<TermBytes> output = CompressPrefixes(src);
        for (int i = 0; i < src.Count; i++)
        {
            CopyBytes(BytesRef.DeepCopyOf(CreateSuffixBytes(output[i])), previous, output[i].GetSuffixOffset());
            AssertEquals("Error in line " + i, src[i].Utf8ToString(), previous.Utf8ToString());
        }
    }

    private void ValidateMapList(Dictionary<string, string> expectedMap, IList<string> src, IList<string> result)
    {
        for (int i = 0; i < src.Count; i++)
        {
            AssertEquals("Error in line " + i, expectedMap[src[i]], result[i]);
        }
    }

    private static IList<TermBytes> CompressPrefixes(IList<BytesRef> vocab)
    {
        IList<TermBytes> termBytes = new List<TermBytes>(vocab.Count);
        BytesRef last = null;
        TermBytes term;
        int mdp;
        foreach (BytesRef current in vocab)
        {
            mdp = TermBytes.ComputeMdpLength(last, current);
            term = new TermBytes(mdp, current);
            termBytes.Add(term);
            last = current;
        }

        return termBytes;
    }

    private static void CopyBytes(BytesRef source, BytesRef target, int targetOffset)
    {
        if (Asserts.Enabled && !(target.offset == 0))
            throw new InvalidOperationException("target.offset==0");
        if (Asserts.Enabled && !(source.offset == 0))
            throw new InvalidOperationException("source.offset==0");
        int newLength = targetOffset + source.length;
        if (newLength > target.bytes.Length)
        {
            byte[] copy = new byte[newLength];
            Array.Copy(target.bytes, 0, copy, 0, targetOffset);
            target.bytes = copy;
        }

        target.length = newLength;
        Array.Copy(source.bytes, 0, target.bytes, targetOffset, source.length);
    }

    private static Dictionary<string, string> ToMap(string[][] src)
    {
        if (Asserts.Enabled && !(src.Length > 0))
            throw new InvalidOperationException("insert at least one row");
        if (Asserts.Enabled && !(src[0].Length == 2))
            throw new InvalidOperationException("two columns are mandatory");
        return DummyArrays.Stream(src).Collect(Collectors.ToMap<string[], string, string>(((kv) => kv[0]), ((kv) => kv[1])));
    }
}