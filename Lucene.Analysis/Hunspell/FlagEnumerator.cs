using System.Text;
using Lucene.Util;

namespace Lucene.Analysis.Hunspell;

/// <summary>
/// A structure similar to <c>Lucene.Util.BytesRefHash</c>, but specialized for sorted
/// char sequences used for Hunspell flags. It deduplicates flag sequences, gives them unique ids,
/// stores the sequences in a contiguous char[] (via <c>Finish()</c> and allows to query presence
/// of the flags later via <see cref="Lucene.Analysis.Hunspell.FlagEnumerator.Lookup.HasFlag"/>.
/// </summary>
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
        Arrays.Sort(chars);
        string key = new string(chars);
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
        builder.Append((char)key.Length);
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
