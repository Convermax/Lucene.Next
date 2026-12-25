# Performance

The Java is written for HotSpot. Translated line by line it is correct and often slow, because the .NET JIT leaves undone what the Java relies on. This page says how to measure, where to look, and what a program that uses the library can do.

## How to work

1. **Measure.** `speed-check` indexes made-up products and times indexing and forty searches. The same program runs against a checkout or a published package:

   ```
   dotnet build tools/port/speed-check.cs -o .tmp/speed/new
   dotnet build tools/port/speed-check.cs -o .tmp/speed/old -p:LucenePackage=11.0.0-beta.2
   dotnet .tmp/speed/new/speed-check.dll --docs 60000 --mmap --out new-1.tsv
   dotnet .tmp/speed/new/speed-check.dll compare old-1.tsv,old-2.tsv new-1.tsv,new-2.tsv
   ```

   `kernel-speed.cs` times each vector method against its scalar twin. Run the builds in turn, twice or more. It takes the fastest of many rounds, which repeats within 3 percent. Differences below 5 percent are noise, and so is "match all", which comes out one of two ways.
2. **Measure on Linux**, which most servers run: system calls, thread-local variables and file reads cost something else there. `bash tools/port/server.sh speed <old> <new> 3` does it on a server, with both builds in turn on a core of their own, and repeats every run that somebody else on the server disturbed ([workspace.md](workspace.md)). Measure with `--threads 8` too. What threads share costs nothing with one and everything with eight.
3. **Profile before you change anything.** `tools/port/profile.sh` names the methods. The guess is wrong about every second time. Look at the second list too, which names those that allocate: the time for that is hidden in libc and the runtime, and in a small search it is 40 percent. Profile merging as well as searching and adding documents: a checksum made byte by byte took a tenth of every merge, and no other profile showed it.

   When everything is inlined and still slow, count: `perf stat -e cycles:u,instructions:u,branch-misses:u -p <process>`, divided by the matches. At four instructions a cycle the processor does not wait, and only fewer instructions help: a match with its score took 135 of them, and now takes 85. The number of instructions stays the same when others use the machine, the time does not. In a container `perf` needs the package `linux-perf` and `docker run --cap-add PERFMON --security-opt seccomp=unconfined`.
4. **Change one thing, measure again**, and keep it only if the numbers say so. For a program, measure against what runs in production too, not only against your last version.
5. **Prove that the results are the same**: the gate, the tests of what you touched, on both systems.

Leave the code that mirrors Java where it is, and put the fast path next to it with a line that says what HotSpot does there. The files have to stay comparable.

## Against Java's own Lucene, and Lucene.NET 4.8

`speed-check` keeps its index if it is told where, and `index-check/SpeedCheck.java` measures the same searches on it by the same names. It shows where we are slower than we have to be, which no comparison with our own last version does. On a server that has the JDK and Java's sources ([testing.md](testing.md)):

```
bash tools/port/server.sh run <name> 'dotnet tools/port/index-check.cs java /out/java/jdk /out/java/src /out/index
  dotnet build tools/port/speed-check.cs -c Release -o /out/speed/<name>'
CPUS=<a core of its own> MEMORY=8g bash tools/port/server.sh run <name> 'cd /out/speed
  dotnet <name>/speed-check.dll --index /out/speed/index --mmap --out net-1.tsv
  /out/java/jdk/bin/java --add-modules jdk.incubator.vector --enable-native-access=ALL-UNNAMED -cp /out/index/classes:/out/index/check SpeedCheck /out/speed/index --mmap --out java-1.tsv
  dotnet <name>/speed-check.dll compare java-1.tsv net-1.tsv'
```

The first command compiles the Java, the second measures. As always, run both in turn, twice or more, and compare all runs of each. [port/STATUS.md](port/STATUS.md) has the last result.

`speed-check-4.8.cs` asks Lucene.NET 4.8 the same. Neither can read the files of the other, so it builds an index of its own from the same products:

```
dotnet build tools/port/speed-check-4.8.cs -o .tmp/speed/4.8
dotnet .tmp/speed/4.8/speed-check-4.8.dll --index .tmp/speed/index-4.8 --mmap --out 4.8-1.tsv
```

To compare how fast they index, leave out the vectors, which 4.8 does not have: give `speed-check` an index of its own with `--no-vectors --only "index again"`, and `SpeedCheck` that index.

## What the JIT leaves undone

| In the Java | What .NET does with it | Instead |
| --- | --- | --- |
| A loop with the comment "auto-vectorizes", or a class in `src/java25/.../vectorization` | One element at a time, always | `Vector<T>`, with a plain loop for the rest. See `SimdVectorUtilSupport`, `BM25Similarity` |
| Small reads in a loop: `readByte` for each token, norm or value | A call for each. A method with `try`/`catch` is never inlined, nor is one behind an interface that several classes implement | Fetch what comes next too, and read from memory: `NormsAhead`, `IndexedDISI`, `LZ4.Decompress` from a span, `MemorySegment.Decode`. How much is better not decided each time: what the processor cannot foresee costs more than some bytes too many |
| `LongValues.get` for each doc value | Two virtual calls and a protected read for each: four to six times the time of Java | Fetch 64 values at once as soon as several lie close together. From one in ten on that pays: `DirectBlock` |
| `score()` for each match, which asks the postings, the norms and the similarity | At best a guard before each inlined call, registers saved for the calls that are left, every field read again: 75 instructions | Ask the usual classes by their sealed types, look up what is computed again and again, and call last whatever is rare, because a method that calls nothing else saves no registers: `TermScorer`, `NormsAhead` |
| A small method with a loop in it, like `nextSetBit` | Never inlined | What mostly happens before the loop: `FixedBitSet.NextSetBit`, `IndexedDISI.AdvanceExact` |
| A heap of objects, moved and compared for each document | Each move of a reference calls the garbage collector's write barrier and checks the type | Numbers: document and place in one `long`. And leave the heap alone as long as its top stays the top: `DisiPriorityQueueN`, `DisjunctionDISIApproximation` |
| A call at which every search has another class: a collector, a comparator, the values of a field | Guesses the class once, by what the process did first, and looks for any other at every document. Each further class at the same call makes it slower for all of them | One class outside, and behind it a method with a struct as its type parameter, which is compiled for each one: `TopFieldCollector`. Measure late in a process that has done other searches before, not only alone |
| `assert` on every step | Runs always, unless it hangs on a switch the JIT can drop | `if (Asserts.Enabled && ...)`; see [java-to-csharp.md](java-to-csharp.md) |
| `MemorySegment.get` | `MemoryMappedViewAccessor` counts a reference on the shared handle for each value. With four threads that is seventy times slower | Pointers behind `MemorySegment`, whose arena waits for the readers |
| A `record` made for each value or vector | Puts it on the heap. HotSpot dissolves it | `readonly record struct`: `QuantizationResult` was 1.6 MB of garbage for one search of 50,000 vectors |
| `new byte[n]` for a buffer that is filled at once | Clears it first | `GC.AllocateUninitializedArray` |
| Large buffers dropped and taken anew for every document | Clears each of them: 64 KB for term vectors took a sixth of the time of indexing | Keep the first one: `TermVectorsConsumer.FinishDocument` |
| A stand-in for something the JVM knows by itself, such as `VarHandle` | What we wrote. This one put every number it read on the heap as an `object`: a price range took 85 µs instead of 50 | Types instead of `Type` and `object`: `VarHandle<int>` |
| `CRC32`, `String.getBytes`, `new String(bytes, UTF_8)`, `Arrays.sort` of numbers, which HotSpot and the JDK do many bytes at a time | What our stand-in does: a table looked up for each byte, an array copied before and cleared afterwards, a comparer called for each pair | .NET's own: `System.IO.Hashing.Crc32` (fifty times faster), `Encoding.UTF8` on spans, `TextUtils.PlainText`, `Array.Sort` |
| `Integer.bitCount`, `Long.reverseBytes`, `Math.fma` | What our stand-in does. Some were loops and arrays | `BitOperations`, `BinaryPrimitives`: look into the stand-in when a profile shows it |

Tried for the walk over matches, measured and dropped:

- **Scoring a stretch of the postings at once**, for whoever asks for the scores one by one. Where all are wanted it is no faster than a short way to each, and in a conjunction a quarter slower.
- **Turning a block of postings that is a bit set into an array** before walking it. The next bit costs less than its share of that.
- **Finding the first of several clauses with vectors** instead of a heap. The processor cannot load eight numbers at once right after one of them was written, and waits every time.

[BlazingFastDotnet](https://github.com/EgorBo/BlazingFastDotnet/blob/main/SKILL.md), by one of the JIT's authors, explains how to write such code.

## Stand-ins or plain .NET

- **We do without J2N**, the package that gives Lucene.NET its Java types. It was used for 35 of them. .NET gives the same answers, and what is left are thin types of our own in `Lucene.Support`.
- **Our stand-ins do cost time now and then.** When one shows in a profile, repair the stand-in and leave its callers as they are: `VarHandle<int>` made 24 files faster without a change in them, and they still compare with the Java.
- **Write a place anew, with .NET's own means, only where it pays**: in a hot path, with a measurement, or where a program sees it. Everywhere else the likeness to the Java is worth more. It is what makes the next Java commit a matter of minutes.
- **In new code take .NET's own type where it behaves like Java's**: `BitOperations`, `BinaryPrimitives`, `Interlocked`, spans, `List`, `Dictionary` with keys that compare by value.
- **Keep the stand-in where Java differs**: collections equal by content, `null` keys, the order of a `LinkedHashMap`, the format of numbers, regular expressions.

## What a program can do

- **Use `MMapDirectory`.** Most searches take a fifth to a half less time than with `NIOFSDirectory`, rare terms a third and vectors a tenth of it. Reading doc values one by one takes about the same. On Windows `NIOFSDirectory` also slows down with more threads, because there reads of one file wait for each other.
- **Get `reader.GetStoredFields()` once per request**, not per document, and load each document once. Documents that lie next to each other come from the same compressed block, and only the object that decompressed it knows that.
- **A program that walks the matches itself**, with `weight.GetScorer(leaf)`, should give prefix and wildcard queries `MultiTermQuery.ConstantScoreRewrite`. The default keeps sixteen terms apart and merges them for each document: three to four times slower there.
- **Let the cheapest iterator lead** when you intersect some of your own, and leave out one that matches everything.
- **Vectors.** Give the search more candidates than you want hits, 100 or so: with 20 it misses near ones. More than 1,024 dimensions need a format whose `GetMaxDimensions` allows them; whoever reads the index needs nothing. 8 bits for each number (`Lucene104HnswScalarQuantizedVectorsFormat`) take up to half the time of floats, if a distance may be off in its second digit. Numbers: [port/STATUS.md](port/STATUS.md).
