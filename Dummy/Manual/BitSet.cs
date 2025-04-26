using J2N.Collections;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using Xunit.Sdk;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace System;

public class BitSet: ICloneable
{
    private readonly BitArray array;

    public BitSet(BitArray arr)
    {
        array = arr;
    }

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
        set {
            if (array.Length - 1 < index && !value)
                return;
            if (array.Length - 1 < index)
            {
                array.Length = Math.Max(array.Length * 2, index+1);
            }
            array[index] = value; 
        }
    }

    public void And(BitSet bitSet)
    {
        bitSet.array.Length = array.Length = Math.Max(array.Length, bitSet.array.Length);
        array.And(bitSet.array);
    }

    public void AndNot(BitSet reachableFromAccept)
    {
        reachableFromAccept.array.Length = array.Length = Math.Max(array.Length, reachableFromAccept.array.Length);
        var clone = (BitArray)reachableFromAccept.array.Clone();
        array.And(clone.Not());
    }
    public bool IsEmpty()
    {
        return !array.HasAnySet();
    }


    public void Clear(int state)
    {
        array.Set(state, false);
    }

    public int Count()
    {
        return array.Length;
    }

    public int NextSetBit(int setIndex)
    {
        int i = setIndex;
        while (i < array.Length)
        {
            if (array[i])
            {
                return i;
            }
            i++;
        }

        return -1;
    }
    public void Set(int index)
    {
        if (array.Length - 1 < index)
        {
            array.Length = Math.Max(array.Length * 2, index + 1);
        }
        array[index] = true;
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
        array.Xor(array);
    }

    public void Clear(int startIndex, int endIndex)
    {
        for(var i = startIndex; i< endIndex; i++)
        {
            array[i] = false;
        }
    }

    public int PreviousSetBit(int index)
    {
        int i = index;
        while (i >= 0)
        {
            if (array[i])
            {
                return i;
            }
            i--;
        }

        return -1;
    }

    public void Set(int startIndex, int endIndex)
    {
        for (var i = startIndex; i < endIndex; i++)
        {
            array[i] = true;
        }
    }

    public object Clone()
    {
        return new BitSet((BitArray)array.Clone());
    }

    public void Flip(int idx, int v)
    {
        for(var i = idx; i< v; i++)
        {
            array[i] = !array[i];
        }
    }

    public void Flip(int idx)
    {
        array[idx] = !array[idx];
    }

    public void Or(BitSet a0)
    {
        a0.array.Length = array.Length = Math.Max(array.Length, a0.array.Length);
        array.Or(a0.array);
    }

    public void Xor(BitSet a0)
    {
        array.Xor(a0.array);
    }

    public int NextClearBit(int clearIndex)
    {
        int i = clearIndex;
        while (i < array.Length)
        {
            if (!array[i])
            {
                return i;
            }
            i++;
        }

        return -1;
    }

    public void Set(int min, int max, bool v)
    {
        for (var i = min; i < max; i++)
        {
            array[i] = v;
        }
    }
}
