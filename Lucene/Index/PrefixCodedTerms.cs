using Lucene.Store;
using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// Prefix codes term instances (prefixes are shared). This is expected to be faster to build than a
/// FST and might also be more compact if there are no common suffixes.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class PrefixCodedTerms : IAccountable
{
    private readonly IList<ByteBuffer> content;
    private readonly long size;
    private int lazyHash;
    private PrefixCodedTerms(IList<ByteBuffer> content, long size)
    {
        this.content = Objects.RequireNonNull(content);
        this.size = size;
    }

    public virtual long RamBytesUsed()
    {
        return content.Stream().MapToLong((buf) => buf.Capacity).Sum() + 2 * sizeof(long);
    }

    /// <summary>
    /// Builds a PrefixCodedTerms: call add repeatedly, then finish.
    /// </summary>
    public class Builder
    {
        private ByteBuffersDataOutput output = new ByteBuffersDataOutput();
        private Term lastTerm = new Term("");
        private BytesRefBuilder lastTermBytes = new BytesRefBuilder();
        private long size;
        /// <summary>
        /// Sole constructor.
        /// </summary>
        public Builder()
        {
        }

        /// <summary>
        /// add a term
        /// </summary>
        public virtual void Add(Term term)
        {
            Add(term.Field(), term.Bytes());
        }

        /// <summary>
        /// add a term. This fully consumes in the incoming <see cref="BytesRef"/>.
        /// </summary>
        public virtual void Add(string field, BytesRef bytes)
        {
            if (Asserts.Enabled && !(lastTerm.Equals(new Term("")) || new Term(field, bytes).CompareTo(lastTerm) > 0))
                throw new InvalidOperationException("lastTerm.Equals(newTerm(\"\"))||newTerm(field,bytes).CompareTo(lastTerm)>0");
            try
            {
                int prefix;
                if (size > 0 && field.Equals(lastTerm.field))
                {
                    // same field as the last term
                    prefix = StringHelper.BytesDifference(lastTerm.bytes, bytes);
                    output.WriteVInt(prefix << 1);
                }
                else
                {
                    // field change
                    prefix = 0;
                    output.WriteVInt(1);
                    output.WriteString(field);
                }

                int suffix = bytes.length - prefix;
                output.WriteVInt(suffix);
                output.WriteBytes(bytes.bytes, bytes.offset + prefix, suffix);
                lastTermBytes.CopyBytes(bytes);
                lastTerm.bytes = lastTermBytes.Get();
                lastTerm.field = field;
                size += 1;
            }
            catch (IOException e)
            {
                throw new Exception(nameof(IOException), e);
            }
        }

        /// <summary>
        /// return finalized form
        /// </summary>
        public virtual PrefixCodedTerms Finish()
        {
            return new PrefixCodedTerms(output.ToBufferList(), size);
        }
    }

    /// <summary>
    /// An iterator over the list of terms stored in a <see cref="PrefixCodedTerms"/>.
    /// </summary>
    public class TermIterator : FieldTermIterator
    {
        internal readonly ByteBuffersDataInput input;
        internal readonly BytesRefBuilder builder = new BytesRefBuilder();
        internal readonly BytesRef bytes;
        internal readonly long end;
        internal string field = "";
        internal TermIterator(ByteBuffersDataInput input)
        {
            this.input = input;
            bytes = builder.Get();
            end = input.Length();
        }

        public override BytesRef Next()
        {
            if (input.Position() < end)
            {
                try
                {
                    int code = input.ReadVInt();
                    bool newField = (code & 1) != 0;
                    if (newField)
                    {
                        field = input.ReadString();
                    }

                    int prefix = code >>> 1;
                    int suffix = input.ReadVInt();
                    ReadTermBytes(prefix, suffix);
                    return bytes;
                }
                catch (IOException e)
                {
                    throw new Exception(nameof(IOException), e);
                }
            }
            else
            {
                field = null;
                return null;
            }
        }

        // TODO: maybe we should freeze to FST or automaton instead?
        private void ReadTermBytes(int prefix, int suffix)
        {
            builder.Grow(prefix + suffix);
            input.ReadBytes(builder.Bytes(), prefix, suffix);
            builder.SetLength(prefix + suffix);
        }

        // Copied from parent-class because javadoc doesn't do it for some reason
        /// <summary>
        /// Returns current field. This method should not be called after iteration is done. Note that
        /// you may use == to detect a change in field.
        /// </summary>
        internal override string Field()
        {
            return field;
        }
    }

    /// <summary>
    /// Return an iterator over the terms stored in this <see cref="PrefixCodedTerms"/>.
    /// </summary>
    public virtual PrefixCodedTerms.TermIterator GetEnumerator()
    {
        return new PrefixCodedTerms.TermIterator(new ByteBuffersDataInput(content));
    }

    /// <summary>
    /// Return the number of terms stored in this <see cref="PrefixCodedTerms"/>.
    /// </summary>
    public virtual long Size()
    {
        return size;
    }

    public override int GetHashCode()
    {
        if (lazyHash == 0)
        {
            int h = 1;
            foreach (ByteBuffer bb in content)
            {
                h = h + 31 * bb.GetHashCode();
            }

            lazyHash = h;
        }

        return lazyHash;
    }

    public override bool Equals(object obj)
    {
        if (this == obj)
        {
            return true;
        }

        if (obj == null || GetType() != obj.GetType())
        {
            return false;
        }

        PrefixCodedTerms other = (PrefixCodedTerms)obj;
        return Size() == other.Size() && Enumerable.SequenceEqual(this.content, other.content);
    }
}
