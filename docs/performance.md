# Performance

The Java is written for HotSpot. Translated line by line it is correct and often slow, because the .NET JIT leaves undone what the Java relies on. This page says how to measure, where to look, and what a program that uses the library can do.

## How to work

1. **Measure.** `speed-check` indexes made-up products and times indexing and some fifty searches. The same program runs against a checkout or a published package:

   ```
   dotnet build tools/port/speed-check.cs -o .tmp/speed/new
   dotnet build tools/port/speed-check.cs -o .tmp/speed/old -p:LucenePackage=11.0.0-beta.3
   dotnet .tmp/speed/new/speed-check.dll --docs 60000 --mmap --out new-1.tsv
   dotnet .tmp/speed/new/speed-check.dll compare old-1.tsv,old-2.tsv new-1.tsv,new-2.tsv
   ```

   `kernel-speed.cs` times each vector method against its scalar twin. Run the builds in turn, twice or more. It takes the fastest of many rounds, which repeats within 3 percent. Differences below 5 percent are noise, and so is "match all", which comes out one of two ways.
2. **Measure on Linux**, which most servers run: system calls, thread-local variables and file reads cost something else there. `bash tools/port/server.sh speed <old> <new> 3` does it on a server, with both builds in turn on a core of their own, and repeats every run that somebody else on the server disturbed ([workspace.md](workspace.md)). Measure with `--threads 8` too. What threads share costs nothing with one and everything with eight.
3. **Profile before you change anything.** `tools/port/profile.sh` names the methods. The guess is wrong about every second time. Look at the second list too, which names those that allocate: the time for that is hidden in libc and the runtime, and in a small search it is 40 percent. Profile merging as well as searching and adding documents: a checksum made byte by byte took a tenth of every merge, and no other profile showed it.

   When everything is inlined and still slow, count: `perf stat -e cycles:u,instructions:u,branch-misses:u -p <process>`, divided by the matches. At four instructions a cycle the processor does not wait, and only fewer instructions help: a match with its score took 135 of them, and now takes 85. The number of instructions stays the same when others use the machine, the time does not. In a container `perf` needs the package `linux-perf` and `docker run --cap-add PERFMON --security-opt seccomp=unconfined`.
4. **Change one thing, measure again**, and keep it only if the numbers say so. For a program, measure against what runs in production too, not only against your last version.
5. **Prove that the results are the same**: the gate, the tests of what you touched, on both systems.

## Hot code

HotSpot makes one loop of an iterator, the values behind it and whoever counts or scores them, and keeps in registers what the Java writes into fields. .NET does neither. So code that takes one document after the other stays behind Java, however well each line of it is translated. What helps is another shape: take a block of documents, look at all of it, and only then go on. That shape is ours, and Java's files do not have it.

- **Only where it pays.** A place gets a shape of its own when a row of `speed-check` becomes at least a tenth faster by it. If it does not, the change goes, and a line under "Tried" says so. Everywhere else the likeness to the Java is worth more.
- **Next to Java's way, if that stays in use**: for other codecs, for fields where not every document has a value, for filters. A comment says what Java does there.
- **The results are Java's**: the hits, their scores, the files. Only a total of hits that is a lower bound may be another lower bound. Java's tests show it, and a random test of our own that compares with a plain look at every document. Each place below has one.
- **A change of Java comes over by its meaning.** If it changes a result, a file, a limit or a public member, port it, with its tests. If it only makes Java faster, measure whether we need it: mostly the block is ahead of it already. Then its row in [port/delta.tsv](port/delta.tsv) says so.

| Place | What Java does | Here | Our test |
| --- | --- | --- | --- |
| `Lucene104PostingsReader`, `PostingsBytes`, `ForUtil`, `PForUtil` | Reads each number of a block through the input | One protection of the mapped memory for a block. `Intersect` and `IntersectBlock` find many documents at once, `AllPositions` gives the positions of a document as an array | `TestPostingsOfAnyDensity` |
| `CommonPostings`, `ConjunctionDISI`, `ExactPhraseMatcher` | Asks one word after the other for its next document and its next position | The blocks of all words are intersected, the positions compared as vectors | `TestPhrasesByBlock` |
| `TermScorer`, `BM25Scorer`, `NormsAhead`, `ScorerUtil`, `MaxScoreBulkScorer`, `BatchScoreBulkScorer`, `FilteredBlockBulkScorer`, `BlockMaxConjunctionBulkScorer` | A score for each document; documents that have all words one by one, until there are enough hits | Frequencies, norms and scores of a block, from the beginning | `TestBestHitsByBlock` |
| `TopFieldCollector`, `BlockComparator`, `TopScoreDocCollector` | Compares each document with the last of the best ones | Looks for the next better one in a block of values. What cannot be better is only counted | `TestBestHitsByBlock` |
| `IEndingCollector`, `IndexSortedLeafFieldComparator`, `TopFieldCollector`, the bulk scorers | Ends a search in the order of its index with an exception, and looks at each hit that only has to be counted | The scorer asks after each window whether the collector wants more, and the window is counted as a whole. Where another collector stands between the two, the exception stays | `TestBestHitsByBlock` |
| `FixedBitSet`, `DocIdSetBuilder` | A bit after the other; HotSpot vectorizes some loops | Vectors, and bits to documents through a table | `TestFixedBitSet`, which is Java's |
| `DirectBlock`, `DirectRange`, `DirectMonotonicReader`, `DocValuesRangeIterator`, `Lucene90DocValuesProducer` | Unpacks one number | 64 at once, or compares them without unpacking, or picks many out of the file | `TestDirectBlock`, `TestRangesOfDenseValues`, `TestFacetsByBlock` |
| `BKDReader` | Goes to both children of a node, compares each value of a leaf | In one dimension looks for the ends of the range | `TestEstimateOfRanges` |
| `Automaton`, `RunAutomaton` | Sorts transitions in their array, by merges in place | Sorts them as values, groups them by counting | The tests of Java |
| `NFARunAutomaton` | Takes two locks for each byte of a term | Reads without a lock what is worked out already | `TestNFARunAutomatonByManyThreads` |
| `TermVectorsBlock`, `DocIDMerger`, `LZ4` | In a sorted merge decodes a block again for each document | Decodes it once | `TestFastLZ4InOneLoop` |
| `FloatsInMemory` | Compares a vector that is being indexed with one other after the other, and four at a time only in mapped files | Four at a time in both | `TestFloatsInMemory` |
| `ReverseRandomAccessReader`, `PairOutputs`, `Util.TopNSearcher`, `FST.ReadOnlyTargetArc` | Reads an FST in a file byte by byte, and the only arc of a node like one of many; makes a new output for each arc of a path; has the open paths in a tree | 64 bytes at once; a node with a single arc, as most of a long input are, is a label; an arc without an output changes nothing; a sorted array | The tests of Java |
| `Lucene.Grouping`: `TermGroupSelector`, `FirstPassGroupingCollector`, `GroupReducer` | Looks up the ordinal in a map and then the value of the group in another, for each document and in both passes | Groups have numbers, and what belongs to them lies in arrays | `TestGroupsByNumber` |
| `Lucene.Facet`: `DocBlocks`, `FacetsCollector`, `LongRangeCounter` | One document, its values one by one | A thousand documents, all their ordinals | `TestFacetsByBlock` |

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

To compare how fast they index, leave out the vectors, which 4.8 does not have: give `speed-check` an index of its own with `--no-vectors --only "index again"`, and `SpeedCheck` that index. With `--threads 8` eight threads share the documents, or ask the same at once.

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
| A step that writes its state into fields: `nextDoc()`, `nextPosition()` | Really writes it, and the next step waits until it can read it back: five to eight cycles for each field that a step takes from the one before, and no other instruction helps. `perf` shows it as time without a cause | Results in variables, `return this.doc = doc` and not `this.doc = doc; return this.doc`. Fewer fields that change with every step: one that says where the positions end, not one that counts those that are left. Best many at once |
| A sorter that calls `compare(i, j)` and `swap(i, j)` | Two virtual calls for each step | `Span.Sort()` of a struct with `IComparable<T>`, laid over the array: `Automaton` |
| `List<DisiWrapper>`, `for (X x : list)` | An `IList` costs two interface calls for each element, and `foreach` over it an object | `List<T>` or an array wherever a loop goes through it |
| `assert` on every step | Runs always, unless it hangs on a switch the JIT can drop | `if (Asserts.Enabled && ...)`; see [java-to-csharp.md](java-to-csharp.md) |
| `MemorySegment.get` | `MemoryMappedViewAccessor` counts a reference on the shared handle for each value. With four threads that is seventy times slower | Pointers behind `MemorySegment`, whose arena waits for the readers |
| `synchronized`, where nobody else wants the lock | `lock` costs twenty cycles and more each time. HotSpot makes it nearly free. A wildcard query spent more than half of its time on it | Read without a lock what is written only once, with `Volatile` on both sides |
| An exception that is no error: at the end of the terms, of the input of a parser, of a search in the order of its index | Takes two microseconds, as long as a small search, and more with every method in between. A query of three words threw five | An answer instead: a flag, `Try...`, a length that is looked at first |
| A `record` made for each value or vector | Puts it on the heap. HotSpot dissolves it | `readonly record struct`: `QuantizationResult` was 1.6 MB of garbage for one search of 50,000 vectors |
| `FileChannel.read(buffer, position)` | `FileStream.SafeFileHandle` moves the position of the file each time it is asked: a second system call, which takes a lock where several threads read the file. It cost a rare word three tenths of its time, and two fifths with eight threads | Ask once and keep it: `FileChannelImpl` |
| `new byte[n]` for a buffer that is filled at once | Clears it first | `GC.AllocateUninitializedArray` |
| Large buffers dropped and taken anew for every document | Clears each of them: 64 KB for term vectors took a sixth of the time of indexing | Keep the first one: `TermVectorsConsumer.FinishDocument` |
| A stand-in for something the JVM knows by itself, such as `VarHandle` | What we wrote. This one put every number it read on the heap as an `object`: a price range took 85 µs instead of 50 | Types instead of `Type` and `object`: `VarHandle<int>` |
| `CRC32`, `String.getBytes`, `new String(bytes, UTF_8)`, `Arrays.sort` of numbers, which HotSpot and the JDK do many bytes at a time | What our stand-in does: a table looked up for each byte, an array copied before and cleared afterwards, a comparer called for each pair | .NET's own: `System.IO.Hashing.Crc32` (fifty times faster), `Encoding.UTF8` on spans, `TextUtils.PlainText`, `Array.Sort` |
| `Integer.bitCount`, `Long.reverseBytes`, `Math.fma` | What our stand-in does. Some were loops and arrays | `BitOperations`, `BinaryPrimitives`: look into the stand-in when a profile shows it |

Tried, measured and dropped:

- **Finding the first of several clauses with vectors** instead of a heap. The processor cannot load eight numbers at once right after one of them was written, and waits every time.
- **Asking a block of postings that is a bit set for one document without decoding it.** When a rare word leads, most blocks of the other one are decoded for nothing. It takes 7 percent off such a search, which is not enough for one more kind of step.
- **A quicker `NextDoc()` for values that every document has.** It costs what it costs to read back the document it has just written, about six cycles. Java keeps it in a register and needs four. Whoever has the document in a variable calls `Advance(doc + 1)`, or takes many with `LongValues`.

Not true any more, now that both are done with vectors: that scoring a stretch of postings at once does not pay, and that a block of postings that is a bit set should not be made an array before it is walked.

[BlazingFastDotnet](https://github.com/EgorBo/BlazingFastDotnet/blob/main/SKILL.md), by one of the JIT's authors, explains how to write such code.

## Stand-ins or plain .NET

- **We do without J2N**, the package that gives Lucene.NET its Java types. It was used for 35 of them. .NET gives the same answers, and what is left are thin types of our own in `Lucene.Support`.
- **Our stand-ins do cost time now and then.** When one shows in a profile, repair the stand-in and leave its callers as they are: `VarHandle<int>` made 24 files faster without a change in them, and they still compare with the Java.
- **Write a place anew, with .NET's own means, only where it pays**: in a hot path, with a measurement, or where a program sees it. Everywhere else the likeness to the Java is worth more. It is what makes the next Java commit a matter of minutes.
- **In new code take .NET's own type where it behaves like Java's**: `BitOperations`, `BinaryPrimitives`, `Interlocked`, spans, `List`, `Dictionary` with keys that compare by value.
- **Keep the stand-in where Java differs**: collections equal by content, `null` keys, the order of a `LinkedHashMap`, the format of numbers, regular expressions.

## What a program can do

- **Use `MMapDirectory`.** With `NIOFSDirectory` reading costs more than searching: most searches take one and a half to three and a half times as long, a rare word fourteen times. On Windows `NIOFSDirectory` also slows down with more threads, because there reads of one file wait for each other.
- **Get `reader.GetStoredFields()` once per request**, not per document, and load each document once. Documents that lie next to each other come from the same compressed block, and only the object that decompressed it knows that.
- **A program that walks the matches itself**, with `weight.GetScorer(leaf)`, should give prefix and wildcard queries `MultiTermQuery.ConstantScoreRewrite`. The default keeps sixteen terms apart and merges them for each document: three to four times slower there.
- **Let the cheapest iterator lead** when you intersect some of your own, and leave out one that matches everything.
- **Vectors.** Give the search more candidates than you want hits, 100 or so: with 20 it misses near ones. More than 1,024 dimensions need a format whose `GetMaxDimensions` allows them; whoever reads the index needs nothing. 8 bits for each number (`Lucene104HnswScalarQuantizedVectorsFormat`) take up to half the time of floats, if a distance may be off in its second digit. Numbers: [port/STATUS.md](port/STATUS.md).
