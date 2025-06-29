using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public class BreakIterator:ICloneable
{
    public static int DONE => throw new NotImplementedException();

    public static BreakIterator GetSentenceInstance(CultureInfo uS)
    {
        throw new NotImplementedException();
    }

    public static BreakIterator GetSentenceInstance(Locale locale)
    {
        throw new NotImplementedException();
    }

    public static BreakIterator GetWordInstance(Locale locale)
    {
        throw new NotImplementedException();
    }

    public virtual object Clone()
    {
        throw new NotImplementedException();
    }

    public int Current()
    {
        throw new NotImplementedException();
    }

    public bool IsBoundary(int v)
    {
        throw new NotImplementedException();
    }

    public int Next()
    {
        throw new NotImplementedException();
    }

    public void SetText(string v)
    {
        throw new NotImplementedException();
    }

    public void SetText(CharacterIterator wrapper)
    {
        throw new NotImplementedException();
    }
}
