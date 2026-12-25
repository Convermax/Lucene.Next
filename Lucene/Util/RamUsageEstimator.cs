using System.Collections;
using System.Globalization;
using Lucene.Index;
using Lucene.Search;

namespace Lucene.Util;

/// <summary>
/// <para>
/// Estimates the size (memory representation) of Java objects.
/// </para>
/// <para>
/// This class uses assumptions that were discovered for the Hotspot virtual machine. If you use a
/// non-OpenJDK/Oracle-based JVM, the measurements may be slightly wrong.
/// </para>
/// </summary>
/// <remarks>
/// <para>See <c>ShallowSizeOf(object)</c></para>
/// <para>See <c>ShallowSizeOfInstance(Class)</c></para>
/// <para>This API is for internal purposes only and might change in incompatible ways in the next release.</para>
/// </remarks>
public sealed class RamUsageEstimator
{
    /// <summary>
    /// One kilobyte bytes.
    /// </summary>
    public static readonly long OneKb = 1024;
    /// <summary>
    /// One megabyte bytes.
    /// </summary>
    public static readonly long OneMb = OneKb * OneKb;
    /// <summary>
    /// One gigabyte bytes.
    /// </summary>
    public static readonly long OneGb = OneKb * OneMb;
    /// <summary>
    /// No instantiation.
    /// </summary>
    private RamUsageEstimator()
    {
    }

    /// <summary>
    /// True, iff compressed references (oops) are enabled by this JVM
    /// </summary>
    public static readonly bool CompressedRefsEnabled;
    /// <summary>
    /// Number of bytes this JVM uses to represent an object reference.
    /// </summary>
    public static readonly int NumBytesObjectRef;
    /// <summary>
    /// Number of bytes to represent an object header (no fields, no alignments).
    /// </summary>
    public static readonly int NumBytesObjectHeader;
    /// <summary>
    /// Number of bytes to represent an array header (no content, but with alignments).
    /// </summary>
    public static readonly int NumBytesArrayHeader;
    /// <summary>
    /// A constant specifying the object alignment boundary inside the JVM. Objects will always take a
    /// full multiple of this constant, possibly wasting some space.
    /// </summary>
    public static readonly int NumBytesObjectAlignment;
    /// <summary>
    /// Approximate memory usage that we assign to all unknown queries - this maps roughly to a
    /// BooleanQuery with a couple term clauses.
    /// </summary>
    public static readonly int QueryDefaultRamBytesUsed = 1024;
    /// <summary>
    /// Approximate memory usage that we assign to all unknown objects - this maps roughly to a few
    /// primitive fields and a couple short String-s.
    /// </summary>
    public static readonly int UnknownDefaultRamBytesUsed = 256;
    /// <summary>
    /// Sizes of primitive classes.
    /// </summary>
    public static IDictionary<Type, int> primitiveSizes;
    static void RamUsageEstimatorBase()
    {
        Dictionary<Type, int> primitiveSizesMap = new IdentityHashMap<Type, int>();
        primitiveSizesMap.Put(typeof(bool), 1);
        primitiveSizesMap.Put(typeof(byte), 1);
        primitiveSizesMap.Put(typeof(sbyte), 1);
        primitiveSizesMap.Put(typeof(char), sizeof(char));
        primitiveSizesMap.Put(typeof(short), sizeof(short));
        primitiveSizesMap.Put(typeof(ushort), sizeof(ushort));
        primitiveSizesMap.Put(typeof(int), sizeof(int));
        primitiveSizesMap.Put(typeof(uint), sizeof(uint));
        primitiveSizesMap.Put(typeof(float), sizeof(float));
        primitiveSizesMap.Put(typeof(double), sizeof(double));
        primitiveSizesMap.Put(typeof(long), sizeof(long));
        primitiveSizesMap.Put(typeof(ulong), sizeof(ulong));
        primitiveSizesMap.Put(typeof(IntPtr), IntPtr.Size);
        primitiveSizesMap.Put(typeof(UIntPtr), UIntPtr.Size);
        primitiveSizes = Collections.UnmodifiableMap(primitiveSizesMap);
    }

    internal static readonly int BooleanSize, ByteSize, CharacterSize, ShortSize, IntegerSize, FloatSize, LongSize, DoubleSize, StringSize;
    /// <summary>
    /// For testing only
    /// </summary>
    internal static readonly bool JvmIsHotspot64bit;
    /* Initialize constants and try to collect information about the JVM internals. */
    /// <summary>
    /// No instantiation.
    /// </summary>
    static RamUsageEstimator()
    {
        RamUsageEstimatorBase();
        if (Constants.JreIs64bit)
        {
            JvmIsHotspot64bit = HotspotVMOptions.IsHotspotVm;
            // Try to get compressed oops and object alignment (the default seems to be 8 on Hotspot);
            // (this only works on 64 bit, on 32 bits the alignment and reference size is fixed):
            CompressedRefsEnabled = HotspotVMOptions.Get("UseCompressedOops").Map(bool.Parse).OrElse(false);
            NumBytesObjectAlignment = HotspotVMOptions.Get("ObjectAlignmentInBytes").Map(int.Parse).OrElse(8);
            // reference size is 4, if we have compressed oops:
            NumBytesObjectRef = CompressedRefsEnabled ? 4 : 8;
            // "best guess" based on reference size:
            NumBytesObjectHeader = 8 + NumBytesObjectRef;
            // array header is NumBytesObjectHeader + NUM_BYTES_INT, but aligned (object alignment):
            NumBytesArrayHeader = (int)AlignObjectSize(NumBytesObjectHeader + sizeof(int));
        }
        else
        {
            JvmIsHotspot64bit = false;
            CompressedRefsEnabled = false;
            NumBytesObjectAlignment = 8;
            NumBytesObjectRef = 4;
            NumBytesObjectHeader = 8;
            // For 32 bit JVMs, no extra alignment of array header:
            NumBytesArrayHeader = NumBytesObjectHeader + sizeof(int);
        }

        // C# has no separate boxed wrapper Type with IsPrimitive == false (unlike Java's Integer.class).
        BooleanSize = (int)AlignObjectSize(NumBytesObjectHeader + primitiveSizes[typeof(bool)]);
        ByteSize = (int)AlignObjectSize(NumBytesObjectHeader + primitiveSizes[typeof(byte)]);
        CharacterSize = (int)AlignObjectSize(NumBytesObjectHeader + primitiveSizes[typeof(char)]);
        ShortSize = (int)AlignObjectSize(NumBytesObjectHeader + primitiveSizes[typeof(short)]);
        IntegerSize = (int)AlignObjectSize(NumBytesObjectHeader + primitiveSizes[typeof(int)]);
        FloatSize = (int)AlignObjectSize(NumBytesObjectHeader + primitiveSizes[typeof(float)]);
        LongSize = (int)AlignObjectSize(NumBytesObjectHeader + primitiveSizes[typeof(long)]);
        DoubleSize = (int)AlignObjectSize(NumBytesObjectHeader + primitiveSizes[typeof(double)]);
        StringSize = (int)ShallowSizeOfInstance(typeof(string));
        HashtableRamBytesPerEntry = (2L * NumBytesObjectRef) * 2;
        LinkedHashtableRamBytesPerEntry = HashtableRamBytesPerEntry + 2L * NumBytesObjectRef; // previous & next references
    }

    /// <summary>
    /// Approximate memory usage that we assign to a Hashtable / HashMap entry.
    /// </summary>
    public static readonly long HashtableRamBytesPerEntry;
    /// <summary>
    /// Approximate memory usage that we assign to a LinkedHashMap entry.
    /// </summary>
    public static readonly long LinkedHashtableRamBytesPerEntry;
    /// <summary>
    /// Aligns an object size to be the next multiple of <see cref="NumBytesObjectAlignment"/>.
    /// </summary>
    public static long AlignObjectSize(long size)
    {
        size += (long)NumBytesObjectAlignment - 1L;
        return size - (size % NumBytesObjectAlignment);
    }

    /// <summary>
    /// Return the shallow size of the provided <see cref="int"/> object. Ignores the possibility that
    /// this object is part of the VM IntegerCache
    /// </summary>
    public static long SizeOf(int ignored)
    {
        return IntegerSize;
    }

    /// <summary>
    /// Return the shallow size of the provided <see cref="long"/> object. Ignores the possibility that this
    /// object is part of the VM LongCache
    /// </summary>
    public static long SizeOf(long ignored)
    {
        return LongSize;
    }

    /// <summary>
    /// Returns the size in bytes of the byte[] object.
    /// </summary>
    public static long SizeOf(byte[] arr)
    {
        return AlignObjectSize((long)NumBytesArrayHeader + arr.Length);
    }

    /// <summary>
    /// Returns the size in bytes of the boolean[] object.
    /// </summary>
    public static long SizeOf(bool[] arr)
    {
        return AlignObjectSize((long)NumBytesArrayHeader + arr.Length);
    }

    /// <summary>
    /// Returns the size in bytes of the char[] object.
    /// </summary>
    public static long SizeOf(char[] arr)
    {
        return AlignObjectSize((long)NumBytesArrayHeader + (long)sizeof(char) * arr.Length);
    }

    /// <summary>
    /// Returns the size in bytes of the short[] object.
    /// </summary>
    public static long SizeOf(short[] arr)
    {
        return AlignObjectSize((long)NumBytesArrayHeader + (long)sizeof(short) * arr.Length);
    }

    /// <summary>
    /// Returns the size in bytes of the int[] object.
    /// </summary>
    public static long SizeOf(int[] arr)
    {
        return AlignObjectSize((long)NumBytesArrayHeader + (long)sizeof(int) * arr.Length);
    }

    /// <summary>
    /// Returns the size in bytes of the float[] object.
    /// </summary>
    public static long SizeOf(float[] arr)
    {
        return AlignObjectSize((long)NumBytesArrayHeader + (long)sizeof(float) * arr.Length);
    }

    /// <summary>
    /// Returns the size in bytes of the long[] object.
    /// </summary>
    public static long SizeOf(long[] arr)
    {
        return AlignObjectSize((long)NumBytesArrayHeader + (long)sizeof(long) * arr.Length);
    }

    /// <summary>
    /// Returns the size in bytes of the double[] object.
    /// </summary>
    public static long SizeOf(double[] arr)
    {
        return AlignObjectSize((long)NumBytesArrayHeader + (long)sizeof(double) * arr.Length);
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
    public static readonly int MaxDepth = 1;
    /// <summary>
    /// Returns the size in bytes of a Map object, including sizes of its keys and values, supplying
    /// <see cref="UnknownDefaultRamBytesUsed"/> when object type is not well known. This method
    /// recurses up to <see cref="MaxDepth"/>.
    /// </summary>
    public static long SizeOfMap(IDictionary map)
    {
        return SizeOfMap(map, 0, UnknownDefaultRamBytesUsed);
    }

    /// <summary>
    /// Returns the size in bytes of a Map object, including sizes of its keys and values, supplying
    /// default object size when object type is not well known. This method recurses up to <see cref="MaxDepth"/>.
    /// </summary>
    public static long SizeOfMap(IDictionary map, long defSize)
    {
        return SizeOfMap(map, 0, defSize);
    }

    private static long SizeOfMap(IDictionary map, int depth, long defSize)
    {
        if (map == null)
        {
            return 0;
        }

        long size = ShallowSizeOf(map);
        if (depth > MaxDepth)
        {
            return size;
        }

        long sizeOfEntry = -1;
        foreach (DictionaryEntry entry in map)
        {
            if (sizeOfEntry == -1)
            {
                sizeOfEntry = ShallowSizeOf(entry);
            }

            size += sizeOfEntry;
            size += SizeOfObject(entry.Key, depth, defSize);
            size += SizeOfObject(entry.Value, depth, defSize);
        }

        return AlignObjectSize(size);
    }

    /// <summary>
    /// Returns the size in bytes of a Collection object, including sizes of its values, supplying
    /// <see cref="UnknownDefaultRamBytesUsed"/> when object type is not well known. This method
    /// recurses up to <see cref="MaxDepth"/>.
    /// </summary>
    public static long SizeOfCollection(IReadOnlyCollection<object> collection)
    {
        return SizeOfCollection(collection, 0, UnknownDefaultRamBytesUsed);
    }

    /// <summary>
    /// Returns the size in bytes of a Collection object, including sizes of its values, supplying
    /// default object size when object type is not well known. This method recurses up to <see cref="MaxDepth"/>.
    /// </summary>
    public static long SizeOfCollection(IReadOnlyCollection<object> collection, long defSize)
    {
        return SizeOfCollection(collection, 0, defSize);
    }

    private static long SizeOfCollection(IReadOnlyCollection<object> collection, int depth, long defSize)
    {
        if (collection == null)
        {
            return 0;
        }

        long size = ShallowSizeOf(collection);
        if (depth > MaxDepth)
        {
            return size;
        }

        // assume array-backed collection and add per-object references
        size += NumBytesArrayHeader + collection.Count * NumBytesObjectRef;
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

            if (query is IAccountable a)
            {
                total += a.RamBytesUsed();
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

        public override QueryVisitor GetSubVisitor(Occur occur, Query parent)
        {
            return this;
        }
    }

    /// <summary>
    /// Returns the size in bytes of a Query object. Unknown query types will be estimated as <see cref="QueryDefaultRamBytesUsed"/>.
    /// </summary>
    public static long SizeOf(Query q)
    {
        return SizeOf(q, QueryDefaultRamBytesUsed);
    }

    /// <summary>
    /// Returns the size in bytes of a Query object. Unknown query types will be estimated using <see cref="ShallowSizeOf(object)"/>, or using the supplied <c>defSize</c> parameter if its value is
    /// greater than 0.
    /// </summary>
    public static long SizeOf(Query q, long defSize)
    {
        if (q is IAccountable a)
        {
            return a.RamBytesUsed();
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
    /// <see cref="UnknownDefaultRamBytesUsed"/>.
    /// </summary>
    public static long SizeOfObject(object o)
    {
        return SizeOfObject(o, 0, UnknownDefaultRamBytesUsed);
    }

    /// <summary>
    /// Best effort attempt to estimate the size in bytes of an undetermined object. Known types will
    /// be estimated according to their formulas, and all other object sizes will be estimated using
    /// <see cref="ShallowSizeOf(object)"/>, or using the supplied <c>defSize</c> parameter if its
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
        switch (o)
        {
            case IAccountable a:
                size = a.RamBytesUsed();
                break;
            case string s:
                size = SizeOf(s);
                break;
            case bool[] ba:
                size = SizeOf(ba);
                break;
            case bool _:
                size = BooleanSize;
                break;
            case byte[] ba:
                size = SizeOf(ba);
                break;
            case byte _:
                size = ByteSize;
                break;
            case char[] ca:
                size = SizeOf(ca);
                break;
            case char _:
                size = CharacterSize;
                break;
            case double[] da:
                size = SizeOf(da);
                break;
            case double _:
                size = DoubleSize;
                break;
            case float[] fa:
                size = SizeOf(fa);
                break;
            case float _:
                size = FloatSize;
                break;
            case int[] ia:
                size = SizeOf(ia);
                break;
            case int _:
                size = IntegerSize;
                break;
            case long _:
                size = LongSize;
                break;
            case long[] la:
                size = SizeOf(la);
                break;
            case short[] sa:
                size = SizeOf(sa);
                break;
            case short _:
                size = ShortSize;
                break;
            case string[] sa:
                size = SizeOf(sa);
                break;
            case Query q:
                size = SizeOf(q, defSize);
                break;
            case IDictionary m:
                size = SizeOfMap(m, ++depth, defSize);
                break;
            case IReadOnlyCollection<object> c:
                size = SizeOfCollection(c, ++depth, defSize);
                break;
            default:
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

                break;
        }

        return size;
    }

    /// <summary>
    /// Returns the size in bytes of the <see cref="IAccountable"/> object, using its <c>Accountable.RamBytesUsed()</c> method. Returns 0, if the <see cref="IAccountable"/> object is null.
    /// </summary>
    public static long SizeOf(IAccountable accountable)
    {
        if (accountable == null)
        {
            return 0;
        }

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
        long size = StringSize + (long)NumBytesArrayHeader + (long)sizeof(char) * s.Length;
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

    // Use this method instead of #shallowSizeOf(Object) to avoid costly reflection
    /// <summary>
    /// Returns the shallow size in bytes of the Object[] object.
    /// </summary>
    public static long ShallowSizeOf(object[] arr)
    {
        return AlignObjectSize((long)NumBytesArrayHeader + (long)NumBytesObjectRef * arr.Length);
    }

    /// <summary>
    /// <para>
    /// Estimates a "shallow" memory usage of the given object. For arrays, this will be the memory
    /// taken by array storage (no subreferences will be followed). For objects, this will be the
    /// memory taken by the fields.
    /// </para>
    /// <para>
    /// JVM object alignments are also applied.
    /// </para>
    /// </summary>
    public static long ShallowSizeOf(object obj)
    {
        if (obj == null)
            return 0;
        Type clz = obj.GetType();
        if (clz.IsArray)
        {
            return ShallowSizeOfArray(obj);
        }
        else
        {
            return ShallowSizeOfInstance(clz);
        }
    }

    public static long ShallowSizeOf(Type clz)
    {
        return ShallowSizeOfInstance(clz);
    }

    /// <summary>
    /// Returns the shallow instance size in bytes an instance of the given class would occupy. This
    /// works with all conventional classes and primitive types, but not with arrays (the size then
    /// depends on the number of elements and varies from object to object).
    /// </summary>
    /// <exception cref="ArgumentException">if <c>clazz</c> is an array class.</exception>
    /// <seealso cref="ShallowSizeOf(object)"/>
    public static long ShallowSizeOfInstance(Type clazz)
    {
        if (clazz.IsArray)
            throw new ArgumentException("This method does not work with array classes.");
        if (clazz.IsPrimitive)
            return primitiveSizes[clazz];
        long size = NumBytesObjectHeader;
        // Walk type hierarchy
        for (; clazz != null; clazz = clazz.GetSuperclass())
        {
            System.Reflection.FieldInfo[] fields = clazz.GetDeclaredFields();
            foreach (System.Reflection.FieldInfo f in fields)
            {
                if (f.DeclaringType != clazz)
                    continue;
                if (!f.IsStatic)
                {
                    size = AdjustForField(size, f);
                }
            }
        }

        return AlignObjectSize(size);
    }

    /// <summary>
    /// Return shallow size of any <c>array</c>.
    /// </summary>
    private static long ShallowSizeOfArray(object array)
    {
        long size = NumBytesArrayHeader;
        int len = ((Array)array).Length;
        if (len > 0)
        {
            Type arrayElementClazz = array.GetType().GetComponentType();
            if (arrayElementClazz.IsPrimitive)
            {
                size += (long)len * primitiveSizes[arrayElementClazz];
            }
            else
            {
                size += (long)NumBytesObjectRef * len;
            }
        }

        return AlignObjectSize(size);
    }

    /// <summary>
    /// <para>
    /// This method returns the maximum representation size of an object. <c>sizeSoFar</c> is the
    /// object's size measured so far. <c>f</c> is the field being probed.
    /// </para>
    /// <para>
    /// The returned offset will be the maximum of whatever was measured so far and <c>f</c>
    /// field's offset and representation size (unaligned).
    /// </para>
    /// </summary>
    public static long AdjustForField(long sizeSoFar, System.Reflection.FieldInfo f)
    {
        Type type = f.FieldType;
        int fsize = type.IsPrimitive ? primitiveSizes[type] : NumBytesObjectRef;
        // TODO: No alignments based on field type/ subclass fields alignments?
        return sizeSoFar + fsize;
    }

    /// <summary>
    /// Returns <c>size</c> in human-readable units (GB, MB, KB or bytes).
    /// </summary>
    public static string HumanReadableUnits(long bytes)
    {
        return HumanReadableUnits(bytes, "F1", Locale.Root);
    }

    /// <summary>
    /// Returns <c>size</c> in human-readable units (GB, MB, KB or bytes).
    /// </summary>
    public static string HumanReadableUnits(long bytes, string format, CultureInfo df)
    {
        if (bytes / OneGb > 0)
        {
            return ((float)bytes / OneGb).ToString(format, df) + " GB";
        }
        else if (bytes / OneMb > 0)
        {
            return ((float)bytes / OneMb).ToString(format, df) + " MB";
        }
        else if (bytes / OneKb > 0)
        {
            return ((float)bytes / OneKb).ToString(format, df) + " KB";
        }
        else
        {
            return bytes + " bytes";
        }
    }

    /// <summary>
    /// Return the size of the provided array of <see cref="IAccountable"/>s by summing up the shallow size of
    /// the array and the memory usage reported by each <see cref="IAccountable"/>.
    /// </summary>
    public static long SizeOf(IAccountable[] accountables)
    {
        long size = ShallowSizeOf(accountables);
        foreach (IAccountable accountable in accountables)
        {
            if (accountable != null)
            {
                size += accountable.RamBytesUsed();
            }
        }

        return size;
    }
}
