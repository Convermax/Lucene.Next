namespace Lucene.Search.MatchHighlight;

/// <summary>
/// A <see cref="CharacterIterator"/> over a <see cref="string"/>.
/// </summary>
internal sealed class CharSequenceIterator : CharacterIterator
{
    private readonly string text;

    private int begin;
    private int end;
    private int pos;

    public CharSequenceIterator(string text)
    {
        this.text = text;
        this.begin = 0;
        this.end = text.Length;
    }

    public override char First()
    {
        pos = begin;
        return Current;
    }

    public override char Last()
    {
        if (end != begin)
        {
            pos = end - 1;
        }
        else
        {
            pos = end;
        }

        return Current;
    }

    public override char SetIndex(int p)
    {
        if (p < begin || p > end)
            throw new ArgumentException("Invalid index");
        pos = p;
        return Current;
    }

    public override char Current
    {
        get
        {
            if (pos >= begin && pos < end)
            {
                return text[pos];
            }
            else
            {
                return Done;
            }
        }
    }

    public override char Next()
    {
        if (pos < end - 1)
        {
            pos++;
            return text[pos];
        }
        else
        {
            pos = end;
            return Done;
        }
    }

    public override char Previous()
    {
        if (pos > begin)
        {
            pos--;
            return text[pos];
        }
        else
        {
            return Done;
        }
    }

    public override int BeginIndex => begin;

    public override int EndIndex => end;

    public override int Index => pos;

    public override object Clone()
    {
        return MemberwiseClone();
    }
}
