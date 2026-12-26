# Coming from Lucene 4.8

For programs that move here from Lucene.Net 4.8. What does not compile is easily found. The namespaces are those of Lucene.NET without the `.Net`, and since 2026-12-25 most members have the names of Lucene.NET too. Constants do not: `Occur.MUST` is `Occur.Must`, and `DocIdSetIterator.NO_MORE_DOCS` is `NoMoreDocs`. This page lists what compiles and then does something else. Most rows were faults in a program that made the move.

## Reading an index

| In 4.8 | Now |
| --- | --- |
| `NumericDocValues.Get(doc)` takes documents in any order | Doc values only move forward: `AdvanceExact(doc)` for an earlier document finds nothing, or another document's value. Read in document order, or open them again. This also hits sort comparators, which ask for a document twice |
| `GetTermDocsEnum`, `GetTermPositionsEnum` | `GetPostings(term, flags)`. Without `PostingsEnum.Positions` or `Payloads` every position is -1 and every payload null, without an error. Deleted documents are included |
| `TopDocs.TotalHits` is exact | `TotalHits.Value` is only a lower bound from 1,000 hits on. Use `searcher.Count(query)`, or a collector manager with `int.MaxValue` as its threshold |
| `FixedBitSet.NextSetBit` ends with -1 | It ends with `NoMoreDocs`, so `>= 0` never ends the loop, and it must not be asked past the last bit |
| `weight.GetScorer` gives an empty scorer | It gives null when nothing matches |
| `reader.Document(doc)` costs little: documents lie in blocks of 16 KB | They lie in blocks of 80 KB, and every `reader.GetStoredFields()` starts anew. Get it once per request, and load each document once. A program that loaded one again for every field it missed was up to two and a half times as slow as with 4.8 |
| The index of the terms is in memory | It is read from the file, a few reads for each term with `NIOFSDirectory`. It is made for `MMapDirectory` |
| Indexes of 4.8 | Cannot be opened. Build them again |

## Scores

| In 4.8 | Now |
| --- | --- |
| `IndexSearcher` scores by TF-IDF | By BM25, unless `Similarity` is set to something else |
| `DefaultSimilarity` | `ClassicSimilarity` is not the same: the idf counts once instead of twice and over the documents that have the field, the share of the clauses that match (`coord`) and the norm of the query are gone, and lengths are kept more exactly. Added boosts weigh much less than before. Who needs the old order has to bring the old formula along |
| A score may be negative | A negative score counts as 0, so such documents lose their order |
| `CustomScoreQuery` multiplies by the function | `new FunctionScoreQuery(query, source)` replaces the score. `FunctionScoreQuery.BoostByValue` multiplies |

## Queries

| In 4.8 | Now |
| --- | --- |
| `BooleanQuery` can be changed | It comes from a builder. A clause added after `Build()` is lost |
| `BooleanQuery.MaxClauseCount` holds for one query | `IndexSearcher.MaxClauseCount` holds for all the clauses of the whole tree |
| The query parser splits the text at spaces before it asks the analyzer | It hands over the whole text and pairs the terms of all fields by their number: `f-150` finds an `f` in one field and a `150` in another. `SplitOnWhitespace = true`, and one query per field for the parts of a word |
| The query parser lower-cases `BREMB*` | It asks `Analyzer.Normalize`, which does nothing unless overridden |
| Boosts of the fields hold for words and phrases | Also for wildcard, fuzzy and range clauses |
| `NumericRangeQuery` | `IntPoint.NewRangeQuery` and its like, on fields that were indexed as points. Bounds are inclusive: use `FloatPoint.NextUp` and `NextDown`. `IntRange` is something else, a field that holds ranges |

## Writing an index

| In 4.8 | Now |
| --- | --- |
| Fields of one name may differ between documents | They have to agree on index options, norms and the type of doc values, or the writer refuses the document |
| `StandardAnalyzer` leaves out English stop words | It leaves out none unless they are passed |
| `SortingMergePolicy`, `SortingAtomicReader` | `IndexWriterConfig.IndexSort`. The field needs the same type of doc values in every document |

## Facets

| In 4.8 | Now |
| --- | --- |
| `Lucene.Net.Facet.Range`, `Lucene.Net.Facet.Taxonomy.Directory` | `Lucene.Facet.Ranges`, `Lucene.Facet.Taxonomy.Directories` |
| `FacetsCollector.Search(...)` | `FacetsCollectorManager.Search(...)` or `searcher.Search(query, new FacetsCollectorManager())` |
| `TaxonomyFacetSumIntAssociations`, `TaxonomyFacetSumFloatAssociations`, `TaxonomyFacetSumValueSource` | `TaxonomyFacetIntAssociations` / `TaxonomyFacetFloatAssociations` with `AssociationAggregationFunction.Sum` or `Max` (and `DoubleValuesSource`) |
| `RangeFacetCounts.GetTopChildren` returns all ranges in constructor order | Returns top-N ranges ordered by count; use `GetAllChildren` for constructor order |
| `DefaultSortedSetDocValuesReaderState(reader, field)` | Pass `FacetsConfig` too for hierarchical or multi-valued dimensions (`RequireDimCount`), or they are silently treated as flat |

## Highlighting and MemoryIndex

| In 4.8 | Now |
| --- | --- |
| `PostingsHighlighter`, in Lucene.NET `ICUPostingsHighlighter` | Gone. `UnifiedHighlighter.GetBuilder(searcher, analyzer).Build()` takes the offsets from the postings, from term vectors, or analyzes the text again |
| `TokenSources.GetAnyTokenStream`, `GetTokenStreamWithOffsets`, and `GetTokenStream` with `Terms`, a `Document` or a reader | `TokenSources.GetTokenStream(field, termVectors, text, analyzer, maxStartOffset)`, or `GetTermVectorTokenStreamOrNull` where there have to be term vectors |
| `memoryIndex.AddField(name, stream, boost)` | Without the boost. It takes doc values and points too, and several threads may search it after `Freeze()` |
| Words and sentences as ICU finds them | As the JDK 25 finds them, without a dictionary, so Thai is not taken apart |

## Joins and grouping

| In 4.8 | Now |
| --- | --- |
| `FixedBitSetCachingWrapperFilter` and `ToParentBlockJoinCollector` | `QueryBitSetProducer` (`IBitSetProducer`, weak reader keys). `ToParentBlockJoinCollector` is gone; use `ToParentBlockJoinQuery`, `ParentChildrenBlockJoinQuery`, or `BlockGroupingCollector` |
| `JoinUtil.CreateJoinQuery` | Takes `multipleValuesPerDocument` (or an `OrdinalMap` overload for global ordinals) and `ScoreMode` |
| `TermFirstPassGroupingCollector`, `TermSecondPassGroupingCollector`, `TermAllGroupsCollector`, `TermAllGroupHeadsCollector`, `Function*` | Generic collectors parameterized by a `GroupSelector<T>` (`TermGroupSelector`, `ValueSourceGroupSelector`, `DoubleRangeGroupSelector`, `LongRangeGroupSelector`), or `GroupingSearch`; `*CollectorManager` variants support concurrent search |

## Suggestions and spell checking

| In 4.8 | Now |
| --- | --- |
| `Lookup.Lookup(...)` | `Lookup.DoLookup(...)` (renamed to avoid clashing with the `Lookup` class name) |
| `AnalyzingSuggester`, `FuzzySuggester`, `TSTLookup`, `FSTCompletionLookup` | Take a temp `Directory` and file prefix for external sorting; `AnalyzingInfixSuggester` takes an index `Directory` directly |
| Document completions | New since 4.8: `SuggestField`, `ContextSuggestField`, `Completion104PostingsFormat`, `CompletionAnalyzer`, `SuggestIndexSearcher`, `PrefixCompletionQuery`, `FuzzyCompletionQuery`, `RegexCompletionQuery`, `ContextQuery` |

## Checking a move

Tests that compare the new version with itself find none of this. Ask the old and the new version the same questions and compare the answers, on real data: [port/STATUS.md](port/STATUS.md) has the result of such a comparison. The same goes for speed. Measured against its own earlier versions a program only got faster; measured against the one with 4.8 it turned out to be slower.
