# Changes

What a program notices, version by version. Until 11.0.0 names and the format of the index may still change; when they do, it says so here.

## 11.0.0-beta.3 (2026-12-26)

**Six more modules, and most searches take less time than in Java.** The [README](README.md#speed) has the numbers, and says where Java is still faster. A program that uses beta.2 has a few lines to change. The usual ones:

| beta.2 | Now |
| --- | --- |
| `config.SetOpenMode(OpenMode.Create).SetRAMBufferSizeMB(64)` | The properties `OpenMode` and `RAMBufferSizeMB`, which an initializer can set. So it is with merge policies |
| `stream.AddAttribute<IOffsetAttribute>(typeof(IOffsetAttribute))` | `stream.AddAttribute<IOffsetAttribute>()` |
| `new IndexSearcher(reader, executor)` | A `TaskScheduler` instead of the executor |
| `ICharSequence` | `string` or `ReadOnlySpan<char>` |

**Indexes of beta.2 stay readable.**

In detail:

- `Lucene.Store.AlreadyClosedException` is gone. Nothing ever threw it: whatever is used after it was closed throws .NET's `ObjectDisposedException`.
- The chainable `SetX` methods of `IndexWriterConfig`, `LiveIndexWriterConfig`, `TieredMergePolicy` and `TemporalMergePolicy` are read/write properties now (`OpenMode`, `RAMBufferSizeMB`, `SegmentsPerTier`, `TemporalField` and the rest), and `IndexWriterConfig.SetInfoStream(TextWriter)` is gone (assign `new PrintStreamInfoStream(writer)` to `InfoStream`). Builders and `ICharTermAttribute.SetEmpty` / `SetLength` keep their methods.
- `AttributeSource.AddAttribute<T>(Type)` and `GetAttribute<T>(Type)` are gone. Write `AddAttribute<T>()`, `GetAttribute<T>()` and `HasAttribute<T>()`. The non-generic `AddAttribute(Type)`, `GetAttribute(Type)` and `HasAttribute(Type)` overloads remain for runtime types and return `IAttribute` / `bool`.
- Public and protected APIs now take .NET's `TaskScheduler` and return `Task` / `Task<T>` instead of Java's `Executor`, `ExecutorService`, `IFuture` and `CompletableFuture` (`IndexSearcher`, `TaskExecutor`, `DirectoryReader.Open` / `OpenIfChanged`, `CheckIndex`, `OfflineSorter`, HNSW formats and writers, `MergePolicy.OneMerge.Reorder`, `Lucene.Misc` reorderers). `MergeScheduler.GetIntraMergeExecutor` and `MergeState.IntraMergeTaskExecutor` are renamed to `GetIntraMergeTaskScheduler` and `IntraMergeTaskScheduler`. `TaskExecutor` catches `TaskSchedulerException` instead of `RejectedExecutionException` when falling back to the calling thread. `SameThreadExecutorService` and `NamedThreadFactory` are removed (`SameThreadTaskScheduler` is internal).
- Unused `java.util.concurrent` stand-ins are removed from `Lucene.Support` (`Executor`, `ExecutorService`, `Executors`, `AbstractExecutorService`, `ThreadPoolExecutor`, `ForkJoinPool`, `IFuture`, `CompletableFuture`, `FutureTask`, `RunnableFuture`, `RecursiveAction`, `LinkedBlockingQueue`, `SynchronousQueue`, `CompletionException`, and `WrapperUtils.Create(Action<Action>)`). `ExecutionException` moves to `Lucene.TestSupport`. `ScheduledThreadPoolExecutor`, `ThreadFactory` and the sync primitives stay.
- `CharArraySet.Add` / `Contains` and `CharArrayMap.Put` / `ContainsKey` / `TryGetValue` / `Get` (including `UnmodifiableCharArrayMap` overrides) take `ReadOnlySpan<char>` instead of `ICharSequence`; existing `string` and `char[]` overloads stay where `null` throws `NullReferenceException`.
- `IIndexableField.CharSequenceValue`, `Field.CharSequenceValue`, `Field(string, ICharSequence, IIndexableFieldType)` and `StoredField(string, ICharSequence, FieldType)` are removed; use `StringValue` and the `string` or `TextReader` constructors.
- Flexible query parser nodes, interfaces, builders, parsers and configuration keys (`IQueryNode.ToQueryString`, `QueryNodeImpl`, `IFieldableNode`, `ITextableQueryNode`, `IValueQueryNode`, `IFieldValuePairQueryNode`, `IEscapeQuerySyntax`, `ISyntaxParser`, `QueryTreeBuilder.SetBuilder`, `QueryNodeParseException.Query`, `ConfigurationKeys.MultiFields` / `FieldDateResolutionMap`, `StandardQueryParser`) use `string` instead of `ICharSequence`. `UnescapedCharSequence` remains a concrete class without `ICharSequence` and is stored internally on `FieldQueryNode` so escaped wildcards and open range bounds stay intact.
- `ICharTermAttribute` and `CharTermAttribute` no longer implement `ICharSequence` or `IAppendable`: `ICharTermAttribute` adds `ReadOnlySpan<char> Span`, `Length`, indexer, `CharAt`, `SubSequence` and `Append(ReadOnlySpan<char>)`, while `Append(string)`, `Append(StringBuilder)` and `char[]` overloads stay and return `ICharTermAttribute` (because `null` appends `"null"`). `OpenStringBuilder` drops `ICharSequence` and `IAppendable`, adds `AsSpan()` and `Append(ReadOnlySpan<char>)`, and returns `OpenStringBuilder` from `Append`. `StopFilter` uses `termAtt.Span`, `CompoundWordTokenFilterBase.CompoundToken.Txt` is `string`, `ConcatenateGraphFilter.IBytesRefBuilderTermAttribute.ToUTF16` returns `CharsRef`, and `CustomAnalyzer.ConditionBuilder.WhenTerm` takes `Func<ReadOnlySpan<char>, bool>`.
- Hunspell and stemmer APIs replace `ICharSequence` with `ReadOnlyMemory<char>`, `ReadOnlySpan<char>` or `string`: `FlyweightEntry.LowerCaseRoot` returns `ReadOnlyMemory<char>`, `IFragmentChecker.FragmentChecker`, `NGramFragmentChecker.HasImpossibleFragmentAround` and `NGramFragmentChecker.NGramConsumer` / `ProcessNGrams` take `ReadOnlySpan<char>`, `NGramFragmentChecker.FromWords` takes `ICollection<string>`, and `StemmerOverrideFilter.Builder.Add` takes `(ReadOnlySpan<char>, string)`.
- `CharsRef`, `CharsRefBuilder`, `BytesRef`, `BytesRefBuilder`, `UnicodeUtil` and `Lucene.Util.Fst.Util` replace `ICharSequence` and `IAppendable` with `ReadOnlySpan<char>` and `string`: `CharsRef` adds `AsSpan()`, `AsMemory()` and `StringHashCode(ReadOnlySpan<char>)` and returns `CharsRef` from `SubSequence`; `CharsRefBuilder` adds `AsSpan()` and `Append(ReadOnlySpan<char>)` and returns `CharsRefBuilder` from `Append` (keeping `string?` overloads for `"null"` semantics); `BytesRef` adds `BytesRef(ReadOnlySpan<char>)` (keeping `BytesRef(string)`); `BytesRefBuilder.CopyChars`, `UnicodeUtil.UTF16toUTF8`, `UnicodeUtil.ValidUTF16String` and `Fst.Util.ToUTF32` take `ReadOnlySpan<char>` (`UTF16toUTF8(string, int, int, byte[], int)` stays); `TopNSearcher.FSTPath.Context` and `AddStartPaths` take `string`. `TestUtil.StringToCharSequence` and `BytesToCharSequence` are removed.
- `ICharSequence`, `IAppendable`, `CharBuffer` and their helpers (`TextUtils.AsCharSequence`, `TextUtils.RegionMatches(..., ICharSequence, ...)`, `Matcher(Regex, ICharSequence)` / `Reset(ICharSequence)`, `RegexUtils.Matcher` / `Matches` for `ICharSequence`, `Character.CodePointAt` / `CodePointCount` for `ICharSequence`, `StringUtils.SubSequence`, `CollectionUtils.CharAt(ICharSequence, int)`, `JavaUtils.CompareTo(ICharSequence, string)`) are removed from `Lucene.Support`.
- `Lucene.Support.CharacterIterator` has four more abstract members, `Last`, `Previous`, `SetIndex` and `Index`, and `BreakIterator.ComputeBoundaries` is gone. `BreakIterator.GetLineInstance` is new. `Lucene.Support.DateFormat` has one more, `TryParse`.
- `ICharStream` of the query parsers has two more methods, `TryReadChar` and `TryBeginToken`, which say that the text is at its end without an exception. A stream of your own works without them, only slower.

New:

- Facets, Java's module of that name: taxonomies, sorted sets, ranges, ranges on ranges, facet sets, associations and drill sideways. The namespaces are `Lucene.Facet`, `Lucene.Facet.Ranges`, `Lucene.Facet.SortedSet`, `Lucene.Facet.Taxonomy` and `Lucene.Facet.Taxonomy.Directories`. Where every document has a value, hits are counted many at a time: taxonomies and sorted sets in two fifths of the time Java takes, ranges in a fifth.
- Highlighters, Java's module `highlighter`: the unified one in `Lucene.Search.UHighlight`, which takes half the time Java takes, and the older ones in `Lucene.Search.VectorHighlight`, `Lucene.Search.MatchHighlight` and `Lucene.Search.Highlight`.
- `MemoryIndex`, Java's module `memory`: an index of a single document, to ask it queries. In `Lucene.Index.Memory`.
- Joins, Java's module `join`: parent-child block joins (including kNN diversifying queries) and query-time joins by terms, points and global ordinals, in `Lucene.Search.Join`.
- Grouping, Java's module `grouping`: multi-pass and single-pass block grouping, group selectors by term, value source or numeric range, and concurrent grouped faceting, in `Lucene.Search.Grouping`. Grouping by a text takes two thirds of the time Java takes.
- Suggestions and spell checking, Java's module `suggest`: analyzing, fuzzy, infix, blended infix, free-text and FST/WFST/TST suggesters, document completion postings (`Completion104PostingsFormat`, `SuggestField`, `ContextSuggestField`, `SuggestIndexSearcher`, `ContextQuery`), and spell checkers (`SpellChecker`, `DirectSpellChecker`, `WordBreakSpellChecker`), in `Lucene.Search.Suggest` and `Lucene.Search.Spell`. Completing a word takes seven tenths of the time Java takes.
- `DateRecognizerFilter` and its factory, which keep only the words that are dates.

Faster:

- Merging a sorted index, or segments with deletions, when there are term vectors: a quarter to a third of the time.
- A range over doc values without an index on them, where every document has a value: a tenth of the time or less.
- Searches through `NIOFSDirectory`: a tenth to three tenths less time, with eight threads at once up to half. Each read moved the position of the file first, which it does not need and for which threads wait for each other.
- Reading postings, above all where a query jumps through a long list: a frequent and a rare word together take a third less time, counting what two words match a quarter less.
- Scoring frequent words with BM25 or the classic similarity: alone, or two to five of them together, a third to a half less time.
- Phrases: half the time, with a slop two thirds. Walking over the documents that several words have in common, one by one: two thirds.
- A frequent word with a filter, or sorted by a text: half to a third of the time.
- A frequent word sorted by a number that is indexed as a point too: two fifths less time.
- A word with a typo, and other queries that make an automaton: up to half the time.
- Queries that give every document the same score, such as ranges and "all documents": what cannot get among the best hits any more is only counted, not collected. All documents of an index with 200,000 take less than a microsecond.
- Price ranges and the like over points: a third less time.
- Small searches: a rare word takes a third less time and half the memory.
- Indexing vectors of floats: a sixth less time.
- Counting the documents that have a field: at once also where some are deleted, if all of a segment had it.
- Prefix, wildcard and fuzzy queries: two microseconds less for each segment. An exception had ended the walk through the terms.
- Regular expressions, and wildcards in front or in the middle: less than half the time, two thirds of what Java takes. Two locks were taken for each byte of each term.
- A search in the order in which the index is sorted: less than half the time, half of what Java takes. What only has to be counted is counted at once, and it takes no exception to end the search.
- Counting the hits of one word, or of any query that knows their number: less than half the time.
- Parsing a query, with the classic, the flexible or the surround parser: a seventh to a half of the time. The end of the text, the name of a field and a range whose ends are no dates were an exception each.
- The first use, in an application of many assemblies: codecs, formats and analyzers are looked for only where they can be. With 195 assemblies a quarter of a second instead of 1.1.

Repaired:

- `Lucene.Support.BreakIterator` finds words, sentences and lines as the JDK 25 does, but for rare chains of punctuation. Analyzers that split texts into sentences first are affected.
- An application holding a class that could not be loaded, of whatever library, could not use Lucene at all: `ReflectionTypeLoadException` from the first index it opened.
- Numbers in a text with a comma in them, such as the boost in `word|1,5` or the setting of a filter: an error, as in Java. `1,5` was 15. The slop in `"a b"~2,` is none, as in Java.
- A wrong query with a character beside the error that is not ASCII, such as `"日本`: the classic and the surround parser threw `ArgumentOutOfRangeException` instead of their `ParseException`.
- The surround parser took the closing quote for a part of a quoted word, so it found nothing.
- Hunspell dictionaries in any character set but UTF-8 and ISO 8859-1 could not be loaded, such as those in ISO 8859-2, KOI8-R and Windows-1251, nor could hyphenation patterns.
- Documents that are added while another thread commits could get into that commit although it had begun before them. A race, which Java has too.
- Segments with more than 2,147,482,624 documents: their deletions can be written, and `CheckIndex` does not call them broken any more. Java fails there.

## 11.0.0-beta.2 (2026-12-26)

**Most names are new.** The library now has the names of .NET, so a program that uses beta.1 does not compile without changes. The usual ones:

| beta.1 | Now |
| --- | --- |
| `Lucene.Document`, `Lucene.Queryparser.Classic`, `Lucene.Analysis.Tokenattributes` | `Lucene.Documents`, `Lucene.QueryParsers.Classic`, `Lucene.Analysis.TokenAttributes` |
| `reader.MaxDoc()`, `searcher.GetSimilarity()`, `searcher.SetSimilarity(x)` | The properties `MaxDoc` and `Similarity` |
| `searcher.StoredFields()` | `searcher.GetStoredFields()` |
| `hits.scoreDocs`, `hits.totalHits` | `hits.ScoreDocs`, `hits.TotalHits` |
| `Occur.MUST`, `Field.Store.YES`, `NO_MORE_DOCS` | `Occur.Must`, `Field.Store.Yes`, `NoMoreDocs` |
| `Collector`, `Bits` | `ICollector`, `IBits` |
| `CharTermAttribute`, `CharTermAttributeImpl` | `ICharTermAttribute`, `CharTermAttribute` |
| `SortField.Type` | `SortFieldType` |
| `Runnable`, `IntFunction<T>` and the like | `Action`, `Func<int, T>` |

[From Java to C#](docs/java-to-csharp.md#names) has the rules.

**Indexes of beta.1 stay readable.** Build one anew if its texts went through a Snowball stemmer or the Brazilian analyzer: the stemmers now come from Java's own, which treat a few words differently, 69 of 280,000 in English, and the Brazilian stop words lacked "no".

New:

- The flexible query parser and the XML query parser.
- An analyzer for Azerbaijani, and stemmers for seven more languages: Azerbaijani, Czech, Early Modern English, Persian, Polish, Sesotho and Ukrainian.
- Documentation and symbols for all assemblies, and the licences, are in the package. `Dummy.dll` is called `Lucene.Support.dll`.
- Of the dependencies only `System.IO.Hashing` is left. J2N, ConcurrentHashSet, CSharpTest.Net.Collections-NetStd2, Nito.Collections.Deque and SharpZipLib are gone.

Faster, on Linux with `MMapDirectory`:

- Scoring matches one by one, and sorting by a text: a third to two fifths less time.
- Reading every value of a field: less than a third of the time. A range without an index on it: half.
- The nearest vectors: two fifths less time.
- Merging: a fifth less time.
- Documents with many short stored fields: 15 percent less time and 42 percent less memory to index them, a third less time to load them.

Repaired:

- Through a symbolic link two writers could open the same index on Linux.
- A function score could lose the best hits, where the field it multiplies by has a skip index or lacks a value ([Java #17051](https://github.com/apache/lucene/issues/17051)).
- Sloppy phrases with a repeated word had a wrong score in some documents ([Java #13520](https://github.com/apache/lucene/issues/13520)).
- Quantized vectors took the corrective terms of another vector ([Java #17076](https://github.com/apache/lucene/issues/17076), [#17167](https://github.com/apache/lucene/issues/17167)), and merging a graph with several threads linked the wrong nodes ([#17106](https://github.com/apache/lucene/issues/17106)).
- A damaged file ends in an error, not in gigabytes of memory or a wrong answer ([Java #16500](https://github.com/apache/lucene/issues/16500), [#16791](https://github.com/apache/lucene/issues/16791), [#17171](https://github.com/apache/lucene/issues/17171)).
- Closing an index during a search for vectors ends in an `ObjectDisposedException`, as every other use of something closed does, and not in a `NullReferenceException`.

## 11.0.0-beta.1 (2026-12-24)

The first version that mirrors Java's `branch_11x`, as of 22 December 2026. The alphas mirrored Java 10.0.

- **It cannot read the indexes of the alphas.** Build them anew.
- **It needs .NET 11.**
- New in Java since then, among others: vectors of 16-bit floats, vectors quantized by several threads, updates of doc values that write only what changed, merges that write several segments, an Albanian analyzer, about 40 repairs.

## 11.0.0-alpha.1 to alpha.10 (July 2025 to November 2026)

**Do not use them any more.**

- alpha.8 and older return wrong results: exact phrases match words that are apart, and conjunctions return documents without a required word.
- alpha.9 and alpha.10 return the right ones, but no commit is forced to the disk, one failed commit closes the writer for good, and closed readers stay in memory.
