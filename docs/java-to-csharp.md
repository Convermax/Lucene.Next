# From Java to C#

How Java became C# here, where the translation goes wrong, and what is different on purpose. Check every file you port or repair against the tables: each row was found in this code, compiled, and gave wrong results, lost data or crashed.

## Names

| Java | Here |
| --- | --- |
| `org.apache.lucene.search.TermQuery` in `lucene/core` | `Lucene.Search.TermQuery` in `Lucene/Search/TermQuery.cs`. Same file name, same members in the same order |
| `getFoo()`, `size()` | `GetFoo()`, `Count()` or `Count` |
| `in`, `out`, `delegate` | `@in`, `@out`, `@delegate` |
| An anonymous class | A nested `Anonymous<Base>` that gets the outer instance as `pclass` |
| JDK and JUnit classes | Stand-ins in `Dummy/` and `Dummy.Test/`, in the namespaces `J2N`, `System` and `Special` |
| `System.getProperty("tests.locale")` | The environment variable of the same name, dots included |

The namespace `J2N` holds both our stand-ins and the NuGet package J2N, and they differ. `Special.ByteBuffer.Allocate` is ours and hands out pooled memory; `J2N.IO.ByteBuffer.Allocate` is the package's and does not.

## Where the translation goes wrong

"Written" is what the converter, or a hurried hand, wrote.

### Classes and control flow

| Java | Written | Must be |
| --- | --- | --- |
| `continue outer;`, `break outer;` | `continue;`, `break;`, which act on the inner loop | `goto` a label at the end of the outer body (`continue`) or after the outer loop (`break`), so that the loop's condition and increment still run |
| An inner class that reads its outer instance | A `pclass` field nobody assigns: a crash on first use | `this` passed through the constructor. The compiler reports it as CS0649; keep that at zero |
| `synchronized (Outer.this)` | `lock (this)`, another lock | `lock (this.pclass)` |
| `super.foo()`, or `Outer.this.foo()` inside the inner class's own `foo()` | `Foo()`: it calls itself until the stack overflows, and that ends the process | `base.Foo()`, `this.pclass.Foo()` |
| `{ ... }` initializer in an anonymous class | A private constructor nobody calls | The body in the constructor that is called, or `: this()` |
| A class overrides a default method of an interface that its base class leaves alone | A new `public` method: calls through the interface still reach the default | The interface named again on the class: `class FixedBitSet : BitSet, Bits` |
| Static fields computed from other static fields | The same fields in another order | Textual order decides in C#: define what is read before what reads it |
| `IntervalIterator::end` | `this.pclass.IntervalIterator.End()` | `it => it.End()` |

### Errors

| Java | Written | Must be |
| --- | --- | --- |
| `catch (Error e)`, `e instanceof Error` | `catch (Exception e)`, `e is Exception`: every failure becomes a fatal one | `catch (Exception e) when (e.IsBad())`, `e.IsBad()` |
| `catch (Throwable t) { ...; throw t; }` | `throw t;`, which resets the stack trace | `throw;` |
| `assert cond : msg;` | `Trace.Fail`, which ends the process, or `Debug.Fail`, which does nothing in Release | `throw new InvalidOperationException(msg)`: run `throw-asserts.py` |
| `future.get()` | `Task.Result` or `Wait`, which wrap the failure in an `AggregateException` no translated `catch` expects | The exception Java names: `ExecutionException`, `TimeoutException` |
| `catch (IOException e)` for a refused access | The same | .NET throws `UnauthorizedAccessException`, which is not an `IOException` |
| `catch (FileAlreadyExistsException e)` | A check of `HResult` against the Windows code | `HResult` holds the errno on Linux: 17 there, `0x80070050` on Windows |

### Numbers and bytes

| Java | Written | Must be |
| --- | --- | --- |
| Signed `byte` arithmetic | Unsigned C# `byte` | A cast to `sbyte` before arithmetic or comparison |
| `Byte.MIN_VALUE`, `Byte.MAX_VALUE` (-128, 127) | `byte.MinValue`, `byte.MaxValue` (0, 255) | Right only where the value stays unsigned throughout, as for norms; else `sbyte` |
| `(byte) x`, `(short) x`, `(char) x` of a float or a double | The same cast. Since .NET 11 it clamps where Java wraps: `(byte)-89.8f` is 0, not 167 | `(byte)(int)x` |
| `Float.MIN_VALUE`, `Double.MIN_VALUE` (smallest positive) | `float.MinValue`, `double.MinValue` (most negative) | `float.Epsilon`, `double.Epsilon` |
| `Integer.toUnsignedLong(i)` | `(long)(ulong)i`, which keeps the sign | `(long)(uint)i` |
| `Math.round(x)` | `Math.Round(x)`, which rounds a half to the even neighbour | `MathUtils.Round(x)`, so far on the port only |
| `Integer`, `Long`, `Double` that may be null | `int`, `long`, `double` | `int?`, `long?`, `double?` |
| `x != null` where `x` became a value type | The same, always true | A nullable type. The compiler reports it as CS0472 |
| `atomicLong != null` | `!=` of `AtomicInt64`, which reads the value and crashes on null | `is not null` |
| `ByteBuffer.allocate(n)` | A pooled array: longer than `n`, and not zeroed | `buffer.Capacity` for the length, never `buffer.Array.Length`; `ByteBuffer.Wrap(new byte[n])` where the array itself is kept |

### Text

| Java | Written | Must be |
| --- | --- | --- |
| `a.compareTo(b)`, `startsWith`, `list.sort(null)`, a sorted collection of strings | The same call, which follows the machine's culture | `string.CompareOrdinal`, `StringComparison.Ordinal`, `StringComparer.Ordinal`. Analyzer rule CA1310 lists them |
| `Double.parseDouble(s)`, `"" + x`, `Double.toString(x)` | `double.Parse(s)`, `x.ToString()`, in the machine's culture | `CultureInfo.InvariantCulture`. Analyzer rule CA1305 lists them |
| `String.format("%d", n)` | `String.Format("%d", n)`, which prints `%d` | `{0}`. Analyzer rule CA2241 finds what does not match its arguments |
| `s.split("\\s+")`, `s.split(" +")` | `s.Split("\\s+")`, which looks for that literal text | `Regex.Split` |
| `s.replaceAll(regex, "\\\\W")` | `Regex.Replace` with the same replacement | Java reads a backslash there as an escape, .NET does not |
| A class or method name in a string, or looked up on the stack | The Java name, so nothing ever matches | The C# name; `NoInlining` on a method that is looked up |
| `reader.read(chars)` at the end of the text | A test for -1 | `TextReader.Read` returns 0 there |

### Collections

| Java | Written | Must be |
| --- | --- | --- |
| `map.get(key)` that may miss | `map[key]`, which throws | `TryGetValue` or `GetValueOrDefault` |
| `map.put(null, x)` | The same. `HashMap` takes a null key, `Dictionary` throws | A key that is never null |
| A `Set` or `List` as a key or inside a set, compared by content | `HashSet` or `List`, compared by identity: nothing is ever found | A comparer: `new HashSetComparer<T>()` |
| `a.equals(b)`, `hashCode()` on null | A call on null | `Objects.Equals`, `?.GetHashCode() ?? 0` |
| `iterator.remove()` | Commented out | A loop that removes from the collection itself |
| `list.remove(i)`, `iterator.remove()` on a list | `Remove(object)`, which looks for an equal element and may find none | `RemoveAt(i)` |
| `Collections.synchronizedX`, `CopyOnWriteArrayX` | Plain collections | The stand-ins of that name in `Dummy/`: they lock per call and enumerate a copy |
| `new ArrayList<>(concurrentMap.keySet())` | `ToList` or `ToArray` over an interface: they ask for the count, then copy, and fail when it grows in between | The copy the collection makes itself, `ConcurrentDictionary.Keys` or `.ToArray()`, or a copy under the lock |
| `list.sort(comparator)` | `List.Sort`, which is not stable | A stable sort where equal elements can be told apart |

## Stand-ins

`Dummy/` implements only what the ported code calls, and its members come in three kinds: ported ones; ones that throw `NotImplementedException`, which means not ported, not unsupported; and ones that **do less than Java without a word**. The worst bugs were of the third kind: `FileChannel.Force` never reached the disk, `SynchronizedSet` did not lock, a weak set kept its items for good. No test complained. So when ported code starts to use a stand-in, read it, and when the C# reads like the Java and still misbehaves, look at the stand-ins it calls.

Known to do less, and accepted:

- `ThreadingUtils.HoldsLock` returns the answer its caller expects, so asserts about locks prove nothing.
- An exception in a background thread is kept by `ThreadWrapper` and thrown again by `Join`. Nobody prints it: a merge thread that fails is silent, except for what `IndexWriter` records.
- `StreamUtils.Printf` prints nothing, so `CheckIndex` loses some lines. `Logger.Warning` goes to the console.
- `CompletableFuture.SupplyAsync` works on the calling thread: `CheckIndex` uses one thread whatever it is told.
- `MemorySegment.Load` and Linux's `madvise` are not ported. They are hints to the system.
- On `main`, `ThreadPoolExecutor` runs its tasks on the calling thread, so one merge never uses several threads. The port has a real pool.
- On `main`, `Constants.LINUX` is false on Linux too. Do not correct it alone: `NativeAccess` throws once it is true. The port has both right.

## Different on purpose

- A failed assert throws `InvalidOperationException` in every configuration. Its message is the condition without spaces, such as `lastField==null||lastField.CompareTo(field)<0`: that is how to recognise one in a log.
- `IsBad()` names the exceptions that stand for Java's `Error`: out of memory, broken type loading and the stand-ins `LinkageError`, `UnknownError` and `ServiceConfigurationError`. Only these close an `IndexWriter` for good.
- Float vector similarity uses `System.Numerics.Vector` (`Lucene/Internal/Vectorization/Simd*.cs`) in place of Java's Panama classes. Byte vectors use the scalar code.
- `DocValuesStats` for doubles starts its maximum at the most negative double. Java 10 starts at the smallest positive one, which is wrong for fields with only negative values; Java 11 fixed it.
- A test gets 60 seconds. One second, as it was, failed hundreds of sound tests.

Not done yet, on both branches: in the classic query parser's date ranges a two-digit year is not read as a date, and the upper bound ignores the parser's time zone.

## Lucene.Net as a reference

[Lucene.NET](https://github.com/apache/lucenenet) is a careful port of Lucene 4.8 by hand. Look there for .NET idioms that have not changed since: file locking, `MMapDirectory`, culture handling, analysis, Snowball, the query parser. Do not take codecs, scoring, points or collectors from it: Java rewrote them after 4.8.
