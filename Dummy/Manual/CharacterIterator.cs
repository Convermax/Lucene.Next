using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public class CharacterIterator : ICloneable
{
    public static char DONE => throw new NotImplementedException();
    public virtual object Clone()
    {
        throw new NotImplementedException();
    }
}
