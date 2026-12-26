namespace Lucene.Search.UHighlight;

/// <summary>
/// A <see cref="BreakIterator"/> that breaks the text whenever a certain separator, provided as a
/// constructor argument, is found.
/// </summary>
public sealed class CustomSeparatorBreakIterator : BreakIterator
{
    private readonly char separator;
    private CharacterIterator text;
    private int current;

    public CustomSeparatorBreakIterator(char separator)
    {
        this.separator = separator;
    }

    public override int Current => current;

    public override int First()
    {
        text.SetIndex(text.BeginIndex);
        return current = text.Index;
    }

    public override int Last()
    {
        text.SetIndex(text.EndIndex);
        return current = text.Index;
    }

    public override int Next()
    {
        if (text.Index == text.EndIndex)
        {
            return Done;
        }
        else
        {
            return AdvanceForward();
        }
    }

    private int AdvanceForward()
    {
        char c;
        while ((c = text.Next()) != CharacterIterator.Done)
        {
            if (c == separator)
            {
                return current = text.Index + 1;
            }
        }

        if (Asserts.Enabled && !(text.Index == text.EndIndex))
            throw new InvalidOperationException("text.Index==text.EndIndex");
        return current = text.Index;
    }

    public override int Following(int pos)
    {
        if (pos < text.BeginIndex || pos > text.EndIndex)
        {
            throw new ArgumentException("offset out of bounds");
        }
        else if (pos == text.EndIndex)
        {
            // this conflicts with the javadocs, but matches actual behavior (Oracle has a bug in
            // something)
            // https://bugs.openjdk.java.net/browse/JDK-8015110
            text.SetIndex(text.EndIndex);
            current = text.Index;
            return Done;
        }
        else
        {
            text.SetIndex(pos);
            current = text.Index;
            return AdvanceForward();
        }
    }

    public override int Previous()
    {
        if (text.Index == text.BeginIndex)
        {
            return Done;
        }
        else
        {
            return AdvanceBackward();
        }
    }

    private int AdvanceBackward()
    {
        char c;
        while ((c = text.Previous()) != CharacterIterator.Done)
        {
            if (c == separator)
            {
                return current = text.Index + 1;
            }
        }

        if (Asserts.Enabled && !(text.Index == text.BeginIndex))
            throw new InvalidOperationException("text.Index==text.BeginIndex");
        return current = text.Index;
    }

    public override int Preceding(int pos)
    {
        if (pos < text.BeginIndex || pos > text.EndIndex)
        {
            throw new ArgumentException("offset out of bounds");
        }
        else if (pos == text.BeginIndex)
        {
            // this conflicts with the javadocs, but matches actual behavior (Oracle has a bug in
            // something)
            // https://bugs.openjdk.java.net/browse/JDK-8015110
            text.SetIndex(text.BeginIndex);
            current = text.Index;
            return Done;
        }
        else
        {
            text.SetIndex(pos);
            current = text.Index;
            return AdvanceBackward();
        }
    }

    public override int Next(int n)
    {
        if (n < 0)
        {
            for (int i = 0; i < -n; i++)
            {
                Previous();
            }
        }
        else
        {
            for (int i = 0; i < n; i++)
            {
                Next();
            }
        }

        return Current;
    }

    public override CharacterIterator GetText()
    {
        return text;
    }

    public override void SetText(CharacterIterator newText)
    {
        text = newText;
        current = text.BeginIndex;
    }
}
