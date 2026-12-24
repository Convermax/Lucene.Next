namespace Lucene.Analysis.Fa;

public class PersianCharFilter : CharFilter
{
    public PersianCharFilter(System.IO.TextReader @in) : base(@in)
    {
    }

    public override int Read(char[] cbuf, int off, int len)
    {
        int charsRead = input.Read(cbuf, off, len);
        if (charsRead > 0)
        {
            int end = off + charsRead;
            while (off < end)
            {
                if (cbuf[off] == '‌')
                    cbuf[off] = ' ';
                off++;
            }
        }

        return charsRead;
    }

    // optimized impl: some other charfilters consume with read()
    public override int Read()
    {
        int ch = input.Read();
        if (ch == '‌')
        {
            return ' ';
        }
        else
        {
            return ch;
        }
    }

    protected override int Correct(int currentOff)
    {
        // we don't change the length of the string
        return currentOff;
    }
}
