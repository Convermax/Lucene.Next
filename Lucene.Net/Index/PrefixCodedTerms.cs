using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Index;
public class PrefixCodedTerms : Accountable
{
    private readonly IList<ByteBuffer> content;
    private readonly long size;
    private long delGen;
    private int lazyHash;
    private PrefixCodedTerms(IList<ByteBuffer> content, long size)
    {
        this.content = Objects.RequireNonNull(content);
        this.size = size;
    }

    public virtual long RamBytesUsed()
    {
        return content.Stream().MapToLong(((buf) => buf.Capacity())).Sum() + 2 * sizeof(long) ;
    }

    /// <summary>
    /// Records del gen for this packet.
    /// </summary>
    public virtual void SetDelGen(long delGen)
    {
        this.delGen = delGen;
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
        /// add a term. This fully consumes in the incoming {@link BytesRef}.
        /// </summary>
        public virtual void Add(string field, BytesRef bytes)
        {
            if (!(lastTerm.Equals(new Term("")) || new Term(field, bytes).CompareTo(lastTerm) > 0))
                Debug.Fail("lastTerm.Equals(newTerm(\"\"))||newTerm(field,bytes).CompareTo(lastTerm)>0");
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
            catch (System.IO.IOException e)
            {
                throw new Exception(e);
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
    /// An iterator over the list of terms stored in a {@link PrefixCodedTerms}.
    /// </summary>
    public class TermIterator : FieldTermIterator
    {
        internal readonly ByteBuffersDataInput input;
        internal readonly BytesRefBuilder builder = new BytesRefBuilder();
        internal readonly BytesRef bytes = builder.Get();
        internal readonly long end;
        internal readonly long delGen;
        internal string field = "";
        private TermIterator(long delGen, ByteBuffersDataInput input)
        {
            this.input = input;
            end = input.Length();
            this.delGen = delGen;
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
                catch (System.IO.IOException e)
                {
                    throw new Exception(e);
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
        public override string Field()
        {
            return field;
        }

        // Copied from parent-class because javadoc doesn't do it for some reason
        /// <summary>
        /// Del gen of the current term.
        /// </summary>
        public override long DelGen()
        {
            return delGen;
        }
    }

    /// <summary>
    /// Return an iterator over the terms stored in this {@link PrefixCodedTerms}.
    /// </summary>
    public virtual Org.Apache.Lucene.Index.PrefixCodedTerms.TermIterator GetEnumerator()
    {
        return new Org.Apache.Lucene.Index.PrefixCodedTerms.TermIterator(delGen, new ByteBuffersDataInput(content));
    }

    /// <summary>
    /// Return the number of terms stored in this {@link PrefixCodedTerms}.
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

            h = 31 * h + (int)((delGen ^ (delGen >>> 32)));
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

        PrefixCodedTerms other = (PrefixCodedTerms)(obj);
        return delGen == other.delGen && Size() == other.Count() && this.content.Equals(other.content);
    }
}
