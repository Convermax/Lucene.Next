using System.Text;

namespace Lucene.Analysis;

/// <summary>
/// Internal class to enable reuse of the string reader by <see cref="Analyzer.GetTokenStream(string, string)"/>
/// </summary>
internal sealed class ReusableStringReader : TextReader
{
    private int pos = 0, size = 0;
    private string s = null;
    internal void SetValue(string s)
    {
        this.s = s;
        this.size = s.Length;
        this.pos = 0;
    }

    public override int Read()
    {
        if (pos < size)
        {
            return s.CharAt(pos++);
        }
        else
        {
            s = null;
            return -1;
        }
    }

    public override int Read(char[] c, int off, int len)
    {
        if (pos < size)
        {
            len = Math.Min(len, size - pos);
            s.GetChars(pos, pos + len, c, off);
            pos += len;
            return len;
        }
        else
        {
            s = null;
            return 0;
        }
    }

    public new void Dispose()
    {
        // this prevents NPE when reading after close!
        pos = size;
        s = null;
    }
}
