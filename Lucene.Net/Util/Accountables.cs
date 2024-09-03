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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Util;
public class Accountables
{
    private Accountables()
    {
    }

    /// <summary>
    /// Returns a String description of an Accountable and any nested resources. This is intended for
    /// development and debugging.
    /// </summary>
    public static string ToString(Accountable a)
    {
        StringBuilder sb = new StringBuilder();
        ToString(sb, a, 0);
        return sb.ToString();
    }

    private static StringBuilder ToString(StringBuilder dest, Accountable a, int depth)
    {
        for (int i = 1; i < depth; i++)
        {
            dest.Append("    ");
        }

        if (depth > 0)
        {
            dest.Append("|-- ");
        }

        dest.Append(a.ToString());
        dest.Append(": ");
        dest.Append(RamUsageEstimator.HumanReadableUnits(a.RamBytesUsed()));
        dest.Append(System.LineSeparator());
        foreach (Accountable child in a.GetChildResources())
        {
            ToString(dest, child, depth + 1);
        }

        return dest;
    }

    /// <summary>
    /// Augments an existing accountable with the provided description.
    /// 
    /// <p>The resource description is constructed in this format: {@code description [toString()]}
    /// 
    /// <p>This is a point-in-time type safe view: consumers will not be able to cast or manipulate the
    /// resource in any way.
    /// </summary>
    public static Accountable NamedAccountable(string description, Accountable @in)
    {
        return NamedAccountable(description + " [" + @in + "]", @in.GetChildResources(), @in.RamBytesUsed());
    }

    /// <summary>
    /// Returns an accountable with the provided description and bytes.
    /// </summary>
    public static Accountable NamedAccountable(string description, long bytes)
    {
        return NamedAccountable(description, Collections.EmptyList(), bytes);
    }

    /// <summary>
    /// Converts a map of resources to a collection.
    /// 
    /// <p>The resource descriptions are constructed in this format: {@code prefix 'key' [toString()]}
    /// 
    /// <p>This is a point-in-time type safe view: consumers will not be able to cast or manipulate the
    /// resources in any way.
    /// </summary>
    public static Collection<Accountable> NamedAccountables(string prefix, Dictionary<object, Accountable> @in)
    {
        IList<Accountable> resources = new List();
        foreach (KeyValuePair<object, Accountable> kv in @in.EntrySet())
        {
            resources.Add(NamedAccountable(prefix + " '" + kv.GetKey() + "'", kv.GetValue()));
        }

        Collections.Sort(resources, new AnonymousIComparer());
        return Collections.UnmodifiableList(resources);
    }

    private sealed class AnonymousIComparer : IComparer<Accountable>
    {
        public int Compare(Accountable o1, Accountable o2)
        {
            return o1.ToString().CompareTo(o2.ToString());
        }
    }

    /// <summary>
    /// Returns an accountable with the provided description, children and bytes.
    /// 
    /// <p>The resource descriptions are constructed in this format: {@code description [toString()]}
    /// 
    /// <p>This is a point-in-time type safe view: consumers will not be able to cast or manipulate the
    /// resources in any way, provided that the passed in children Accountables (and all their
    /// descendants) were created with one of the namedAccountable functions.
    /// </summary>
    public static Accountable NamedAccountable(string description, Collection<Accountable> children, long bytes)
    {
        return new AnonymousAccountable(bytes, children, description);
    }

    private sealed class AnonymousAccountable : Accountable
    {
        public long RamBytesUsed()
        {
            return bytes;
        }

        public Collection<Accountable> GetChildResources()
        {
            return children;
        }

        public override string ToString()
        {
            return description;
        }

        private readonly long bytes;
        private readonly Collection<Accountable> children;
        private readonly string description;
        public AnonymousAccountable(long bytes, Collection<Accountable> children, string description)
        {
            this.bytes = bytes;
            this.children = children;
            this.description = description;
        }
    }
}