using System.Text;
using Lucene.Util;
using Lucene.Util.Fst;

namespace Lucene.Analysis.Hunspell;

/// <summary>
/// ICONV or OCONV replacement table
/// </summary>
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
        catch (IOException bogus)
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
                catch (IOException bogus)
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

    /// <summary>
    /// Text changed by <see cref="ApplyMappings"/> contains a whole key, so it contains a char for which
    /// this returns true. Keys often start with a common letter (e.g. a letter followed by a combining
    /// accent), so their last char is a much more selective filter than <see cref="MightReplaceChar"/>.
    /// </summary>
    internal virtual bool MightEndKey(char c)
    {
        return lastCharHashes[c % mod];
    }
}
