# Status

Updated 2026-12-26.

| | |
| --- | --- |
| Mirrors Java at | `02ea8d1dd88` of `branch_11x`, 2026-12-22 (before 11.0), with 22 changes ahead of it |
| Runs on | `net11.0` |
| Tests, on Windows | 13,359 of 13,836 pass, 477 are skipped (8 projects); on Linux before facets: 13,055 of 13,522 pass, 467 skipped; at night 3,521 more pass and none fails. One fails now and then, for which .NET is to blame |
| `query-check`, 12 seeds, on Windows and Linux | 10,405 of 10,405 |
| Against Java's own Lucene | Each reads the index of the other: same terms, values, hits and facet counts, 680 lines ([../testing.md](../testing.md)) |
| Published | `Lucene.Next` 11.0.0-beta.2, on 2026-12-26 |

## What the build leaves out

- `Lucene.QueryParser`: `CorePlusExtensionsParser` and `FuzzyLikeThisQueryBuilder`, which need Java's `sandbox`. The flexible and the XML parser are in since 2026-12-25.
- `Lucene.Analysis`: `DateRecognizerFilter`, one Hunspell decoder.
- `Lucene.Misc`: `DirectIODirectory`, `RAFDirectory`.
- `Lucene`: Java's Panama and native classes, replaced by `Simd*.cs`; of those that compare vectors in a mapped file the ones for bytes; lock stress tools.

Whole modules that are not ported: [README.md](README.md), "Not ported".

## Tests

60 s per test, with `run-tests.mjs`, on 2026-12-25 on Linux (with "Decode the documents of a range with vectors"). `Lucene.Tests.Facet` ran on 2026-12-26 on Windows (150 s per class; 13,359 of 13,836 pass across all 8 projects there, 0 failed).

| Project | Tests | Pass | Skipped |
| --- | --- | --- | --- |
| `Lucene.Tests` | 9,055 | 8,746 | 309 |
| `Lucene.Tests.Analysis` | 1,975 | 1,933 | 42 |
| `Lucene.Tests.Codecs` | 703 | 625 | 78 |
| `Lucene.Tests.TestFramework` | 554 | 529 | 25 |
| `Lucene.Tests.Queries` | 538 | 533 | 5 |
| `Lucene.Tests.QueryParser` | 506 | 505 | 1 |
| `Lucene.Tests.Facet` | 314 | 308 | 6 |
| `Lucene.Tests.Misc` | 191 | 184 | 7 |

One test fails in every second or third run, and will: `TestIndexWriter.TestThreadInterruptDeadlock`. .NET interrupts a thread that waits for a `lock`, Java never does. See [../java-to-csharp.md](../java-to-csharp.md), "Different on purpose".

Of the skipped tests 302 run only at night and 26 are Java's monsters. 25 need the Thai dictionary of the JDK. The rest Java skips too: [../testing.md](../testing.md), "What is skipped". Tests that start a JVM are left out of the build; `writer-check startup` does what one of them is for.

The nightly tests ran to their end for the first time on 2026-12-25, at `0f78e6c0d` on Linux and one commit earlier on Windows: 137 classes, 3,520 tests passed, none failed. The day before, 20 classes had run out of time. Tests share a `Random` between threads, and .NET's does not stand that: it ends up saying 0 for ever, and what should be slow "one time in 200" was slow always. They ran once more on Linux after the walk over matches was gone through: 3,521 passed, none failed.

Java's monsters, first run on 2026-12-25: 17 of 26 pass, among them stored fields of more than 4 GB and two billion positions, values and bytes of postings. `TestLucene90LiveDocsFormat.TestOverflow` and `Test2BDocs` fail through two faults of Java's own, which Java's code shows too ([README.md](README.md), "Faults elsewhere"). The other seven take hours and have not been through yet.

One race was Java's own: `DocumentsWriterFlushControl.nextPendingFlush` checks out a writer without looking again whether a full flush has begun in the meantime. An assert reported it as `expected: DWDQ`, about once in a thousand runs of an extreme stress test (`writer-check documents`), and in every run once the gap between the two looks was made longer. Here the second look is under the lock, and 420 runs with the long gap had no error. Java still has it.

## Speed

Microseconds per operation on a Linux server with four virtual CPUs, 60,000 made-up products, one thread, the best of two runs of `speed-check`. The library is made for `MMapDirectory`, the last column.

| | alpha.10, `NIOFSDirectory` | beta.1, `NIOFSDirectory` | beta.1, `MMapDirectory` |
| --- | --- | --- | --- |
| Indexing a product with term vectors | 122 | 95 | 96 |
| A rare word | 31 | 27 | 9.5 |
| A frequent word | 180 | 128 | 101 |
| Three words, all required | 160 | 122 | 61 |
| Five words, any of them | 425 | 393 | 258 |
| A phrase | 447 | 359 | 307 |
| Words that start with a text | 1,491 | 993 | 716 |
| A price range | 86 | 62 | 52 |
| A frequent word, sorted by price | 388 | 184 | 133 |
| Counting what two words match | 232 | 80 | 51 |
| The twenty nearest vectors | 872 | 874 | 78 |
| Twenty stored documents | 915 | 475 | 372 |

Slower than alpha.10 is one walk that touches every value, positions one by one (195 to 280). "Match all" takes 240 µs instead of 13, because Java 11 collects the whole range where Java 10 stops after a thousand hits.

Vectors of bytes and of four bits, which the table leaves out, are compared 8 to 32 times faster than before 2026-12-24.

[../performance.md](../performance.md) says what made the difference and how to measure.

### Side by side with Java and Lucene.NET 4.8

On 2026-12-25, all with the same 200,000 made-up products, in turn on one core of a Linux server, each the best of three runs that nobody disturbed. Java 25 with its vector module, the others on .NET 11.0.1. Java and this library share an index, in `MMapDirectory`. Lucene.NET has its own, scores with BM25 too, and leaves out no words. It is 4.8.0-beta00018 of June 2026, and in the last column its sources of 10 December 2026, `f629f54f4`, which read mapped files in a new way and are not released. Both libraries give the same number of hits for each search, and the same first twenty where a field decides the order. Microseconds:

| | Java | Here | 4.8, `MMapDirectory` | 4.8, `NIOFSDirectory` | Its sources of December |
| --- | --- | --- | --- | --- | --- |
| Indexing a document | 22 | 17 | 23 | 22 | 21 |
| Merging, per document | 3.7 | 2.2 | 7.3 | 7.2 | 7.0 |
| A rare word | 2.7 | 4.2 | 5.4 | 8.5 | 4.1 |
| A frequent word | 50 | 55 | 345 | 423 | 327 |
| Three words, all required | 48 | 55 | 174 | 305 | 129 |
| Five words, any of them | 102 | 142 | 1,012 | 1,045 | 859 |
| A phrase | 399 | 458 | 729 | 908 | 604 |
| Words that start with a text | 443 | 534 | 3,184 | 3,338 | 2,287 |
| A word with a typo | 77 | 101 | 120 | 227 | 106 |
| A price range | 16 | 21 | 60 | 87 | 49 |
| A frequent word within a price range | 253 | 312 | 619 | 804 | 558 |
| A frequent word, sorted by price | 58 | 82 | 1,448 | 1,579 | 708 |
| A frequent word, sorted by brand | 239 | 279 | 1,331 | 1,486 | 699 |
| Counting what two words match | 39 | 56 | 548 | 665 | 478 |
| A price range without an index on it | 50 | 127 | 5,216 | 2,726 | 2,113 |
| Loading twenty stored documents | 238 | 143 | 634 | 495 | 324 |
| The twenty nearest vectors | 19 | 21 | n/a | n/a | n/a |
| All documents | 439 | 273 | 876 | 867 | 876 |
| Two frequent words, both required | 130 | 156 | 614 | 732 | 545 |
| A frequent and a rare word, both required | 7.9 | 14 | 41 | 112 | 27 |
| Two frequent words, either of them | 128 | 160 | 930 | 956 | 785 |
| A phrase with up to three words between | 536 | 627 | 922 | 1,199 | 830 |
| Each match with its score: a frequent word | 194 | 205 | 366 | 440 | 340 |
| ... two words, both required | 199 | 251 | 612 | 726 | 537 |
| ... five words, any of them | 1,355 | 1,276 | 1,776 | 1,911 | 1,718 |
| ... a phrase | 408 | 432 | 725 | 899 | 596 |
| ... all documents, with a word as the filter | 211 | 162 | 366 | 440 | 339 |
| ... words that start with a text | 4,383 | 4,183 | 2,868 | 2,983 | 1,933 |
| ... the same with `ConstantScoreRewrite` | 1,131 | 1,022 | 2,876 | 2,976 | 1,924 |
| Every number of a field | 160 | 211 | 4,416 | 1,994 | 1,504 |
| Every text of a field, by its number | 129 | 212 | 3,879 | 1,750 | 1,527 |
| Every position of a frequent word | 307 | 354 | 298 | 439 | 236 |
| Every fifth document of a frequent word | 68 | 70 | 163 | 219 | 132 |
| A term vector | 13 | 14 | 14 | 19 | 11 |
| Taking a page of 150 words apart | 5.3 | 4.9 | 6.0 | 6.1 | 6.3 |
| Indexing a document, where the index is sorted by price | 19 | 16 | n/a | n/a | n/a |
| Merging such an index, per document | 29 | 27 | n/a | n/a | n/a |

- **Indexing is without vectors here,** which 4.8 does not have. The next table has it with them.
- **Merging a sorted index costs ten times as much,** in Java too: its documents are taken one by one. More than half of the time goes into term vectors, whose block of up to 128 documents is decoded anew for each of them.
- **4.8 looks at every match and counts them all.** Since then Lucene skips what cannot get among the best twenty, and stops counting at 1,000.
- **4.8 is faster in two places:** where a program walks over all words that start with a text without `ConstantScoreRewrite` ([../performance.md](../performance.md), "What a program can do"), and where it reads every position of a word. Its sources of December also read a term vector faster.

### Against Java's own Lucene

On 2026-12-25, both on the same index of 200,000 made-up products, with `MMapDirectory`, on one core of a Linux server, each the best of three runs that nobody disturbed. Java 25 with its vector module, .NET 11. "Before" is the state before the walk over matches was gone through, that is before "Look for the next bit in the same word first". Microseconds per operation:

| | Java | Before | Here | Here to Java |
| --- | --- | --- | --- | --- |
| Indexing a product with term vectors | 39 | 38 | 38 | 0.97 |
| Merging, per product | 3.8 | 2.5 | 2.4 | 0.63 |
| Twenty stored documents | 244 | 140 | 142 | 0.58 |
| Words that start with a text | 563 | 531 | 537 | 0.95 |
| A frequent word | 51 | 63 | 56 | 1.09 |
| Three words, all required | 45 | 62 | 57 | 1.25 |
| Five words, any of them | 103 | 148 | 143 | 1.38 |
| A phrase | 417 | 476 | 456 | 1.09 |
| The twenty nearest vectors | 20 | 22 | 22 | 1.08 |
| Every value of a field | 160 | 221 | 213 | 1.33 |
| A frequent word and a price range | 271 | 388 | 304 | 1.12 |
| A frequent word, sorted by a text | 247 | 426 | 279 | 1.13 |
| A frequent word, sorted by a number | 58 | 85 | 81 | 1.40 |
| A range without an index on it | 51 | 134 | 129 | 2.53 |

| Each match with its score, one by one | Java | Before | Here | Here to Java |
| --- | --- | --- | --- | --- |
| A frequent word | 201 | 352 | 207 | 1.03 |
| Two words, both required | 209 | 305 | 246 | 1.18 |
| Five words, any of them | 1,312 | 1,799 | 1,285 | 0.98 |
| A phrase | 403 | 465 | 441 | 1.09 |
| Words that start with a text | 4,500 | 5,172 | 4,272 | 0.95 |
| The same with `ConstantScoreRewrite` | 1,265 | 1,126 | 1,034 | 0.82 |
| All products, with a word as the filter | 222 | 179 | 156 | 0.70 |

Before the first comparison the range without an index took 262 µs, every value of a field 698 and the nearest vectors 36. Then values came to be read by the block (`DirectBlock`), and vectors to be compared where they are in the mapped file. After it came the walk over matches: the score of a word, the norms, the heap of a disjunction, the collector of a sorted search. [../performance.md](../performance.md), "What the JIT leaves undone", says how.

**Alone or after others.** The tables show each search in a process that has done those above it before, as a server has. .NET decides once what it expects behind a call, by what came first, and HotSpot decides anew when it was wrong. In a process that does nothing else both are faster:

| Alone | Java | Before | Here | Here to Java |
| --- | --- | --- | --- | --- |
| A frequent word and a price range | 203 | 330 | 229 | 1.13 |
| A frequent word, sorted by a text | 238 | 306 | 268 | 1.13 |
| A frequent word, one by one | 199 | 309 | 204 | 1.03 |
| Two words, both required, one by one | 177 | 229 | 203 | 1.15 |

This also moves what nobody touched. Reading a term vector after all these searches takes 13.9 µs instead of 13.5, and alone 13, as before.

**With `NIOFSDirectory`** the same searches gained as much: a frequent word one by one 438 to 296, five words 2,208 to 1,676, a word and a price range 545 to 468, one sorted by a text 586 to 450.

**Where only some documents have the field**, as when a product and its variants are documents of their own, a match with its score takes half the time it took: 5.9 ns instead of 12.9 with a third of the documents in a row, 7.7 instead of 13.1 with four in five of them here and there.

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

This was with `NIOFSDirectory`; `MMapDirectory` takes another 5 to 18 percent off a single search. Why suggestions take longer in the last set is open.

## The ledger

Done. 322 Java commits touched a ported module between the base and the pin (317 before `facet`, 5 for `facet`), about 34,500 changed library lines without the generated ones. 303 are ported with their tests, 17 are skipped because they touch nothing we build, 2 cancel each other out.

The last two regenerate the Snowball stemmers and add an analyzer on top of them. `tools/port/snowball2cs.cs` translates what Java's generator wrote, so nobody needs Snowball itself. All 39 stemmers were compared with Java's: 10.4 million words, no difference. Our earlier ones, from Snowball's generator for C#, had stemmed 69 of 280,000 English words differently, "international" among them.

An audit afterwards looked at all 799 files that Java changed in this range: no method is missing in ours, none that Java dropped is left, and every changed library line without a counterpart is one we spell differently.

New with it: merges that write several segments, incremental doc-values updates, float16 vectors, vectors quantized by several merge threads, prefetching for vector search, an Albanian analyzer, about 40 bug fixes of Java's own.

## Ahead of Java

On 2026-12-24 every open issue and pull request of Java Lucene got a verdict, with the commits that only Java's `main` has and the open items of Lucene.NET: 2,873 rows in [upstream.tsv](upstream.tsv) (76 facet rows re-judged on 2026-12-26 after porting `Lucene.Facet`). 2,339 are nothing for us, 297 we have or never had the problem, 208 wait for Java or for a measurement, 3 are marked `take` (none ported yet). 26 rows stand for 22 changes we made before Java. [upstream.md](upstream.md) says how to keep it up.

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
