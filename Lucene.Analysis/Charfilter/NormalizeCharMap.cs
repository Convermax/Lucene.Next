using Lucene.Internal.Hppc;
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

namespace Lucene.Analysis.Charfilter;
public class NormalizeCharMap
{
    internal readonly FST<CharsRef> map;
    internal readonly CharObjectHashMap<FST.Arc<CharsRef>> cachedRootArcs = new CharObjectHashMap<FST.Arc<CharsRef>>();
    // Use the builder to create:
    private NormalizeCharMap(FST<CharsRef> map)
    {
        this.map = map;
        if (map != null)
        {
            try
            {
                // Pre-cache root arcs:
                FST.Arc<CharsRef> scratchArc = new FST.Arc<CharsRef>();
                FST.BytesReader fstReader = map.GetBytesReader();
                map.GetFirstArc(scratchArc);
                if (FST.TargetHasArcs(scratchArc))
                {
                    map.ReadFirstRealTargetArc(scratchArc.Target(), scratchArc, fstReader);
                    while (true)
                    {
                        if (Asserts.Enabled && !(scratchArc.Label() != FST.END_LABEL))
                            throw new InvalidOperationException("scratchArc.Label()!=FST.END_LABEL");
                        cachedRootArcs.Put((char)(scratchArc.Label()), new FST.Arc<CharsRef>().CopyFrom(scratchArc));
                        if (scratchArc.IsLast())
                        {
                            break;
                        }

                        map.ReadNextRealArc(scratchArc, fstReader);
                    }
                } // System.out.println("cached " + cachedRootArcs.size() + " root arcs");
            }
            catch (System.IO.IOException ioe)
            {
                // Bogus FST IOExceptions!!  (will never happen)
                throw new Exception(nameof(IOException), ioe);
            }
        }
    }

    /// <summary>
    /// Builds an NormalizeCharMap.
    /// 
    /// <p>Call add() until you have added all the mappings, then call build() to get a
    /// NormalizeCharMap
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public class Builder
    {
        private readonly IDictionary<string, string> pendingPairs = new TreeMap<string, string>();
        /// <summary>
        /// Records a replacement to be applied to the input stream. Whenever <code>singleMatch</code>
        /// occurs in the input, it will be replaced with <code>replacement</code>.
        /// </summary>
        /// <param name = "match">input String to be replaced</param>
        /// <param name = "replacement">output String</param>
        /// <exception cref = "IllegalArgumentException">if <code>match</code> is the empty string, or was already
        ///     previously added</exception>
        public virtual void Add(string match, string replacement)
        {
            if (match.Length == 0)
            {
                throw new ArgumentException("cannot match the empty string");
            }

            if (pendingPairs.PutIfAbsent(match, replacement) != null)
            {
                throw new ArgumentException("match \"" + match + "\" was already added");
            }
        }

        /// <summary>
        /// Builds the NormalizeCharMap; call this once you are done calling {@link #add}.
        /// </summary>
        public virtual NormalizeCharMap Build()
        {
            FST<CharsRef> map;
            try
            {
                Outputs<CharsRef> outputs = CharSequenceOutputs.GetSingleton();
                FSTCompiler<CharsRef> fstCompiler = new FSTCompiler.Builder<CharsRef>(FST.INPUT_TYPE.BYTE2, outputs).Build();
                IntsRefBuilder scratch = new IntsRefBuilder();
                foreach (KeyValuePair<string, string> ent in pendingPairs.EntrySet())
                {
                    fstCompiler.Add(Lucene.Util.Fst.Util.ToUTF16(ent.GetKey(), scratch), new CharsRef(ent.GetValue()));
                }

                map = FST.FromFSTReader(fstCompiler.Compile(), fstCompiler.GetFSTReader());
                pendingPairs.Clear();
            }
            catch (System.IO.IOException ioe)
            {
                // Bogus FST IOExceptions!!  (will never happen)
                throw new Exception(nameof(IOException), ioe);
            }

            return new NormalizeCharMap(map);
        }
    }
}