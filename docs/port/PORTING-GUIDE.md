# Porting guide

How Java becomes C# here, and where the translation has gone wrong before. The bulk of the code came from an automated converter and was then repaired by hand; the converter is not in this repository.

## Porting one Java commit

1. Read the Java diff: `git -C <lucene> show <commit>`.
2. Apply it to the C# twin by hand, keeping the file, member order and names. Do not regenerate a whole file: that loses the repairs.
3. Port the tests of the same commit.
4. Build, run the affected test classes, compare with the baseline.
5. Set the commit's `status` in [delta.tsv](delta.tsv) (`todo`, `ported`, `skipped`, `reverted`) and give a reason in `note` for the last two.

A commit and its later revert are both marked `reverted` and neither is ported.

## Names

`getFoo()` is `GetFoo()`; `size()` on collections is `Count()` or `Count`; packages drop `org.apache`, so `org.apache.lucene.search` is `Lucene.Search`. Reserved words take `@` (`@in`, `@out`, `@delegate`). An anonymous class becomes a nested `Anonymous<Base>` that receives the outer instance as `pclass`.

## Defects to look for in translated code

Each of these compiled and gave wrong results or crashes. Check every new file for them. Compiling proves little here: the June conversion compiled and could not open an index. Three tools find most of them: `find-translator-defects.py` (labeled jumps, initializers, rethrows), the compiler's CS0649, and `find-stubs`, which lists the unimplemented JDK stand-ins a library can call.

| Java | What the converter wrote | What it must be |
| --- | --- | --- |
| `continue outer;` / `break outer;` | `continue;` / `break;`, which act on the inner loop | `goto` to a label at the end of the loop body (`continue`) or after the loop (`break`), so the loop's condition and increment still run |
| `{ ... }` initializer in an anonymous class | A private constructor nobody calls | The body moved into the constructor that is called, or `: this()` |
| An inner class that reads its outer instance | A `pclass` field that is never assigned: a crash on first use | `this` passed through the constructor and assigned. The compiler reports it as **CS0649**; keep that at zero |
| `synchronized (Outer.this)` | `lock (this)`, a different lock | `lock (this.pclass)` |
| `catch (Throwable t) { ...; throw t; }` | `throw t;`, which resets the stack trace | `throw;` |
| `assert cond : msg;` | `Trace.Fail` (ends the process) or `Debug.Fail` (does nothing in Release) | `throw new InvalidOperationException(msg)`: run `throw-asserts.py` |
| Signed `byte` arithmetic | Unsigned C# `byte` | Cast to `sbyte` before arithmetic or comparison |
| `Integer`, `Long`, `Double` that may be null | `int`, `long`, `double` | `int?`, `long?`, `double?` |
| `map.get(key)` that may miss | `map[key]`, which throws | `TryGetValue`, null when absent |
| `ByteBuffer.allocate(n)` | A pooled array: longer than `n` and not zeroed | `buffer.Capacity` for the length, never `buffer.Array.Length`; `ByteBuffer.Wrap(new byte[n])` when the array itself is kept |
| `Collection` sorted by natural `String` order | Culture-aware order | `StringComparer.Ordinal` |
| Static fields computed from other static fields | The same text in another order | Textual order in C# decides: define arrays before the constants read from them |
| `String.format("%d", n)` | `String.Format("%d", n)`, which prints `%d` | `{0}` patterns or interpolation |
| `e instanceof Error` | `e is Exception`, always true | `e.IsBad()` |
| `Float.MIN_VALUE`, `Double.MIN_VALUE` (smallest positive) | `float.MinValue`, `double.MinValue` (most negative) | `float.Epsilon`, `double.Epsilon` |
| `Byte.MIN_VALUE`, `Byte.MAX_VALUE` (-128, 127) | `byte.MinValue`, `byte.MaxValue` (0, 255) | Right only where the port keeps the value unsigned throughout, as for norms; else `sbyte` |
| `a.equals(b)`, `hashCode()` on null | A call on null | `Objects.Equals`, `?.GetHashCode() ?? 0` |
| `Integer.toUnsignedLong(i)` | `(long)(ulong)i`, which keeps the sign | `(long)(uint)i` |
| `list.sort(null)`, `a.compareTo(b)` and `startsWith` on strings | The same call, which is culture-aware | `StringComparer.Ordinal`, `string.CompareOrdinal`, `StringComparison.Ordinal`. Analyzer rule **CA1310** lists them |
| `x != null` where `x` became a value type | The same text, always true | A nullable type. The compiler reports it as **CS0472** |
| `atomicLong != null` | `!=` of `AtomicInt64`, which reads the value and crashes on null | `is not null` |
| `iterator.remove()` | Commented out | A loop that removes from the collection itself |
| `a >>> n`, `(int) longValue`, `char` arithmetic | Usually right | Check the width and the sign on both sides |
| `IntervalIterator::end` | `this.pclass.IntervalIterator.End()` | A lambda, `it => it.End()` |
| `list.toArray(new T[0])` | `.ToArray<T[]>()` | `.ToArray()` |
| A class overrides an interface's default method that its base class leaves alone | A new `public` method: calls through the interface still reach the default | The interface named again on the class: `class FixedBitSet : BitSet, Bits`. `find-dead-overrides` lists them |
| Raw generic (`new ArrayList<>()`) | `new List()` | The type arguments written out |

## Deliberate differences

- A failed assert throws `InvalidOperationException` in every configuration.
- Float vector similarity uses `System.Numerics.Vector` (`Lucene/Internal/Vectorization/Simd*.cs`) in place of the Panama classes; byte vectors use the scalar code.
- `Dummy/Stubs` implements only the JDK members the library uses. A member that throws `NotImplementedException` is unported, not unsupported.
- `DocValuesStats` for doubles starts its maximum at the most negative double. Java 10 starts at the smallest positive one, which is wrong for all-negative fields; Java 11 fixed it.
- Dates in classic range queries: a two-digit year is not read as a date, and the upper bound ignores the parser's time zone. Not deliberate, only not done; `main` is the same.
- `ThreadPoolExecutor` runs tasks inline, so a single merge does not yet use several threads.
- Test methods get 60 s each. The harness used to allow 1 s, which failed hundreds of sound tests on a busy machine.

## Lucene.Net as a reference

[Lucene.NET](https://github.com/apache/lucenenet) is a careful hand port of Lucene 4.8. Look there for .NET idioms that have not changed since: file locking, `MMapDirectory`, culture handling, analysis and Snowball, the query parser. Do not copy codecs, scoring, points or collectors from it: Java rewrote them after 4.8.
