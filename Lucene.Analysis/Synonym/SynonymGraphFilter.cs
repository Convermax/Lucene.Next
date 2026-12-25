using Lucene.Analysis.TokenAttributes;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Fst;

namespace Lucene.Analysis.Synonym;

/// <summary>
/// <para>
/// Applies single- or multi-token synonyms from a <see cref="SynonymMap"/> to an incoming <see cref="Lucene.Analysis.TokenStream"/>, producing a fully correct graph output. This is a replacement for <see cref="SynonymFilter"/>, which produces incorrect graphs for multi-token synonyms.
/// </para>
/// <para>
/// However, if you use this during indexing, you must follow it with <see cref="Lucene.Analysis.Core.FlattenGraphFilter"/>
/// to squash tokens on top of one another like <see cref="SynonymFilter"/>, because the indexer can't
/// directly consume a graph. To get fully correct positional queries when your synonym replacements
/// are multiple tokens, you should instead apply synonyms using this <c>TokenFilter</c> at query
/// time and translate the resulting graph to a <c>TermAutomatonQuery</c> e.g. using <c>TokenStreamToTermAutomatonQuery</c>.
/// </para>
/// <para>
/// <b>NOTE</b>: this cannot consume an incoming graph; results will be undefined.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class SynonymGraphFilter : TokenFilter
{
    public static readonly string TYPE_SYNONYM = "SYNONYM";
    private readonly ICharTermAttribute termAtt;
    private readonly IPositionIncrementAttribute posIncrAtt;
    private readonly IPositionLengthAttribute posLenAtt;
    private readonly ITypeAttribute typeAtt;
    private readonly IOffsetAttribute offsetAtt;
    private readonly SynonymMap synonyms;
    private readonly bool ignoreCase;
    private readonly FST<BytesRef> fst;
    private readonly FST.BytesReader fstReader;
    private readonly FST.Arc<BytesRef> scratchArc;
    private readonly ByteArrayDataInput bytesReader = new ByteArrayDataInput();
    private readonly BytesRef scratchBytes = new BytesRef();
    private readonly CharsRefBuilder scratchChars = new CharsRefBuilder();
    private readonly LinkedList<BufferedOutputToken> outputBuffer = new LinkedList<BufferedOutputToken>();
    private int nextNodeOut;
    private int lastNodeOut;
    private int maxLookaheadUsed;
    // For testing:
    private int captureCount;
    private bool liveToken;
    // Start/end offset of the current match:
    private int matchStartOffset;
    private int matchEndOffset;
    // True once the input TokenStream is exhausted:
    private bool finished;
    private int lookaheadNextRead;
    private int lookaheadNextWrite;
    private RollingBuffer<BufferedInputToken> lookahead = new AnonymousRollingBuffer();
    private sealed class AnonymousRollingBuffer : RollingBuffer<BufferedInputToken>
    {
        public AnonymousRollingBuffer() : base(NewInstance)
        {
        }

        internal new static BufferedInputToken NewInstance()
        {
            return new BufferedInputToken();
        }
    }

    internal class BufferedInputToken : RollingBuffer.IResettable
    {
        internal readonly CharsRefBuilder term = new CharsRefBuilder();
        internal AttributeSource.State state;
        internal int startOffset = -1;
        internal int endOffset = -1;
        public virtual void Reset()
        {
            state = null;
            term.Clear();
            // Intentionally invalid to ferret out bugs:
            startOffset = -1;
            endOffset = -1;
        }
    }

    /// <summary>
    /// </summary>
    /// <param name = "state">Non-null if this was an incoming token:</param>
    record BufferedOutputToken(State state, string term, int startNode, int endNode)
    {
    }

    /// <summary>
    /// Apply previously built synonyms to incoming tokens.
    /// </summary>
    /// <param name="input">input tokenstream</param>
    /// <param name="synonyms">synonym map</param>
    /// <param name="ignoreCase">case-folds input for matching with <c>char.ToLowerCase(int)</c>. Note,
    ///     if you set this to true, it's your responsibility to lowercase the input entries when you
    ///     create the <see cref="SynonymMap"/></param>
    public SynonymGraphFilter(TokenStream input, SynonymMap synonyms, bool ignoreCase) : base(input)
    {
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        posIncrAtt = AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
        posLenAtt = AddAttribute<IPositionLengthAttribute>(typeof(IPositionLengthAttribute));
        typeAtt = AddAttribute<ITypeAttribute>(typeof(ITypeAttribute));
        offsetAtt = AddAttribute<IOffsetAttribute>(typeof(IOffsetAttribute));
        this.synonyms = synonyms;
        this.fst = synonyms.fst;
        if (fst == null)
        {
            throw new ArgumentException("fst must be non-null");
        }

        this.fstReader = fst.GetBytesReader();
        scratchArc = new FST.Arc<BytesRef>();
        this.ignoreCase = ignoreCase;
    }

    public override bool IncrementToken()
    {
        if (Asserts.Enabled && !(lastNodeOut <= nextNodeOut))
            throw new InvalidOperationException("lastNodeOut<=nextNodeOut");
        if (outputBuffer.IsEmpty() == false)
        {
            // We still have pending outputs from a prior synonym match:
            ReleaseBufferedToken();
            // System.out.println("  syn: ret buffered=" + this);
            if (Asserts.Enabled && !(liveToken == false))
                throw new InvalidOperationException("liveToken==false");
            return true;
        }

        if (Parse())
        {
            // A new match was found:
            ReleaseBufferedToken();
            // System.out.println("  syn: after parse, ret buffered=" + this);
            if (Asserts.Enabled && !(liveToken == false))
                throw new InvalidOperationException("liveToken==false");
            return true;
        }

        if (lookaheadNextRead == lookaheadNextWrite)
        {
            // Fast path: parse pulled one token, but it didn't match
            // the start for any synonym, so we now return it "live" w/o having
            // cloned all of its atts:
            if (finished)
            {
                // System.out.println("  syn: ret END");
                return false;
            }

            if (Asserts.Enabled && !liveToken)
                throw new InvalidOperationException("liveToken");
            liveToken = false; // NOTE: no need to change posInc since it's relative, i.e. whatever
                               // node our output is upto will just increase by the incoming posInc.
                               // We also don't need to change posLen, but only because we cannot
                               // consume a graph, so the incoming token can never span a future
                               // synonym match.
        }
        else
        {
            // We still have buffered lookahead tokens from a previous
            // parse attempt that required lookahead; just replay them now:
            // System.out.println("  restore buffer");
            if (Asserts.Enabled && !(lookaheadNextRead < lookaheadNextWrite))
                throw new InvalidOperationException("read=" + lookaheadNextRead + " write=" + lookaheadNextWrite);
            BufferedInputToken token = lookahead[lookaheadNextRead];
            lookaheadNextRead++;
            RestoreState(token.state);
            lookahead.FreeBefore(lookaheadNextRead);
            // System.out.println("  after restore offset=" + offsetAtt.startOffset() + "-" +
            // offsetAtt.endOffset());
            if (Asserts.Enabled && !(liveToken == false))
                throw new InvalidOperationException("liveToken==false");
        }

        lastNodeOut += posIncrAtt.GetPositionIncrement();
        nextNodeOut = lastNodeOut + posLenAtt.GetPositionLength();
        return true;
    }

    private void ReleaseBufferedToken()
    {
        BufferedOutputToken token = outputBuffer.PollFirst();
        if (token.state != null)
        {
            // This is an original input token (keepOrig=true case):
            // System.out.println("    hasState");
            RestoreState(token.state); // System.out.println("    startOffset=" + offsetAtt.startOffset() + " endOffset=" +
                                       // offsetAtt.endOffset());
        }
        else
        {
            ClearAttributes();
            // System.out.println("    no state");
            termAtt.Append(token.term);
            // We better have a match already:
            if (Asserts.Enabled && !(matchStartOffset != -1))
                throw new InvalidOperationException("matchStartOffset!=-1");
            offsetAtt.SetOffset(matchStartOffset, matchEndOffset);
            // System.out.println("    startOffset=" + matchStartOffset + " endOffset=" + matchEndOffset);
            typeAtt.SetType(TYPE_SYNONYM);
        }

        posIncrAtt.SetPositionIncrement(token.startNode - lastNodeOut);
        lastNodeOut = token.startNode;
        posLenAtt.SetPositionLength(token.endNode - token.startNode);
    }

    /// <summary>
    /// Scans the next input token(s) to see if a synonym matches. Returns true if a match was found.
    /// </summary>
    private bool Parse()
    {
        // System.out.println(Thread.currentThread().getName() + ": S: parse: " +
        // System.identityHashCode(this));
        // Holds the longest match we've seen so far:
        BytesRef matchOutput = null;
        int matchInputLength = 0;
        BytesRef pendingOutput = fst.outputs.GetNoOutput();
        fst.GetFirstArc(scratchArc);
        if (Asserts.Enabled && !(scratchArc.Output() == fst.outputs.GetNoOutput()))
            throw new InvalidOperationException("scratchArc.Output()==fst.outputs.GetNoOutput()");
        // How many tokens in the current match
        int matchLength = 0;
        bool doFinalCapture = false;
        int lookaheadUpto = lookaheadNextRead;
        matchStartOffset = -1;
        //byToken:
        while (true)
        {
            // System.out.println("  cycle lookaheadUpto=" + lookaheadUpto + " maxPos=" +
            // lookahead.getMaxPos());
            // Pull next token's chars:
            char[] buffer;
            int bufferLen;
            int inputEndOffset;
            if (lookaheadUpto <= lookahead.GetMaxPos())
            {
                // Still in our lookahead buffer
                BufferedInputToken token = lookahead[lookaheadUpto];
                lookaheadUpto++;
                buffer = token.term.Chars();
                bufferLen = token.term.Length();
                inputEndOffset = token.endOffset;
                // System.out.println("    use buffer now max=" + lookahead.getMaxPos());
                if (matchStartOffset == -1)
                {
                    matchStartOffset = token.startOffset;
                }
            }
            else
            {
                if (Asserts.Enabled && !(finished || liveToken == false))
                    throw new InvalidOperationException("finished||liveToken==false");
                if (finished)
                {
                    // System.out.println("    break: finished");
                    break;
                }
                else if (input.IncrementToken())
                {
                    // System.out.println("    input.incrToken");
                    liveToken = true;
                    buffer = termAtt.Buffer;
                    bufferLen = termAtt.Length;
                    if (matchStartOffset == -1)
                    {
                        matchStartOffset = offsetAtt.StartOffset();
                    }

                    inputEndOffset = offsetAtt.EndOffset();
                    lookaheadUpto++;
                }
                else
                {
                    // No more input tokens
                    finished = true;
                    // System.out.println("    break: now set finished");
                    break;
                }
            }

            matchLength++;
            // System.out.println("    cycle term=" + new String(buffer, 0, bufferLen));
            // Run each char in this token through the FST:
            int bufUpto = 0;
            while (bufUpto < bufferLen)
            {
                int codePoint = Character.CodePointAt(buffer, bufUpto, bufferLen);
                if (fst.FindTargetArc(ignoreCase ? CharUtils.ToLower(codePoint) : codePoint, scratchArc, scratchArc, fstReader) == null)
                {
                    goto byTokenEnd;
                }

                // Accum the output
                pendingOutput = fst.outputs.Add(pendingOutput, scratchArc.Output());
                bufUpto += Character.CharCount(codePoint);
            }

            if (Asserts.Enabled && !(bufUpto == bufferLen))
                throw new InvalidOperationException("bufUpto==bufferLen");
            // OK, entire token matched; now see if this is a final
            // state in the FST (a match):
            if (scratchArc.IsFinal())
            {
                matchOutput = fst.outputs.Add(pendingOutput, scratchArc.NextFinalOutput());
                matchInputLength = matchLength;
                matchEndOffset = inputEndOffset; // System.out.println("    ** match");
            }

            // See if the FST can continue matching (ie, needs to
            // see the next input token):
            if (fst.FindTargetArc(SynonymMap.WORD_SEPARATOR, scratchArc, scratchArc, fstReader) == null)
            {
                // No further rules can match here; we're done
                // searching for matching rules starting at the
                // current input position.
                break;
            }
            else
            {
                // More matching is possible -- accum the output (if
                // any) of the WORD_SEP arc:
                pendingOutput = fst.outputs.Add(pendingOutput, scratchArc.Output());
                doFinalCapture = true;
                if (liveToken)
                {
                    Capture();
                }
            }
        }

    byTokenEnd:

        if (doFinalCapture && liveToken && finished == false)
        {
            // Must capture the final token if we captured any prior tokens:
            Capture();
        }

        if (matchOutput != null)
        {
            if (liveToken)
            {
                // Single input token synonym; we must buffer it now:
                Capture();
            }

            // There is a match!
            BufferOutputTokens(matchOutput, matchInputLength);
            lookaheadNextRead += matchInputLength;
            // System.out.println("  precmatch; set lookaheadNextRead=" + lookaheadNextRead + " now max="
            // + lookahead.getMaxPos());
            lookahead.FreeBefore(lookaheadNextRead);
            // System.out.println("  match; set lookaheadNextRead=" + lookaheadNextRead + " now max=" +
            // lookahead.getMaxPos());
            return true;
        }
        else
        {
            // System.out.println("  no match; lookaheadNextRead=" + lookaheadNextRead);
            return false;
        } // System.out.println("  parse done inputSkipCount=" + inputSkipCount + " nextRead=" + nextRead
          // + " nextWrite=" + nextWrite);
    }

    /// <summary>
    /// Expands the output graph into the necessary tokens, adding synonyms as side paths parallel to
    /// the input tokens, and buffers them in the output token buffer.
    /// </summary>
    private void BufferOutputTokens(BytesRef bytes, int matchInputLength)
    {
        bytesReader.Reset(bytes.bytes, bytes.offset, bytes.length);
        int code = bytesReader.ReadVInt();
        bool keepOrig = (code & 0x1) == 0;
        // System.out.println("  buffer: keepOrig=" + keepOrig + " matchInputLength=" +
        // matchInputLength);
        // How many nodes along all paths; we need this to assign the
        // node ID for the final end node where all paths merge back:
        int totalPathNodes;
        if (keepOrig)
        {
            if (Asserts.Enabled && !(matchInputLength > 0))
                throw new InvalidOperationException("matchInputLength>0");
            totalPathNodes = matchInputLength - 1;
        }
        else
        {
            totalPathNodes = 0;
        }

        // How many synonyms we will insert over this match:
        int count = code >>> 1;
        // TODO: we could encode this instead into the FST:
        // 1st pass: count how many new nodes we need
        IList<IList<string>> paths = new List<IList<string>>();
        for (int outputIDX = 0; outputIDX < count; outputIDX++)
        {
            int wordID = bytesReader.ReadVInt();
            synonyms.words.Get(wordID, scratchBytes);
            scratchChars.CopyUTF8Bytes(scratchBytes);
            int lastStart = 0;
            IList<string> path = new List<string>();
            paths.Add(path);
            int chEnd = scratchChars.Length();
            for (int chUpto = 0; chUpto <= chEnd; chUpto++)
            {
                if (chUpto == chEnd || scratchChars.CharAt(chUpto) == SynonymMap.WORD_SEPARATOR)
                {
                    path.Add(new string(scratchChars.Chars(), lastStart, chUpto - lastStart));
                    lastStart = 1 + chUpto;
                }
            }

            if (Asserts.Enabled && !(path.Count > 0))
                throw new InvalidOperationException("path.Count>0");
            totalPathNodes += path.Count - 1;
        }

        int startNode = nextNodeOut;
        int endNode = startNode + totalPathNodes + 1;
        // System.out.println("  " + paths.size() + " new side-paths");
        // First, fanout all tokens departing start node for these new side paths:
        int newNodeCount = 0;
        foreach (IList<string> path in paths)
        {
            int pathEndNode;
            // System.out.println("    path size=" + path.size());
            if (path.Count == 1)
            {
                // Single token output, so there are no intermediate nodes:
                pathEndNode = endNode;
            }
            else
            {
                pathEndNode = nextNodeOut + newNodeCount + 1;
                newNodeCount += path.Count - 1;
            }

            outputBuffer.Add(new BufferedOutputToken(null, path[0], startNode, pathEndNode));
        }

        // We must do the original tokens last, else the offsets "go backwards":
        if (keepOrig)
        {
            BufferedInputToken token = lookahead[lookaheadNextRead];
            int inputEndNode;
            if (matchInputLength == 1)
            {
                // Single token matched input, so there are no intermediate nodes:
                inputEndNode = endNode;
            }
            else
            {
                inputEndNode = nextNodeOut + newNodeCount + 1;
            }

            outputBuffer.Add(new BufferedOutputToken(token.state, token.term.ToString(), startNode, inputEndNode));
        }

        nextNodeOut = endNode;
        // Do full side-path for each syn output:
        for (int pathID = 0; pathID < paths.Count; pathID++)
        {
            IList<string> path = paths[pathID];
            if (path.Count > 1)
            {
                int lastNode = outputBuffer.ElementAt(pathID).endNode;
                for (int i = 1; i < path.Count - 1; i++)
                {
                    outputBuffer.Add(new BufferedOutputToken(null, path[i], lastNode, lastNode + 1));
                    lastNode++;
                }

                outputBuffer.Add(new BufferedOutputToken(null, path[path.Count - 1], lastNode, endNode));
            }
        }

        if (keepOrig && matchInputLength > 1)
        {
            // Do full "side path" with the original tokens:
            int lastNode = outputBuffer.ElementAt(paths.Count).endNode;
            for (int i = 1; i < matchInputLength - 1; i++)
            {
                BufferedInputToken subtoken = lookahead[lookaheadNextRead + i];
                outputBuffer.Add(new BufferedOutputToken(subtoken.state, subtoken.term.ToString(), lastNode, lastNode + 1));
                lastNode++;
            }

            BufferedInputToken token = lookahead[lookaheadNextRead + matchInputLength - 1];
            outputBuffer.Add(new BufferedOutputToken(token.state, token.term.ToString(), lastNode, endNode));
        } /*
    System.out.println("  after buffer: " + outputBuffer.size() + " tokens:");
    for(BufferedOutputToken token : outputBuffer) {
      System.out.println("    tok: " + token.term + " startNode=" + token.startNode + " endNode=" + token.endNode);
    }
    */
    }

    /// <summary>
    /// Buffers the current input token into lookahead buffer.
    /// </summary>
    private void Capture()
    {
        if (Asserts.Enabled && !liveToken)
            throw new InvalidOperationException("liveToken");
        liveToken = false;
        BufferedInputToken token = lookahead[lookaheadNextWrite];
        lookaheadNextWrite++;
        token.state = CaptureState();
        token.startOffset = offsetAtt.StartOffset();
        token.endOffset = offsetAtt.EndOffset();
        if (Asserts.Enabled && !(token.term.Length() == 0))
            throw new InvalidOperationException("token.term.Length()==0");
        token.term.Append(termAtt);
        captureCount++;
        maxLookaheadUsed = Math.Max(maxLookaheadUsed, lookahead.GetBufferSize()); // System.out.println("  maxLookaheadUsed=" + maxLookaheadUsed);
    }

    public override void Reset()
    {
        base.Reset();
        lookahead.Reset();
        lookaheadNextWrite = 0;
        lookaheadNextRead = 0;
        captureCount = 0;
        lastNodeOut = -1;
        nextNodeOut = 0;
        matchStartOffset = -1;
        matchEndOffset = -1;
        finished = false;
        liveToken = false;
        outputBuffer.Clear();
        maxLookaheadUsed = 0; // System.out.println("S: reset");
    }

    // for testing
    internal int GetCaptureCount()
    {
        return captureCount;
    }

    // for testing
    internal int GetMaxLookaheadUsed()
    {
        return maxLookaheadUsed;
    }
}
