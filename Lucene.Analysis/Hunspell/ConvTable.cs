using Lucene.Util;
using Lucene.Util.Fst;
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
internal class ConvTable
{
    private readonly FST<CharsRef> fst;
    private readonly FixedBitSet firstCharHashes;
    private readonly FixedBitSet lastCharHashes;
    private readonly int mod;
    internal ConvTable(TreeMap<string, string> mappings)
    {
        mod = Math.Max(4096, Integer.HighestOneBit(mappings.Count) << 1);
        firstCharHashes = new FixedBitSet(mod);
        lastCharHashes = new FixedBitSet(mod);
        try
        {
            Outputs<CharsRef> outputs = CharSequenceOutputs.GetSingleton();
            FSTCompiler<CharsRef> fstCompiler = new FSTCompiler.Builder<CharsRef>(FST.INPUT_TYPE.BYTE2, outputs).Build();
            IntsRefBuilder scratchInts = new IntsRefBuilder();
            foreach (KeyValuePair<string, string> entry in mappings.EntrySet())
            {
                string key = entry.GetKey();
                if (Asserts.Enabled && !(key.Length > 0))
                    throw new InvalidOperationException("key.Length()>0");
                firstCharHashes.Set(key.CharAt(0) % mod);
                lastCharHashes.Set(key.CharAt(key.Length - 1) % mod);
                Lucene.Util.Fst.Util.ToUTF16(key, scratchInts);
                fstCompiler.Add(scratchInts.Get(), new CharsRef(entry.GetValue()));
            }

            fst = FST.FromFSTReader(fstCompiler.Compile(), fstCompiler.GetFSTReader());
        }
        catch (System.IO.IOException bogus)
        {
            throw new Exception(nameof(IOException), bogus);
        }
    }

    internal virtual void ApplyMappings(StringBuilder sb)
    {
        FST.BytesReader bytesReader = null;
        FST.Arc<CharsRef> firstArc = null;
        FST.Arc<CharsRef> arc = null;
        int longestMatch;
        CharsRef longestOutput;
        for (int i = 0; i < sb.Length; i++)
        {
            if (!MightReplaceChar(sb.CharAt(i)))
            {
                continue;
            }

            if (firstArc == null)
            {
                firstArc = fst.GetFirstArc(new FST.Arc<CharsRef>());
                bytesReader = fst.GetBytesReader();
                arc = new FST.Arc<CharsRef>();
            }

            arc.CopyFrom(firstArc);
            CharsRef output = fst.outputs.GetNoOutput();
            longestMatch = -1;
            longestOutput = null;
            for (int j = i; j < sb.Length; j++)
            {
                char ch = sb.CharAt(j);
                try
                {
                    if (fst.FindTargetArc(ch, arc, arc, bytesReader) == null)
                    {
                        break;
                    }

                    output = fst.outputs.Add(output, arc.Output());
                }
                catch (System.IO.IOException bogus)
                {
                    throw new Exception(nameof(IOException), bogus);
                }

                if (arc.IsFinal())
                {
                    longestOutput = fst.outputs.Add(output, arc.NextFinalOutput());
                    longestMatch = j;
                }
            }

            if (longestMatch >= 0)
            {
                sb.Delete(i, longestMatch + 1 - i);
                sb.Insert(i, longestOutput);
                i += (longestOutput.length - 1);
            }
        }
    }

    internal virtual bool MightReplaceChar(char c)
    {
        return firstCharHashes[c % mod];
    }

    internal virtual bool MightEndKey(char c)
    {
        return lastCharHashes[c % mod];
    }
}