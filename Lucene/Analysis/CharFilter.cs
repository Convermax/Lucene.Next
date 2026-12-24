namespace Lucene.Analysis;

/// <summary>
/// <para>
/// Subclasses of CharFilter can be chained to filter a Reader They can be used as <see cref="TextReader"/> with additional offset correction. <see cref="Tokenizer"/>s will automatically use
/// <c>CorrectOffset</c> if a CharFilter subclass is used.
/// </para>
/// <para>
/// This class is abstract: at a minimum you must implement <c>Read(char[], int, int)</c>,
/// transforming the input in some way from <c>Input</c>, and <c>Correct(int)</c> to adjust the
/// offsets to match the originals.
/// </para>
/// <para>
/// You can optionally provide more efficient implementations of additional methods like <c>Read()</c>, <c>Read(char[])</c>, <c>Read(java.nio.CharBuffer)</c>, but this is not required.
/// </para>
/// <para>
/// For examples and integration with <see cref="Analyzer"/>, see the Analysis package documentation.
/// </para>
/// </summary>
public abstract class CharFilter : TextReader
{
    /// <summary>
    /// The underlying character-input stream.
    /// </summary>
    protected readonly TextReader input;
    /// <summary>
    /// Create a new CharFilter wrapping the provided reader.
    /// </summary>
    /// <param name = "input">a Reader, can also be a CharFilter for chaining.</param>
    public CharFilter(TextReader input)
    {
        this.input = input;
    }

    /// <summary>
    /// <para>
    /// Closes the underlying input stream.
    /// </para>
    /// <para>
    /// <b>NOTE:</b> The default implementation closes the input Reader, so be sure to call <c>super.close()</c> when overriding this method.
    /// </para>
    /// </summary>
    protected override void Dispose(bool disposing)
    {
        input.Dispose();
    }

    /// <summary>
    /// Subclasses override to correct the current offset.
    /// </summary>
    /// <param name = "currentOff">current offset</param>
    /// <returns>corrected offset</returns>
    protected abstract int Correct(int currentOff);
    /// <summary>
    /// Chains the corrected offset through the input CharFilter(s).
    /// </summary>
    public int CorrectOffset(int currentOff)
    {
        int corrected = Correct(currentOff);
        return (input is CharFilter charFilter) ? charFilter.CorrectOffset(corrected) : corrected;
    }

    public abstract override int Read(char[] buffer, int index, int count);

    public override int Read()
    {
        var buffer = new char[1];
        int count = Read(buffer, 0, 1);
        return (count < 1) ? -1 : buffer[0];
    }
}
