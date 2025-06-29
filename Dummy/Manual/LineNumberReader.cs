using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public class LineNumberReader: TextReader, IDisposable
{
    private TextReader streamReader;

    public LineNumberReader(TextReader streamReader)
    {
        this.streamReader = streamReader;
    }

    public int GetLineNumber()
    {
        throw new NotImplementedException();
    }

}
