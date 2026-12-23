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
using System.Reflection;
using System.Collections;

namespace Lucene.Tests.Util;
public sealed class RamUsageTester
{
    /// <summary>
    /// An accumulator of object references. This class allows for customizing RAM usage estimation.
    /// </summary>
    public class Accumulator
    {
        /// <summary>
        /// Accumulate transitive references for the provided fields of the given object into <code>queue
        /// </code> and return the shallow size of this object.
        /// </summary>
        public virtual long AccumulateObject(object o, long shallowSize, IDictionary<System.Reflection.FieldInfo, object> fieldValues, ICollection<object> queue)
        {
            queue.AddAll(fieldValues.Values());
            return shallowSize;
        }

        /// <summary>
        /// Accumulate transitive references for the provided values of the given array into <code>queue
        /// </code> and return the shallow size of this array.
        /// </summary>
        public virtual long AccumulateArray(object array, long shallowSize, IReadOnlyList<object> values, ICollection<object> queue)
        {
            queue.AddAll(values);
            return shallowSize;
        }
    }

    /// <summary>
    /// Estimates the RAM usage by the given object. It will walk the object tree and sum up all
    /// referenced objects.
    /// 
    /// <p><b>Resource Usage:</b> This method internally uses a set of every object seen during
    /// traversals so it does allocate memory (it isn't side effect free). After the method exits, this
    /// memory should be GCed.
    /// </summary>
    public static long RamUsed(object obj, Accumulator accumulator)
    {
        return MeasureObjectSize(obj, accumulator);
    }

    /// <summary>
    /// Same as calling <code>sizeOf(obj, DEFAULT_FILTER)</code>.
    /// </summary>
    public static long RamUsed(object obj)
    {
        return RamUsed(obj, new Accumulator());
    }

    /// <summary>
    /// Return a human-readable size of a given object.
    /// </summary>
    /// <remarks>
    /// @see#ramUsed(Object)
    /// @seeRamUsageEstimator#humanReadableUnits(long)
    /// </remarks>
    public static string HumanSizeOf(object @object)
    {
        return RamUsageEstimator.HumanReadableUnits(RamUsed(@object));
    }

    /*
     * Non-recursive version of object descend. This consumes more memory than recursive in-depth
     * traversal but prevents stack overflows on long chains of objects
     * or complex graphs (a max. recursion depth on my machine was ~5000 objects linked in a chain
     * so not too much).
     */
    private static long MeasureObjectSize(object root, Accumulator accumulator)
    {
        // Objects seen so far.
        HashSet<object> seen = Collections.NewSetFromMap(new IdentityHashMap<object, object>());
        // Class cache with reference Field and precalculated shallow size.
        IdentityHashMap<Type, ClassCache> classCache = new IdentityHashMap<Type, ClassCache>();
        // Stack of objects pending traversal. Recursion caused stack overflows.
        List<object> stack = new List<object>();
        stack.Add(root);
        long totalSize = 0;
        while (!stack.IsEmpty())
        {
            object ob = stack.RemoveElement(stack.Count - 1);
            if (ob == null || seen.Contains(ob))
            {
                continue;
            }

            seen.Add(ob);
            long obSize;
            Type obClazz = ob.GetType();
            if (Asserts.Enabled && !(obClazz != null))
                throw new InvalidOperationException("jvm bug detected (Object.getClass() == null). please report this to your vendor");
            if (obClazz.IsArray)
            {
                obSize = HandleArray(accumulator, stack, (Array)ob, obClazz);
            }
            else
            {
                obSize = HandleOther(accumulator, classCache, stack, ob, obClazz);
            }

            totalSize += obSize; // Dump size of each object for comparisons across JVMs and flags.
        // System.out.println("  += " + obClazz + " | " + obSize);
        }

        // Help the GC (?).
        seen.Clear();
        stack.Clear();
        classCache.Clear();
        return totalSize;
    }

    private static long HandleOther(Accumulator accumulator, IdentityHashMap<Type, ClassCache> classCache, List<object> stack, object ob, Type obClazz)
    {
        // Ignore JDK objects we can't access or handle properly.
        Predicate<object> isIgnorable = ((clazz) => (clazz is CharsetEncoder) || (clazz is CharsetDecoder) || (clazz is ReaderWriterLockSlim) || (obClazz.IsGenericType && obClazz.GetGenericTypeDefinition() == typeof(AtomicReference<>)));
        if (isIgnorable.Test(ob))
        {
            return accumulator.AccumulateObject(ob, 0, Collections.EmptyMap<FieldInfo, object>(), stack);
        }

        /*
         * Consider an object. Push any references it has to the processing stack
         * and accumulate this object's shallow size.
         */
        //try
        //{
            long alignedShallowInstanceSize = RamUsageEstimator.ShallowSizeOf(ob);
            Predicate<Type> isSystemModule = ((clazz) => clazz.GetName().StartsWith("System.", StringComparison.Ordinal));
            // Java 9+: Best guess for some known types, as we cannot precisely look into runtime
            // classes:
            if (SIMPLE_TYPES.TryGetValue(obClazz, out ToLongFunction<object>? func))
            {
                // some simple type like String where the size is easy to get from public
                // properties
                return accumulator.AccumulateObject(ob, alignedShallowInstanceSize + func(ob), Collections.EmptyMap<FieldInfo, object>(), stack);
            }
            else if (ob is Enum)
            {
                return alignedShallowInstanceSize;
            }
            else if (ob is Special.ByteBuffer)
            {
                // Approximate ByteBuffers with their underlying storage (ignores field overhead).
                return ByteArraySize(((Special.ByteBuffer)(ob)).Capacity);
            }
            else if (isSystemModule.Test(obClazz) && ob is System.Collections.IDictionary dic)
            {
                IReadOnlyList<object> values = dic.Keys.Cast<object>().Concat(dic.Values.Cast<object>()).ToList();
                return accumulator.AccumulateArray(ob, alignedShallowInstanceSize + RamUsageEstimator.NUM_BYTES_ARRAY_HEADER, values, stack) + RamUsageEstimator.NUM_BYTES_ARRAY_HEADER;
            }
            else if (isSystemModule.Test(obClazz) && ob is System.Collections.ICollection)
            {
                IReadOnlyList<object> values = ((System.Collections.ICollection)(ob)).Cast<object>().ToHashSet().ToList();
                return accumulator.AccumulateArray(ob, alignedShallowInstanceSize + RamUsageEstimator.NUM_BYTES_ARRAY_HEADER, values, stack) + RamUsageEstimator.NUM_BYTES_ARRAY_HEADER;
            }

            ClassCache? cachedInfo = classCache.GetValueOrDefault(obClazz);
            if (cachedInfo == null)
            {
                classCache.Put(obClazz, cachedInfo = CreateCacheEntry(obClazz));
            }

            Dictionary<System.Reflection.FieldInfo, object> fieldValues = new Dictionary<System.Reflection.FieldInfo, object>();
            foreach (System.Reflection.FieldInfo f in cachedInfo.referenceFields)
            {
                fieldValues.Put(f, f.GetValue(ob));
            }

            return accumulator.AccumulateObject(ob, cachedInfo.alignedShallowInstanceSize, fieldValues, stack);
        //}
        //catch (IllegalAccessException e)
        //{
        //    // this should never happen as we enabled setAccessible().
        //    throw new Exception("Reflective field access failed?", e);
        //}
    }

    private static long HandleArray(Accumulator accumulator, List<object> stack, Array ob, Type obClazz)
    {
        /*
         * Consider an array, possibly of primitive types. Push any of its references to
         * the processing stack and accumulate this array's shallow size.
         */
        long shallowSize = RamUsageEstimator.ShallowSizeOf(ob);
        int len = ob.Length;
        IReadOnlyList<object> values;
        Type componentClazz = obClazz.GetComponentType();
        if (componentClazz.IsPrimitive)
        {
            values = Collections.EmptyList<object>();
        }
        else
        {
            values = new AnonymousAbstractList(ob, len);
        }

        return accumulator.AccumulateArray(ob, shallowSize, values, stack);
    }

    private sealed class AnonymousAbstractList : AbstractList<object>
    {
        public override object Get(int index)
        {
            return ob.GetValue(index);
        }

        public override int Size()
        {
            return len;
        }

        private readonly Array ob;
        private readonly int len;
        public AnonymousAbstractList(Array ob, int len)
        {
            this.ob = ob;
            this.len = len;
        }
    }

    /// <summary>
    /// This map contains a function to calculate sizes of some "simple types" like String just from
    /// their public properties. This is needed for Java 9, which does not allow to look into runtime
    /// class fields.
    /// </summary>
    private static readonly IDictionary<Type, ToLongFunction<object>> SIMPLE_TYPES = Collections.UnmodifiableMap(new AnonymousIdentityHashMap());
    private sealed class AnonymousIdentityHashMap : IdentityHashMap<Type, ToLongFunction<object>>
    {
        internal AnonymousIdentityHashMap()
        {
            Init();
        }

        [SuppressForbidden(reason: "We measure some forbidden classes")]
        private void Init()
        {
            // String types:
            A<string>(typeof(string), ((v) => CharArraySize(v.Length))); // may not be correct with Java 9's compact strings!
            A<StringBuffer>(typeof(StringBuilder), ((v) => CharArraySize(v.Capacity)));
            A<StringBuffer>(typeof(StringBuffer), ((v) => CharArraySize(v.Capacity)));
            // Approximate the underlying long[] buffer.
            A<System.BitSet>(typeof(System.BitSet), ((v) => (v.Count() / (sizeof(byte) * 8))));
            // Types with large buffers:
            A<MemoryStream>(typeof(System.IO.MemoryStream), ((v) => ByteArraySize((int)v.Length)));
            // For File and Path, we just take the length of String representation as
            // approximation:

            //A<File>(typeof(File), ((v) => CharArraySize(v.ToString().Length())));
            A<FileStream>(typeof(FileStream), ((v) => v.Length / (sizeof(byte) * 8)));
            A<FileSystemInfo>(typeof(System.IO.FileSystemInfo), ((v) => CharArraySize(v.ToString().Length)));
            // Ignorable JDK classes.
            A<ByteOrder>(typeof(ByteOrder), ((_) => 0));
            // For LongAdder, assume it has the size of a single long, as we can't access its
            // internal fields and it
            // is designed to be space efficient when not contended.
            A<LongAdder>(typeof(LongAdder), ((_) => (sizeof(long) * 8)));
        }

        private void A<T>(Type clazz, ToLongFunction<T> func)
        {
            base.Add(clazz, v=>(func((T)v)));
        }

        private long CharArraySize(int len)
        {
            return RamUsageEstimator.AlignObjectSize((long)(RamUsageEstimator.NUM_BYTES_ARRAY_HEADER) + (long)(sizeof(char)) * len);
        }
    }

    /// <summary>
    /// Cached information about a given class.
    /// </summary>
    private record ClassCache(long alignedShallowInstanceSize, System.Reflection.FieldInfo[] referenceFields)
    {
    }

    /// <summary>
    /// Create a cached information about shallow size and reference fields for a given class.
    /// </summary>
    [SuppressForbidden(reason: "We need to access private fields of measured objects.")]
    private static ClassCache CreateCacheEntry(Type clazz)
    {
        ClassCache cachedInfo;
        long shallowInstanceSize = RamUsageEstimator.NUM_BYTES_OBJECT_HEADER;
        List<System.Reflection.FieldInfo> referenceFields = new List<System.Reflection.FieldInfo>(32);
        for (Type c = clazz; c != null; c = c.GetSuperclass())
        {
            if (c == typeof(Type))
            {
                // prevent inspection of Class' fields, throws SecurityException in Java 9+
                continue;
            }

                System.Reflection.FieldInfo[] fields = c.GetFields(BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public | BindingFlags.Static);
                foreach (System.Reflection.FieldInfo f in fields)
                {
                    if (f.DeclaringType != c)
                        continue;

                    if (!f.IsStatic)
                    {
                        shallowInstanceSize = RamUsageEstimator.AdjustForField(shallowInstanceSize, f);
                        if (!f.FieldType.IsPrimitive)
                        {
                            //try
                            //{
                            //    f.SetAccessible(true);
                                referenceFields.Add(f);
                            //}
                            //catch (Exception re)
                            //{
                            //    throw new Exception(String.Format(Locale.ROOT, "Can't access field '{0}' of class '{1}' for RAM estimation.", f.GetName(), clazz.GetName()), re);
                            //}
                        }
                    }
                }
            }

        cachedInfo = new ClassCache(RamUsageEstimator.AlignObjectSize(shallowInstanceSize), referenceFields.ToArray());
        return cachedInfo;
    }

    private static long ByteArraySize(int len)
    {
        return RamUsageEstimator.AlignObjectSize((long)(RamUsageEstimator.NUM_BYTES_ARRAY_HEADER) + len);
    }
}