using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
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
public sealed class RamUsageEstimator
{
    /// <summary>
    /// One kilobyte bytes.
    /// </summary>
    public static readonly long ONE_KB = 1024;
    /// <summary>
    /// One megabyte bytes.
    /// </summary>
    public static readonly long ONE_MB = ONE_KB * ONE_KB;
    /// <summary>
    /// One gigabyte bytes.
    /// </summary>
    public static readonly long ONE_GB = ONE_KB * ONE_MB;
    /// <summary>
    /// No instantiation.
    /// </summary>
    private RamUsageEstimator()
    {
    }

    /// <summary>
    /// True, iff compressed references (oops) are enabled by this JVM
    /// </summary>
    public static readonly bool COMPRESSED_REFS_ENABLED;
    /// <summary>
    /// Number of bytes this JVM uses to represent an object reference.
    /// </summary>
    public static readonly int NUM_BYTES_OBJECT_REF;
    /// <summary>
    /// Number of bytes to represent an object header (no fields, no alignments).
    /// </summary>
    public static readonly int NUM_BYTES_OBJECT_HEADER;
    /// <summary>
    /// Number of bytes to represent an array header (no content, but with alignments).
    /// </summary>
    public static readonly int NUM_BYTES_ARRAY_HEADER;
    /// <summary>
    /// A constant specifying the object alignment boundary inside the JVM. Objects will always take a
    /// full multiple of this constant, possibly wasting some space.
    /// </summary>
    public static readonly int NUM_BYTES_OBJECT_ALIGNMENT;
    /// <summary>
    /// Approximate memory usage that we assign to all unknown queries - this maps roughly to a
    /// BooleanQuery with a couple term clauses.
    /// </summary>
    public static readonly int QUERY_DEFAULT_RAM_BYTES_USED = 1024;
    /// <summary>
    /// Approximate memory usage that we assign to all unknown objects - this maps roughly to a few
    /// primitive fields and a couple short String-s.
    /// </summary>
    public static readonly int UNKNOWN_DEFAULT_RAM_BYTES_USED = 256;
    /// <summary>
    /// Sizes of primitive classes.
    /// </summary>
    public static readonly Dictionary<Type, int> primitiveSizes;
    static RamUsageEstimator()
    {
        Dictionary<Type, int> primitiveSizesMap = new IdentityHashMap();
        primitiveSizesMap.Put(typeof(bool), 1);
        primitiveSizesMap.Put(typeof(byte), 1);
        primitiveSizesMap.Put(typeof(char), Integer.ValueOf(sizeof(char)));
        primitiveSizesMap.Put(typeof(short), Integer.ValueOf(sizeof(short)));
        primitiveSizesMap.Put(typeof(int), Integer.ValueOf(sizeof(int)));
        primitiveSizesMap.Put(typeof(float), Integer.ValueOf(sizeof(float)));
        primitiveSizesMap.Put(typeof(double), Integer.ValueOf(sizeof(double)));
        primitiveSizesMap.Put(typeof(long), Integer.ValueOf(sizeof(long) ));
        primitiveSizes = Collections.UnmodifiableMap(primitiveSizesMap);
    }

    internal static readonly int INTEGER_SIZE, LONG_SIZE, STRING_SIZE;
    /// <summary>
    /// For testing only
    /// </summary>
    internal static readonly bool JVM_IS_HOTSPOT_64BIT;
    /// <summary>
    /// Initialize constants and try to collect information about the JVM internals.
    /// </summary>
    static RamUsageEstimator()
    {
        if (Constants.JRE_IS_64BIT)
        {
            JVM_IS_HOTSPOT_64BIT = HotspotVMOptions.IS_HOTSPOT_VM;
            // Try to get compressed oops and object alignment (the default seems to be 8 on Hotspot);
            // (this only works on 64 bit, on 32 bits the alignment and reference size is fixed):
            COMPRESSED_REFS_ENABLED = HotspotVMOptions["UseCompressedOops"].Map(bool.ValueOf()).OrElse(false);
            NUM_BYTES_OBJECT_ALIGNMENT = HotspotVMOptions["ObjectAlignmentInBytes"].Map(@int.ValueOf()).OrElse(8);
            // reference size is 4, if we have compressed oops:
            NUM_BYTES_OBJECT_REF = COMPRESSED_REFS_ENABLED ? 4 : 8;
            // "best guess" based on reference size:
            NUM_BYTES_OBJECT_HEADER = 8 + NUM_BYTES_OBJECT_REF;
            // array header is NUM_BYTES_OBJECT_HEADER + NUM_BYTES_INT, but aligned (object alignment):
            NUM_BYTES_ARRAY_HEADER = (int)(AlignObjectSize(NUM_BYTES_OBJECT_HEADER + sizeof(int)));
        }
        else
        {
            JVM_IS_HOTSPOT_64BIT = false;
            COMPRESSED_REFS_ENABLED = false;
            NUM_BYTES_OBJECT_ALIGNMENT = 8;
            NUM_BYTES_OBJECT_REF = 4;
            NUM_BYTES_OBJECT_HEADER = 8;
            // For 32 bit JVMs, no extra alignment of array header:
            NUM_BYTES_ARRAY_HEADER = NUM_BYTES_OBJECT_HEADER + sizeof(int);
        }

        INTEGER_SIZE = (int)(ShallowSizeOfInstance(typeof(int)));
        LONG_SIZE = (int)(ShallowSizeOfInstance(typeof(long)));
        STRING_SIZE = (int)(ShallowSizeOfInstance(typeof(string)));
    }

    /// <summary>
    /// Approximate memory usage that we assign to a Hashtable / HashMap entry.
    /// </summary>
    public static readonly long HASHTABLE_RAM_BYTES_PER_ENTRY = (2L * NUM_BYTES_OBJECT_REF) * 2;
    /// <summary>
    /// Approximate memory usage that we assign to a LinkedHashMap entry.
    /// </summary>
    public static readonly long LINKED_HASHTABLE_RAM_BYTES_PER_ENTRY = HASHTABLE_RAM_BYTES_PER_ENTRY + 2L * NUM_BYTES_OBJECT_REF; // previous & next references
    /// <summary>
    /// Aligns an object size to be the next multiple of {@link #NUM_BYTES_OBJECT_ALIGNMENT}.
    /// </summary>
    public static long AlignObjectSize(long size)
    {
        size += (long)(NUM_BYTES_OBJECT_ALIGNMENT) - 1L;
        return size - (size % NUM_BYTES_OBJECT_ALIGNMENT);
    }

    /// <summary>
    /// Return the shallow size of the provided {@link Integer} object. Ignores the possibility that
    /// this object is part of the VM IntegerCache
    /// </summary>
    public static long SizeOf(int ignored)
    {
        return INTEGER_SIZE;
    }

    /// <summary>
    /// Return the shallow size of the provided {@link Long} object. Ignores the possibility that this
    /// object is part of the VM LongCache
    /// </summary>
    public static long SizeOf(long ignored)
    {
        return LONG_SIZE;
    }

    /// <summary>
    /// Returns the size in bytes of the byte[] object.
    /// </summary>
    public static long SizeOf(byte[] arr)
    {
        return AlignObjectSize((long)(NUM_BYTES_ARRAY_HEADER) + arr.Length);
    }

    /// <summary>
    /// Returns the size in bytes of the boolean[] object.
    /// </summary>
    public static long SizeOf(bool[] arr)
    {
        return AlignObjectSize((long)(NUM_BYTES_ARRAY_HEADER) + arr.Length);
    }

    /// <summary>
    /// Returns the size in bytes of the char[] object.
    /// </summary>
    public static long SizeOf(char[] arr)
    {
        return AlignObjectSize((long)(NUM_BYTES_ARRAY_HEADER) + (long)(sizeof(char)) * arr.Length);
    }

    /// <summary>
    /// Returns the size in bytes of the short[] object.
    /// </summary>
    public static long SizeOf(short[] arr)
    {
        return AlignObjectSize((long)(NUM_BYTES_ARRAY_HEADER) + (long)(sizeof(short)) * arr.Length);
    }

    /// <summary>
    /// Returns the size in bytes of the int[] object.
    /// </summary>
    public static long SizeOf(int[] arr)
    {
        return AlignObjectSize((long)(NUM_BYTES_ARRAY_HEADER) + (long)(sizeof(int)) * arr.Length);
    }

    /// <summary>
    /// Returns the size in bytes of the float[] object.
    /// </summary>
    public static long SizeOf(float[] arr)
    {
        return AlignObjectSize((long)(NUM_BYTES_ARRAY_HEADER) + (long)(sizeof(float)) * arr.Length);
    }

    /// <summary>
    /// Returns the size in bytes of the long[] object.
    /// </summary>
    public static long SizeOf(long[] arr)
    {
        return AlignObjectSize((long)(NUM_BYTES_ARRAY_HEADER) + (long)(sizeof(long) ) * arr.Length);
    }

    /// <summary>
    /// Returns the size in bytes of the double[] object.
    /// </summary>
    public static long SizeOf(double[] arr)
    {
        return AlignObjectSize((long)(NUM_BYTES_ARRAY_HEADER) + (long)(sizeof(double)) * arr.Length);
    }

    /// <summary>
    /// Returns the size in bytes of the String[] object.
    /// </summary>
    public static long SizeOf(string[] arr)
    {
        long size = ShallowSizeOf(arr);
        foreach (string s in arr)
        {
            if (s == null)
            {
                continue;
            }

            size += SizeOf(s);
        }

        return size;
    }

    /// <summary>
    /// Recurse only into immediate descendants.
    /// </summary>
    public static readonly int MAX_DEPTH = 1;
    /// <summary>
    /// Returns the size in bytes of a Map object, including sizes of its keys and values, supplying
    /// {@link #UNKNOWN_DEFAULT_RAM_BYTES_USED} when object type is not well known. This method
    /// recurses up to {@link #MAX_DEPTH}.
    /// </summary>
    public static long SizeOfMap(Dictionary<object, object> map)
    {
        return SizeOfMap(map, 0, UNKNOWN_DEFAULT_RAM_BYTES_USED);
    }

    /// <summary>
    /// Returns the size in bytes of a Map object, including sizes of its keys and values, supplying
    /// default object size when object type is not well known. This method recurses up to {@link
    /// #MAX_DEPTH}.
    /// </summary>
    public static long SizeOfMap(Dictionary<object, object> map, long defSize)
    {
        return SizeOfMap(map, 0, defSize);
    }

    private static long SizeOfMap(Dictionary<object, object> map, int depth, long defSize)
    {
        if (map == null)
        {
            return 0;
        }

        long size = ShallowSizeOf(map);
        if (depth > MAX_DEPTH)
        {
            return size;
        }

        long sizeOfEntry = -1;
        foreach (KeyValuePair<object, object> entry in map.EntrySet())
        {
            if (sizeOfEntry == -1)
            {
                sizeOfEntry = ShallowSizeOf(entry);
            }

            size += sizeOfEntry;
            size += SizeOfObject(entry.GetKey(), depth, defSize);
            size += SizeOfObject(entry.GetValue(), depth, defSize);
        }

        return AlignObjectSize(size);
    }

    /// <summary>
    /// Returns the size in bytes of a Collection object, including sizes of its values, supplying
    /// {@link #UNKNOWN_DEFAULT_RAM_BYTES_USED} when object type is not well known. This method
    /// recurses up to {@link #MAX_DEPTH}.
    /// </summary>
    public static long SizeOfCollection(Collection<object> collection)
    {
        return SizeOfCollection(collection, 0, UNKNOWN_DEFAULT_RAM_BYTES_USED);
    }

    /// <summary>
    /// Returns the size in bytes of a Collection object, including sizes of its values, supplying
    /// default object size when object type is not well known. This method recurses up to {@link
    /// #MAX_DEPTH}.
    /// </summary>
    public static long SizeOfCollection(Collection<object> collection, long defSize)
    {
        return SizeOfCollection(collection, 0, defSize);
    }

    private static long SizeOfCollection(Collection<object> collection, int depth, long defSize)
    {
        if (collection == null)
        {
            return 0;
        }

        long size = ShallowSizeOf(collection);
        if (depth > MAX_DEPTH)
        {
            return size;
        }

        // assume array-backed collection and add per-object references
        size += NUM_BYTES_ARRAY_HEADER + collection.Count * NUM_BYTES_OBJECT_REF;
        foreach (object o in collection)
        {
            size += SizeOfObject(o, depth, defSize);
        }

        return AlignObjectSize(size);
    }

    private sealed class RamUsageQueryVisitor : QueryVisitor
    {
        internal long total;
        internal long defSize;
        internal Query root;
        internal RamUsageQueryVisitor(Query root, long defSize)
        {
            this.root = root;
            this.defSize = defSize;
            if (defSize > 0)
            {
                total = defSize;
            }
            else
            {
                total = ShallowSizeOf(root);
            }
        }

        public override void ConsumeTerms(Query query, params Term[] terms)
        {
            if (query != root)
            {
                if (defSize > 0)
                {
                    total += defSize;
                }
                else
                {
                    total += ShallowSizeOf(query);
                }
            }

            if (terms != null)
            {
                total += SizeOf(terms);
            }
        }

        public override void VisitLeaf(Query query)
        {
            if (query == root)
            {
                return;
            }

            if (query is Accountable)
            {
                total += ((Accountable)(query)).RamBytesUsed();
            }
            else
            {
                if (defSize > 0)
                {
                    total += defSize;
                }
                else
                {
                    total += ShallowSizeOf(query);
                }
            }
        }

        public override QueryVisitor GetSubVisitor(BooleanClause.Occur occur, Query parent)
        {
            return this;
        }
    }

    /// <summary>
    /// Returns the size in bytes of a Query object. Unknown query types will be estimated as {@link
    /// #QUERY_DEFAULT_RAM_BYTES_USED}.
    /// </summary>
    public static long SizeOf(Query q)
    {
        return SizeOf(q, QUERY_DEFAULT_RAM_BYTES_USED);
    }

    /// <summary>
    /// Returns the size in bytes of a Query object. Unknown query types will be estimated using {@link
    /// #shallowSizeOf(Object)}, or using the supplied <code>defSize</code> parameter if its value is
    /// greater than 0.
    /// </summary>
    public static long SizeOf(Query q, long defSize)
    {
        if (q is Accountable)
        {
            return ((Accountable)(q)).RamBytesUsed();
        }
        else
        {
            RamUsageQueryVisitor visitor = new RamUsageQueryVisitor(q, defSize);
            q.Visit(visitor);
            return AlignObjectSize(visitor.total);
        }
    }

    /// <summary>
    /// Best effort attempt to estimate the size in bytes of an undetermined object. Known types will
    /// be estimated according to their formulas, and all other object sizes will be estimated as
    /// {@link #UNKNOWN_DEFAULT_RAM_BYTES_USED}.
    /// </summary>
    public static long SizeOfObject(object o)
    {
        return SizeOfObject(o, 0, UNKNOWN_DEFAULT_RAM_BYTES_USED);
    }

    /// <summary>
    /// Best effort attempt to estimate the size in bytes of an undetermined object. Known types will
    /// be estimated according to their formulas, and all other object sizes will be estimated using
    /// {@link #shallowSizeOf(Object)}, or using the supplied <code>defSize</code> parameter if its
    /// value is greater than 0.
    /// </summary>
    public static long SizeOfObject(object o, long defSize)
    {
        return SizeOfObject(o, 0, defSize);
    }

    private static long SizeOfObject(object o, int depth, long defSize)
    {
        if (o == null)
        {
            return 0;
        }

        long size;
        if (o is Accountable)
        {
            size = ((Accountable)(o)).RamBytesUsed();
        }
        else if (o is string)
        {
            size = SizeOf((string)(o));
        }
        else if (o is bool[])
        {
            size = SizeOf((bool[])(o));
        }
        else if (o is byte[])
        {
            size = SizeOf((byte[])(o));
        }
        else if (o is char[])
        {
            size = SizeOf((char[])(o));
        }
        else if (o is double[])
        {
            size = SizeOf((double[])(o));
        }
        else if (o is float[])
        {
            size = SizeOf((float[])(o));
        }
        else if (o is int[])
        {
            size = SizeOf((int[])(o));
        }
        else if (o is int)
        {
            size = SizeOf((int)(o));
        }
        else if (o is long)
        {
            size = SizeOf((long)(o));
        }
        else if (o is long[])
        {
            size = SizeOf((long[])(o));
        }
        else if (o is short[])
        {
            size = SizeOf((short[])(o));
        }
        else if (o is string[])
        {
            size = SizeOf((string[])(o));
        }
        else if (o is Query)
        {
            size = SizeOf((Query)(o), defSize);
        }
        else if (o is Dictionary)
        {
            size = SizeOfMap((Dictionary<object, object>)(o), ++depth, defSize);
        }
        else if (o is Collection)
        {
            size = SizeOfCollection((Collection<object>)(o), ++depth, defSize);
        }
        else
        {
            if (defSize > 0)
            {
                size = defSize;
            }
            else
            {
                size = ShallowSizeOf(o);
            }
        }

        return size;
    }

    /// <summary>
    /// Returns the size in bytes of the {@link Accountable} object, using its {@link
    /// Accountable#ramBytesUsed()} method.
    /// </summary>
    public static long SizeOf(Accountable accountable)
    {
        return accountable.RamBytesUsed();
    }

    /// <summary>
    /// Returns the size in bytes of the String object.
    /// </summary>
    public static long SizeOf(string s)
    {
        if (s == null)
        {
            return 0;
        }

        // may not be true in Java 9+ and CompactStrings - but we have no way to determine this
        // char[] + hashCode
        long size = STRING_SIZE + (long)(NUM_BYTES_ARRAY_HEADER) + (long)(sizeof(char)) * s.Length();
        return AlignObjectSize(size);
    }

    /// <summary>
    /// Returns the size in bytes of the byte[] object.
    /// </summary>
    public static long ShallowSizeOf(byte[] arr)
    {
        return SizeOf(arr);
    }

    /// <summary>
    /// Returns the size in bytes of the boolean[] object.
    /// </summary>
    public static long ShallowSizeOf(bool[] arr)
    {
        return SizeOf(arr);
    }

    /// <summary>
    /// Returns the size in bytes of the char[] object.
    /// </summary>
    public static long ShallowSizeOf(char[] arr)
    {
        return SizeOf(arr);
    }

    /// <summary>
    /// Returns the size in bytes of the short[] object.
    /// </summary>
    public static long ShallowSizeOf(short[] arr)
    {
        return SizeOf(arr);
    }

    /// <summary>
    /// Returns the size in bytes of the int[] object.
    /// </summary>
    public static long ShallowSizeOf(int[] arr)
    {
        return SizeOf(arr);
    }

    /// <summary>
    /// Returns the size in bytes of the float[] object.
    /// </summary>
    public static long ShallowSizeOf(float[] arr)
    {
        return SizeOf(arr);
    }

    /// <summary>
    /// Returns the size in bytes of the long[] object.
    /// </summary>
    public static long ShallowSizeOf(long[] arr)
    {
        return SizeOf(arr);
    }

    /// <summary>
    /// Returns the size in bytes of the double[] object.
    /// </summary>
    public static long ShallowSizeOf(double[] arr)
    {
        return SizeOf(arr);
    }

    /// <summary>
    /// Returns the shallow size in bytes of the Object[] object.
    /// </summary>
     // Use this method instead of #shallowSizeOf(Object) to avoid costly reflection
    public static long ShallowSizeOf(object[] arr)
    {
        return AlignObjectSize((long)(NUM_BYTES_ARRAY_HEADER) + (long)(NUM_BYTES_OBJECT_REF) * arr.Length);
    }

    /// <summary>
    /// Estimates a "shallow" memory usage of the given object. For arrays, this will be the memory
    /// taken by array storage (no subreferences will be followed). For objects, this will be the
    /// memory taken by the fields.
    /// 
    /// <p>JVM object alignments are also applied.
    /// </summary>
    public static long ShallowSizeOf(object obj)
    {
        if (obj == null)
            return 0;
        Type clz = obj.GetType();
        if (clz.IsArray())
        {
            return ShallowSizeOfArray(obj);
        }
        else
        {
            return ShallowSizeOfInstance(clz);
        }
    }

    /// <summary>
    /// Returns the shallow instance size in bytes an instance of the given class would occupy. This
    /// works with all conventional classes and primitive types, but not with arrays (the size then
    /// depends on the number of elements and varies from object to object).
    /// </summary>
    /// <exception cref = "IllegalArgumentException">if {@code clazz} is an array class.</exception>
    /// <remarks>@see#shallowSizeOf(Object)</remarks>
    public static long ShallowSizeOfInstance(Type clazz)
    {
        if (clazz.IsArray())
            throw new ArgumentException("This method does not work with array classes.");
        if (clazz.IsPrimitive())
            return primitiveSizes[clazz];
        long size = NUM_BYTES_OBJECT_HEADER;
        // Walk type hierarchy
        for (; clazz != null; clazz = clazz.GetSuperclass())
        {
            Type target = clazz;
            Org.Apache.Lucene.Document.Field[] fields;
            try
            {
                fields = DoPrivileged((PrivilegedAction<Org.Apache.Lucene.Document.Field[]>)(target.GetDeclaredFields()));
            }
            catch (UnauthorizedAccessException e)
            {
                throw new Exception("Can't access fields of class: " + target, e);
            }

            foreach (Org.Apache.Lucene.Document.Field f in fields)
            {
                if (!Modifier.IsStatic(f.GetModifiers()))
                {
                    size = AdjustForField(size, f);
                }
            }
        }

        return AlignObjectSize(size);
    }

    // Extracted to a method to give the SuppressForbidden annotation the smallest possible scope
    [SuppressForbidden(reason: "security manager")]
    private static T DoPrivileged<T>(PrivilegedAction<T> action)
    {
        return AccessController.DoPrivileged(action);
    }

    /// <summary>
    /// Return shallow size of any <code>array</code>.
    /// </summary>
    private static long ShallowSizeOfArray(object array)
    {
        long size = NUM_BYTES_ARRAY_HEADER;
        int len = Array.GetLength(array);
        if (len > 0)
        {
            Type arrayElementClazz = array.GetType().GetComponentType();
            if (arrayElementClazz.IsPrimitive())
            {
                size += (long)(len) * primitiveSizes[arrayElementClazz];
            }
            else
            {
                size += (long)(NUM_BYTES_OBJECT_REF) * len;
            }
        }

        return AlignObjectSize(size);
    }

    /// <summary>
    /// This method returns the maximum representation size of an object. <code>sizeSoFar</code> is the
    /// object's size measured so far. <code>f</code> is the field being probed.
    /// 
    /// <p>The returned offset will be the maximum of whatever was measured so far and <code>f</code>
    /// field's offset and representation size (unaligned).
    /// </summary>
    public static long AdjustForField(long sizeSoFar, Org.Apache.Lucene.Document.Field f)
    {
        Type type = f.GetType();
        int fsize = type.IsPrimitive() ? primitiveSizes[type] : NUM_BYTES_OBJECT_REF;
        // TODO: No alignments based on field type/ subclass fields alignments?
        return sizeSoFar + fsize;
    }

    /// <summary>
    /// Returns <code>size</code> in human-readable units (GB, MB, KB or bytes).
    /// </summary>
    public static string HumanReadableUnits(long bytes)
    {
        return HumanReadableUnits(bytes, new DecimalFormat("0.#", DecimalFormatSymbols.GetInstance(Locale.ROOT)));
    }

    /// <summary>
    /// Returns <code>size</code> in human-readable units (GB, MB, KB or bytes).
    /// </summary>
    public static string HumanReadableUnits(long bytes, DecimalFormat df)
    {
        if (bytes / ONE_GB > 0)
        {
            return df.Format((float)(bytes) / ONE_GB) + " GB";
        }
        else if (bytes / ONE_MB > 0)
        {
            return df.Format((float)(bytes) / ONE_MB) + " MB";
        }
        else if (bytes / ONE_KB > 0)
        {
            return df.Format((float)(bytes) / ONE_KB) + " KB";
        }
        else
        {
            return bytes + " bytes";
        }
    }

    /// <summary>
    /// Return the size of the provided array of {@link Accountable}s by summing up the shallow size of
    /// the array and the {@link Accountable#ramBytesUsed() memory usage} reported by each {@link
    /// Accountable}.
    /// </summary>
    public static long SizeOf(Accountable[] accountables)
    {
        long size = ShallowSizeOf(accountables);
        foreach (Accountable accountable in accountables)
        {
            if (accountable != null)
            {
                size += accountable.RamBytesUsed();
            }
        }

        return size;
    }
}