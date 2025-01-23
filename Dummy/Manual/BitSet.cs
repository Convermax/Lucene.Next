using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public class BitSet: ICloneable
{
    private readonly BitArray array;

    public BitSet(int numStates)
    {
        array = new BitArray((numStates / 64 + 1)* 64);
    }

    public BitSet()
    {
        array = new BitArray(64);
    }

    public bool this[int index]
    {
        get { return index < array.Length && array[index]; }
        set { array[index] = value; }
    }

    public void And(BitSet bitSet)
    {
        array.And(bitSet.array);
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

    public int NextSetBit(int setIndex)
    {
        int i = 0;
        while(i < array.Length)
        {
            if (array[i])
            {
                setIndex--;
                if (setIndex < 0)
                    return setIndex++;
            }
            i++;
        }

        return -1;
    }
    public void Set(int state)
    {
        array[state] = true;
    }

    public int Cardinality()
    {
        int i = 0, result = 0;
        while (i < array.Length)
        {
            if (array[i])
            {
                result++;
            }
            i++;
        }

        return result;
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

    public object Clone()
    {
        throw new NotImplementedException();
    }

    public void Flip(int idx, int v)
    {
        throw new NotImplementedException();
    }

    public void Flip(int idx)
    {
        throw new NotImplementedException();
    }

    public void Or(BitSet a0)
    {
        throw new NotImplementedException();
    }

    public void Xor(BitSet a0)
    {
        throw new NotImplementedException();
    }

    public int NextClearBit(int v)
    {
        throw new NotImplementedException();
    }

    public void Set(int v1, int v2, bool v3)
    {
        throw new NotImplementedException();
    }
}
