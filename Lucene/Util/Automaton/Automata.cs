using Lucene.Internal.Hppc;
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
using System.Globalization;

namespace Lucene.Util.Automaton;
public sealed class Automata
{
    /// <summary>
    /// {@link #makeStringUnion(Iterable)} limits terms of this max length to ensure the stack doesn't
    /// overflow while building, since our algorithm currently relies on recursion.
    /// </summary>
    public static readonly int MAX_STRING_UNION_TERM_LENGTH = 1000;
    private Automata()
    {
    }

    /// <summary>
    /// Returns a new (deterministic) automaton with the empty language.
    /// </summary>
    public static Lucene.Util.Automaton.Automaton MakeEmpty()
    {
        Lucene.Util.Automaton.Automaton a = new Lucene.Util.Automaton.Automaton();
        a.FinishState();
        return a;
    }

    /// <summary>
    /// Returns a new (deterministic) automaton that accepts only the empty string.
    /// </summary>
    public static Lucene.Util.Automaton.Automaton MakeEmptyString()
    {
        Lucene.Util.Automaton.Automaton a = new Lucene.Util.Automaton.Automaton();
        a.CreateState();
        a.SetAccept(0, true);
        return a;
    }

    /// <summary>
    /// Returns a new (deterministic) automaton that accepts all strings.
    /// </summary>
    public static Lucene.Util.Automaton.Automaton MakeAnyString()
    {
        Lucene.Util.Automaton.Automaton a = new Lucene.Util.Automaton.Automaton();
        int s = a.CreateState();
        a.SetAccept(s, true);
        a.AddTransition(s, s, Character.MinCodePoint, Character.MaxCodePoint);
        a.FinishState();
        return a;
    }

    /// <summary>
    /// Returns a new (deterministic) automaton that accepts all binary terms.
    /// </summary>
    public static Lucene.Util.Automaton.Automaton MakeAnyBinary()
    {
        Lucene.Util.Automaton.Automaton a = new Lucene.Util.Automaton.Automaton();
        int s = a.CreateState();
        a.SetAccept(s, true);
        a.AddTransition(s, s, 0, 255);
        a.FinishState();
        return a;
    }

    /// <summary>
    /// Returns a new (deterministic) automaton that accepts all binary terms except the empty string.
    /// </summary>
    public static Lucene.Util.Automaton.Automaton MakeNonEmptyBinary()
    {
        Lucene.Util.Automaton.Automaton a = new Lucene.Util.Automaton.Automaton();
        int s1 = a.CreateState();
        int s2 = a.CreateState();
        a.SetAccept(s2, true);
        a.AddTransition(s1, s2, 0, 255);
        a.AddTransition(s2, s2, 0, 255);
        a.FinishState();
        return a;
    }

    /// <summary>
    /// Returns a new (deterministic) automaton that accepts any single codepoint.
    /// </summary>
    public static Lucene.Util.Automaton.Automaton MakeAnyChar()
    {
        return MakeCharRange(Character.MinCodePoint, Character.MaxCodePoint);
    }

    /// <summary>
    /// Accept any single character starting from the specified state, returning the new state
    /// </summary>
    public static int AppendAnyChar(Lucene.Util.Automaton.Automaton a, int state)
    {
        int newState = a.CreateState();
        a.AddTransition(state, newState, Character.MinCodePoint, Character.MaxCodePoint);
        return newState;
    }

    /// <summary>
    /// Returns a new (deterministic) automaton that accepts a single codepoint of the given value.
    /// </summary>
    public static Lucene.Util.Automaton.Automaton MakeChar(int c)
    {
        return MakeCharRange(c, c);
    }

    /// <summary>
    /// Returns a new (deterministic and minimal) automaton that accepts potentially multiple
    /// codepoints of the given value that are case-insensitive equivalents.
    /// </summary>
    public static Lucene.Util.Automaton.Automaton MakeCaseInsensitiveChar(int c)
    {
        return MakeCharSet(ToCaseInsensitiveChar(c));
    }

    /// <summary>
    /// Appends the specified character to the specified state, returning a new state.
    /// </summary>
    public static int AppendChar(Lucene.Util.Automaton.Automaton a, int state, int c)
    {
        int newState = a.CreateState();
        a.AddTransition(state, newState, c, c);
        return newState;
    }

    /// <summary>
    /// Returns a new (deterministic) automaton that accepts a single codepoint whose value is in the
    /// given interval (including both end points).
    /// </summary>
    public static Lucene.Util.Automaton.Automaton MakeCharRange(int min, int max)
    {
        if (min > max)
        {
            return MakeEmpty();
        }

        Lucene.Util.Automaton.Automaton a = new Lucene.Util.Automaton.Automaton();
        int s1 = a.CreateState();
        int s2 = a.CreateState();
        a.SetAccept(s2, true);
        a.AddTransition(s1, s2, min, max);
        a.FinishState();
        return a;
    }

    /// <summary>
    /// Returns a new minimal automaton that accepts any of the provided codepoints
    /// </summary>
    public static Lucene.Util.Automaton.Automaton MakeCharSet(int[] codepoints)
    {
        return MakeCharClass(codepoints, codepoints);
    }

    /// <summary>
    /// Returns a new minimal automaton that accepts any of the codepoint ranges
    /// </summary>
    public static Lucene.Util.Automaton.Automaton MakeCharClass(int[] starts, int[] ends)
    {
        Objects.RequireNonNull(starts);
        Objects.RequireNonNull(ends);
        if (starts.Length != ends.Length)
        {
            throw new ArgumentException("starts must match ends");
        }

        if (starts.Length == 0)
        {
            return MakeEmpty();
        }

        Lucene.Util.Automaton.Automaton a = new Lucene.Util.Automaton.Automaton();
        int s1 = a.CreateState();
        int s2 = a.CreateState();
        a.SetAccept(s2, true);
        for (int i = 0; i < starts.Length; i++)
        {
            a.AddTransition(s1, s2, starts[i], ends[i]);
        }

        a.FinishState();
        return a;
    }

    /// <summary>
    /// Constructs sub-automaton corresponding to decimal numbers of length x.substring(n).length().
    /// </summary>
    private static int AnyOfRightLength(Automaton.Builder builder, string x, int n)
    {
        int s = builder.CreateState();
        if (x.Length == n)
        {
            builder.SetAccept(s, true);
        }
        else
        {
            builder.AddTransition(s, AnyOfRightLength(builder, x, n + 1), '0', '9');
        }

        return s;
    }

    /// <summary>
    /// Constructs sub-automaton corresponding to decimal numbers of value at least x.substring(n) and
    /// length x.substring(n).length().
    /// </summary>
    private static int AtLeast(Automaton.Builder builder, string x, int n, ICollection<int> initials, bool zeros)
    {
        int s = builder.CreateState();
        if (x.Length == n)
        {
            builder.SetAccept(s, true);
        }
        else
        {
            if (zeros)
            {
                initials.Add(s);
            }

            char c = x.CharAt(n);
            builder.AddTransition(s, AtLeast(builder, x, n + 1, initials, zeros && c == '0'), c);
            if (c < '9')
            {
                builder.AddTransition(s, AnyOfRightLength(builder, x, n + 1), (char)((c + 1)), '9');
            }
        }

        return s;
    }

    /// <summary>
    /// Constructs sub-automaton corresponding to decimal numbers of value at most x.substring(n) and
    /// length x.substring(n).length().
    /// </summary>
    private static int AtMost(Automaton.Builder builder, string x, int n)
    {
        int s = builder.CreateState();
        if (x.Length == n)
        {
            builder.SetAccept(s, true);
        }
        else
        {
            char c = x.CharAt(n);
            builder.AddTransition(s, AtMost(builder, x, (char)(n) + 1), c);
            if (c > '0')
            {
                builder.AddTransition(s, AnyOfRightLength(builder, x, n + 1), '0', (char)((c - 1)));
            }
        }

        return s;
    }

    /// <summary>
    /// Constructs sub-automaton corresponding to decimal numbers of value between x.substring(n) and
    /// y.substring(n) and of length x.substring(n).length() (which must be equal to
    /// y.substring(n).length()).
    /// </summary>
    private static int Between(Automaton.Builder builder, string x, string y, int n, ICollection<int> initials, bool zeros)
    {
        int s = builder.CreateState();
        if (x.Length == n)
        {
            builder.SetAccept(s, true);
        }
        else
        {
            if (zeros)
            {
                initials.Add(s);
            }

            char cx = x.CharAt(n);
            char cy = y.CharAt(n);
            if (cx == cy)
            {
                builder.AddTransition(s, Between(builder, x, y, n + 1, initials, zeros && cx == '0'), cx);
            }
            else
            {
                // cx<cy
                builder.AddTransition(s, AtLeast(builder, x, n + 1, initials, zeros && cx == '0'), cx);
                builder.AddTransition(s, AtMost(builder, y, n + 1), cy);
                if (cx + 1 < cy)
                {
                    builder.AddTransition(s, AnyOfRightLength(builder, x, n + 1), (char)((cx + 1)), (char)((cy - 1)));
                }
            }
        }

        return s;
    }

    private static bool SuffixIsZeros(BytesRef br, int len)
    {
        for (int i = len; i < br.length; i++)
        {
            if (br.bytes[br.offset + i] != 0)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Creates a new deterministic, minimal automaton accepting all binary terms in the specified
    /// interval. Note that unlike {@link #makeDecimalInterval}, the returned automaton is infinite,
    /// because terms behave like floating point numbers leading with a decimal point. However, in the
    /// special case where min == max, and both are inclusive, the automata will be finite and accept
    /// exactly one term.
    /// </summary>
    public static Lucene.Util.Automaton.Automaton MakeBinaryInterval(BytesRef min, bool minInclusive, BytesRef max, bool maxInclusive)
    {
        if (min == null && minInclusive == false)
        {
            throw new ArgumentException("minInclusive must be true when min is null (open ended)");
        }

        if (max == null && maxInclusive == false)
        {
            throw new ArgumentException("maxInclusive must be true when max is null (open ended)");
        }

        if (min == null)
        {
            min = new BytesRef();
            minInclusive = true;
        }

        int cmp;
        if (max != null)
        {
            cmp = min.CompareTo(max);
        }
        else
        {
            cmp = -1;
            if (min.length == 0)
            {
                if (minInclusive)
                {
                    return MakeAnyBinary();
                }
                else
                {
                    return MakeNonEmptyBinary();
                }
            }
        }

        if (cmp == 0)
        {
            if (minInclusive == false || maxInclusive == false)
            {
                return MakeEmpty();
            }
            else
            {
                return MakeBinary(min);
            }
        }
        else if (cmp > 0)
        {
            // max < min
            return MakeEmpty();
        }

        if (max != null && StringHelper.StartsWith(max, min) && SuffixIsZeros(max, min.length))
        {
            int maxLength = max.length;
            // the == case was handled above
            if (Asserts.Enabled && !(maxLength > min.length))
                throw new InvalidOperationException("maxLength>min.length");
            //  bar -> bar\0+
            if (maxInclusive == false)
            {
                maxLength--;
            }

            if (maxLength == min.length)
            {
                if (minInclusive == false)
                {
                    return MakeEmpty();
                }
                else
                {
                    return MakeBinary(min);
                }
            }

            Lucene.Util.Automaton.Automaton au = new Lucene.Util.Automaton.Automaton();
            int lastCreatedState = au.CreateState();
            for (int i = 0; i < min.length; i++)
            {
                int state = au.CreateState();
                int label = min.bytes[min.offset + i] & 0xff;
                au.AddTransition(lastCreatedState, state, label);
                lastCreatedState = state;
            }

            if (minInclusive)
            {
                au.SetAccept(lastCreatedState, true);
            }

            for (int i = min.length; i < maxLength; i++)
            {
                int state = au.CreateState();
                au.AddTransition(lastCreatedState, state, 0);
                au.SetAccept(state, true);
                lastCreatedState = state;
            }

            au.FinishState();
            return au;
        }

        Lucene.Util.Automaton.Automaton a = new Lucene.Util.Automaton.Automaton();
        int startState = a.CreateState();
        int sinkState = a.CreateState();
        a.SetAccept(sinkState, true);
        // This state accepts all suffixes:
        a.AddTransition(sinkState, sinkState, 0, 255);
        bool equalPrefix = true;
        int lastState = startState;
        int firstMaxState = -1;
        int sharedPrefixLength = 0;
        for (int i = 0; i < min.length; i++)
        {
            int minLabel = min.bytes[min.offset + i] & 0xff;
            int maxLabel;
            if (max != null && equalPrefix && i < max.length)
            {
                maxLabel = max.bytes[max.offset + i] & 0xff;
            }
            else
            {
                maxLabel = -1;
            }

            int nextState;
            if (minInclusive && i == min.length - 1 && (equalPrefix == false || minLabel != maxLabel))
            {
                nextState = sinkState;
            }
            else
            {
                nextState = a.CreateState();
            }

            if (equalPrefix)
            {
                if (minLabel == maxLabel)
                {
                    // Still in shared prefix
                    a.AddTransition(lastState, nextState, minLabel);
                }
                else if (max == null)
                {
                    equalPrefix = false;
                    sharedPrefixLength = 0;
                    a.AddTransition(lastState, sinkState, minLabel + 1, 0xff);
                    a.AddTransition(lastState, nextState, minLabel);
                }
                else
                {
                    // This is the first point where min & max diverge:
                    if (Asserts.Enabled && !(maxLabel > minLabel))
                        throw new InvalidOperationException("maxLabel>minLabel");
                    a.AddTransition(lastState, nextState, minLabel);
                    if (maxLabel > minLabel + 1)
                    {
                        a.AddTransition(lastState, sinkState, minLabel + 1, maxLabel - 1);
                    }

                    // Now fork off path for max:
                    if (maxInclusive || i < max.length - 1)
                    {
                        firstMaxState = a.CreateState();
                        if (i < max.length - 1)
                        {
                            a.SetAccept(firstMaxState, true);
                        }

                        a.AddTransition(lastState, firstMaxState, maxLabel);
                    }

                    equalPrefix = false;
                    sharedPrefixLength = i;
                }
            }
            else
            {
                // OK, already diverged:
                a.AddTransition(lastState, nextState, minLabel);
                if (minLabel < 255)
                {
                    a.AddTransition(lastState, sinkState, minLabel + 1, 255);
                }
            }

            lastState = nextState;
        }

        // Accept any suffix appended to the min term:
        if (equalPrefix == false && lastState != sinkState && lastState != startState)
        {
            a.AddTransition(lastState, sinkState, 0, 255);
        }

        if (minInclusive)
        {
            // Accept exactly the min term:
            a.SetAccept(lastState, true);
        }

        if (max != null)
        {
            // Now do max:
            if (firstMaxState == -1)
            {
                // Min was a full prefix of max
                sharedPrefixLength = min.length;
            }
            else
            {
                lastState = firstMaxState;
                sharedPrefixLength++;
            }

            for (int i = sharedPrefixLength; i < max.length; i++)
            {
                int maxLabel = max.bytes[max.offset + i] & 0xff;
                if (maxLabel > 0)
                {
                    a.AddTransition(lastState, sinkState, 0, maxLabel - 1);
                }

                if (maxInclusive || i < max.length - 1)
                {
                    int nextState = a.CreateState();
                    if (i < max.length - 1)
                    {
                        a.SetAccept(nextState, true);
                    }

                    a.AddTransition(lastState, nextState, maxLabel);
                    lastState = nextState;
                }
            }

            if (maxInclusive)
            {
                a.SetAccept(lastState, true);
            }
        }

        a.FinishState();
        if (Asserts.Enabled && !(a.IsDeterministic()))
            throw new InvalidOperationException(a.ToDot());
        return a;
    }

    /// <summary>
    /// Returns a new automaton that accepts strings representing decimal (base 10) non-negative
    /// integers in the given interval.
    /// </summary>
    /// <param name = "min">minimal value of interval</param>
    /// <param name = "max">maximal value of interval (both end points are included in the interval)</param>
    /// <param name = "digits">if &gt; 0, use fixed number of digits (strings must be prefixed by 0's to obtain
    ///     the right length) - otherwise, the number of digits is not fixed (any number of leading 0s
    ///     is accepted)</param>
    /// <exception cref = "IllegalArgumentException">if min &gt; max or if numbers in the interval cannot be
    ///     expressed with the given fixed number of digits</exception>
    public static Lucene.Util.Automaton.Automaton MakeDecimalInterval(int min, int max, int digits)
    {
        // TODO: can this be improved to always return a DFA?
        string x = Convert.ToString(min, CultureInfo.InvariantCulture);
        string y = Convert.ToString(max, CultureInfo.InvariantCulture);
        if (min > max || (digits > 0 && y.Length > digits))
        {
            throw new ArgumentException();
        }

        int d;
        if (digits > 0)
            d = digits;
        else
            d = y.Length;
        StringBuilder bx = new StringBuilder();
        for (int i = x.Length; i < d; i++)
        {
            bx.Append('0');
        }

        bx.Append(x);
        x = bx.ToString();
        StringBuilder by = new StringBuilder();
        for (int i = y.Length; i < d; i++)
        {
            by.Append('0');
        }

        by.Append(y);
        y = by.ToString();
        Automaton.Builder builder = new Automaton.Builder();
        if (digits <= 0)
        {
            // Reserve the "real" initial state:
            builder.CreateState();
        }

        ICollection<int> initials = new List<int>();
        Between(builder, x, y, 0, initials, digits <= 0);
        Lucene.Util.Automaton.Automaton a1 = builder.Finish();
        if (digits <= 0)
        {
            a1.AddTransition(0, 0, '0');
            foreach (int p in initials)
            {
                a1.AddEpsilon(0, p);
            }

            a1.FinishState();
        }

        return Operations.RemoveDeadStates(a1);
    }

    /// <summary>
    /// Returns a new (deterministic) automaton that accepts the single given string.
    /// </summary>
    public static Lucene.Util.Automaton.Automaton MakeString(string s)
    {
        Lucene.Util.Automaton.Automaton a = new Lucene.Util.Automaton.Automaton();
        int lastState = a.CreateState();
        for (int i = 0, cp = 0; i < s.Length; i += Character.CharCount(cp))
        {
            int state = a.CreateState();
            cp = s.CodePointAt(i);
            a.AddTransition(lastState, state, cp);
            lastState = state;
        }

        a.SetAccept(lastState, true);
        a.FinishState();
        if (Asserts.Enabled && !(a.IsDeterministic()))
            throw new InvalidOperationException("a.IsDeterministic()");
        if (Asserts.Enabled && !(Operations.HasDeadStates(a) == false))
            throw new InvalidOperationException("Operations.HasDeadStates(a)==false");
        return a;
    }

    /// <summary>
    /// Returns a new (deterministic and minimal) automaton that accepts the single given string and
    /// the case-insensitive equivalents.
    /// </summary>
    public static Lucene.Util.Automaton.Automaton MakeCaseInsensitiveString(string s)
    {
        Lucene.Util.Automaton.Automaton a = new Lucene.Util.Automaton.Automaton();
        int lastState = a.CreateState();
        for (int i = 0, cp = 0; i < s.Length; i += Character.CharCount(cp))
        {
            int state = a.CreateState();
            cp = s.CodePointAt(i);
            foreach (int alt in ToCaseInsensitiveChar(cp))
            {
                a.AddTransition(lastState, state, alt);
            }

            lastState = state;
        }

        a.SetAccept(lastState, true);
        a.FinishState();
        if (Asserts.Enabled && !(a.IsDeterministic()))
            throw new InvalidOperationException("a.IsDeterministic()");
        if (Asserts.Enabled && !(Operations.HasDeadStates(a) == false))
            throw new InvalidOperationException("Operations.HasDeadStates(a)==false");
        return a;
    }

    /// <summary>
    /// Returns a new (deterministic) automaton that accepts the single given binary term.
    /// </summary>
    public static Lucene.Util.Automaton.Automaton MakeBinary(BytesRef term)
    {
        Lucene.Util.Automaton.Automaton a = new Lucene.Util.Automaton.Automaton();
        int lastState = a.CreateState();
        for (int i = 0; i < term.length; i++)
        {
            int state = a.CreateState();
            int label = term.bytes[term.offset + i] & 0xff;
            a.AddTransition(lastState, state, label);
            lastState = state;
        }

        a.SetAccept(lastState, true);
        a.FinishState();
        if (Asserts.Enabled && !(a.IsDeterministic()))
            throw new InvalidOperationException("a.IsDeterministic()");
        if (Asserts.Enabled && !(Operations.HasDeadStates(a) == false))
            throw new InvalidOperationException("Operations.HasDeadStates(a)==false");
        return a;
    }

    /// <summary>
    /// Returns a new (deterministic) automaton that accepts the single given string from the specified
    /// unicode code points.
    /// </summary>
    public static Lucene.Util.Automaton.Automaton MakeString(int[] word, int offset, int length)
    {
        Lucene.Util.Automaton.Automaton a = new Lucene.Util.Automaton.Automaton();
        a.CreateState();
        int s = 0;
        for (int i = offset; i < offset + length; i++)
        {
            int s2 = a.CreateState();
            a.AddTransition(s, s2, word[i]);
            s = s2;
        }

        a.SetAccept(s, true);
        a.FinishState();
        return a;
    }

    /// <summary>
    /// Returns a new (deterministic and minimal) automaton that accepts the union of the given
    /// collection of {@link BytesRef}s representing UTF-8 encoded strings.
    /// </summary>
    /// <param name = "utf8Strings">The input strings, UTF-8 encoded. The collection must be in sorted order.</param>
    /// <returns>An {@link Automaton} accepting all input strings. The resulting automaton is codepoint
    ///     based (full unicode codepoints on transitions).</returns>
    public static Lucene.Util.Automaton.Automaton MakeStringUnion(IEnumerable<BytesRef> utf8Strings)
    {
        if (utf8Strings.Any() == false)
        {
            return MakeEmpty();
        }
        else
        {
            return StringsToAutomaton.Build(utf8Strings, false);
        }
    }

    /// <summary>
    /// Returns a new (deterministic and minimal) automaton that accepts the union of the given
    /// collection of {@link BytesRef}s representing UTF-8 encoded strings. The resulting automaton
    /// will be built in a binary representation.
    /// </summary>
    /// <param name = "utf8Strings">The input strings, UTF-8 encoded. The collection must be in sorted order.</param>
    /// <returns>An {@link Automaton} accepting all input strings. The resulting automaton is binary
    ///     based (UTF-8 encoded byte transition labels).</returns>
    public static Lucene.Util.Automaton.Automaton MakeBinaryStringUnion(IEnumerable<BytesRef> utf8Strings)
    {
        if (utf8Strings.Any() == false)
        {
            return MakeEmpty();
        }
        else
        {
            return StringsToAutomaton.Build(utf8Strings, true);
        }
    }

    /// <summary>
    /// Returns a new (deterministic and minimal) automaton that accepts the union of the given
    /// iterator of {@link BytesRef}s representing UTF-8 encoded strings.
    /// </summary>
    /// <param name = "utf8Strings">The input strings, UTF-8 encoded. The iterator must be in sorted order.</param>
    /// <returns>An {@link Automaton} accepting all input strings. The resulting automaton is codepoint
    ///     based (full unicode codepoints on transitions).</returns>
    public static Lucene.Util.Automaton.Automaton MakeStringUnion(BytesRefIterator utf8Strings)
    {
        return StringsToAutomaton.Build(utf8Strings, false);
    }

    /// <summary>
    /// Returns a new (deterministic and minimal) automaton that accepts the union of the given
    /// iterator of {@link BytesRef}s representing UTF-8 encoded strings. The resulting automaton will
    /// be built in a binary representation.
    /// </summary>
    /// <param name = "utf8Strings">The input strings, UTF-8 encoded. The iterator must be in sorted order.</param>
    /// <returns>An {@link Automaton} accepting all input strings. The resulting automaton is binary
    ///     based (UTF-8 encoded byte transition labels).</returns>
    public static Lucene.Util.Automaton.Automaton MakeBinaryStringUnion(BytesRefIterator utf8Strings)
    {
        return StringsToAutomaton.Build(utf8Strings, true);
    }

    /// <summary>
    /// This function handles uses the Unicode spec for generating case-insensitive alternates.
    /// 
    /// <p>See the {@link RegExp#CASE_INSENSITIVE} flag for details on case folding within the Unicode
    /// spec.
    /// </summary>
    /// <param name = "codepoint">the Character code point to encode as an Automaton</param>
    /// <returns>the original codepoint and the set of alternates</returns>
    private static int[] ToCaseInsensitiveChar(int codepoint)
    {
        IntArrayList list = new IntArrayList();
        CaseExpansion.Expand(codepoint, ((int variant) =>
        {
            list.Add(variant);
        }));
        list.Sort();
        return list.ToArray();
    }
}