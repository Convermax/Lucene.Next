# From Java to C#

How Java became C# here, where the translation goes wrong, and what is different on purpose. Check every file you port or repair against the tables: each row was found in this code, compiled, and gave wrong results, lost data or crashed.

## Names

| Java | Here |
| --- | --- |
| `org.apache.lucene.search.TermQuery` in `lucene/core` | `Lucene.Search.TermQuery` in `Lucene/Search/TermQuery.cs`. Same file name, same members in the same order |
| The package `analysis.tokenattributes` | The namespace `Lucene.Analysis.TokenAttributes`, in the folder of that name: every word with a capital. The plural where the namespace would hide a class: `CharFilters`, `CharStreams`, `Columns`, `Documents`, `QueryParsers`, `ValueSources`. Lucene.NET has the same names. The list is in `tools/port/shared/Modules.cs`, where the tools take them from |
| `import org.apache.lucene.store.Directory;` | `using Lucene.Store;`, and in the code the short name, as in the Java. `Directory` and `Version` are Lucene's in every file (`Directory.Build.props`); the others are `System.IO.Directory` and `System.Version`. A full name only where two classes have the same short one |
| `getFoo()`, `isFoo()`, `maxDoc()`: it tells a value | The property `Foo`, `IsFoo`, `MaxDoc`. `size()` is `Count`, `length()` is `Length` |
| `getFoo()` with a `setFoo(x)` that returns nothing, or its own object on a settings class | One property with both, where the getter stands in the Java (`IndexWriterConfig`, `LiveIndexWriterConfig`, `TieredMergePolicy`, `TemporalMergePolicy`). `SetFoo(x)` stays where there is no getter, and on builders (`BooleanQuery.Builder`, `PhraseQuery.Builder`, `FSTCompiler.Builder`) and `ICharTermAttribute` (`SetEmpty`, `SetLength`) |
| `getNextToken()`, `getMergeInstance()`: it moves on, makes something, or reads | The method `GetNextToken()` |
| `termsEnum()`, `scorer(context)`, `terms(field)`: a noun that makes something or looks it up | A method with a verb: `GetTermsEnum()`, `GetScorer(context)`, `GetTerms(field)`. Not where the calls are a language of their own: `Intervals.Phrase(...)`, `DocIdStream`, streams, parsers |
| `iterator()` | `GetEnumerator()` if it gives an `IEnumerator`, `GetIterator()` for a `DocIdSetIterator`, a `TermsEnum` and the like |
| A public field, `scoreDocs`; the component of a record | `ScoreDocs`. All other fields keep their names, and so do the arrays in `Internal/Hppc` |
| `MAX_DOCS`, `Occur.MUST` | `MaxDocs`, `Occur.Must`. Between two digits the underscore stays: `Lucene11_0_0`. A constant that is not public gives way when something else has the name: `noOutput`, `FieldName`. The value of an enum always has the enum in front, in `case` too |
| `"type=" + type`, `Mode.valueOf(text)` | `type.Name()`, `EnumUtils.ValueOf<Mode>(text)`. They keep Java's spelling, which messages and some files of the index have |
| `interface Collector` | `ICollector`, still in `Collector.cs`. `IOContext` begins with an `I` already |
| `CharTermAttribute`, `CharTermAttributeImpl` | `ICharTermAttribute`, `CharTermAttribute`. The attribute factory takes the `I` off to find the class |
| `addAttribute(X.class)`, `getAttribute(X.class)`, `hasAttribute(X.class)` | `AddAttribute<IX>()`, `GetAttribute<IX>()`, `HasAttribute<IX>()`. When the type is known only at run time, the `(Type)` overload stays and returns `IAttribute` (or `bool` for `HasAttribute`) |
| `SortField.Type`, and other types whose name a property of their class needs | Outside of the class: `SortFieldType`, `StoredValueType`, `TotalHitsRelation`, `RegExpKind`, `CheckIndexLevel`, `UsageContext` for `IOContext.Context`; `Occur`, `OpenMode`, `ReuseStrategy`, `RewriteMethod`, `SizeUnit`, `ScalarEncoding`, `Density`, `NumericKind` |
| `scoreMode.needsScores()`: a method of an enum | An extension in a class called after the enum, `ScoreModeExtensions`: a property if it is a getter |
| `add_escapes()`, `jj_consume_token()` and the like, from JavaCC and JFlex | `AddEscapes()`, `JjConsumeToken()`. Where digits count something the underscore stays: `Jj_2_1()` |
| `in`, `out`, `delegate`; `field` within a property | `@in`, `@out`, `@delegate`; `this.field` or `@field`. `public string Field => field;` compiles, and is always null |
| An anonymous class | A nested `Anonymous<Base>`, `AnonymousIntersectVisitor` for a `PointValues.IntersectVisitor`, that gets the outer instance as `pclass` |
| JDK and JUnit classes | `Lucene.Support/`, and `Lucene.TestSupport/` for JUnit and what only tests call, both in the namespace `Lucene.Support`, which every project imports (`Directory.Build.props`) |
| `Runnable`, `Callable<T>`, `IntFunction<T>`, `UnaryOperator<T>`, `BiPredicate<A, B>`, `IntPredicate`, `LongPredicate`, `LongConsumer`, `LongSupplier`, `ToLongFunction<T>`, `DoubleToLongFunction` | `Action`, `Func<T>`, `Func<int, T>`, `Func<T, T>`, `Func<A, B, bool>`, `Func<int, bool>`, `Func<long, bool>`, `Action<long>`, `Func<long>`, `Func<T, long>`, `Func<double, long>`. `Predicate<T>` is .NET's own |
| `ClassLoader`, `Optional<T>`, `Duration` or `(long, TimeUnit)`, `Executor` / `ExecutorService`, `Future<T>` / `CompletableFuture<T>`, `Stream<T>`, `Enumeration<T>`, where a program sees them | `Assembly`; `T?` for a value, or an object that its comment says may be `null`; `TimeSpan`; `TaskScheduler` (`RejectedExecutionException` becomes `TaskSchedulerException`, `getIntraMergeExecutor` becomes `GetIntraMergeTaskScheduler`, `intraMergeTaskExecutor` becomes `IntraMergeTaskScheduler`, `SameThreadExecutorService` becomes internal `SameThreadTaskScheduler`); `Task<T>` (`Task` for `Void`); `IEnumerable<T>`; `IEnumerator<T>`. Modules have no counterpart |
| `CharSequence`, `Appendable` | `string`, `ReadOnlySpan<char>` (for read-only inputs), or `ReadOnlyMemory<char>` (for stored slices); `TextWriter`, `StringBuilder`, or the concrete builder. `ICharTermAttribute` exposes `ReadOnlySpan<char> Span` alongside `Buffer` and `Length`; `CharArraySet` and `CharArrayMap` take `ReadOnlySpan<char>` directly (keeping `string` overloads where `null` throws `NullReferenceException`) |
| `System`, `Arrays`, `Number`, `BitSet`, `PriorityQueue` and `Random` of `java.util`, where another class has the name | `JavaSystem`, `Arrays`, `Number`, `JavaBitSet`, `JavaPriorityQueue`, `JavaRandom`; `Support.Semaphore` |
| `System.getProperty("tests.locale")` | The environment variable of the same name, dots included |
| `AlreadyClosedException` | .NET's `ObjectDisposedException`, wherever something is used that is closed. There is no class of the Java name |
| `Lookup.lookup` | `Lookup.DoLookup` (C# forbids a member with its enclosing class name) |

## Where the translation goes wrong

"Written" is what the converter, or a hurried hand, wrote.

### Classes and control flow

| Java | Written | Must be |
| --- | --- | --- |
| `continue outer;`, `break outer;` | `continue;`, `break;`, which act on the inner loop | `goto` a label at the end of the outer body (`continue`) or after the outer loop (`break`), so that the loop's condition and increment still run |
| An inner class that reads its outer instance | A `pclass` field nobody assigns: a crash on first use | `this` passed through the constructor. A build stops at it (CS0649) |
| An anonymous class that captures a local variable or a parameter | `this.pclass.x`, the field of the outer class with the same name. Java often makes a copy and calls it like the field: here the copy is made and not used | The local, passed through the constructor. `find-silent-defects` lists the places where both exist |
| `synchronized (Outer.this)` | `lock (this)`, another lock | `lock (this.pclass)` |
| `super.foo()`, or `Outer.this.foo()` inside the inner class's own `foo()` | `Foo()`: it calls itself until the stack overflows, and that ends the process | `base.Foo()`, `this.pclass.Foo()` |
| `{ ... }` initializer in an anonymous class | A private constructor nobody calls | The body in the constructor that is called, or `: this()` |
| `@Override` of a method with a default | The same method without `override`, or with `IList` where the interface has `IReadOnlyList`: callers get the default | `override`, and the parameter types of the base. A build stops at the first kind (CS0114), `find-dead-overrides` lists the second |
| A class overrides a default method of an interface that its base class leaves alone | A new `public` method that is not `virtual`: calls through the interface still reach the default | `public virtual`, or the interface named again on the class: `class FixedBitSet : BitSet, Bits`. If the base class has the method itself, `override` |
| An enum with a field, such as `FLOAT32(4)` | The field as the number of the enum. `ordinal()`, `values()` and the index files then go by the size, not by the place | The numbers as Java counts the places, from 0 on, and the field as an extension method. See `VectorEncoding` |
| `x instanceof Foo<?>`, `case Foo<?> f`, or the raw `Foo` | `x is Foo<object>`, which is never true for a `Foo<float[]>` | A base class or interface without type arguments under the same name, as `VectorColumn` and `TopTermsRewrite` have |
| A class overrides one of several overloads, as `DecimalFormat` does with `format` | The same. But C# does not count an override when it looks for an overload: `f.Format(5L)` takes a `Format(long)` of the base class, if there is one, and not the overridden `Format(Number)` | One virtual method that all overloads of the base class end in. See `NumberFormat` |
| Static fields computed from other static fields | The same fields in another order | Textual order decides in C#: define what is read before what reads it |
| `IntervalIterator::end` | `this.pclass.IntervalIterator.End()` | `it => it.End()` |

### Errors

| Java | Written | Must be |
| --- | --- | --- |
| `catch (Error e)`, `e instanceof Error` | `catch (Exception e)`, `e is Exception`: every failure becomes a fatal one | `catch (Exception e) when (e.IsBad())`, `e.IsBad()` |
| `catch (Throwable t) { ...; throw t; }` | `throw t;`, which resets the stack trace | `throw;` |
| `assert cond : msg;` | `Trace.Fail`, which ends the process, `Debug.Fail`, which does nothing in Release, or a check that always runs: one that looks at a whole block in every step made phrases three times slower | `if (Asserts.Enabled && !(cond)) throw new InvalidOperationException(msg);`. A loop that only feeds an assert needs the switch too. |
| `throw` and `catch` where nothing is wrong: a prepared exception without a stack, `catch (ArrayIndexOutOfBoundsException e)` at the end of an array, `catch (ParseException e) { /* not a date */ }` | The same, which takes .NET two microseconds and more | A flag, a length that is looked at first, `Try...`. `speed-check` tells when something it measures throws |
| `future.get()` | `Task.Result` or `Wait`, which wrap the failure in an `AggregateException` no translated `catch` expects | `.GetAwaiter().GetResult()`, which rethrows the original exception type and stack trace |
| `catch (IOException e)` for a refused access | The same. .NET throws `UnauthorizedAccessException`, which is not an `IOException` | Every file operation goes through `Files` or `FileChannel`: they throw `AccessDeniedException` and the other types Java has |
| `catch (NumberFormatException e)`, and other exceptions of the JDK | The stand-in of that name, which nothing throws | What .NET throws there: `FormatException` or `OverflowException`, `DecoderFallbackException`. `find-translator-defects.cs` lists what is left |
| `catch (FileAlreadyExistsException e)` | A check of `HResult` against the Windows code | `HResult` holds the errno on Linux: 17 there, `0x80070050` on Windows |
| `expectThrows(AssertionError.class, ...)` | `InvalidOperationException` everywhere | That where an `assert` fails; `Xunit.Sdk.XunitException` where an assertion of JUnit does |
| `try (var x = ...) { ... }` | `using (var x = ...)`: when the body and then `Dispose()` throw, the second error replaces the first | `catch (Exception t) { IOUtils.CloseWhileSuppressingExceptions(t, x); throw; }` and `x.Dispose()` at the normal end, where a caller looks at the error or where closing can fail: token streams, writers |

### Numbers and bytes

| Java | Written | Must be |
| --- | --- | --- |
| Signed `byte` arithmetic | Unsigned C# `byte` | A cast to `sbyte` before arithmetic or comparison |
| `Byte.MIN_VALUE`, `Byte.MAX_VALUE` (-128, 127) | `byte.MinValue`, `byte.MaxValue` (0, 255) | Right only where the value stays unsigned throughout, as for norms; else `sbyte` |
| `(byte) x`, `(short) x`, `(char) x` of a float or a double | The same cast. Since .NET 11 it clamps where Java wraps: `(byte)-89.8f` is 0, not 167 | `(byte)(int)x` |
| `Float.MIN_VALUE`, `Double.MIN_VALUE` (smallest positive) | `float.MinValue`, `double.MinValue` (most negative) | `float.Epsilon`, `double.Epsilon` |
| `Integer.toUnsignedLong(i)` | `(long)(ulong)i`, which keeps the sign | `(long)(uint)i` |
| `Math.round(x)` | `Math.Round(x)`, which rounds a half to the even neighbour | `MathUtils.Round(x)` |
| `Double.compare(a, b)`, `Float.compare`, `Arrays.sort(doubles)` | `a.CompareTo(b)`, `Array.Sort`: NaN comes first instead of last, and -0.0 equals 0.0 | `DoubleUtils.Compare`, `FloatUtils.Compare` and `Arrays.Sort` |
| `x == 0x80000000` of an `int` | The same. The literal is unsigned in C#, so it is never equal | `x == int.MinValue` |
| `Integer`, `Long`, `Double` that may be null | `int`, `long`, `double` | `int?`, `long?`, `double?` |
| `x != null` where `x` became a value type, or a `T` that may be one | The same, always true: `default` of a number is 0, not null | A nullable type, or a separate answer for "none". A build stops at the first kind (CS0472) |
| `atomicLong != null` | `!=` of `AtomicInt64`, which reads the value and crashes on null | `is not null` |
| `ByteBuffer.allocate(n)` | A pooled array: longer than `n`, and not zeroed | `buffer.Capacity` for the length, never `buffer.Array.Length`; `ByteBuffer.Wrap(new byte[n])` where the array itself is kept |

### Text

| Java | Written | Must be |
| --- | --- | --- |
| `a.compareTo(b)`, `startsWith`, `list.sort(null)`, a sorted collection of strings | The same call, which follows the machine's culture | `string.CompareOrdinal`, `StringComparison.Ordinal`, `StringComparer.Ordinal`. A build stops at these calls (CA1310); sorts without a comparer `find-silent-defects` lists |
| `Character.toLowerCase(c)`, `toUpperCase` | `Character.ToLower(c)`, `char.ToLower(c)`, in the machine's culture: in Turkish `I` becomes `ı` | `CharUtils.ToLower(c)`, `ToUpper`. A build stops at the others (CA1304, CA1311) |
| `Double.parseDouble(s)`, `"" + x`, `Double.toString(x)` | `double.Parse(s)`, `x.ToString()`, in the machine's culture. .NET also writes `3` and `True` where Java writes `3.0` and `true` | `CultureInfo.InvariantCulture`, and `NumberStyles.Float` for a number that is read: without it `1,5` is 15; in descriptions and explanations `JavaText.Format(x)`. A build stops at calls that follow the culture (CA1305) |
| `"" + list`, `sb.append(map)`, `"" + thread` | The same, which prints the name of the type: ``System.Collections.Generic.List`1[System.String]`` | `JavaText.Format(list)`. `find-silent-defects` lists them |
| `s.hashCode()`, where an order, a file or a random choice follows it | `s.GetHashCode()`, which is another number in every process | `s.HashCode()`, Java's own |
| `String.format("%d", n)` | `String.Format("%d", n)`, which prints `%d` | `{0}`. A build stops at a pattern that does not match its arguments (CA2241) |
| `s.substring(start, end)`, `sb.append(s, start, end)` | `s.Substring(start, end)`, `sb.Append(s, start, end)`, which take a length | `s.SubstringFromTo(start, end)`, `sb.AppendFromTo(s, start, end)`. `find-silent-defects` lists the calls whose last argument is called an end or is the length of the text itself; `substring(2, 11)` it does not see |
| A text block, `"""` | A literal with the indentation of the source and with `\r\n` | Without the indentation its lines have in common, and with `\n` |
| `s.split("\\s+")`, `s.split(" +")` | `s.Split("\\s+")`, which looks for that literal text | `s.SplitRegex("\\s+")` |
| `s.split(" ")` | The same call. Java drops the empty strings at the end, .NET keeps them | `s.SplitJava(" ")` |
| `s.matches(regex)` | `Regex.IsMatch`, which is content with a part of the text | `s.Matches(regex)`: the whole text |
| A pattern with `\p{Space}`, `\p{IsAlphabetic}`, `\p{IsLetter}` | The same pattern, which .NET refuses | `[ \t\n\x0B\f\r]`, `[\p{L}\p{Nl}]`, `\p{L}` |
| `sb.appendCodePoint(c)` | `sb.Append((char)c)`, which cuts a character beyond U+FFFF in half | `sb.AppendCodePoint(c)` |
| `Charset.forName(name)` | `Encoding.GetEncoding(name)`, which finds the old code pages only in a program that registers them, and does not know names like `ISO8859-2` | `Charset.ForName(name)` |
| `s.replaceAll(regex, "\\\\W")` | `Regex.Replace` with the same replacement | Java reads a backslash there as an escape, .NET does not |
| A class or method name in a string, or looked up on the stack | The Java name, so nothing ever matches | The C# name; `NoInlining` on a method that is looked up |
| `reader.read(chars)` until it returns -1 | A test for -1, or for fewer characters than asked | `TextReader.Read` returns 0 at the end, and before it any number of characters it likes. The same goes for `Stream.Read` |

### Collections

| Java | Written | Must be |
| --- | --- | --- |
| `map.get(key)` that may miss | `map[key]`, which throws | `TryGetValue` or `GetValueOrDefault`. `find-silent-defects` lists the places where the code goes on to test for null |
| `map.put(null, x)` | The same. `HashMap` takes a null key, `Dictionary` throws | A key that is never null |
| `list.equals(other)`, `buffer.equals(other)` | The same call. .NET compares the objects, not what is in them, so a query never equals its copy and is never found in the query cache | `Objects.Equals(a, b)` and `Objects.Hash(a)`, which look at the content of lists, sets and maps; `SequenceEqual` with `Take(n)` for `subList(0, n)`; `Equals` and `GetHashCode` on the stand-in |
| A `Set` or `List` as a key or inside a set, compared by content | `HashSet` or `List`, compared by identity: nothing is ever found | A comparer: `new HashSetComparer<T>()` |
| `a.equals(b)`, `hashCode()` on null | A call on null | `Objects.Equals`, `?.GetHashCode() ?? 0` |
| `while (it.hasNext()) { x = it.next(); }` | `while (it.MoveNext()) { x = it.Next(); }`. Our `Next()` moves on as well, so every second element is skipped | `it.Current`. `find-silent-defects` lists them |
| `iterator.remove()` | Commented out | A loop that removes from the collection itself |
| `list.remove(i)`, `iterator.remove()` on a list | `Remove(object)`, which looks for an equal element and may find none | `RemoveAt(i)` |
| `Collections.synchronizedX`, `CopyOnWriteArrayX` | Plain collections | The stand-ins of that name: they lock per call and enumerate a copy |
| `Random`, shared by threads | .NET's `Random` with a seed. Once two threads have drawn at the same moment, it may say 0 for ever, and "one time in 200" becomes "always" | `Random` means `JavaRandom` in our projects (`Directory.Build.props`): the numbers of the JDK, for any number of threads |
| `new ArrayList<>(concurrentMap.keySet())` | `ToList` or `ToArray` over an interface: they ask for the count, then copy, and fail when it grows in between | The copy the collection makes itself, `ConcurrentDictionary.Keys` or `.ToArray()`, or a copy under the lock |
| `Collections.unmodifiableMap(m)`, `Map.of(...)` | The map itself, which a caller can change | `Collections.UnmodifiableMap(m)` |
| `list.sort(comparator)` | `List.Sort`, which is not stable | A stable sort where equal elements can be told apart |

## Stand-ins

`Lucene.Support/` implements only what the ported code calls: add what a new commit needs, and take out what nobody calls any more. Its members come in three kinds: ported ones; ones that throw `NotImplementedException`, which means not ported, not unsupported; and ones that **do less than Java without a word**. The worst bugs were of the third kind: `FileChannel.Force` never reached the disk, `NanoTime` counted milliseconds, `SynchronizedSet` did not lock, a weak set kept its items for good. No test complained. So when ported code starts to use a stand-in, read it, and when the C# reads like the Java and still misbehaves, look at the stand-ins it calls.

Known to do less, and accepted:

- A thread that is interrupted in `Monitor.Wait` may come back without the lock: a fault of .NET 11.0.1, which 9 and 10 do not have. The `lock` statement around it then ends in a `SynchronizationLockException`. Our thread pool takes the lock again; `IndexWriter` and the others do not, so do not interrupt their threads. `Thread.Join` has a fault of the same version: it goes on waiting when the interrupt came before it, and on Linux it cannot be interrupted at all.
- `Character.IsLower` and `IsUpper` go by the category of the character. So ª, º, modifier letters, Roman numerals and circled letters are neither, and Java counts them. Lucene.Net 4.8 does the same. Everything else in `Character` agrees with Java 21 for every code point.
- `LinkedHashMap` and `LinkedHashSet` are a plain `Dictionary` and `HashSet`: they keep the order as long as nothing is removed. Where something is, take `LinkedDictionary`.
- `Logger.Warning` goes to the console.
- `CompletableFuture.SupplyAsync` works on the calling thread: `CheckIndex` uses one thread whatever it is told.
- `BreakIterator` is a clean-room managed implementation matching JDK 25 for `Locale.Root`, with no locale-specific tailoring or Thai dictionary segmentation (so `ThaiTokenizer.DbbiAvailable` is false and `ThaiTokenizer` throws `NotSupportedException`). Rare unstructured adjacent punctuation or control-character chains (such as combining marks on punctuation or quotes, consecutive hyphens with currency or brackets, or Devanagari danda / U+000B / U+0085 combinations) can differ slightly from the JDK in sentence and line modes. `SentenceBreakIterator.Previous()` and `Preceding()` stay consistent with `Next()` rather than reproducing JDK's mid-abbreviation backward stops (for example inside `Dr.`).
- `EnumMap` inherits `Dictionary` because callers declare it as one, so it iterates in insertion order rather than enum order (`BooleanQuery` inserts its keys in enum order).
- `IdentityHashMap` inherits `Dictionary` because callers declare it as one, so it rejects `null` keys.
- `Collections.NewSetFromMap` returns a detached `HashSet` snapshot because callers declare it as one, so mutations to the map do not reflect in the set and `ConcurrentDictionary` does not yield a thread-safe set.
- `CollectionUtils.TailMap` returns a detached `SortedDictionary` copy because callers declare it as one, not a live view.
- `Collections.SingletonList` returns a mutable `List` because callers declare `List<T>` (`IndexWriter.cs`).
- `EnumSet` inherits `HashSet` because callers declare it as one (`BaseTermVectorsFormatTestCase.cs`), so `Of`, `AllOf`, `ComplementOf`, and its constructor iterate in enum order while later `Add` calls append in insertion order.
- `Arrays.AsList` returns a detached mutable `List` because callers declare `List<T>`.
- `FSUtils.Relativize` returns `"."` for identical paths because `DirectoryInfo` rejects an empty path string.
- `BasicFileAttributes.FileKey` returns the Windows volume serial and file index via `GetFileInformationByHandle` where JDK 21 on Windows returns `null`.
- `Collectors` methods return single-use stateful `Collector` instances rather than reusable collector definitions.
- `Collectors.ToMap` returns a `Dictionary`, so it rejects `null` keys (where Java's `HashMap` accepts one).
- `LongStream.Average` returns `Optional<double>` rather than `OptionalDouble`.
- `ForkJoinPool` runs submitted tasks on the calling thread rather than a work-stealing pool; `RecursiveAction.InvokeAll` uses `Parallel.Invoke`.

## Different on purpose

- The code in which searches and merges spend their time has a shape of its own: [performance.md](performance.md), "Hot code", lists the places.
- Asserts run where the program sets the switch `Lucene.Asserts`, which is to us what `-ea` is to Java: `Directory.Build.props` sets it for the tests and the check programs. The JIT drops the checks when it is off. To look for a fault in a running program, set it in its `runtimeconfig.template.json`, `"configProperties": { "Lucene.Asserts": true }`.
- A failed assert throws `InvalidOperationException`. Its message is the condition without spaces, such as `lastField==null||lastField.CompareTo(field)<0`: that is how to recognise one in a log.
- `IsBad()` names the exceptions that stand for Java's `Error`: out of memory, broken type loading and the stand-ins `LinkageError`, `UnknownError` and `ServiceConfigurationError`. Only these close an `IndexWriter` for good.
- Mapped files are read through pointers. Java makes a read of a closed arena throw; here it would end the process. So every thread notes which arena it reads (`MappedReads.cs`), and closing one waits for these reads before it unmaps the memory. Reach mapped memory only through `MemorySegment`; its `Open()` gives a computation the memory itself, for as long as the `using` lasts.
- Two places keep memory that Java lets go, because clearing new memory costs more here. `TermVectorsConsumer` keeps its first blocks from one document to the next. Every clone of a mapped input has a `MemorySegment` of its own, because a segment remembers which thread reads it.
- `Lucene/Internal/Vectorization/Simd*.cs` stand in for Java's Panama classes: `System.Numerics.Vector` for floats, instructions of x86 and ARM for bytes, four bits and quantization, with exactly the results of the scalar code. `MemorySegmentBulkVectorOps` compares four float vectors at once where they are in a mapped file. As in Java, its scores can differ in the last digit from those of a single comparison. Vectors of bytes and float16 are still copied out of the file first.
- Java finds out who calls by walking the stack. .NET leaves frames out: it inlines small methods, and it jumps where a call is the last statement. So `VectorizationProvider` forbids inlining on the way to its check, and the setters of `TestSecrets` do without the stack. Written as in Java, the library did not start with tiered compilation off. Methods that a test looks for on the stack are neither inlined nor optimised.
- `DocValuesStats` for doubles starts its maximum at the most negative double. Java 10 starts at the smallest positive one, which is wrong for fields with only negative values; Java 11 fixed it.
- `Thread.Interrupt` also strikes where a `lock` has to wait; Java's `synchronized` never throws. So it can cut a cleanup short and leave files open: do not interrupt a thread that works on an index. `TestIndexWriter.TestThreadInterruptDeadlock` fails for that reason, in one run of six.
- What is `final` in Java is not `sealed` here, so `TokenStream` does not check that token streams are final, and `TestAssertions` leaves that part out.
- `DisiPriorityQueueN` has numbers in its heap, the document of each clause and its place, where Java has the clauses. So only the first clause may move on while it is in the heap, any other has to be added anew. Java's callers keep to that.
- `BufferedIndexInput.DefaultBufferSize` is 4096, like .NET's own file buffers, not 1024.
- A text that `IOUtils.GetDecodingReader` reads from a stream may begin with a byte order mark, which is dropped. In Java it stays, and the first word of such a list is one that nothing matches.
- The query parsers look ahead without an exception, as JavaCC lets them do in C++, and their `ICharStream` can say that it is at the end. `DateFormat.TryParse` says that a text is no date.
- A pattern that a program gives is a regular expression of .NET, also in the settings of a factory such as that of `PatternTokenizer`. There `\w`, `\d`, `\s` and `\b` mean the letters, digits and spaces of all languages, in Java only those of ASCII.
- `ByteSlicePool` and `ByteSliceReader` are public, and `FST.Arc.Output` can be set, for programs that write an index of their own or walk over an FST themselves.
- A test gets 60 seconds. One second, as it was, failed hundreds of sound tests.
- `MemorySegmentIndexInput.BuildSlice` says "Already closed" when another thread closes the file at that very moment. Java lets a `NullPointerException` out. A search for vectors takes a slice for every query, so `writer-check vectors` met it.

## Lucene.Net as a reference

[Lucene.NET](https://github.com/apache/lucenenet) is a careful port of Lucene 4.8 by hand. Look there for .NET idioms that have not changed since: file locking, `MMapDirectory`, culture handling, analysis, Snowball, the query parser. Do not take codecs, scoring, points or collectors from it: Java rewrote them after 4.8.
