// Clean-room implementation based on public Java SE StringCharacterIterator documentation.
namespace Lucene.Support;

public sealed class StringCharacterIterator : CharacterIterator
{
    private string text;
    private int begin;
    private int end;
    private int pos;

    public StringCharacterIterator(string text) : this(text, 0)
    {
    }

    public StringCharacterIterator(string text, int pos) : this(text, 0, text?.Length ?? 0, pos)
    {
    }

    public StringCharacterIterator(string text, int begin, int end, int pos)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (begin < 0 || begin > end || end > text.Length)
            throw new ArgumentException("Invalid substring range");
        if (pos < begin || pos > end)
            throw new ArgumentException("Invalid position");

        this.text = text;
        this.begin = begin;
        this.end = end;
        this.pos = pos;
    }

    internal string RawText => text;

    public void SetText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        this.text = text;
        this.begin = 0;
        this.end = text.Length;
        this.pos = 0;
    }

    public override char First()
    {
        pos = begin;
        return Current;
    }

    public override char Last()
    {
        pos = end != begin ? end - 1 : end;
        return Current;
    }

    public override char SetIndex(int position)
    {
        if (position < begin || position > end)
            throw new ArgumentException("Invalid index");
        pos = position;
        return Current;
    }

    public override char Current => pos >= begin && pos < end ? text[pos] : Done;

    public override char Next()
    {
        if (pos < end - 1)
        {
            pos++;
            return text[pos];
        }
        pos = end;
        return Done;
    }

    public override char Previous()
    {
        if (pos > begin)
        {
            pos--;
            return text[pos];
        }
        return Done;
    }

    public override int BeginIndex => begin;

    public override int EndIndex => end;

    public override int Index => pos;

    public override bool Equals(object? obj)
    {
        if (ReferenceEquals(this, obj))
            return true;
        if (obj is not StringCharacterIterator other)
            return false;
        return pos == other.pos
            && begin == other.begin
            && end == other.end
            && string.Equals(text, other.text, StringComparison.Ordinal);
    }

    public override int GetHashCode()
    {
        return text.GetHashCode(StringComparison.Ordinal) ^ pos ^ begin ^ end;
    }

    public override object Clone()
    {
        return MemberwiseClone();
    }
}
