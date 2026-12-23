using Lucene.Index;
using Lucene.Util;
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

namespace Lucene.Search;
public sealed class FuzzyTermsEnum : BaseTermsEnum
{
    // NOTE: we can't subclass FilteredTermsEnum here because we need to sometimes change actualEnum:
    private Lucene.Index.TermsEnum actualEnum;
    private readonly AttributeSource atts;
    // We use this to communicate the score (boost) of the current matched term we are on back to
    // MultiTermQuery.TopTermsBlendedFreqScoringRewrite that is collecting the best (default 50)
    // matched terms:
    private readonly BoostAttribute boostAtt;
    // MultiTermQuery.TopTermsBlendedFreqScoringRewrite tells us the worst boost still in its queue
    // using this att,
    // which we use to know when we can reduce the automaton from ed=2 to ed=1, or ed=0 if only single
    // top term is collected:
    private readonly MaxNonCompetitiveBoostAttribute maxBoostAtt;
    private readonly CompiledAutomaton[] automata;
    private readonly Terms terms;
    private readonly int termLength;
    private readonly Term term;
    private float bottom;
    private BytesRef bottomTerm;
    private BytesRef queuedBottom;
    // Maximum number of edits we will accept.  This is either 2 or 1 (or, degenerately, 0) passed by
    // the user originally,
    // but as we collect terms, we can lower this (e.g. from 2 to 1) if we detect that the term queue
    // is full, and all
    // collected terms are ed=1:
    private int maxEdits;
    /// <summary>
    /// Constructor for enumeration of all terms from specified <code>reader</code> which share a
    /// prefix of length <code>prefixLength</code> with <code>term</code> and which have at most {@code
    /// maxEdits} edits.
    /// 
    /// <p>After calling the constructor the enumeration is already pointing to the first valid term if
    /// such a term exists.
    /// </summary>
    /// <param name = "terms">Delivers terms.</param>
    /// <param name = "term">Pattern term.</param>
    /// <param name = "maxEdits">Maximum edit distance.</param>
    /// <param name = "prefixLength">the length of the required common prefix</param>
    /// <param name = "transpositions">whether transpositions should count as a single edit</param>
    /// <exception cref = "IOException">if there is a low-level IO error</exception>
    public FuzzyTermsEnum(Terms terms, Term term, int maxEdits, int prefixLength, bool transpositions) : this(terms, new AttributeSource(), term, (() => new FuzzyAutomatonBuilder(term.Text(), maxEdits, prefixLength, transpositions)))
    {
    }

    /// <summary>
    /// Constructor for enumeration of all terms from specified <code>reader</code> which share a
    /// prefix of length <code>prefixLength</code> with <code>term</code> and which have at most {@code
    /// maxEdits} edits.
    /// 
    /// <p>After calling the constructor the enumeration is already pointing to the first valid term if
    /// such a term exists.
    /// </summary>
    /// <param name = "terms">Delivers terms.</param>
    /// <param name = "atts">An AttributeSource used to share automata between segments</param>
    /// <param name = "term">Pattern term.</param>
    /// <param name = "maxEdits">Maximum edit distance.</param>
    /// <param name = "prefixLength">the length of the required common prefix</param>
    /// <param name = "transpositions">whether transpositions should count as a single edit</param>
    /// <exception cref = "IOException">if there is a low-level IO error</exception>
    internal FuzzyTermsEnum(Terms terms, AttributeSource atts, Term term, int maxEdits, int prefixLength, bool transpositions) : this(terms, atts, term, (() => new FuzzyAutomatonBuilder(term.Text(), maxEdits, prefixLength, transpositions)))
    {
    }

    private FuzzyTermsEnum(Terms terms, AttributeSource atts, Term term, Func<FuzzyAutomatonBuilder> automatonBuilder)
    {
        this.terms = terms;
        this.atts = atts;
        this.term = term;
        this.maxBoostAtt = atts.AddAttribute<MaxNonCompetitiveBoostAttribute>(typeof(MaxNonCompetitiveBoostAttribute));
        this.boostAtt = atts.AddAttribute<BoostAttribute>(typeof(BoostAttribute));
        atts.AddAttributeImpl(new AutomatonAttributeImpl());
        AutomatonAttribute aa = atts.AddAttribute<AutomatonAttribute>(typeof(AutomatonAttribute));
        aa.Init(automatonBuilder);
        this.automata = aa.GetAutomata();
        this.termLength = aa.GetTermLength();
        this.maxEdits = this.automata.Length - 1;
        bottom = maxBoostAtt.GetMaxNonCompetitiveBoost();
        bottomTerm = maxBoostAtt.GetCompetitiveTerm();
        BottomChanged(null);
    }

    /// <summary>
    /// Sets the maximum non-competitive boost, which may allow switching to a lower max-edit automaton
    /// at run time
    /// </summary>
    public void SetMaxNonCompetitiveBoost(float boost)
    {
        this.maxBoostAtt.SetMaxNonCompetitiveBoost(boost);
    }

    /// <summary>
    /// Gets the boost of the current term
    /// </summary>
    public float GetBoost()
    {
        return boostAtt.GetBoost();
    }

    /// <summary>
    /// return an automata-based enum for matching up to editDistance from lastTerm, if possible
    /// </summary>
    private Lucene.Index.TermsEnum GetAutomatonEnum(int editDistance, BytesRef lastTerm)
    {
        if (Asserts.Enabled && !(editDistance < automata.Length))
            throw new InvalidOperationException("editDistance<automata.length");
        CompiledAutomaton compiled = automata[editDistance];
        BytesRef initialSeekTerm;
        if (lastTerm == null)
        {
            // This is the first enum we are pulling:
            initialSeekTerm = null;
        }
        else
        {
            // We are pulling this enum (e.g., ed=1) after iterating for a while already (e.g., ed=2):
            initialSeekTerm = compiled.Floor(lastTerm, new BytesRefBuilder());
        }

        return terms.Intersect(compiled, initialSeekTerm);
    }

    /// <summary>
    /// fired when the max non-competitive boost has changed. this is the hook to swap in a smarter
    /// actualEnum.
    /// </summary>
    private void BottomChanged(BytesRef lastTerm)
    {
        int oldMaxEdits = maxEdits;
        // true if the last term encountered is lexicographically equal or after the bottom term in the
        // PQ
        bool termAfter = bottomTerm == null || (lastTerm != null && lastTerm.CompareTo(bottomTerm) >= 0);
        // as long as the max non-competitive boost is >= the max boost
        // for some edit distance, keep dropping the max edit distance.
        while (maxEdits > 0)
        {
            float maxBoost = 1.0F - ((float)(maxEdits) / (float)(termLength));
            if (bottom < maxBoost || (bottom == maxBoost && termAfter == false))
            {
                break;
            }

            maxEdits--;
        }

        if (oldMaxEdits != maxEdits || lastTerm == null)
        {
            // This is a very powerful optimization: the maximum edit distance has changed.  This happens
            // because we collect only the top scoring
            // N (= 50, by default) terms, and if e.g. maxEdits=2, and the queue is now full of matching
            // terms, and we notice that the worst entry
            // in that queue is ed=1, then we can switch the automata here to ed=1 which is a big speedup.
            actualEnum = GetAutomatonEnum(maxEdits, lastTerm);
        }
    }

    public override BytesRef Next()
    {
        if (queuedBottom != null)
        {
            BottomChanged(queuedBottom);
            queuedBottom = null;
        }

        BytesRef term;
        term = actualEnum.Next();
        if (term == null)
        {
            // end
            return null;
        }

        int ed = maxEdits;
        // we know the outer DFA always matches.
        // now compute exact edit distance
        while (ed > 0)
        {
            if (Matches(term, ed - 1))
            {
                ed--;
            }
            else
            {
                break;
            }
        }

        if (ed == 0)
        {
            // exact match
            boostAtt.SetBoost(1.0F);
        }
        else
        {
            int codePointCount = UnicodeUtil.CodePointCount(term);
            int minTermLength = Math.Min(codePointCount, termLength);
            float similarity = 1.0F - (float)(ed) / (float)(minTermLength);
            boostAtt.SetBoost(similarity);
        }

        float bottom = maxBoostAtt.GetMaxNonCompetitiveBoost();
        BytesRef bottomTerm = maxBoostAtt.GetCompetitiveTerm();
        if (bottom != this.bottom || bottomTerm != this.bottomTerm)
        {
            this.bottom = bottom;
            this.bottomTerm = bottomTerm;
            // clone the term before potentially doing something with it
            // this is a rare but wonderful occurrence anyway
            // We must delay bottomChanged until the next next() call otherwise we mess up docFreq(),
            // etc., for the current term:
            queuedBottom = BytesRef.DeepCopyOf(term);
        }

        return term;
    }

    /// <summary>
    /// returns true if term is within k edits of the query term
    /// </summary>
    private bool Matches(BytesRef termIn, int k)
    {
        return k == 0 ? termIn.Equals(term.Bytes()) : ( (ByteRunnable)automata[k].runAutomaton).Run(termIn.bytes, termIn.offset, termIn.length);
    }

    // proxy all other enum calls to the actual enum
    public override int DocFreq()
    {
        return actualEnum.DocFreq();
    }

    public override long TotalTermFreq()
    {
        return actualEnum.TotalTermFreq();
    }

    public override PostingsEnum Postings(PostingsEnum reuse, int flags)
    {
        return actualEnum.Postings(reuse, flags);
    }

    public override ImpactsEnum Impacts(int flags)
    {
        return actualEnum.Impacts(flags);
    }

    public override void SeekExact(BytesRef term, TermState state)
    {
        actualEnum.SeekExact(term, state);
    }

    public override TermState TermState()
    {
        return actualEnum.TermState();
    }

    public override long Ord()
    {
        return actualEnum.Ord();
    }

    public override AttributeSource Attributes()
    {
        return atts;
    }

    public override bool SeekExact(BytesRef text)
    {
        return actualEnum.SeekExact(text);
    }

    public override IOBooleanSupplier PrepareSeekExact(BytesRef text)
    {
        return actualEnum.PrepareSeekExact(text);
    }

    public override Lucene.Index.TermsEnum.SeekStatus SeekCeil(BytesRef text)
    {
        return actualEnum.SeekCeil(text);
    }

    public override void SeekExact(long ord)
    {
        actualEnum.SeekExact(ord);
    }

    public override BytesRef Term()
    {
        return actualEnum.Term();
    }

    /// <summary>
    /// Thrown to indicate that there was an issue creating a fuzzy query for a given term. Typically
    /// occurs with terms longer than 220 UTF-8 characters, but also possible with shorter terms
    /// consisting of UTF-32 code points.
    /// </summary>
    public class FuzzyTermsException : Exception
    {
        internal FuzzyTermsException(string term, Exception cause) : base("Term too complex: " + term, cause)
        {
        }
    }

    /// <summary>
    /// Used for sharing automata between segments
    /// 
    /// <p>Levenshtein automata are large and expensive to build; we don't want to build them directly
    /// on the query because this can blow up caches that use queries as keys; we also don't want to
    /// rebuild them for every segment. This attribute allows the FuzzyTermsEnum to build the automata
    /// once for its first segment and then share them for subsequent segment calls.
    /// </summary>
    private interface AutomatonAttribute : Lucene.Util.Attribute
    {
        CompiledAutomaton[] GetAutomata();
        int GetTermLength();
        void Init(Func<FuzzyAutomatonBuilder> builder);
    }

    private class AutomatonAttributeImpl : AttributeImpl, AutomatonAttribute
    {
        private CompiledAutomaton[] automata;
        private int termLength;
        public virtual CompiledAutomaton[] GetAutomata()
        {
            return automata;
        }

        public virtual int GetTermLength()
        {
            return termLength;
        }

        public virtual void Init(Func<FuzzyAutomatonBuilder> supplier)
        {
            if (automata != null)
            {
                return;
            }

            FuzzyAutomatonBuilder builder = supplier.Get();
            this.termLength = builder.GetTermLength();
            this.automata = builder.BuildAutomatonSet();
        }

        public override void Clear()
        {
            this.automata = null;
        }

        public override void ReflectWith(AttributeReflector reflector)
        {
            throw new NotSupportedException();
        }

        public override void CopyTo(AttributeImpl target)
        {
            throw new NotSupportedException();
        }
    }
}