using System.Globalization;
using Lucene.Analysis.Util;
using Lucene.Util;
using Lucene.Util.Fst;
using static Lucene.Analysis.Morph.Viterbi;

namespace Lucene.Analysis.Morph;

/// <summary>
/// Performs <see href="https://en.wikipedia.org/wiki/Viterbi_algorithm">Viterbi algorithm</see> for
/// morphological Tokenizers, which split texts by Hidden Markov Model or Conditional Random Fields.
/// </summary>
/// <typeparam name="T">output token class</typeparam>
/// <typeparam name="U">position class</typeparam>
public abstract class Viterbi<T, U>
    where T : Token
    where U : Viterbi.Position
{
    protected static readonly bool VERBOSE = false;
    // For safety:
    protected static readonly int MAX_UNKNOWN_WORD_LENGTH = 1024;
    private static readonly int MAX_BACKTRACE_GAP = 1024;
    private readonly TokenInfoFST fst;
    private readonly BinaryDictionary<IMorphData> dictionary;
    private readonly IDictionary<IMorphData> userDictionary;
    protected readonly ConnectionCosts costs;
    private readonly FST.Arc<Long> arc = new FST.Arc<Long>();
    private readonly FST.BytesReader fstReader;
    protected readonly IntsRef wordIdRef = new IntsRef();
    private readonly FST.BytesReader userFSTReader;
    private readonly TokenInfoFST userFST;
    protected readonly RollingCharBuffer buffer = new RollingCharBuffer();
    protected readonly WrappedPositionArray<U> positions;
    // True once we've hit the EOF from the input reader:
    protected bool end;
    // Last absolute position we backtraced from:
    protected int lastBackTracePos;
    // Next absolute position to process:
    protected int pos;
    // Already parsed, but not yet passed to caller, tokens:
    protected readonly IList<T> pending = new List<T>();
    protected bool outputNBest = false;
    protected bool enableSpacePenaltyFactor = false;
    protected bool outputLongestUserEntryOnly = false;
    protected Viterbi(TokenInfoFST fst, FST.BytesReader fstReader, BinaryDictionary<IMorphData> dictionary, TokenInfoFST userFST, FST.BytesReader userFSTReader, IDictionary<IMorphData> userDictionary, ConnectionCosts costs, Type positionImpl)
    {
        this.fst = fst;
        this.fstReader = fstReader;
        this.dictionary = dictionary;
        this.userFST = userFST;
        this.userFSTReader = userFSTReader;
        this.userDictionary = userDictionary;
        this.costs = costs;
        this.positions = new WrappedPositionArray<U>(positionImpl);
    }

    /// <summary>
    /// Incrementally parse some more characters. This runs the viterbi search forwards "enough" so
    /// that we generate some more tokens. How much forward depends on the chars coming in, since some
    /// chars could cause longer-lasting ambiguity in the parsing. Once the ambiguity is resolved, then
    /// we back trace, produce the pending tokens, and return.
    /// </summary>
    public void Forward()
    {
        if (VERBOSE)
        {
            JavaSystem.Out.Println("\nPARSE");
        }

        // Index of the last character of unknown word:
        int unknownWordEndIndex = -1;
        // Maximum posAhead of user word in the entire input
        int userWordMaxPosAhead = -1;
        // Advances over each position (character):
        while (buffer[pos] != -1)
        {
            Position posData = positions[pos];
            bool isFrontier = positions.GetNextPos() == pos + 1;
            if (posData.count == 0)
            {
                // No arcs arrive here; move to next position:
                if (VERBOSE)
                {
                    JavaSystem.Out.Println("    no arcs in; skip pos=" + pos);
                }

                pos++;
                continue;
            }

            if (pos > lastBackTracePos && posData.count == 1 && isFrontier)
            {
                // We are at a "frontier", and only one node is
                // alive, so whatever the eventual best path is must
                // come through this node.  So we can safely commit
                // to the prefix of the best path at this point:
                if (outputNBest)
                {
                    BacktraceNBest(posData, false);
                }

                Backtrace(posData, 0);
                if (outputNBest)
                {
                    FixupPendingList();
                }

                // Re-base cost so we don't risk int overflow:
                posData.costs[0] = 0;
                if (pending.Count > 0)
                {
                    return;
                }
                else
                {
                }
            }

            if (pos - lastBackTracePos >= MAX_BACKTRACE_GAP)
            {
                // Safety: if we've buffered too much, force a
                // backtrace now.  We find the least-cost partial
                // path, across all paths, backtrace from it, and
                // then prune all others.  Note that this, in
                // general, can produce the wrong result, if the
                // total best path did not in fact back trace
                // through this partial best path.  But it's the
                // best we can do... (short of not having a
                // safety!).
                // First pass: find least cost partial path so far,
                // including ending at future positions:
                int leastIDX = -1;
                int leastCost = int.MaxValue;
                Position leastPosData = null;
                for (int pos2 = pos; pos2 < positions.GetNextPos(); pos2++)
                {
                    Position posData2 = positions[pos2];
                    for (int idx = 0; idx < posData2.count; idx++)
                    {
                        // System.out.println("    idx=" + idx + " cost=" + cost);
                        int cost = posData2.costs[idx];
                        if (cost < leastCost)
                        {
                            leastCost = cost;
                            leastIDX = idx;
                            leastPosData = posData2;
                        }
                    }
                }

                // We will always have at least one live path:
                if (Asserts.Enabled && !(leastIDX != -1))
                    throw new InvalidOperationException("leastIDX!=-1");
                if (outputNBest)
                {
                    BacktraceNBest(leastPosData, false);
                }

                // Second pass: prune all but the best path:
                for (int pos2 = pos; pos2 < positions.GetNextPos(); pos2++)
                {
                    Position posData2 = positions[pos2];
                    if (posData2 != leastPosData)
                    {
                        posData2.Reset();
                    }
                    else
                    {
                        if (leastIDX != 0)
                        {
                            posData2.costs[0] = posData2.costs[leastIDX];
                            posData2.lastRightID[0] = posData2.lastRightID[leastIDX];
                            posData2.backPos[0] = posData2.backPos[leastIDX];
                            posData2.backWordPos[0] = posData2.backWordPos[leastIDX];
                            posData2.backIndex[0] = posData2.backIndex[leastIDX];
                            posData2.backID[0] = posData2.backID[leastIDX];
                            posData2.backType[0] = posData2.backType[leastIDX];
                        }

                        posData2.count = 1;
                    }
                }

                Backtrace(leastPosData, 0);
                if (outputNBest)
                {
                    FixupPendingList();
                }

                // Re-base cost so we don't risk int overflow:
                Arrays.Fill(leastPosData.costs, 0, leastPosData.count, 0);
                if (pos != leastPosData.pos)
                {
                    // We jumped into a future position:
                    if (Asserts.Enabled && !(pos < leastPosData.pos))
                        throw new InvalidOperationException("pos<leastPosData.pos");
                    pos = leastPosData.pos;
                }

                if (pending.Count > 0)
                {
                    return;
                }
                else
                {
                    // This means the backtrace only produced
                    // punctuation tokens, so we must keep parsing.
                    continue;
                }
            }

            if (VERBOSE)
            {
                JavaSystem.Out.Println("\n  extend @ pos=" + pos + " char=" + (char)buffer[pos] + " hex=" + Integer.ToHexString(buffer[pos]));
            }

            if (VERBOSE)
            {
                JavaSystem.Out.Println("    " + posData.count + " arcs in");
            }

            if (enableSpacePenaltyFactor && Character.GetType(buffer[pos]) == UnicodeCategory.SpaceSeparator)
            {
                // We add single space separator as prefixes of the terms that we extract.
                // This information is needed to compute the space penalty factor of each term.
                // These whitespace prefixes are removed when the final tokens are generated, or
                // added as separated tokens when discardPunctuation is unset.
                if (buffer[++pos] == -1)
                {
                    pos = posData.pos;
                }
            }

            bool anyMatches = false;
            // First try user dict:
            if (userFST != null)
            {
                userFST.GetFirstArc(arc);
                int output = 0;
                int maxPosAhead = 0;
                int outputMaxPosAhead = 0;
                int arcFinalOutMaxPosAhead = 0;
                for (int posAhead = pos; ; posAhead++)
                {
                    int ch = buffer[posAhead];
                    if (ch == -1)
                    {
                        break;
                    }

                    if (userFST.FindTargetArc(ch, arc, arc, posAhead == pos, userFSTReader) == null)
                    {
                        break;
                    }

                    output += arc.Output().IntValue();
                    if (arc.IsFinal())
                    {
                        maxPosAhead = posAhead;
                        outputMaxPosAhead = output;
                        arcFinalOutMaxPosAhead = arc.NextFinalOutput().IntValue();
                        anyMatches = true;
                        if (!outputLongestUserEntryOnly)
                        {
                            // add all matched user entries.
                            Add(userDictionary.GetMorphAttributes(), posData, pos, posAhead + 1, output + arc.NextFinalOutput().IntValue(), TokenType.USER, false);
                        }
                    }
                }

                // Longest matching for user word
                if (anyMatches && maxPosAhead > userWordMaxPosAhead)
                {
                    if (outputLongestUserEntryOnly)
                    {
                        if (VERBOSE)
                        {
                            JavaSystem.Out.Println("    USER word " + new string(buffer.Get(pos, maxPosAhead + 1)) + " toPos=" + (maxPosAhead + 1));
                        }

                        Add(userDictionary.GetMorphAttributes(), posData, pos, maxPosAhead + 1, outputMaxPosAhead + arcFinalOutMaxPosAhead, TokenType.USER, false);
                    }

                    userWordMaxPosAhead = Math.Max(userWordMaxPosAhead, maxPosAhead);
                }
            }

            if (!anyMatches)
            {
                // Next, try known dictionary matches
                fst.GetFirstArc(arc);
                int output = 0;
                for (int posAhead = pos; ; posAhead++)
                {
                    int ch = buffer[posAhead];
                    if (ch == -1)
                    {
                        break;
                    }

                    if (fst.FindTargetArc(ch, arc, arc, posAhead == pos, fstReader) == null)
                    {
                        break;
                    }

                    output += arc.Output().IntValue();
                    if (arc.IsFinal())
                    {
                        dictionary.LookupWordIds(output + arc.NextFinalOutput().IntValue(), wordIdRef);
                        if (VERBOSE)
                        {
                            JavaSystem.Out.Println("    KNOWN word " + new string(buffer.Get(pos, posAhead - pos + 1)) + " toPos=" + (posAhead + 1) + " " + wordIdRef.length + " wordIDs");
                        }

                        for (int ofs = 0; ofs < wordIdRef.length; ofs++)
                        {
                            Add(dictionary.GetMorphAttributes(), posData, pos, posAhead + 1, wordIdRef.ints[wordIdRef.offset + ofs], TokenType.KNOWN, false);
                            anyMatches = true;
                        }
                    }
                }
            }

            if (!ShouldSkipProcessUnknownWord(unknownWordEndIndex, posData))
            {
                int unknownWordLength = ProcessUnknownWord(anyMatches, posData);
                unknownWordEndIndex = posData.pos + unknownWordLength;
            }

            pos++;
        }

        end = true;
        if (pos > 0)
        {
            Position endPosData = positions[pos];
            int leastCost = int.MaxValue;
            int leastIDX = -1;
            if (VERBOSE)
            {
                JavaSystem.Out.Println("  end: " + endPosData.count + " nodes");
            }

            for (int idx = 0; idx < endPosData.count; idx++)
            {
                // Add EOS cost:
                int cost = endPosData.costs[idx] + costs.Get(endPosData.lastRightID[idx], 0);
                // System.out.println("    idx=" + idx + " cost=" + cost + " (pathCost=" +
                // endPosData.costs[idx] + " bgCost=" + costs.get(endPosData.lastRightID[idx], 0) + ")
                // backPos=" + endPosData.backPos[idx]);
                if (cost < leastCost)
                {
                    leastCost = cost;
                    leastIDX = idx;
                }
            }

            if (outputNBest)
            {
                BacktraceNBest(endPosData, true);
            }

            Backtrace(endPosData, leastIDX);
            if (outputNBest)
            {
                FixupPendingList();
            }
        }
        else
        {
        }
    }

    protected virtual bool ShouldSkipProcessUnknownWord(int unknownWordEndIndex, Position posData)
    {
        return unknownWordEndIndex > posData.pos;
    }

    /// <summary>
    /// Add unknown words to the position graph.
    /// </summary>
    /// <returns>word length</returns>
    protected abstract int ProcessUnknownWord(bool anyMatches, Position posData);
    /// <summary>
    /// Backtrace from the provided position, back to the last time we back-traced, accumulating the
    /// resulting tokens to the pending list. The pending list is then in-reverse (last token should be
    /// returned first).
    /// </summary>
    protected abstract void Backtrace(Position endPosData, int fromIDX);
    /// <summary>
    /// Backtrace the n-best path. Subclasses that support n-best paths should implement this method.
    /// </summary>
    protected virtual void BacktraceNBest(Position endPosData, bool useEOS)
    {
        throw new NotSupportedException();
    }

    /// <summary>
    /// Remove duplicated tokens from the pending list; this is needed because <see cref="Backtrace(Position, int)"/> and <see cref="BacktraceNBest(Position, bool)"/> can add same tokens
    /// to the list. Subclasses that support n-best paths should implement this method.
    /// </summary>
    protected virtual void FixupPendingList()
    {
        throw new NotSupportedException();
    }

    /// <summary>
    /// Add a token on the minimum cost path to the pending token list.
    /// </summary>
    protected void Add(IMorphData morphData, Position fromPosData, int wordPos, int endPos, int wordID, TokenType type, bool addPenalty)
    {
        int wordCost = morphData.GetWordCost(wordID);
        int leftID = morphData.GetLeftId(wordID);
        int leastCost = int.MaxValue;
        int leastIDX = -1;
        if (Asserts.Enabled && !(fromPosData.count > 0))
            throw new InvalidOperationException("fromPosData.count>0");
        for (int idx = 0; idx < fromPosData.count; idx++)
        {
            // The number of spaces before the term
            int numSpaces = wordPos - fromPosData.pos;
            // Cost is path cost so far, plus word cost (added at
            // end of loop), plus bigram cost and space penalty cost.
            int cost = fromPosData.costs[idx] + costs.Get(fromPosData.lastRightID[idx], leftID) + ComputeSpacePenalty(morphData, wordID, numSpaces);
            if (VERBOSE)
            {
                JavaSystem.Out.Println("      fromIDX=" + idx + ": cost=" + cost + " (prevCost=" + fromPosData.costs[idx] + " wordCost=" + wordCost + " bgCost=" + costs.Get(fromPosData.lastRightID[idx], leftID) + " spacePenalty=" + ComputeSpacePenalty(morphData, wordID, numSpaces) + ") leftID=" + leftID + ")");
            }

            if (cost < leastCost)
            {
                leastCost = cost;
                leastIDX = idx;
                if (VERBOSE)
                {
                    JavaSystem.Out.Println("        **");
                }
            }
        }

        leastCost += wordCost;
        if (VERBOSE)
        {
            JavaSystem.Out.Println("      + cost=" + leastCost + " wordID=" + wordID + " leftID=" + leftID + " leastIDX=" + leastIDX + " toPos=" + endPos + " toPos.idx=" + positions[endPos].count);
        }

        if (addPenalty && type != TokenType.USER)
        {
            int penalty = ComputePenalty(fromPosData.pos, endPos - fromPosData.pos);
            if (VERBOSE)
            {
                if (penalty > 0)
                {
                    JavaSystem.Out.Println("        + penalty=" + penalty + " cost=" + (leastCost + penalty));
                }
            }

            leastCost += penalty;
        }

        positions[endPos].Add(leastCost, morphData.GetRightId(wordID), fromPosData.pos, wordPos, leastIDX, wordID, type);
    }

    /// <summary>
    /// Returns the space penalty.
    /// </summary>
    protected virtual int ComputeSpacePenalty(IMorphData morphData, int wordID, int numSpaces)
    {
        return 0;
    }

    /// <summary>
    /// Returns the penalty for a specific input region
    /// </summary>
    protected virtual int ComputePenalty(int pos, int length)
    {
        return 0;
    }

    public virtual int GetPos()
    {
        return pos;
    }

    public virtual bool IsEnd()
    {
        return end;
    }

    public virtual IList<T> GetPending()
    {
        return pending;
    }

    public virtual bool IsOutputNBest()
    {
        return outputNBest;
    }

    public virtual void ResetBuffer(TextReader reader)
    {
        buffer.Reset(reader);
    }

    public virtual void ResetState()
    {
        positions.Reset();
        pos = 0;
        end = false;
        lastBackTracePos = 0;
        pending.Clear();
        // Add BOS:
        positions[0].Add(0, 0, -1, -1, -1, -1, TokenType.KNOWN);
    }
}

/// <summary>
/// Performs <see href="https://en.wikipedia.org/wiki/Viterbi_algorithm">Viterbi algorithm</see> for
/// morphological Tokenizers, which split texts by Hidden Markov Model or Conditional Random Fields.
/// </summary>
public abstract class Viterbi
{
    /// <summary>
    /// <para>
    /// Holds all back pointers arriving to this position.
    /// </para>
    /// <para>
    /// NOTE: This and subclasses must have no-arg constructor. See <see cref="WrappedPositionArray{T}"/>.
    /// </para>
    /// </summary>
    public class Position
    {
        internal int pos;
        internal int count;
        // maybe single int array * 5?
        internal int[] costs = new int[8];
        internal int[] lastRightID = new int[8];
        internal int[] backPos = new int[8];
        internal int[] backWordPos = new int[8];
        internal int[] backIndex = new int[8];
        internal int[] backID = new int[8];
        internal TokenType[] backType = new TokenType[8];
        private void Grow()
        {
            costs = ArrayUtil.Grow(costs, 1 + count);
            lastRightID = ArrayUtil.Grow(lastRightID, 1 + count);
            backPos = ArrayUtil.Grow(backPos, 1 + count);
            backWordPos = ArrayUtil.Grow(backWordPos, 1 + count);
            backIndex = ArrayUtil.Grow(backIndex, 1 + count);
            backID = ArrayUtil.Grow(backID, 1 + count);
            // NOTE: sneaky: grow separately because
            // ArrayUtil.grow will otherwise pick a different
            // length than the int[]s we just grew:
            TokenType[] newBackType = new TokenType[backID.Length];
            Array.Copy(backType, 0, newBackType, 0, backType.Length);
            backType = newBackType;
        }

        public virtual void Add(int cost, int lastRightID, int backPos, int backRPos, int backIndex, int backID, TokenType backType)
        {
            // NOTE: this isn't quite a true Viterbi search,
            // because we should check if lastRightID is
            // already present here, and only update if the new
            // cost is less than the current cost, instead of
            // simply appending.  However, that will likely hurt
            // performance (usually we add a lastRightID only once),
            // and it means we actually create the full graph
            // intersection instead of a "normal" Viterbi lattice:
            if (count == costs.Length)
            {
                Grow();
            }

            this.costs[count] = cost;
            this.lastRightID[count] = lastRightID;
            this.backPos[count] = backPos;
            this.backWordPos[count] = backRPos;
            this.backIndex[count] = backIndex;
            this.backID[count] = backID;
            this.backType[count] = backType;
            count++;
        }

        public virtual void Reset()
        {
            count = 0;
        }

        public virtual int GetPos()
        {
            return pos;
        }

        public virtual int GetCount()
        {
            return count;
        }

        public virtual void SetCount(int count)
        {
            this.count = count;
        }

        public virtual int GetCost(int index)
        {
            return costs[index];
        }

        public virtual int GetBackPos(int index)
        {
            return backPos[index];
        }

        public virtual int GetBackWordPos(int index)
        {
            return backWordPos[index];
        }

        public virtual int GetBackID(int index)
        {
            return backID[index];
        }

        public virtual int GetBackIndex(int index)
        {
            return backIndex[index];
        }

        public virtual TokenType GetBackType(int index)
        {
            return backType[index];
        }

        public virtual int GetLastRightID(int index)
        {
            return lastRightID[index];
        }
    }

    /// <summary>
    /// Holds partial graph (array of positions) for calculating the minimum cost path
    /// </summary>
    public sealed class WrappedPositionArray<U>
        where U : Viterbi.Position
    {
        private U[] positions;
        private readonly Type clazz;
        internal WrappedPositionArray(Type clazz)
        {
            this.clazz = clazz;
            positions = (U[])Array.CreateInstance(clazz, 8);
            for (int i = 0; i < positions.Length; i++)
            {
                try
                {
                    positions[i] = clazz.GetConstructor().NewInstance<U>();
                }
                catch (ReflectiveOperationException e)
                {
                    // shouldn't happen; Position class should have no-arg constructor.
                    throw new InvalidOperationException(nameof(ReflectiveOperationException), e);
                }
            }
        }

        // Next array index to write to in positions:
        private int nextWrite;
        // Next position to write:
        private int nextPos;
        // How many valid Position instances are held in the
        // positions array:
        private int count;
        internal void Reset()
        {
            nextWrite--;
            while (count > 0)
            {
                if (nextWrite == -1)
                {
                    nextWrite = positions.Length - 1;
                }

                positions[nextWrite--].Reset();
                count--;
            }

            nextWrite = 0;
            nextPos = 0;
            count = 0;
        }

        /// <summary>
        /// Get Position instance for this absolute position; this is allowed to be arbitrarily far "in
        /// the future" but cannot be before the last freeBefore.
        /// </summary>
        public U Get(int pos)
        {
            while (pos >= nextPos)
            {
                // System.out.println("count=" + count + " vs len=" + positions.length);
                if (count == positions.Length)
                {
                    // Position[] newPositions =
                    //    new Position[ArrayUtil.oversize(1 + count, RamUsageEstimator.NUM_BYTES_OBJECT_REF)];
                    U[] newPositions = (U[])Array.CreateInstance(clazz, ArrayUtil.Oversize(1 + count, RamUsageEstimator.NUM_BYTES_OBJECT_REF));
                    // System.out.println("grow positions " + newPositions.length);
                    Array.Copy(positions, nextWrite, newPositions, 0, positions.Length - nextWrite);
                    Array.Copy(positions, 0, newPositions, positions.Length - nextWrite, nextWrite);
                    for (int i = positions.Length; i < newPositions.Length; i++)
                    {
                        try
                        {
                            newPositions[i] = clazz.GetConstructor().NewInstance<U>();
                        }
                        catch (ReflectiveOperationException e)
                        {
                            // shouldn't happen
                            throw new InvalidOperationException(nameof(ReflectiveOperationException), e);
                        }
                    }

                    nextWrite = positions.Length;
                    positions = newPositions;
                }

                if (nextWrite == positions.Length)
                {
                    nextWrite = 0;
                }

                // Should have already been reset:
                if (Asserts.Enabled && !(positions[nextWrite].count == 0))
                    throw new InvalidOperationException("positions[nextWrite].count==0");
                positions[nextWrite++].pos = nextPos++;
                count++;
            }

            if (Asserts.Enabled && !InBounds(pos))
                throw new InvalidOperationException("InBounds(pos)");
            int index = GetIndex(pos);
            if (Asserts.Enabled && !(positions[index].pos == pos))
                throw new InvalidOperationException("positions[index].pos==pos");
            return positions[index];
        }

        internal int GetNextPos()
        {
            return nextPos;
        }

        // For assert:
        private bool InBounds(int pos)
        {
            return pos < nextPos && pos >= nextPos - count;
        }

        private int GetIndex(int pos)
        {
            int index = nextWrite - (nextPos - pos);
            if (index < 0)
            {
                index += positions.Length;
            }

            return index;
        }

        public void FreeBefore(int pos)
        {
            int toFree = count - (nextPos - pos);
            if (Asserts.Enabled && !(toFree >= 0))
                throw new InvalidOperationException("toFree>=0");
            if (Asserts.Enabled && !(toFree <= count))
                throw new InvalidOperationException("toFree<=count");
            int index = nextWrite - count;
            if (index < 0)
            {
                index += positions.Length;
            }

            for (int i = 0; i < toFree; i++)
            {
                if (index == positions.Length)
                {
                    index = 0;
                }

                // System.out.println("  fb idx=" + index);
                positions[index].Reset();
                index++;
            }

            count -= toFree;
        }

        public U this[int pos]
        {
            get
            {
                return Get(pos);
            }
        }
    }
}
