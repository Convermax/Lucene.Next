using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public class RandomBytes
{
    public static byte[] RandomBytesOfLength(Random random, int v)
    {
        return Enumerable.Range(0, v).Select(v => (byte)random.Next(byte.MinValue, byte.MaxValue)).ToArray();
    }

    public static byte[] RandomBytesOfLengthBetween(Random random, int v1, int v2)
    {
        return Enumerable.Range(0, RandomNumbers.RandomIntBetween(random, v1, v2)).Select(v => (byte)random.Next(byte.MinValue, byte.MaxValue)).ToArray();
    }

}
