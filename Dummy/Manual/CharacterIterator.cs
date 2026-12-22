using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace J2N;

public abstract class CharacterIterator : ICloneable
{
    public static char DONE => '\uFFFF';
    public abstract char Current();
    public abstract char First();
    public abstract int GetBeginIndex();
    public abstract int GetEndIndex();
    public abstract char Next();
    public virtual object Clone()
    {
        return MemberwiseClone();
    }
}
