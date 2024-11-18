using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public class BitSet
{
    private int numStates;

    public BitSet(int numStates)
    {
        this.numStates = numStates;
    }

    public BitSet()
    {
    }

    public bool this[int index]
    {
        get { throw new NotImplementedException(); }
        set { throw new NotImplementedException(); }
    }

    public void And(BitSet bitSet)
    {
        throw new NotImplementedException();
    }

    public void AndNot(BitSet reachableFromAccept)
    {
        throw new NotImplementedException();
    }
    public bool IsEmpty()
    {
        throw new NotImplementedException();
    }


    public void Clear(int state)
    {
        throw new NotImplementedException();
    }

    public int Count()
    {
        throw new NotImplementedException();
    }

    public int NextSetBit(int state)
    {
        throw new NotImplementedException();
    }
    public int Set(int state)
    {
        throw new NotImplementedException();
    }

    public int Cardinality()
    {
        throw new NotImplementedException();
    }

    public void Clear()
    {
        throw new NotImplementedException();
    }

    public void Clear(int startIndex, int endIndex)
    {
        throw new NotImplementedException();
    }

    public int PreviousSetBit(int index)
    {
        throw new NotImplementedException();
    }

    public void Set(int v, int numBits)
    {
        throw new NotImplementedException();
    }
}
