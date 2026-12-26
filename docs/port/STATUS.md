# Status

Updated 2026-12-26.

| | |
| --- | --- |
| Mirrors Java at | `02ea8d1dd88` of `branch_11x`, 2026-12-22 (before 11.0), with 22 changes ahead of it |
| Runs on | `net11.0` |
| Tests | 14,568 of 15,052 pass on Linux, 14,566 on Windows, none fails, the rest are skipped (13 projects). At night 3,623 pass, none fails. 24 of Java's 26 largest tests pass |
| `query-check`, 12 seeds, on Windows and Linux | 10,405 of 10,405 |
| Against Java's own Lucene | Each reads the index of the other: same terms, values, hits, facet counts, highlighted passages, `MemoryIndex` scores, joins, groups, completion postings and suggestions, 1,505 lines. What the query parsers and all analyzers, tokenizers and filters make of random texts is the same too, 51,000 lines ([../testing.md](../testing.md)) |
| Published | `Lucene.Next` 11.0.0-beta.3, on 2026-12-26 |

## What the build leaves out

- `Lucene.QueryParser`: `CorePlusExtensionsParser` and `FuzzyLikeThisQueryBuilder`, which need Java's `sandbox`. The flexible and the XML parser are in since 2026-12-25.
- `Lucene.Misc`: `DirectIODirectory`, `RAFDirectory`.
- `Lucene`: Java's Panama and native classes, replaced by `Simd*.cs`; of those that compare vectors in a mapped file the ones for bytes; lock stress tools.

Whole modules that are not ported: [README.md](README.md), "Not ported".

## Tests

On 2026-12-26 at `35a8aace9`, with `run-tests.mjs`, on Linux:

| Project | Tests | Pass | Skipped |
| --- | --- | --- | --- |
| `Lucene.Tests` | 9,072 | 8,762 | 310 |
| `Lucene.Tests.Analysis` | 1,993 | 1,951 | 42 |
| `Lucene.Tests.Highlighter` | 730 | 730 | 0 |
| `Lucene.Tests.Codecs` | 703 | 625 | 78 |
| `Lucene.Tests.TestFramework` | 554 | 529 | 25 |
| `Lucene.Tests.Queries` | 538 | 533 | 5 |
| `Lucene.Tests.QueryParser` | 510 | 509 | 1 |
| `Lucene.Tests.Facet` | 316 | 310 | 6 |
| `Lucene.Tests.Suggest` | 237 | 230 | 7 |
| `Lucene.Tests.Misc` | 191 | 184 | 7 |
| `Lucene.Tests.Join` | 109 | 106 | 3 |
| `Lucene.Tests.Grouping` | 57 | 57 | 0 |
| `Lucene.Tests.Memory` | 42 | 42 | 0 |

Two tests fail now and then, and will:

- `TestIndexWriter.TestThreadInterruptDeadlock`, in every second or third run. .NET interrupts a thread that waits for a `lock`, Java never does. See [../java-to-csharp.md](../java-to-csharp.md), "Different on purpose".
- `TestShapeDocValues.TestLatLonPolygonCentroid`, once in many runs, with "at least three non-collinear points required". Java's test takes any polygon that it draws, also one whose points lie on a line. The test beside it leaves those out.

Of the skipped tests 311 run only at night and 26 are Java's monsters. 25 need the Thai dictionary of the JDK. The rest Java skips too: [../testing.md](../testing.md), "What is skipped". Tests that start a JVM are left out of the build; `writer-check startup` does what one of them is for. In December 2026 we looked for tests of Java that never ran here: `tools/port/find-lost-tests.cs`.

**The nightly tests** ran on 2026-12-26 at `53f5657ce` on Linux, after postings, scoring and merging had been rewritten: 145 classes, 3,623 tests passed, none failed.

**Java's monsters:** 24 of 26 pass, among them two billion documents, terms, points and values, and stored fields of more than 4 GB. `TestLucene90LiveDocsFormat.TestOverflow` and `Test2BDocs` had failed through two faults of Java's own, which are repaired here ([README.md](README.md), "Faults elsewhere"). Two we could not run: `Test4BBKDPoints.Test2D` needs more than 145 GB of disk, `TestSimpleTextLiveDocsFormat.TestOverflow` more than 12 GB of memory.

One race was Java's own: `DocumentsWriterFlushControl.nextPendingFlush` checks out a writer without looking again whether a full flush has begun in the meantime. An assert reported it as `expected: DWDQ`, about once in a thousand runs of an extreme stress test (`writer-check documents`), and in every run once the gap between the two looks was made longer. Here the second look is under the lock, and 420 runs with the long gap had no error. Java still has it.

## Speed

The library is made for `MMapDirectory`. [../performance.md](../performance.md) says what made the difference and how to measure.

### Side by side with Java and Lucene.NET 4.8

All with the same 200,000 made-up products, in turn on one core of a Linux server. Java 25 with its vector module, the others on .NET 11.0.1. Java and this library share an index, in `MMapDirectory`. Lucene.NET has its own, scores with BM25 too, and leaves out no words. The best of three runs or more, on 2026-12-25 and 26. It is 4.8.0-beta00018 of June 2026, and in the last column its sources of 10 December 2026, `f629f54f4`, which read mapped files in a new way and are not released. Lucene.NET and this library give the same number of hits for each search, and the same first twenty where a field decides the order. Microseconds:

| | Java | Here | 4.8, `MMapDirectory` | 4.8, `NIOFSDirectory` | Its sources of December |
| --- | --- | --- | --- | --- | --- |
| Indexing a document | 21 | 18 | 25 | 24 | |
| ... one in eight with a vector of 96 floats | 29 | 27 | n/a | n/a | n/a |
| ... in an index that is sorted by price | 36 | 24 | n/a | n/a | n/a |
| Merging eight segments into one, per document | 2.2 | 2.4 | 8.6 | 9.3 | |
| ... with such vectors | 10 | 12 | n/a | n/a | n/a |
| ... of an index that is sorted by price | 2.4 | 5.7 | n/a | n/a | n/a |
| Adding a document to a small index in memory, and finding it at once | 577 | 580 | 358 | 357 | |
| Opening an index | 126 | 266 | 715 | 597 | |
| A rare word | 2.6 | 2.4 | 5.4 | 8.5 | 4.1 |
| A frequent word | 49 | 34 | 345 | 423 | 327 |
| Three words, all required | 44 | 33 | 174 | 305 | 129 |
| Five words, any of them | 99 | 82 | 1,012 | 1,045 | 859 |
| Five hundred words, any of them (`TermInSetQuery`) | 537 | 592 | 2,136 | 3,405 | |
| A phrase | 393 | 232 | 729 | 908 | 604 |
| Two words near each other, as spans | 565 | 711 | 1,348 | 1,628 | |
| Words that start with a text | 507 | 443 | 3,184 | 3,338 | 2,287 |
| Words with a wildcard in the middle | 1,783 | 2,555 | 2,017 | 3,410 | |
| A regular expression | 2,417 | 3,240 | 4,030 | 8,179 | |
| A word with a typo | 74 | 52 | 120 | 227 | 106 |
| A price range | 16 | 12 | 60 | 87 | 49 |
| A frequent word within a price range | 220 | 120 | 619 | 804 | 558 |
| A frequent word, sorted by price | 57 | 46 | 1,448 | 1,579 | 708 |
| ... in an index that is sorted by price itself | 6.1 | 3.0 | n/a | n/a | n/a |
| A frequent word, sorted by brand | 249 | 97 | 1,331 | 1,486 | 699 |
| A frequent word, its score multiplied by a field | 595 | 599 | 1,881 | 1,926 | |
| Counting what two words match | 39 | 34 | 548 | 665 | 478 |
| Counting what one word matches | 0.7 | 0.9 | 220 | 296 | |
| A price range without an index on it | 49 | 4.3 | 5,216 | 2,726 | 2,113 |
| Loading twenty stored documents | 239 | 132 | 634 | 495 | 324 |
| The hits of a frequent word, counted by brand and category | 791 | 272 | 1,656 | 2,857 | |
| ... counted by five price ranges | 647 | 124 | 3,142 | 2,554 | |
| ... by brand and category without a taxonomy | 804 | 271 | 2,805 | 2,648 | |
| Choosing a category, with the counts of the others beside it | 1,525 | 1,094 | 2,047 | 4,400 | |
| Two passages each out of twenty texts of 350 words, analyzed again | 1,085 | 583 | n/a | n/a | n/a |
| ... with the offsets in the postings | 769 | 317 | 1,408 | 1,275 | |
| Completing the first three letters of a frequent word, ten suggestions | 83 | 59 | n/a | n/a | n/a |
| ... from anywhere in the text (`AnalyzingInfixSuggester`) | 26 | 22 | 529 | 369 | |
| Joining: the best twenty of 40,000 documents, by a frequent word in their children | 111 | 65 | 456 | 515 | |
| The hits of a frequent word, the best of each of twenty brands | 1,097 | 751 | 2,293 | 2,996 | |
| The twenty nearest vectors | 20 | 20 | n/a | n/a | n/a |
| All documents | 436 | 0.6 | 876 | 867 | 876 |
| Two frequent words, both required | 115 | 88 | 614 | 732 | 545 |
| A frequent and a rare word, both required | 7.8 | 8.4 | 41 | 112 | 27 |
| Two frequent words, either of them | 120 | 96 | 930 | 956 | 785 |
| A phrase with up to three words between | 524 | 430 | 922 | 1,199 | 830 |
| Each match with its score: a frequent word | 198 | 172 | 366 | 440 | 340 |
| ... two words, both required | 193 | 138 | 612 | 726 | 537 |
| ... five words, any of them | 1,305 | 1,191 | 1,776 | 1,911 | 1,718 |
| ... a phrase | 401 | 211 | 725 | 899 | 596 |
| ... all documents, with a word as the filter | 208 | 130 | 366 | 440 | 339 |
| ... words that start with a text | 4,445 | 4,126 | 2,868 | 2,983 | 1,933 |
| ... the same with `ConstantScoreRewrite` | 1,248 | 949 | 2,876 | 2,976 | 1,924 |
| Every number of a field | 157 | 209 | 4,416 | 1,994 | 1,504 |
| Every text of a field, by its number | 119 | 208 | 3,879 | 1,750 | 1,527 |
| Every position of a frequent word | 308 | 317 | 298 | 439 | 236 |
| Every fifth document of a frequent word | 66 | 65 | 163 | 219 | 132 |
| A term vector | 12 | 9.9 | 14 | 19 | 11 |
| Taking a page of 150 words apart | 5.1 | 4.8 | 6.0 | 6.1 | 6.3 |
| Taking a query of three words and a phrase apart | 2.8 | 4.3 | 8.4 | 8.4 | |
| The first answer of a new process, in **milli**seconds | 242 | 204 | 127 | | |

- **In fourteen rows Java is faster.** The widest gap is at merging a sorted index, which takes more than twice as long here. Two of them walk over every value of a field: a step of such a walk waits until the processor can read back the document it has just written down, and HotSpot keeps that in a register ([../performance.md](../performance.md), "Tried"). Taking a query apart takes a microsecond and a half more, which many small objects share. Merging, opening an index, wildcards in the middle, regular expressions, spans and hundreds of words at once are rows of 2026-12-26: nobody has looked yet why they are behind. A frequent word with a rare one, every position of a word, and counting one word are behind by 3 to 10 percent, or a fifth of a microsecond.
- **An index that is sorted itself** answers a search in its own order from its first documents. Java ends such a search with an exception, we ask the collector after each window.
- **Indexing** counts until the documents are written, in eight segments. Until 2026-12-26 it stopped before that, and what was called merging was the writing: one segment, and nothing to merge.
- **Writing a sorted segment** puts its documents in order one by one, and much of the time goes into term vectors. Java decodes a block of up to 128 documents anew for each of them, we do it once.
- **4.8 looks at every match and counts them all.** Since then Lucene skips what cannot get among the best twenty, and stops counting at 1,000. "All documents" takes less than a microsecond here, because hits of equal score are not collected once there are twenty.
- **4.8 is the fastest in four places:** where a program looks for a document that it has just added; where a process has only begun, and little of the library is compiled yet; where a program walks over all words that start with a text without `ConstantScoreRewrite` ([../performance.md](../performance.md), "What a program can do"); and where it reads every position of a word. At wildcards in the middle it is behind Java and ahead of us. Its sources of December also read a term vector as fast.
- **With `NIOFSDirectory`** reading the file costs more than searching: a frequent word takes 89 µs instead of 32, a rare one 32 instead of 2.6, two frequent words 248 instead of 88, one sorted by a number 151 instead of 49. Java takes 1.4 to 2.1 times as long there.
- **Alone or after others.** Each search is measured in a process that has done those above it before, as a server has. .NET decides once what it expects behind a call, by what came first, and HotSpot decides anew when it was wrong.

### Eight at once

Eight threads that ask the same, or share the documents to index, on six cores with two threads each. On 2026-12-26, the best of two runs or three. Microseconds, for a search or for a document; in brackets how many times as long a search takes as alone:

| | Java | Here | 4.8, `MMapDirectory` | 4.8, `NIOFSDirectory` |
| --- | --- | --- | --- | --- |
| A frequent word | 52 (1.1) | 40 (1.2) | 381 (1.1) | 473 (1.1) |
| Three words, all required | 49 (1.1) | 40 (1.2) | 1,075 (6.2) | 701 (2.3) |
| A phrase | 559 (1.4) | 248 (1.1) | 814 (1.1) | 1,032 (1.1) |
| A frequent word, sorted by brand | 280 (1.1) | 108 (1.1) | 41,617 (31) | 2,895 (1.9) |
| Loading twenty stored documents | 261 (1.1) | 224 (1.7) | 15,862 (25) | 1,067 (2.2) |
| The hits of a frequent word, counted by five price ranges | 786 (1.2) | 140 (1.1) | 161,470 (51) | 4,411 (1.7) |
| Indexing a document | 6.6 | 5.0 | 8.2 | 8.6 |
| Merging what they have written, per document | 1.9 | 2.2 | 8.9 | 8.6 |

- **4.8.0-beta00018 counts a reference to the mapped file for each value that it reads,** and eight threads wait for each other there. Its sources of December do so no more; we have not measured them with eight threads.
- **Merging takes one thread** also then. The others are free for the compiler and the garbage collector.

### Vectors, against usearch

[usearch](https://github.com/unum-cloud/usearch) 2.26.6 is a native library for nearest neighbours. Both libraries stood behind the same small class, which takes vectors by key and gives the nearest by cosine: usearch with its own settings, Lucene with 128 candidates for each new vector and 200 at least when searching. On a Linux server, files mapped.

**Products of an online store,** two sets, with a vector of 3,072 floats for each product:

| | usearch | Lucene |
| --- | --- | --- |
| **180,000 products:** the four most similar to a product, asked with its own vector, 3,000 times | | |
| How many of them are truly the nearest | 99.1 % | 99.8 % |
| Products that do not find themselves with their own vector | 667 | 216 |
| One search, and searches a second with eight threads | 0.53 ms, 13,700 | 0.70 ms, 8,600 |
| Building | 178 s | 154 s |
| **135,000 products:** the 5,000 nearest to a question, 900 times | | |
| How many of them are found | 98.4 % | 98.6 % |
| One search, and searches a second with eight threads | 18.9 ms, 189 | 11.4 ms, 203 |
| Building | 134 s | 110 s |

- **Both give nearly the same answers.** 98 percent of the products get the same four from both. Of the first 60 of the 5,000 either misses less than one in a thousand.
- **The 900 questions are made up:** vectors of products, and what a product and its 20 or 300 nearest have in common, with as much of something else added.
- **The graph is Java's.** From 20,000 of these vectors Java's Lucene writes the same files, byte for byte but for the id and the checksum, at once and merged from four segments. A buffer of a given size is full 0.4 percent earlier here, so large indexes are merged from other parts than Java's, with the same quality.
- **20 to 30 products in each set are not found by a vector,** with either library, not even among the 5,000 nearest to their own. No link of Lucene's graph leads to 3 and 9 of them, and at the others the search ends before it gets there. Java's graph loses as many: Java has switched off the step that links what nothing leads to (#14214), because it can take very long.

**With public vectors,** which are harder than real products, at more sizes: 3,072 floats that OpenAI's text-embedding-3-large made of texts from DBpedia, one thread, 200 queries that are not in the index. Milliseconds per query, and in brackets how many percent of the truly nearest were found:

| Vectors | Nearest | usearch | Lucene |
| --- | --- | --- | --- |
| 10,000 | 21 | 1.07 (97.2) | 1.41 (99.8) |
| | 1,000 | 6.8 (99.2) | 3.9 (99.5) |
| | 5,000 | 11.2 (100) | 4.8 (100) |
| 50,000 | 21 | 1.29 (95.7) | 1.89 (99.5) |
| | 1,000 | 11.5 (96.7) | 6.8 (97.8) |
| | 5,000 | 34.1 (99.1) | 23.8 (100) |
| 135,000 | 21 | 1.37 (95.4) | 1.95 (99.3) |
| | 1,000 | 13.3 (95.6) | 7.5 (96.9) |
| | 5,000 | 48.2 (97.8) | 27.0 (98.5) |
| 181,000 | 21 | 1.42 (94.6) | 1.90 (99.0) |
| | 1,000 | 14.0 (95.4) | 8.2 (96.3) |
| | 5,000 | 51.5 (97.5) | 27.5 (97.9) |

- **Many at once.** With eight threads the memory of the machine is the limit. For one page usearch then answers more searches, because Lucene looks at more vectors for its better answer.
- **Memory.** Building needs 1.7 and 2.4 GB beside the vectors for the two sets of products, as much as with usearch.
- **After a restart,** with the files not in memory yet, the first search for 5,000 takes 1.5 seconds with either.
- **Catalogs of near-equal products** are hard for both. Made from these vectors, in groups of 30 and of 200 variants, Lucene finds 98 and 92 percent of the 21 nearest, usearch 95 and 92. For that the graph has to be built with 128 candidates for each vector, not Lucene's 100, and searched with 200 at least.

**Floats, not 8 bits.** 8 bits need about a third less time still, but a single distance is off by up to 0.012, which matters to a program that looks at small differences. The distances of floats agree with those of usearch to six digits.

### Against Lucene.Net 4.8

A program that had run on Lucene.Net 4.8 moved to this library ([../from-lucene-4.8.md](../from-lucene-4.8.md)). In December 2026 both versions indexed 14 sets of products from an online store and answered 8,385 requests: what shoppers had searched for, facets, sortings, suggestions, corrected texts. No product, count or suggestion differs, and the order in one search, by two products whose scores agree to the seventh digit. For that the program brings the score formula of 4.8 along.

Milliseconds per search, 4.8 → this library, for five of the sets: the mean over the requests, each at its fastest of many rounds. And requests a second with eight at once. On Linux, ten processors:

| Set | All products | A text | A facet value | A suggestion | Requests a second |
| --- | --- | --- | --- | --- | --- |
| 1 | 4.8 → 3.0 | 1.7 → 1.4 | 4.1 → 2.6 | 1.5 → 1.3 | 1,900 → 2,250 |
| 2 | 6.4 → 5.8 | 2.7 → 2.7 | 7.8 → 6.8 | 1.6 → 1.5 | 550 → 650 |
| 3 | 3.4 → 2.1 | 1.9 → 1.9 | 1.7 → 1.0 | 1.0 → 0.9 | 2,100 → 3,150 |
| 4 | 6.7 → 4.5 | 4.5 → 3.3 | 4.9 → 3.3 | 2.1 → 1.6 | 1,000 → 1,450 |
| 5 | 8.1 → 5.4 | 5.7 → 3.9 | 4.7 → 3.1 | 2.5 → 2.8 | 900 → 1,550 |

This was with `NIOFSDirectory` and a beta of 2026-12-24.

## The ledger

Done. 345 Java commits touched a ported module between the base and the pin (317 before `facet`, 5 for `facet`, 4 for `highlighter`, 9 for `join`, 9 for `grouping`, 1 for `suggest`), about 34,500 changed library lines without the generated ones. 326 are ported with their tests, 17 are skipped because they touch nothing we build, 2 cancel each other out.

The last two regenerate the Snowball stemmers and add an analyzer on top of them. `tools/port/snowball2cs.cs` translates what Java's generator wrote, so nobody needs Snowball itself. All 39 stemmers were compared with Java's: 10.4 million words, no difference. Our earlier ones, from Snowball's generator for C#, had stemmed 69 of 280,000 English words differently, "international" among them.

An audit afterwards looked at all 799 files that Java changed in this range: no method is missing in ours, none that Java dropped is left, and every changed library line without a counterpart is one we spell differently.

New with it: merges that write several segments, incremental doc-values updates, float16 vectors, vectors quantized by several merge threads, prefetching for vector search, an Albanian analyzer, about 40 bug fixes of Java's own.

## Ahead of Java

On 2026-12-24 every open issue and pull request of Java Lucene got a verdict, with the commits that only Java's `main` has and the open items of Lucene.NET: 2,873 rows in [upstream.tsv](upstream.tsv) (76 facet rows, 71 highlighter/memory rows, 63 join/grouping rows and 52 suggest rows re-judged on 2026-12-26). 2,291 are nothing for us, 306 we have or never had the problem, 247 wait for Java or for a measurement, 3 are marked `take` (none ported yet). 26 rows stand for 22 changes we made before Java. [upstream.md](upstream.md) says how to keep it up.

What they mean for a program:

- **A function score could lose the best hits**, where the field it multiplies by has a skip index or lacks a value (#17051).
- **Sloppy phrases with a repeated word had a wrong score** in some documents (#13520; an open question in Java). Lucene 4.8 does the same, so such scores differ from those of 4.8.
- **Faster:** words that start with a text by 9 to 15 percent, counting a facet from its postings by 17 with a quarter less memory, synonyms where a segment has only one of them (#16564, #17024, #17193).
- **Damaged files end in an error**, not in gigabytes of memory or an answer (#16500, #16791, #17171).
- **Vectors:** quantized ones took the terms of another vector, and merging a graph with several threads linked the wrong nodes (#17076, #17167, #17106).

Three faults of our own came up on the way. Through a symbolic link two writers could open one index on Linux. A repeat count too large for a number ended in the wrong exception. And one word was missing in the Brazilian stop words, because the conversion of June 2026 had not taken over the word lists.

## The stand-ins

One package is left that we depend on, Microsoft's `System.IO.Hashing` for CRC32. J2N, `ConcurrentHashSet`, a collection library of 2014, `Nito.Collections.Deque` and SharpZipLib are gone. `Dummy` is `Lucene.Support`, with one namespace and folders by topic, and what only tests need is in `Lucene.TestSupport`, which does not ship. What nobody could reach, 48 types and about 120 methods, is out. `support-check` runs the rest beside JDK 21, 817,000 calls in a few seconds, and finds no difference but those that [../java-to-csharp.md](../java-to-csharp.md) names.

Measured on the way, on Linux: a document with 301 short stored texts is indexed in 15 percent less time with 42 percent less memory, and loaded in 31 percent less time; 20,000 products are merged in 13 percent less. `speed-check` on a server, before and after: merging 18 percent less time, words that start with a text and numbers from doc values 5 percent, the other forty measures the same. Three stand-ins were to blame: texts copied before each conversion, a checksum made byte by byte, and the bounds of a buffer checked three times for each value.

## The names

Since 2026-12-25 the library shows itself with the names of .NET: `reader.MaxDoc` for `maxDoc()`, `ICollector`, `Occur.Must`. [../java-to-csharp.md](../java-to-csharp.md), "Names", has the rules, and Java's code still finds its counterpart by them. About 3,900 of the 16,420 members that a program can see had looked like Java. A program made the change; of about 99,000 compiled entries of the library and its tests only those differ that were meant to. The files of an index stay as they are: beta.1 and this version read what the other one wrote, with the same answers.

[../from-lucene-4.8.md](../from-lucene-4.8.md) helps programs that come from Lucene.Net 4.8.
