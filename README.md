# Lucene.Next

[![NuGet](https://img.shields.io/nuget/vpre/Lucene.Next?label=nuget&color=004880)](https://www.nuget.org/packages/Lucene.Next)
[![Downloads](https://img.shields.io/nuget/dt/Lucene.Next)](https://www.nuget.org/packages/Lucene.Next)
[![Build](https://github.com/Convermax/Lucene.Next/actions/workflows/build.yml/badge.svg?branch=main)](https://github.com/Convermax/Lucene.Next/actions/workflows/build.yml)
[![.NET 11](https://img.shields.io/badge/.NET-11-512bd4)](https://dotnet.microsoft.com/download/dotnet/11.0)
[![Mirrors Java Lucene branch_11x at 02ea8d1](https://img.shields.io/badge/mirrors_Java-branch__11x_@_02ea8d1-orange)](https://github.com/apache/lucene/commit/02ea8d1dd88666b731e700bd911795341236f58c)
[![License](https://img.shields.io/badge/license-Apache--2.0-blue)](https://github.com/Convermax/Lucene.Next/blob/main/LICENSE)

**Apache Lucene for .NET, ported from the newest Java.** Full-text and vector search as a library, written in C#, with nothing to install beside it.

> [!WARNING]
> **This is an UNOFFICIAL port.** For the official Apache Lucene.NET project, please visit [github.com/apache/lucenenet](https://github.com/apache/lucenenet/).

Lucene.Next follows the line of Java Lucene that is going to be version 11, commit by commit. It stands at [`02ea8d1dd88`](https://github.com/apache/lucene/commit/02ea8d1dd88666b731e700bd911795341236f58c) of 22 December 2026, reads and writes the same index files as the Java at that commit, and brings Java's own tests along.

## What it can do

- **Text.** BM25 ranking, phrases, prefixes, wildcards, fuzzy words, regular expressions, intervals and spans. Analyzers for some forty languages, synonyms, word delimiters, Hunspell. The query parsers of Java: classic, complex phrase, flexible, simple, surround and XML.
- **Vectors.** Nearest neighbours by HNSW graphs, over floats, 16-bit floats or bytes, with filters, and quantized to 8, 7, 4, 2 or 1 bits if you like. Distances are computed with SIMD.
- **Numbers, dates and places.** Ranges, sorting, geo points and shapes, and indexes that are sorted themselves.
- **Facets.** Taxonomy, sorted-set, numeric range, range-on-range, facet sets, associations and drill sideways.
- **Highlighting.** Unified, fast vector, match and original highlighters, plus the single-document `MemoryIndex`.
- **Joins and grouping.** Block joins (parent-child), query-time joins by terms, points or global ordinals, and grouping by field, value source or range.
- **Suggestions and spell checking.** Analyzing, fuzzy, infix, blended infix, free-text and FST/WFST/TST suggesters, document completion postings, and spell checkers.
- **While you write.** Many threads add documents, and new ones can be searched before they are committed. When a commit returns, it is on the disk.
- **Files that Java reads.** An index from Java Lucene at the same commit opens here, and the other way round.
- **At home in .NET.** `reader.MaxDoc`, `ICollector` and `Occur.Must`, not `maxDoc()`, `Collector` and `MUST`. One package, with documentation and symbols, and a single dependency, Microsoft's `System.IO.Hashing`.

Not in it, among others: Java's modules for expressions and monitoring, the analyzers with large dictionaries (Kuromoji, Nori, Smart Chinese), and `backward-codecs`, which reads the indexes of older versions.

## Getting started

```
dotnet add package Lucene.Next --prerelease
```

```csharp
using Lucene.Analysis.Standard;
using Lucene.Documents;
using Lucene.Index;
using Lucene.QueryParsers.Classic;
using Lucene.Search;
using Lucene.Store;

using MMapDirectory directory = new(new DirectoryInfo("index"));
StandardAnalyzer analyzer = new();

using (IndexWriter writer = new(directory, new IndexWriterConfig(analyzer) { OpenMode = OpenMode.Create }))
{
    Add("Trail running shoes", 89, [0.9f, 0.1f, 0.2f]);
    Add("Road running shoes, light", 129, [0.8f, 0.2f, 0.1f]);
    Add("Leather boots for hiking", 159, [0.4f, 0.9f, 0.1f]);

    void Add(string title, int price, float[] vector) => writer.AddDocument(
    [
        new TextField("title", title, Field.Store.Yes),
        new IntField("price", price, Field.Store.Yes),
        new KnnFloatVectorField("vector", vector),
    ]);
}

using DirectoryReader reader = DirectoryReader.Open(directory);
IndexSearcher searcher = new(reader);

// Words, with a price range as the filter
Query query = new BooleanQuery.Builder()
    .Add(new QueryParser("title", analyzer).Parse("run* AND shoes"), Occur.Must)
    .Add(IntField.NewRangeQuery("price", 0, 100), Occur.Filter)
    .Build();
Show("Words", searcher.Search(query, 10));

// The nearest vectors
Show("Vectors", searcher.Search(new KnnFloatVectorQuery("vector", [0.5f, 0.8f, 0.1f], 2), 2));

void Show(string what, TopDocs hits)
{
    Console.WriteLine($"{what}: {hits.TotalHits}");
    StoredFields documents = reader.GetStoredFields();
    foreach (ScoreDoc hit in hits.ScoreDocs)
        Console.WriteLine($"  {hit.Score:F3}  {documents.GetDocument(hit.Doc).Get("title")}");
}
```

```
Words: 1 hits
  1.231  Trail running shoes
Vectors: 2 hits
  0.980  Leather boots for hiking
  0.690  Road running shoes, light
```

The example needs 11.0.0-beta.2 or newer. beta.1 still had the names of Java, such as `hits.scoreDocs`: the [change log](https://github.com/Convermax/Lucene.Next/blob/main/CHANGELOG.md) says what is called differently now.

## Lucene.Next or Lucene.NET?

| | Lucene.Next | [Apache Lucene.NET](https://github.com/apache/lucenenet/) |
| --- | --- | --- |
| Who makes it | Unofficial, a small team | The official project of the Apache Software Foundation, with a community of its own |
| Ported from | Java `branch_11x`, December 2026 | Java 4.8 |
| Runs on | .NET 11 | .NET 8 and 6, .NET Standard 2.0 and 2.1, .NET Framework 4.6.2 |
| Vector search | Yes | No |
| Facets | Yes | Yes |
| Highlighting | Yes | Yes |
| Joins and grouping | Yes | Yes |
| Suggestions | Yes | Yes |
| Index files | Those of Java 11 | Those of Java 4.8 |

Take Lucene.NET if you need one of its modules, an older .NET, or a project with a foundation behind it. Take Lucene.Next if you want what Lucene has learned since 2014 and can live with a beta.

Coming from Lucene.NET 4.8? Most names are the same. [This page](https://github.com/Convermax/Lucene.Next/blob/main/docs/from-lucene-4.8.md) lists what compiles and then does something else.

## Speed

All three indexed the same 200,000 made-up products and were asked the same, in turn, on one core of a Linux server. Microseconds, less is better, the fastest in bold:

| | Java Lucene | Lucene.Next | Lucene.NET 4.8 |
| --- | ---: | ---: | ---: |
| **Writing** | | | |
| Indexing a document | 21 | **18** | 24 |
| ... with eight threads on six cores | 6.6 | **5.0** | 8.2 |
| Merging, per document | **2.2** | 2.4 | 8.6 |
| ... where one in eight has a vector | **10** | 12 | n/a |
| ... where the index is sorted | **2.4** | 5.7 | n/a |
| Adding a document and finding it at once | 577 | 580 | **357** |
| Opening an index | **126** | 266 | 597 |
| **Finding the best twenty** | | | |
| A rare word | 2.6 | **2.4** | 5.4 |
| A frequent word | 49 | **34** | 345 |
| A frequent and a rare word, both required | **7.8** | 8.4 | 41 |
| Three words, all required | 44 | **33** | 174 |
| Five words, any of them | 99 | **82** | 1,012 |
| Five hundred words, any of them | **537** | 592 | 2,136 |
| A phrase | 393 | **232** | 729 |
| Two words near each other, as spans | **565** | 711 | 1,348 |
| Words that start with a text | 507 | **443** | 3,184 |
| Words with a wildcard in the middle | **1,783** | 2,555 | 2,017 |
| A regular expression | **2,417** | 3,240 | 4,030 |
| A word with a typo | 74 | **52** | 120 |
| A price range | 16 | **12** | 60 |
| A frequent word within a price range | 220 | **120** | 619 |
| A frequent word, sorted by price | 57 | **46** | 1,448 |
| A frequent word, sorted by brand | 249 | **97** | 1,331 |
| A frequent word, its score multiplied by a field | **595** | **599** | 1,881 |
| The twenty nearest vectors | **20** | **20** | n/a |
| **Counting, grouping, showing** | | | |
| Counting what one word matches | **0.7** | 0.9 | 220 |
| Counting what two words match | 39 | **34** | 548 |
| A price range without an index on it | 49 | **4.3** | 2,726 |
| The hits of a frequent word, counted by brand and category | 791 | **272** | 1,656 |
| ... counted by five price ranges | 647 | **124** | 2,554 |
| ... the best one of each of twenty brands | 1,097 | **751** | 2,293 |
| Loading twenty stored documents | 239 | **132** | 495 |
| Highlighting in twenty texts | 769 | **317** | 1,275 |
| **Walking through everything** | | | |
| Every number of a field | **157** | 209 | 1,994 |
| Every text of a field, by its number | **119** | 208 | 1,750 |
| Every match of the words that start with a text, with its score | 4,445 | 4,126 | **2,868** |
| **Beside the search** | | | |
| Parsing a query | **2.8** | 4.3 | 8.4 |
| The first answer of a new process, in milliseconds | 242 | 204 | **127** |

**Java is still faster** at merging, above all of sorted indexes, at wildcards, regular expressions, spans and hundreds of words at once, at opening an index, at parsing a query, and where a program reads a value for every document. **Lucene.NET 4.8 is the fastest** at finding a document that was just added, at the first answer of a new process, and where a program asks for every match of many words with its score.

Java Lucene is the commit that Lucene.Next mirrors, on Java 25. Lucene.NET is 4.8.0-beta00018, with `MMapDirectory` or `NIOFSDirectory`, whichever is faster. Both .NET libraries ran on .NET 11. Measured in December 2026.

Where the time of a usual search is spent, Lucene.Next takes documents by the block and not one by one as Java does. The hits and their scores are the same.

Most of the distance to 4.8 is what Lucene has learned since. Then it looked at every match; now it skips those that cannot get among the best twenty, and stops counting at a thousand. Lucene.NET does not stand still either: its sources of December 2026, not released yet, need 3 to 51 percent less time than beta00018 where we measured both.

[docs/port/STATUS.md](https://github.com/Convermax/Lucene.Next/blob/main/docs/port/STATUS.md#side-by-side-with-java-and-lucenenet-48) has more of these, eight searches at once, and a comparison of the vector search with usearch. [docs/performance.md](https://github.com/Convermax/Lucene.Next/blob/main/docs/performance.md) says how to repeat the measurement, and how a program gets the most out of the library.

## How we know that it works

- **Java's own tests** are ported with the code: more than 15,000 run on Windows and Linux.
- **Java itself.** Both libraries write the same documents and read each other's index. Every term, position, value, vector, stored field, facet count, highlighted passage, join, group, completion posting and suggestion has to agree, and so do the hits of 33 queries.
- **Brute force.** Random documents are searched with thirteen kinds of queries, and the hits compared with an answer that was worked out the slow way.
- **The JDK.** Some of its classes had to be rebuilt for the port. 800,000 calls to them are compared with JDK 21.

## State of things

Beta. What is listed above works and is tested, but until 11.0.0 names may still change, and so may the index format, for as long as Java has not released its version 11. Then an index has to be built anew; the [change log](https://github.com/Convermax/Lucene.Next/blob/main/CHANGELOG.md) says so.

## Documentation

The classes work as in Java, so [Java's documentation](https://lucene.apache.org/core/documentation.html) holds here too, with the names of .NET. What is particular to this port:

| | |
| --- | --- |
| [From Java to C#](https://github.com/Convermax/Lucene.Next/blob/main/docs/java-to-csharp.md) | How Java's names look here, and what is different on purpose |
| [Coming from Lucene.NET 4.8](https://github.com/Convermax/Lucene.Next/blob/main/docs/from-lucene-4.8.md) | What changed without a word |
| [Performance](https://github.com/Convermax/Lucene.Next/blob/main/docs/performance.md) | What a program can do, and what the JIT leaves undone |
| [Status](https://github.com/Convermax/Lucene.Next/blob/main/docs/port/STATUS.md) | What is ported, tested and measured, with numbers |
| [Changes](https://github.com/Convermax/Lucene.Next/blob/main/CHANGELOG.md) | From version to version |

## Building and contributing

With the .NET 11 SDK:

```
git clone https://github.com/Convermax/Lucene.Next
cd Lucene.Next
dotnet build Lucene.sln -c Release
dotnet tools/port/query-check.cs
```

Reports of bugs are welcome, best with a small program that shows them, and so are pull requests: [CONTRIBUTING.md](https://github.com/Convermax/Lucene.Next/blob/main/CONTRIBUTING.md) says what we take and how to test it.

## License

[Apache License 2.0](https://github.com/Convermax/Lucene.Next/blob/main/LICENSE), like Lucene itself. [NOTICE](https://github.com/Convermax/Lucene.Next/blob/main/NOTICE) names what Lucene took from others.

Apache, Apache Lucene, Apache Lucene.NET and Lucene are trademarks of [The Apache Software Foundation](https://www.apache.org/), which neither makes nor endorses this project.
