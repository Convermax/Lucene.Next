using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Internal.Hppc;
using Lucene.Store;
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

namespace Lucene.Analysis.Synonym;
public class SynonymMap
{
    /// <summary>
    /// for multiword support, you must separate words with this separator
    /// </summary>
    public static readonly char WORD_SEPARATOR = (char)0;
    /// <summary>
    /// map&lt;input word, list&lt;ord&gt; &gt;
    /// </summary>
    public readonly FST<BytesRef> fst;
    /// <summary>
    /// map&lt;ord, outputword&gt;
    /// </summary>
    public readonly BytesRefHash words;
    /// <summary>
    /// maxHorizontalContext: maximum context we need on the tokenstream
    /// </summary>
    public readonly int maxHorizontalContext;
    public SynonymMap(FST<BytesRef> fst, BytesRefHash words, int maxHorizontalContext)
    {
        this.fst = fst;
        this.words = words;
        this.maxHorizontalContext = maxHorizontalContext;
    }

    /// <summary>
    /// Builds an FSTSynonymMap.
    /// 
    /// <p>Call add() until you have added all the mappings, then call build() to get an FSTSynonymMap
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public class Builder
    {
        private readonly Dictionary<CharsRef, MapEntry> workingSet = new Dictionary<CharsRef, MapEntry>();
        private readonly BytesRefHash words = new BytesRefHash();
        private readonly BytesRefBuilder utf8Scratch = new BytesRefBuilder();
        private int maxHorizontalContext;
        private readonly bool dedup;
        /// <summary>
        /// Default constructor, passes {@code dedup=true}.
        /// </summary>
        public Builder() : this(true)
        {
        }

        /// <summary>
        /// If dedup is true then identical rules (same input, same output) will be added only once.
        /// </summary>
        public Builder(bool dedup)
        {
            this.dedup = dedup;
        }

        private class MapEntry
        {
            internal bool includeOrig;
            // we could sort for better sharing ultimately, but it could confuse people
            internal IntArrayList ords = new IntArrayList();
        }

        /// <summary>
        /// Sugar: just joins the provided terms with {@link SynonymMap#WORD_SEPARATOR}. reuse and its
        /// chars must not be null.
        /// </summary>
        public static CharsRef Join(string[] words, CharsRefBuilder reuse)
        {
            int upto = 0;
            char[] buffer = reuse.Chars();
            foreach (string word in words)
            {
                int wordLen = word.Length;
                // Add 1 for WORD_SEPARATOR
                int needed = (0 == upto ? wordLen : 1 + upto + wordLen);
                if (needed > buffer.Length)
                {
                    reuse.Grow(needed);
                    buffer = reuse.Chars();
                }

                if (upto > 0)
                {
                    buffer[upto++] = SynonymMap.WORD_SEPARATOR;
                }

                word.GetChars(0, wordLen, buffer, upto);
                upto += wordLen;
            }

            reuse.SetLength(upto);
            return reuse.Get();
        }

        /// <summary>
        /// only used for asserting!
        /// </summary>
        private bool HasHoles(CharsRef chars)
        {
            int end = chars.offset + chars.length;
            for (int idx = chars.offset + 1; idx < end; idx++)
            {
                if (chars.chars[idx] == SynonymMap.WORD_SEPARATOR && chars.chars[idx - 1] == SynonymMap.WORD_SEPARATOR)
                {
                    return true;
                }
            }

            if (chars.chars[chars.offset] == '\0')
            {
                return true;
            }

            if (chars.chars[chars.offset + chars.length - 1] == '\0')
            {
                return true;
            }

            return false;
        }

        // NOTE: while it's tempting to make this public, since
        // caller's parser likely knows the
        // numInput/numOutputWords, sneaky exceptions, much later
        // on, will result if these values are wrong; so we always
        // recompute ourselves to be safe:
        private void Add(CharsRef input, int numInputWords, CharsRef output, int numOutputWords, bool includeOrig)
        {
            // first convert to UTF-8
            if (numInputWords <= 0)
            {
                throw new ArgumentException("numInputWords must be > 0 (got " + numInputWords + ")");
            }

            if (input.length <= 0)
            {
                throw new ArgumentException("input.length must be > 0 (got " + input.length + ")");
            }

            if (numOutputWords <= 0)
            {
                throw new ArgumentException("numOutputWords must be > 0 (got " + numOutputWords + ")");
            }

            if (output.length <= 0)
            {
                throw new ArgumentException("output.length must be > 0 (got " + output.length + ")");
            }

            if (Asserts.Enabled && !(!HasHoles(input)))
                throw new InvalidOperationException("input has holes: " + input);
            if (Asserts.Enabled && !(!HasHoles(output)))
                throw new InvalidOperationException("output has holes: " + output);
            // System.out.println("fmap.add input=" + input + " numInputWords=" + numInputWords + "
            // output=" + output + " numOutputWords=" + numOutputWords);
            utf8Scratch.CopyChars(output.chars, output.offset, output.length);
            // lookup in hash
            int ord = words.Add(utf8Scratch.Get());
            if (ord < 0)
            {
                // already exists in our hash
                ord = (-ord) - 1; // System.out.println("  output=" + output + " old ord=" + ord);
            }
            else
            {
            }

            MapEntry? e = workingSet.GetValueOrDefaultNullable(input);
            if (e == null)
            {
                e = new MapEntry();
                workingSet.Put(CharsRef.DeepCopyOf(input), e); // make a copy, since we will keep around in our map
            }

            e.ords.Add(ord);
            e.includeOrig |= includeOrig;
            maxHorizontalContext = Math.Max(maxHorizontalContext, numInputWords);
            maxHorizontalContext = Math.Max(maxHorizontalContext, numOutputWords);
        }

        /// <summary>
        /// Compares by Unicode code point, which matches the UTF-8 byte order the FST requires.
        /// </summary>
        internal static int CompareCodePoints(CharsRef a, CharsRef b)
        {
            int aEnd = a.offset + a.length;
            int bEnd = b.offset + b.length;
            int i = a.offset;
            int j = b.offset;
            while (i < aEnd && j < bEnd)
            {
                int aCp = Character.CodePointAt(a.chars, i, aEnd);
                int bCp = Character.CodePointAt(b.chars, j, bEnd);
                if (aCp != bCp)
                {
                    return aCp.CompareTo(bCp);
                }

                i += Character.CharCount(aCp);
                j += Character.CharCount(bCp);
            }

            return (aEnd - i).CompareTo(bEnd - j);
        }

        private int CountWords(CharsRef chars)
        {
            int wordCount = 1;
            int upto = chars.offset;
            int limit = chars.offset + chars.length;
            while (upto < limit)
            {
                if (chars.chars[upto++] == SynonymMap.WORD_SEPARATOR)
                {
                    wordCount++;
                }
            }

            return wordCount;
        }

        /// <summary>
        /// Add a phrase-&gt;phrase synonym mapping. Phrases are character sequences where words are
        /// separated with character zero (U+0000). Empty words (two U+0000s in a row) are not allowed in
        /// the input nor the output!
        /// </summary>
        /// <param name = "input">input phrase</param>
        /// <param name = "output">output phrase</param>
        /// <param name = "includeOrig">true if the original should be included</param>
        public virtual void Add(CharsRef input, CharsRef output, bool includeOrig)
        {
            Add(input, CountWords(input), output, CountWords(output), includeOrig);
        }

        /// <summary>
        /// Builds an {@link SynonymMap} and returns it.
        /// </summary>
        public virtual SynonymMap Build()
        {
            ByteSequenceOutputs outputs = ByteSequenceOutputs.GetSingleton();
            // TODO: are we using the best sharing options?
            FSTCompiler<BytesRef> fstCompiler = new FSTCompiler.Builder<BytesRef>(FST.INPUT_TYPE.BYTE4, outputs).Build();
            BytesRefBuilder scratch = new BytesRefBuilder();
            ByteArrayDataOutput scratchOutput = new ByteArrayDataOutput();
            IntHashSet dedupSet;
            if (dedup)
            {
                dedupSet = new IntHashSet();
            }
            else
            {
                dedupSet = null;
            }

            byte[] spare = new byte[5];
            ISet<CharsRef> keys = workingSet.KeySet();
            CharsRef[] sortedKeys = keys.ToArray();
            DummyArrays.Sort(sortedKeys, Comparer<CharsRef>.Create(SynonymMap.Builder.CompareCodePoints));
            IntsRefBuilder scratchIntsRef = new IntsRefBuilder();
            // System.out.println("fmap.build");
            for (int keyIdx = 0; keyIdx < sortedKeys.Length; keyIdx++)
            {
                CharsRef input = sortedKeys[keyIdx];
                MapEntry output = workingSet[input];
                int numEntries = output.ords.Count();
                // output size, assume the worst case
                // numEntries + one ord for each entry
                int estimatedSize = 5 + numEntries * 5;
                scratch.Grow(estimatedSize);
                scratchOutput.Reset(scratch.Bytes());
                // now write our output data:
                int count = 0;
                for (int i = 0; i < numEntries; i++)
                {
                    if (dedupSet != null)
                    {
                        int ent = output.ords[i];
                        if (dedupSet.Contains(ent))
                        {
                            continue;
                        }

                        dedupSet.Add(ent);
                    }

                    scratchOutput.WriteVInt(output.ords[i]);
                    count++;
                }

                int pos = scratchOutput.GetPosition();
                scratchOutput.WriteVInt(count << 1 | (output.includeOrig ? 0 : 1));
                int pos2 = scratchOutput.GetPosition();
                int vIntLen = pos2 - pos;
                // Move the count + includeOrig to the front of the byte[]:
                Array.Copy(scratch.Bytes(), pos, spare, 0, vIntLen);
                Array.Copy(scratch.Bytes(), 0, scratch.Bytes(), vIntLen, pos);
                Array.Copy(spare, 0, scratch.Bytes(), 0, vIntLen);
                if (dedupSet != null)
                {
                    dedupSet.Clear();
                }

                scratch.SetLength(scratchOutput.GetPosition());
                // System.out.println("  add input=" + input + " output=" + scratch + " offset=" +
                // scratch.offset + " length=" + scratch.length + " count=" + count);
                fstCompiler.Add(Lucene.Util.Fst.Util.ToUTF32(input, scratchIntsRef), scratch.ToBytesRef());
            }

            FST<BytesRef> fst = FST.FromFSTReader(fstCompiler.Compile(), fstCompiler.GetFSTReader());
            return new SynonymMap(fst, words, maxHorizontalContext);
        }
    }

    /// <summary>
    /// Abstraction for parsing synonym files.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public abstract class Parser : Builder
    {
        private readonly Analyzer analyzer;
        public Parser(bool dedup, Analyzer analyzer) : base(dedup)
        {
            this.analyzer = analyzer;
        }

        /// <summary>
        /// Parse the given input, adding synonyms to the inherited {@link Builder}.
        /// </summary>
        /// <param name = "in">The input to parse</param>
        public abstract void Parse(System.IO.TextReader @in);
        /// <summary>
        /// Sugar: analyzes the text with the analyzer and separates by {@link
        /// SynonymMap#WORD_SEPARATOR}. reuse and its chars must not be null.
        /// </summary>
        public virtual CharsRef Analyze(string text, CharsRefBuilder reuse)
        {
            TokenStream ts = analyzer.TokenStream("", text);
            try
            {
                CharTermAttribute termAtt = ts.AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
                PositionIncrementAttribute posIncAtt = ts.AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
                ts.Reset();
                reuse.Clear();
                while (ts.IncrementToken())
                {
                    int length = termAtt.Length;
                    if (length == 0)
                    {
                        throw new ArgumentException("term: " + text + " analyzed to a zero-length token");
                    }

                    if (posIncAtt.GetPositionIncrement() != 1)
                    {
                        throw new ArgumentException("term: " + text + " analyzed to a token (" + termAtt + ") with position increment != 1 (got: " + posIncAtt.GetPositionIncrement() + ")");
                    }

                    reuse.Grow(reuse.Length() + length + 1);
                    /* current + word + separator */
                    int end = reuse.Length();
                    if (reuse.Length() > 0)
                    {
                        reuse.SetCharAt(end++, SynonymMap.WORD_SEPARATOR);
                        reuse.SetLength(reuse.Length() + 1);
                    }

                    Array.Copy(termAtt.Buffer, 0, reuse.Chars(), end, length);
                    reuse.SetLength(reuse.Length() + length);
                }

                ts.End();
            }
            catch (Exception t)
            {
                IOUtils.CloseWhileSuppressingExceptions(t, ts);
                throw;
            }

            ts.Dispose();

            if (reuse.Length() == 0)
            {
                throw new ArgumentException("term: " + text + " was completely eliminated by analyzer");
            }

            return reuse.Get();
        }
    }
}
