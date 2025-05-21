using Org.Apache.Lucene.Tests.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Util;
public class TestRollingBuffer : LuceneTestCase
{
    private class Position : RollingBuffer.Resettable
    {
        public int pos;
        public virtual void Reset()
        {
            pos = -1;
        }
    }

    public virtual void Test()
    {
        RollingBuffer<Position> buffer = new AnonymousRollingBuffer();
        for (int iter = 0; iter < 100 * RANDOM_MULTIPLIER; iter++)
        {
            int freeBeforePos = 0;
            int maxPos = AtLeast(10000);
            FixedBitSet posSet = new FixedBitSet(maxPos + 1000);
            int posUpto = 0;
            Random random = Random();
            while (freeBeforePos < maxPos)
            {
                if (random.NextInt(4) == 1)
                {
                    int limit = Rarely() ? 1000 : 20;
                    int inc = random.NextInt(limit);
                    int pos = freeBeforePos + inc;
                    posUpto = Math.Max(posUpto, pos);
                    if (VERBOSE)
                    {
                        System.@out.Println("  check pos=" + pos + " posUpto=" + posUpto);
                    }

                    Position posData = buffer[pos];
                    if (!posSet.GetAndSet(pos))
                    {
                        AssertEquals(-1, posData.pos);
                        posData.pos = pos;
                    }
                    else
                    {
                        AssertEquals(pos, posData.pos);
                    }
                }
                else
                {
                    if (posUpto > freeBeforePos)
                    {
                        freeBeforePos += random.NextInt(posUpto - freeBeforePos);
                    }

                    if (VERBOSE)
                    {
                        System.@out.Println("  freeBeforePos=" + freeBeforePos);
                    }

                    buffer.FreeBefore(freeBeforePos);
                }
            }

            buffer.Reset();
        }
    }

    private sealed class AnonymousRollingBuffer : RollingBuffer<Position>
    {
        protected override Position NewInstance()
        {
            Position pos = new Position();
            pos.pos = -1;
            return pos;
        }
    }
}