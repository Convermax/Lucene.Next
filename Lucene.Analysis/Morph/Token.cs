namespace Lucene.Analysis.Morph;

/// <summary>
/// Analyzed token with morphological data.
/// </summary>
public abstract class Token
{
    protected readonly char[] surfaceForm;
    protected readonly int offset;
    protected readonly int length;
    protected readonly int startOffset;
    protected readonly int endOffset;
    protected int posIncr = 1;
    protected int posLen = 1;
    protected readonly TokenType type;
    protected Token(char[] surfaceForm, int offset, int length, int startOffset, int endOffset, TokenType type)
    {
        this.surfaceForm = surfaceForm;
        this.offset = offset;
        this.length = length;
        this.startOffset = startOffset;
        this.endOffset = endOffset;
        this.type = type;
    }

    /// <summary>
    /// </summary>
    /// <returns>surfaceForm</returns>
    public virtual char[] SurfaceForm => surfaceForm;

    /// <summary>
    /// </summary>
    /// <returns>offset into surfaceForm</returns>
    public virtual int Offset => offset;

    /// <summary>
    /// </summary>
    /// <returns>length of surfaceForm</returns>
    public virtual int Length => length;

    /// <summary>
    /// </summary>
    /// <returns>surfaceForm as a String</returns>
    public virtual string SurfaceFormString => new string(surfaceForm, offset, length);

    /// <summary>
    /// Get the start offset of the term in the analyzed text.
    /// </summary>
    public virtual int StartOffset => startOffset;

    /// <summary>
    /// Get the end offset of the term in the analyzed text.
    /// </summary>
    public virtual int EndOffset => endOffset;

    public virtual int PositionIncrement
    {
        get => posIncr;
        set => this.posIncr = value;
    }

    /// <summary>
    /// Gets or sets the position length (in tokens) of this token. For normal tokens this is 1; for compound
    /// tokens it's &gt; 1.
    /// </summary>
    public virtual int PositionLength
    {
        get => posLen;
        set => this.posLen = value;
    }

    /// <summary>
    /// Returns the type of this token
    /// </summary>
    public new virtual TokenType GetType()
    {
        return type;
    }
}
