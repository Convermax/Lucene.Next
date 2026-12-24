using Lucene.Util;

namespace Lucene.Analysis;

/// <summary>
/// <para>
/// A Tokenizer is a TokenStream whose input is a Reader.
/// </para>
/// <para>
/// This is an abstract class; subclasses must override <c>IncrementToken()</c>
/// </para>
/// <para>
/// NOTE: Subclasses overriding <c>IncrementToken()</c> must call <c>AttributeSource.ClearAttributes()</c> before setting attributes.
/// </para>
/// </summary>
public abstract class Tokenizer : TokenStream
{
    /// <summary>
    /// The text source for this Tokenizer.
    /// </summary>
    protected TextReader input = ILLEGAL_STATE_READER;
    /// <summary>
    /// Pending reader: not actually assigned to input until reset()
    /// </summary>
    private TextReader inputPending = ILLEGAL_STATE_READER;
    /// <summary>
    /// Construct a tokenizer with no input, awaiting a call to <see cref="SetReader(TextReader)"/> to
    /// provide input.
    /// </summary>
    protected Tokenizer()
    {
    }

    /// <summary>
    /// Construct a tokenizer with no input, awaiting a call to <see cref="SetReader(TextReader)"/> to
    /// provide input.
    /// </summary>
    /// <param name="factory">attribute factory.</param>
    protected Tokenizer(AttributeFactory factory) : base(factory)
    {
    }

    /// <summary>
    /// <para>
    /// <inheritdoc/>
    /// </para>
    /// <para>
    /// <b>NOTE:</b> The default implementation closes the input Reader, so be sure to call <c>super.close()</c> when overriding this method.
    /// </para>
    /// </summary>
    public override void Dispose()
    {
        input.Dispose();
        // LUCENE-2387: don't hold onto Reader after close, so
        // GC can reclaim
        inputPending = input = ILLEGAL_STATE_READER;
    }

    /// <summary>
    /// Return the corrected offset. If <c>Input</c> is a <see cref="CharFilter"/> subclass this method
    /// calls <see cref="CharFilter.CorrectOffset"/>, else returns <c>currentOff</c>.
    /// </summary>
    /// <param name="currentOff">offset as seen in the output</param>
    /// <returns>corrected offset based on the input</returns>
    /// <seealso cref="CharFilter.CorrectOffset"/>
    protected int CorrectOffset(int currentOff)
    {
        return (input is CharFilter charFilter) ? charFilter.CorrectOffset(currentOff) : currentOff;
    }

    /// <summary>
    /// Expert: Set a new reader on the Tokenizer. Typically, an analyzer (in its tokenStream method)
    /// will use this to re-use a previously created tokenizer.
    /// </summary>
    public void SetReader(TextReader input)
    {
        if (input == null)
        {
            throw new NullReferenceException("input must not be null");
        }
        else if (this.input != ILLEGAL_STATE_READER)
        {
            throw new InvalidOperationException("TokenStream contract violation: close() call missing");
        }

        this.inputPending = input;
        SetReaderTestPoint();
    }

    public override void Reset()
    {
        base.Reset();
        input = inputPending;
        inputPending = ILLEGAL_STATE_READER;
    }

    /// <summary>
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    protected virtual void SetReaderTestPoint()
    {
    }

    private static readonly TextReader ILLEGAL_STATE_READER = new AnonymousTextReader();
    private sealed class AnonymousTextReader : TextReader
    {
        public override int Read()
        {
            throw new InvalidOperationException("TokenStream contract violation: reset()/close() call missing, " + "reset() called multiple times, or subclass does not call super.reset(). " + "Please see Javadocs of TokenStream class for more information about the correct consuming workflow.");
        }
    }
}
