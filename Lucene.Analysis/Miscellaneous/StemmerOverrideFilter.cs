using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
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

namespace Lucene.Analysis.Miscellaneous;
public sealed class StemmerOverrideFilter : TokenFilter
{
    private readonly StemmerOverrideMap stemmerOverrideMap;
    private readonly CharTermAttribute termAtt;
    private readonly KeywordAttribute keywordAtt;
    private readonly FST.BytesReader fstReader;
    private readonly FST.Arc<BytesRef> scratchArc = new FST.Arc<BytesRef>();
    private char[] spare = new char[0];
    /// <summary>
    /// Create a new StemmerOverrideFilter, performing dictionary-based stemming with the provided
    /// <code>dictionary</code>.
    /// 
    /// <p>Any dictionary-stemmed terms will be marked with {@link KeywordAttribute} so that they will
    /// not be stemmed with stemmers down the chain.
    /// </summary>
    public StemmerOverrideFilter(TokenStream input, StemmerOverrideMap stemmerOverrideMap) : base(input)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        keywordAtt = AddAttribute<KeywordAttribute>(typeof(KeywordAttribute));
        this.stemmerOverrideMap = stemmerOverrideMap;
        fstReader = stemmerOverrideMap.GetBytesReader();
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            if (fstReader == null)
            {
                // No overrides
                return true;
            }

            if (!keywordAtt.IsKeyword())
            {
                // don't muck with already-keyworded terms
                BytesRef stem = stemmerOverrideMap.Get(termAtt.Buffer, termAtt.Length, scratchArc, fstReader);
                if (stem != null)
                {
                    spare = ArrayUtil.Grow(termAtt.Buffer, stem.length);
                    int length = UnicodeUtil.UTF8toUTF16(stem, spare);
                    if (spare != termAtt.Buffer)
                    {
                        termAtt.CopyBuffer(spare, 0, length);
                    }
                    else
                    {
                        termAtt.SetLength(length);
                    }

                    keywordAtt.SetKeyword(true);
                }
            }

            return true;
        }
        else
        {
            return false;
        }
    }

    /// <summary>
    /// A read-only 4-byte FST backed map that allows fast case-insensitive key value lookups for
    /// {@link StemmerOverrideFilter}
    /// </summary>
     // TODO maybe we can generalize this and reuse this map somehow?
    public sealed class StemmerOverrideMap
    {
        private readonly FST<BytesRef> fst;
        private readonly bool ignoreCase;
        /// <summary>
        /// Creates a new {@link StemmerOverrideMap}
        /// </summary>
        /// <param name = "fst">the fst to lookup the overrides</param>
        /// <param name = "ignoreCase">if the keys case should be ignored</param>
        public StemmerOverrideMap(FST<BytesRef> fst, bool ignoreCase)
        {
            this.fst = fst;
            this.ignoreCase = ignoreCase;
        }

        /// <summary>
        /// Returns a {@link BytesReader} to pass to the {@link #get(char[], int, FST.Arc,
        /// FST.BytesReader)} method.
        /// </summary>
        public FST.BytesReader GetBytesReader()
        {
            if (fst == null)
            {
                return null;
            }
            else
            {
                return fst.GetBytesReader();
            }
        }

        /// <summary>
        /// Returns the value mapped to the given key or <code>null</code> if the key is not in the FST
        /// dictionary.
        /// </summary>
        public BytesRef Get(char[] buffer, int bufferLen, FST.Arc<BytesRef> scratchArc, FST.BytesReader fstReader)
        {
            BytesRef pendingOutput = fst.outputs.GetNoOutput();
            BytesRef matchOutput = null;
            int bufUpto = 0;
            fst.GetFirstArc(scratchArc);
            while (bufUpto < bufferLen)
            {
                int codePoint = Character.CodePointAt(buffer, bufUpto, bufferLen);
                if (fst.FindTargetArc(ignoreCase ? CharUtils.ToLower(codePoint) : codePoint, scratchArc, scratchArc, fstReader) == null)
                {
                    return null;
                }

                pendingOutput = fst.outputs.Add(pendingOutput, scratchArc.Output());
                bufUpto += Character.CharCount(codePoint);
            }

            if (scratchArc.IsFinal())
            {
                matchOutput = fst.outputs.Add(pendingOutput, scratchArc.NextFinalOutput());
            }

            return matchOutput;
        }
    }

    /// <summary>
    /// This builder builds an {@link FST} for the {@link StemmerOverrideFilter}
    /// </summary>
    public class Builder
    {
        private readonly BytesRefHash hash = new BytesRefHash();
        private readonly BytesRefBuilder spare = new BytesRefBuilder();
        private readonly List<ICharSequence> outputValues = new List<ICharSequence>();
        private readonly bool ignoreCase;
        private readonly CharsRefBuilder charsSpare = new CharsRefBuilder();
        /// <summary>
        /// Creates a new {@link Builder} with ignoreCase set to <code>false</code>
        /// </summary>
        public Builder() : this(false)
        {
        }

        /// <summary>
        /// Creates a new {@link Builder}
        /// </summary>
        /// <param name = "ignoreCase">if the input case should be ignored.</param>
        public Builder(bool ignoreCase)
        {
            this.ignoreCase = ignoreCase;
        }

        /// <summary>
        /// Adds an input string and its stemmer override output to this builder.
        /// </summary>
        /// <param name = "input">the input char sequence</param>
        /// <param name = "output">the stemmer override output char sequence</param>
        /// <returns><code>false</code> iff the input has already been added to this builder otherwise
        ///     <code>true</code>.</returns>
        public virtual bool Add(ICharSequence input, ICharSequence output)
        {
            int length = input.Length;
            if (ignoreCase)
            {
                // convert on the fly to lowercase
                charsSpare.Grow(length);
                char[] buffer = charsSpare.Chars();
                for (int i = 0; i < length;)
                {
                    i += Character.ToChars(CharUtils.ToLower(Character.CodePointAt(input, i)), buffer, i);
                }

                spare.CopyChars(buffer, 0, length);
            }
            else
            {
                spare.CopyChars(input, 0, length);
            }

            if (hash.Add(spare.Get()) >= 0)
            {
                outputValues.Add(output);
                return true;
            }

            return false;
        }
        
        /// <summary>
        /// Returns an {@link StemmerOverrideMap} to be used with the {@link StemmerOverrideFilter}
        /// </summary>
        /// <returns>an {@link StemmerOverrideMap} to be used with the {@link StemmerOverrideFilter}</returns>
        /// <exception cref = "IOException">if an {@link IOException} occurs;</exception>
        public virtual StemmerOverrideMap Build()
        {
            ByteSequenceOutputs outputs = ByteSequenceOutputs.GetSingleton();
            FSTCompiler<BytesRef> fstCompiler = new FSTCompiler.Builder<BytesRef>(FST.INPUT_TYPE.BYTE4, outputs).Build();
            int[] sort = hash.Sort();
            IntsRefBuilder intsSpare = new IntsRefBuilder();
            int size = hash.Size();
            BytesRef spare = new BytesRef();
            for (int i = 0; i < size; i++)
            {
                int id = sort[i];
                BytesRef bytesRef = hash.Get(id, spare);
                intsSpare.CopyUTF8Bytes(bytesRef);
                fstCompiler.Add(intsSpare.Get(), new BytesRef(outputValues[id].ToString()));
            }

            return new StemmerOverrideMap(FST.FromFSTReader(fstCompiler.Compile(), fstCompiler.GetFSTReader()), ignoreCase);
        }
    }
}
