using Lucene.Util;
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

namespace Lucene.Analysis.Hunspell;
internal class FlagEnumerator
{
    private readonly StringBuilder builder = new StringBuilder();
    private readonly Dictionary<string, int> indices = new Dictionary<string, int>();
    internal FlagEnumerator()
    {
        // no flags -> ord 0
        Add(new char[0]);
    }

    internal virtual int Add(char[] chars)
    {
        DummyArrays.Sort(chars);
        string key = new string (chars);
        if (key.Length > char.MaxValue)
        {
            throw new ArgumentException("Too many flags: " + key);
        }

        int? existing = indices.GetValueOrDefaultNullable(key);
        if (existing != null)
        {
            return existing.Value;
        }

        int result = builder.Length;
        indices.Put(key, result);
        builder.Append((char)(key.Length));
        builder.Append(key);
        return result;
    }

    internal virtual Lookup Finish()
    {
        char[] result = new char[builder.Length];
        builder.GetChars(0, builder.Length, result, 0);
        return new Lookup(result);
    }

    internal static bool HasFlagInSortedArray(char flag, char[] array, int start, int length)
    {
        if (flag == Dictionary.FLAG_UNSET)
            return false;
        for (int i = start; i < start + length; i++)
        {
            char c = array[i];
            if (c == flag)
                return true;
            if (c > flag)
                return false;
        }

        return false;
    }

    internal class Lookup
    {
        private readonly char[] data;
        internal Lookup(char[] data)
        {
            this.data = data;
        }

        internal virtual bool HasFlag(int entryId, char flag)
        {
            return entryId >= 0 && HasFlagInSortedArray(flag, data, entryId + 1, data[entryId]);
        }

        internal virtual bool HasAnyFlag(int entryId, char[] sortedFlags)
        {
            int length = data[entryId];
            if (length == 0)
                return false;
            int pos1 = entryId + 1;
            int limit1 = entryId + 1 + length;
            int pos2 = 0;
            int limit2 = sortedFlags.Length;
            char c1 = data[pos1];
            char c2 = sortedFlags[pos2];
            while (true)
            {
                if (c1 == c2)
                {
                    return true;
                }

                if (c1 < c2)
                {
                    if (++pos1 >= limit1)
                    {
                        return false;
                    }

                    c1 = data[pos1];
                }
                else
                {
                    if (++pos2 >= limit2)
                    {
                        return false;
                    }

                    c2 = sortedFlags[pos2];
                }
            }
        }

        internal virtual char[] GetFlags(int entryId)
        {
            return ArrayUtil.CopyOfSubArray(data, entryId + 1, entryId + 1 + data[entryId]);
        }
    }
}