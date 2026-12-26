using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;

namespace Lucene.Search.UHighlight;

/// <summary>
/// Provides a base class for analysis based offset strategies to extend from. Requires an Analyzer
/// and provides an override-able method for altering how the TokenStream is created.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public abstract class AnalysisOffsetStrategy : FieldOffsetStrategy
{
    protected readonly Analyzer analyzer;

    public AnalysisOffsetStrategy(UHComponents components, Analyzer analyzer) : base(components)
    {
        this.analyzer = analyzer;
        if (analyzer.GetOffsetGap(Field) != 1)
        { // note: 1 is the default. It is RARELY changed.
            throw new ArgumentException("offset gap of the provided analyzer should be 1 (field " + Field + ")");
        }
    }

    public sealed override UnifiedHighlighter.OffsetSource OffsetSource => UnifiedHighlighter.OffsetSource.Analysis;

    protected virtual TokenStream TokenStream(string content)
    {
        // If there is no splitChar in content then we needn't wrap:
        int splitCharIdx = content.IndexOf(UnifiedHighlighter.MultivalSepChar);
        if (splitCharIdx == -1)
        {
            return analyzer.GetTokenStream(Field, content);
        }

        TokenStream subTokenStream = analyzer.GetTokenStream(Field, content.SubstringFromTo(0, splitCharIdx));

        return new MultiValueTokenStream(subTokenStream, Field, analyzer, content, UnifiedHighlighter.MultivalSepChar, splitCharIdx);
    }

    /// <summary>
    /// <para>
    /// Wraps an <see cref="Analyzer"/> and string text that represents multiple values delimited by a
    /// specified character. This exposes a TokenStream that matches what would get indexed considering
    /// the <see cref="Analyzer.GetPositionIncrementGap(string)"/>. Currently this assumes <see cref="Analyzer.GetOffsetGap(string)"/> is 1; an exception will be thrown if it isn't.
    /// </para>
    /// <para>
    /// It would be more orthogonal for this to be an Analyzer since we're wrapping an Analyzer but
    /// doing so seems like more work. The underlying components see a Reader not a String -- and the
    /// String is easy to split up without redundant buffering.
    /// </para>
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    // TODO we could make this go away.  MemoryIndexOffsetStrategy could simply split and analyze each
    // value into the
    //   MemoryIndex. TokenStreamOffsetStrategy's hack TokenStreamPostingsEnum could incorporate this
    // logic,
    //   albeit with less code, less hack.
    private sealed class MultiValueTokenStream : TokenFilter
    {
        private readonly string fieldName;
        private readonly Analyzer indexAnalyzer;
        private readonly string content;
        private readonly char splitChar;

        private readonly IPositionIncrementAttribute posIncAtt;
        private readonly IOffsetAttribute offsetAtt;

        private int startValIdx = 0;
        private int endValIdx;
        private int remainingPosInc = 0;

        internal MultiValueTokenStream(TokenStream subTokenStream, string fieldName, Analyzer indexAnalyzer, string content, char splitChar, int splitCharIdx) : base(subTokenStream)
        {
            posIncAtt = AddAttribute<IPositionIncrementAttribute>();
            offsetAtt = AddAttribute<IOffsetAttribute>();
            this.fieldName = fieldName;
            this.indexAnalyzer = indexAnalyzer;
            this.content = content;
            this.splitChar = splitChar;
            this.endValIdx = splitCharIdx;
        }

        public override void Reset()
        {
            if (startValIdx != 0)
            {
                throw new InvalidOperationException("This TokenStream wasn't developed to be re-used.");
                // ... although we could if a need for it arises.
            }

            base.Reset();
        }

        public override bool IncrementToken()
        {
            while (true)
            {
                if (input.IncrementToken())
                {
                    // Position tracking:
                    if (remainingPosInc > 0)
                    {
                        // usually true first token of additional values (not first val)
                        posIncAtt.PositionIncrement = remainingPosInc + posIncAtt.PositionIncrement;
                        remainingPosInc = 0; // reset
                    }
                    // Offset tracking:
                    offsetAtt.SetOffset(startValIdx + offsetAtt.StartOffset, startValIdx + offsetAtt.EndOffset);
                    return true;
                }

                if (endValIdx == content.Length)
                { // no more
                    return false;
                }

                input.End(); // might adjust position increment
                remainingPosInc += posIncAtt.PositionIncrement;
                input.Dispose();
                remainingPosInc += indexAnalyzer.GetPositionIncrementGap(fieldName);

                // Get new tokenStream based on next segment divided by the splitChar
                startValIdx = endValIdx + 1;
                endValIdx = content.IndexOf(splitChar, startValIdx);
                if (endValIdx == -1)
                { // EOF
                    endValIdx = content.Length;
                }

                TokenStream tokenStream = indexAnalyzer.GetTokenStream(fieldName, content.SubstringFromTo(startValIdx, endValIdx));
                if (tokenStream != input)
                { // (input is defined in TokenFilter set in the constructor)
                    // This is a grand trick we do -- knowing that the analyzer's re-use strategy is going to
                    // produce the
                    // very same tokenStream instance and thus have the same AttributeSource as this wrapping
                    // TokenStream
                    // since we used it as our input in the constructor.
                    // Were this not the case, we'd have to copy every attribute of interest since we can't
                    // alter the
                    // AttributeSource of this wrapping TokenStream post-construction (it's all
                    // private/final).
                    // If this is a problem, we could do that instead; maybe with a custom CharTermAttribute
                    // that allows
                    // us to easily set the char[] reference without literally copying char by char.
                    throw new InvalidOperationException("Require TokenStream re-use.  Unsupported re-use strategy?: " + indexAnalyzer.ReuseStrategy);
                }

                tokenStream.Reset();
            } // while loop to increment token of this new value
        }

        public override void End()
        {
            base.End();
            // Offset tracking:
            offsetAtt.SetOffset(startValIdx + offsetAtt.StartOffset, startValIdx + offsetAtt.EndOffset);
        }
    }
}
