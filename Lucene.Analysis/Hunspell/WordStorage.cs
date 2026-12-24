using Lucene.Internal.Hppc;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Fst;

namespace Lucene.Analysis.Hunspell;

/// <summary>
/// A data structure for memory-efficient word storage and fast lookup/enumeration. Each dictionary
/// entry is stored as:
///
/// <list type="number">
/// <item><description>the last character</description></item>
/// <item><description>pointer to a similar entry for the prefix (all characters except the last one)</description></item>
/// <item><description>value data: a list of ints representing word flags and morphological data, and a pointer to
///       hash collisions, if any</description></item>
/// </list>
///
/// There's only one entry for each prefix, so it's like a trie/<c>Lucene.Util.Fst.FST</c>, but a reversed one: each node points to a single previous node
/// instead of several following ones. For example, "abc" and "abd" point to the same prefix entry
/// "ab" which points to "a" which points to 0.<br/>
/// <br/>
/// The entries are stored in a contiguous byte array, identified by their offsets, using <c>DataOutput.WriteVInt</c> ()} VINT} format for compression.
/// </summary>
internal abstract class WordStorage
{
    private static readonly int OFFSET_BITS = 25;
    private static readonly int OFFSET_MASK = (1 << OFFSET_BITS) - 1;
    private static readonly int COLLISION_MASK = 0x40;
    private static readonly int SUGGESTIBLE_MASK = 0x20;
    private static readonly int MAX_STORED_LENGTH = SUGGESTIBLE_MASK - 1;
    private readonly int maxEntryLength;
    private readonly bool hasCustomMorphData;
    /// <summary>
    /// A map from word's hash (modulo array's length) into an int containing:
    ///
    /// <list type="bullet">
    /// <item><description>lower <see cref="OFFSET_BITS"/>: the offset in <c>WordData</c> of the last entry with this
    ///       hash</description></item>
    /// <item><description>the remaining highest bits: COLLISION+SUGGESTIBLE+LENGTH info for that entry, i.e. one
    ///       bit indicating whether there are other entries with the same hash, one bit indicating
    ///       whether this entry makes sense to be used in suggestions, and the length of the entry in
    ///       chars, or <see cref="MAX_STORED_LENGTH"/> if the length exceeds that limit (next highest bits)</description></item>
    /// </list>
    /// </summary>
    private readonly int[] hashTable;
    /// <summary>
    /// An array of word entries:
    ///
    /// <list type="bullet">
    /// <item><description>VINT: the word's last character</description></item>
    /// <item><description>VINT: a delta pointer to the entry for the same word without the last character.
    ///       Precisely, it's the difference of this entry's start and the prefix's entry start. 0 for
    ///       single-character entries</description></item>
    /// <item><description>(Optional, for hash-colliding entries only)
    ///       <list type="bullet">
    /// <item><description>BYTE: COLLISION+SUGGESTIBLE+LENGTH info (see <c>HashTable</c>) for the previous
    ///             entry with the same hash</description></item>
    /// <item><description>VINT: (delta) pointer to the previous entry</description></item>
    /// </list></description></item>
    /// <item><description>(Optional, for non-leaf entries only) VINT+: word form data, returned from <see cref="LookupWord"/>, preceded by its length</description></item>
    /// </list>
    /// </summary>
    private readonly byte[] wordData;
    internal WordStorage(Builder builder)
    {
        if (builder.hashTable.Length > 0)
        {
            if (Asserts.Enabled && !(!builder.group.IsEmpty()))
                throw new InvalidOperationException("WordStorage builder should be only used once");
            builder.FlushGroup();
        }

        this.maxEntryLength = builder.maxEntryLength;
        this.hasCustomMorphData = builder.hasCustomMorphData;
        this.hashTable = builder.hashTable.Length == 0 ? new int[1] : builder.hashTable;
        this.wordData = ArrayUtil.CopyOfSubArray(builder.wordData, 0, builder.dataWriter.GetPosition());
    }

    internal virtual IntsRef LookupWord(char[] word, int offset, int length)
    {
        if (Asserts.Enabled && !(length > 0))
            throw new InvalidOperationException("length>0");
        int hash = Math.Abs(CharsRef.StringHashCode(word, offset, length) % hashTable.Length);
        int entryCode = hashTable[hash];
        if (entryCode == 0)
        {
            return null;
        }

        int pos = entryCode & OFFSET_MASK;
        int mask = entryCode >>> OFFSET_BITS;
        char lastChar = word[offset + length - 1];
        ByteArrayDataInput @in = new ByteArrayDataInput(wordData);
        while (true)
        {
            @in.SetPosition(pos);
            char c = (char)@in.ReadVInt();
            int prevPos = pos - @in.ReadVInt();
            bool last = !HasCollision(mask);
            bool mightMatch = c == lastChar && HasLength(mask, length);
            if (!last)
            {
                mask = @in.ReadByte();
                pos -= @in.ReadVInt();
            }

            if (mightMatch)
            {
                int beforeForms = @in.GetPosition();
                if (IsSameString(word, offset, length - 1, prevPos, @in))
                {
                    @in.SetPosition(beforeForms);
                    int formLength = @in.ReadVInt();
                    IntsRef forms = new IntsRef(formLength);
                    ReadForms(forms, @in, formLength);
                    return forms;
                }
            }

            if (last)
            {
                return null;
            }
        }
    }

    private static bool HasCollision(int mask)
    {
        return (mask & COLLISION_MASK) != 0;
    }

    private static bool HasSuggestibleEntries(int mask)
    {
        return (mask & SUGGESTIBLE_MASK) != 0;
    }

    /// <summary>
    /// Calls the processor for every dictionary entry with length between minLength and maxLength,
    /// both ends inclusive, and at least one suggestible alternative (without NOSUGGEST, FORBIDDENWORD
    /// or ONLYINCOMPOUND flags). Note that the callback arguments (word and forms) are reused, so they
    /// can be modified in any way, but may not be saved for later by the processor
    /// </summary>
    internal virtual void ProcessSuggestibleWords(int minLength, int maxLength, Action<FlyweightEntry> processor)
    {
        ProcessAllWords(minLength, maxLength, true, processor);
    }

    internal virtual void ProcessAllWords(int minLength, int maxLength, bool suggestibleOnly, Action<FlyweightEntry> processor)
    {
        if (Asserts.Enabled && !(minLength <= maxLength))
            throw new InvalidOperationException("minLength<=maxLength");
        maxLength = Math.Min(maxEntryLength, maxLength);
        CharsRef chars = new CharsRef(maxLength);
        ByteArrayDataInput @in = new ByteArrayDataInput(wordData);
        var entry = new MyFlyweightEntry(chars, @in, this);
        foreach (int entryCode in hashTable)
        {
            int pos = entryCode & OFFSET_MASK;
            int mask = entryCode >>> OFFSET_BITS;
            while (pos != 0)
            {
                int wordStart = maxLength - 1;
                @in.SetPosition(pos);
                chars.chars[wordStart] = (char)@in.ReadVInt();
                int prevPos = pos - @in.ReadVInt();
                bool last = !HasCollision(mask);
                bool mightMatch = (!suggestibleOnly || HasSuggestibleEntries(mask)) && HasLengthInRange(mask, minLength, maxLength);
                if (!last)
                {
                    mask = @in.ReadByte();
                    pos -= @in.ReadVInt();
                }

                if (mightMatch)
                {
                    entry.dataPos = @in.GetPosition();
                    while (prevPos != 0 && wordStart > 0)
                    {
                        @in.SetPosition(prevPos);
                        chars.chars[--wordStart] = (char)@in.ReadVInt();
                        prevPos -= @in.ReadVInt();
                    }

                    if (prevPos == 0)
                    {
                        chars.offset = wordStart;
                        chars.length = maxLength - wordStart;
                        processor.Accept(entry);
                    }
                }

                if (last)
                {
                    break;
                }
            }
        }
    }

    private bool HasLength(int mask, int length)
    {
        int lenCode = mask & MAX_STORED_LENGTH;
        return lenCode == MAX_STORED_LENGTH ? length >= MAX_STORED_LENGTH : lenCode == length;
    }

    private static bool HasLengthInRange(int mask, int minLength, int maxLength)
    {
        int lenCode = mask & MAX_STORED_LENGTH;
        if (lenCode == MAX_STORED_LENGTH)
        {
            return maxLength >= MAX_STORED_LENGTH;
        }

        return lenCode >= minLength && lenCode <= maxLength;
    }

    private bool IsSameString(char[] word, int offset, int length, int dataPos, ByteArrayDataInput @in)
    {
        for (int i = length - 1; i >= 0; i--)
        {
            @in.SetPosition(dataPos);
            char c = (char)@in.ReadVInt();
            if (c != word[i + offset])
            {
                return false;
            }

            dataPos -= @in.ReadVInt();
            if (dataPos == 0)
            {
                return i == 0;
            }
        }

        return length == 0 && dataPos == 0;
    }

    private void ReadForms(IntsRef forms, ByteArrayDataInput @in, int length)
    {
        for (int i = 0; i < length; i++)
        {
            forms.ints[i] = @in.ReadVInt();
        }

        forms.length = length;
    }

    internal class Builder
    {
        internal readonly bool hasCustomMorphData;
        internal readonly int[] hashTable;
        internal byte[] wordData;
        private readonly char[] noSuggestFlags;
        private readonly int[] chainLengths;
        private readonly IntsRefBuilder currentOrds = new IntsRefBuilder();
        internal readonly IList<char[]> group = new List<char[]>();
        private readonly IntArrayList morphDataIDs = new IntArrayList();
        private string currentEntry = null;
        private readonly int wordCount;
        private readonly double hashFactor;
        private readonly FlagEnumerator flagEnumerator;
        internal readonly ByteArrayDataOutput dataWriter;
        private int commonPrefixLength, commonPrefixPos;
        private int actualWords;
        internal int maxEntryLength;
        /// <summary>
        /// </summary>
        /// <param name = "wordCount">an approximate number of the words in the resulting dictionary, used to
        ///     pre-size the hash table. This argument can be a bit larger than the actual word count,
        ///     but not smaller.</param>
        internal Builder(int wordCount, double hashFactor, bool hasCustomMorphData, FlagEnumerator flagEnumerator, char[] noSuggestFlags)
        {
            this.wordCount = wordCount;
            this.hashFactor = hashFactor;
            this.flagEnumerator = flagEnumerator;
            this.hasCustomMorphData = hasCustomMorphData;
            this.noSuggestFlags = noSuggestFlags;
            hashTable = new int[(int)(wordCount * hashFactor)];
            wordData = new byte[wordCount * 6];
            dataWriter = new AnonymousByteArrayDataOutput(wordData, this);
            // zero index is root, contains nothing
            dataWriter.WriteByte((byte)0);
            chainLengths = new int[hashTable.Length];
        }

        private sealed class AnonymousByteArrayDataOutput : ByteArrayDataOutput
        {
            public override void WriteByte(byte b)
            {
                int pos = GetPosition();
                if (pos == this.pclass.wordData.Length)
                {
                    this.pclass.wordData = ArrayUtil.Grow(this.pclass.wordData);
                    Reset(this.pclass.wordData, pos, this.pclass.wordData.Length - pos);
                }

                base.WriteByte(b);
            }

            private readonly Builder pclass;
            public AnonymousByteArrayDataOutput(byte[] wordData, Builder pclass) : base(wordData)
            {
                this.pclass = pclass;
            }
        }

        /// <summary>
        /// Add a dictionary entry. This method should be called for entries sorted non-descending by
        /// <c>string.CompareTo</c> rules.
        /// </summary>
        internal virtual void Add(string entry, char[] flags, int morphDataID)
        {
            maxEntryLength = Math.Max(maxEntryLength, entry.Length);
            if (!entry.Equals(currentEntry))
            {
                if (currentEntry != null)
                {
                    if (string.CompareOrdinal(entry, currentEntry) < 0)
                    {
                        throw new ArgumentException("out of order: " + entry + " < " + currentEntry);
                    }

                    int pos = FlushGroup();
                    commonPrefixLength = GeneratingSuggester.CommonPrefix(CharBuffer.Wrap(currentEntry), CharBuffer.Wrap(entry));
                    ByteArrayDataInput @in = new ByteArrayDataInput(wordData);
                    @in.SetPosition(pos);
                    for (int i = currentEntry.Length - 1; i >= commonPrefixLength; i--)
                    {
                        char c = (char)@in.ReadVInt();
                        if (Asserts.Enabled && !(c == currentEntry.CharAt(i)))
                            throw new InvalidOperationException("c==currentEntry.CharAt(i)");
                        pos -= @in.ReadVInt();
                        @in.SetPosition(pos);
                    }

                    commonPrefixPos = pos;
                }

                currentEntry = entry;
            }

            group.Add(flags);
            if (hasCustomMorphData)
            {
                morphDataIDs.Add(morphDataID);
            }
        }

        internal int FlushGroup()
        {
            if (++actualWords > wordCount)
            {
                throw new Exception("Don't add more words than wordCount!");
            }

            currentOrds.Clear();
            bool hasNonHidden = false;
            bool isSuggestible = false;
            foreach (char[] flags in group)
            {
                if (!HasFlag(flags, Dictionary.HIDDEN_FLAG))
                {
                    hasNonHidden = true;
                }

                if (!HasNoSuggestFlag(flags))
                {
                    isSuggestible = true;
                }
            }

            for (int i = 0; i < group.Count; i++)
            {
                char[] flags = group[i];
                if (hasNonHidden && group.Count > 1 && HasFlag(flags, Dictionary.HIDDEN_FLAG))
                {
                    continue;
                }

                currentOrds.Append(flagEnumerator.Add(flags));
                if (hasCustomMorphData)
                {
                    currentOrds.Append(morphDataIDs[i]);
                }
            }

            // write the non-leaf entries for chars after the shared prefix, except the last one
            int lastPos = commonPrefixPos;
            for (int i = commonPrefixLength; i < currentEntry.Length - 1; i++)
            {
                int subpos = dataWriter.GetPosition();
                dataWriter.WriteVInt(currentEntry.CharAt(i));
                dataWriter.WriteVInt(subpos - lastPos);
                lastPos = subpos;
            }

            int pos = dataWriter.GetPosition();
            if (pos >= 1 << OFFSET_BITS)
            {
                throw new Exception("Too much word data, please report this to dev@lucene.apache.org");
            }

            int hash = Math.Abs(CharsRef.StringHashCode(currentEntry.ToCharArray(), 0, currentEntry.Length) % hashTable.Length);
            int prevCode = hashTable[hash];
            int mask = (prevCode == 0 ? 0 : COLLISION_MASK) | (isSuggestible ? SUGGESTIBLE_MASK : 0) | Math.Min(currentEntry.Length, MAX_STORED_LENGTH);
            hashTable[hash] = (mask << OFFSET_BITS) | pos;
            if (++chainLengths[hash] > 20)
            {
                throw new Exception("Too many collisions. " + ("Try a larger Dictionary#hashFactor (now " + hashFactor + "). ") + "If this doesn't help, please report this to dev@lucene.apache.org");
            }

            // write the leaf entry for the last character
            dataWriter.WriteVInt(currentEntry.CharAt(currentEntry.Length - 1));
            dataWriter.WriteVInt(pos - lastPos);
            if (prevCode != 0)
            {
                dataWriter.WriteByte((byte)(prevCode >>> OFFSET_BITS));
                dataWriter.WriteVInt(pos - (prevCode & OFFSET_MASK));
            }

            IntSequenceOutputs.GetSingleton().Write(currentOrds.Get(), dataWriter);
            group.Clear();
            morphDataIDs.Clear();
            return pos;
        }

        private bool HasNoSuggestFlag(char[] flags)
        {
            foreach (char flag in flags)
            {
                if (HasFlag(noSuggestFlags, flag))
                    return true;
            }

            return false;
        }

        private static bool HasFlag(char[] flags, char flag)
        {
            foreach (char f in flags)
            {
                if (f == flag)
                {
                    return true;
                }
            }

            return false;
        }
    }

    internal abstract char CaseFold(char c);
    private class MyFlyweightEntry : FlyweightEntry
    {
        private readonly CharsRef chars;
        private readonly ByteArrayDataInput @in;
        internal int dataPos;
        private readonly IntsRef forms = new IntsRef();
        private readonly ICharSequence lower;
        internal MyFlyweightEntry(CharsRef chars, ByteArrayDataInput @in, WordStorage pclass)
        {
            this.pclass = pclass;
            this.chars = chars;
            this.@in = @in;
            lower = new AnonymousCharSequence(this);
        }

        private sealed class AnonymousCharSequence : ICharSequence
        {
            public int Length()
            {
                return this.pclass.chars.length;
            }

            public char CharAt(int index)
            {
                return this.pclass.pclass.CaseFold(this.pclass.chars.chars[index + this.pclass.chars.offset]);
            }

            public ICharSequence SubSequence(int start, int end)
            {
                throw new NotSupportedException();
            }

            public override string ToString()
            {
                throw new NotSupportedException();
            }

            public ICharSequence Subsequence(int startIndex, int length)
            {
                throw new NotSupportedException();
            }

            int ICharSequence.Length => Length();

            public char this[int index] => CharAt(index);

            private readonly MyFlyweightEntry pclass;
            public AnonymousCharSequence(MyFlyweightEntry pclass)
            {
                this.pclass = pclass;
            }
        }

        public override bool HasTitleCase()
        {
            return Character.IsUpper(chars.CharAt(0)) && WordCaseUtils.CaseOf(chars) == WordCase.TITLE;
        }

        public override CharsRef Root()
        {
            return chars;
        }

        public override ICharSequence LowerCaseRoot()
        {
            return lower;
        }

        public override IntsRef Forms()
        {
            @in.SetPosition(dataPos);
            int entryCount = @in.ReadVInt() / (this.pclass.hasCustomMorphData ? 2 : 1);
            if (forms.ints.Length < entryCount)
            {
                forms.ints = new int[entryCount];
            }

            for (int i = 0; i < entryCount; i++)
            {
                forms.ints[i] = @in.ReadVInt();
                if (this.pclass.hasCustomMorphData)
                {
                    @in.ReadVInt();
                }
            }

            forms.length = entryCount;
            return forms;
        }

        private readonly WordStorage pclass;
    }
}
