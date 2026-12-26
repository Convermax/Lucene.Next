# Testing

## The gate: two programs

```
dotnet tools/port/query-check.cs
dotnet tools/port/writer-check.cs
dotnet tools/port/support-check.cs
```

`query-check` indexes random documents and compares thirteen query shapes, top hits, sorting and nearest vectors with a brute-force answer, and scores with their explanations. `writer-check` uses an index the way a server does: many threads, operations that fail, readers reopened again and again, commits that must reach the disk. Both take about a minute, and both have failed on packages we shipped, so they do find things. `writer-check startup` also starts processes of its own, in which twenty threads use the codecs for the first time: static constructors that wait for each other show only there. The Java test for that starts a JVM and is left out. `support-check` compares the `Lucene.Support` stand-ins against JDK 21 across six groups in a few seconds; run it after changes in `Lucene.Support/`.

Their first line names the build they loaded: `Lucene 1.0.0+<commit>` for a checkout, the version for a package. Read it. The commit is the one that was checked out; changes not committed do not show.

A race shows only when it happens, and that depends on what else the machine is doing. One pass of `writer-check` proves little about threads: repeat it when you have changed something there.

Run them after every change to the core, and on Linux too before a release: most servers run it, and only Linux can count disk flushes. From Git Bash:

```
export MSYS_NO_PATHCONV=1
dotnet build tools/port/writer-check.cs -o .tmp/writer-check
docker run --rm --cpus 6 --memory 3g -v "$(pwd -W)/.tmp/writer-check:/app:ro" mcr.microsoft.com/dotnet/sdk:11.0-resolute dotnet /app/writer-check.dll
```

Built with `-p:LucenePackage=<version>` they test that package instead of the checkout ([releasing.md](releasing.md)). This goes from beta.2 on: before, the namespaces had other names.

## Against Java's own Lucene

```
dotnet tools/port/index-check.cs java <jdk 25> <lucene checkout> <empty folder>
```

compiles Java's core, facets, queries, memory, highlighter, join, grouping, analysis/common, suggest and queryparser from the checkout, which has to be at the commit we mirror, and lets both write and read. Each writes 6,000 documents with every kind of field, once plain, once sorted, compressed and merged into one file, with deletions and updated values, plus 2,000 faceted documents (taxonomy, sorted-set, ranges, drill sideways and associations), 30 multi-sentence documents for highlighting and `MemoryIndex` (English, German, French and CJK), ~200 parent-child blocks with deletes and updates for block joins, query-time joins, grouping and grouped facets, and 200 completion documents across two segments with deletions (`Completion104PostingsFormat`), an `AnalyzingSuggester` binary store/load and an `AnalyzingInfixSuggester` index with contexts and payloads. Then each reads both indexes: every term, position, payload, value, point, vector, stored field, facet result, highlighted passage (unified, fast vector, match and original highlighters), `MemoryIndex` score, join result, group result, completion posting and suggestion goes into the output, and 33 queries are asked in four orders. All 1,505 lines have to be the same, whoever wrote and whoever reads. So do 16,000 lines of what the classic, the flexible, the complex phrase and the surround parser make of random texts, half of them wrong, and 35,000 of what every analyzer, tokenizer and filter makes of words of all languages. Only the scores of quantized vectors may differ in the last digit between the two indexes, because the order in which floats are added up depends on the processor, in Java too.

Run it after a change to a codec, to a stand-in that reads or writes files, and before a release. It takes half a minute. On a server ([workspace.md](workspace.md)), with the JDK in `out/java/jdk` and the sources in `out/java/src`:

```
bash tools/port/server.sh run <name> 'dotnet tools/port/index-check.cs java /out/java/jdk /out/java/src /out/index'
```

`git -C <lucene checkout> archive <commit> lucene/core/src lucene/facet/src lucene/queries/src lucene/memory/src lucene/highlighter/src lucene/join/src lucene/grouping/src lucene/analysis/common/src lucene/suggest/src lucene/queryparser/src` gives the sources. When the mirrored commit changes, renew them and delete `out/index`.

`index-check analyze <file>` gives the checksum of the tokens that `StandardAnalyzer` makes of a file of texts, in both languages (`IndexCheck analyze`).

## The ported tests

Thirteen projects, 15,050 tests and more. They run as plain programs, one process per class, so that a class that hangs costs only its own time.

```
dotnet build Lucene.sln -c Release
node tools/port/run-tests.mjs run . Lucene.Tests .tmp/run/Lucene.Tests.tsv --jobs 8 --timeout 150
node tools/port/run-tests.mjs compare tools/port/baseline/Lucene.Tests.tsv .tmp/run/Lucene.Tests.tsv
```

The first build takes up to five minutes. With 9 jobs on a quiet machine all projects take about 6 minutes, more than half of it `Lucene.Tests`, and twice that beside somebody else's work. The runner prints one line at the end; until then `<out>.tsv.log` grows, which also holds the failure texts. `--filter <regex>` picks classes by name.

`dotnet tools/port/find-lost-tests.cs . <lucene checkout> [commit]` checks that every Java `@Test` and `test*` method in the ported modules is discovered by the corresponding built Release test project (asked via `-list methods`), with intentional exclusions and renames listed in the tool.

Tests that were skipped are in `<out>.tsv.skipped`, each with its reason.

**How much to run.** After a change: the gate, and the classes that test what you touched. All of `Lucene.Tests` only when the change is in something that much of the library uses. All projects before a release, and after a change to a stand-in in `Lucene.Support`: they have callers where you do not expect them.

**Hardly any test fails, and one or two do at random.** A total says nothing; `compare` does. The baseline lists every test that failed in at least one of several runs of the same code, so what `compare` calls worse deserves a look. When your change makes tests pass, or fail for a reason you accept, run the project three times, `merge` the runs into a new baseline and commit it with the change:

```
node tools/port/run-tests.mjs merge tools/port/baseline/Lucene.Tests.tsv .tmp/run/1.tsv .tmp/run/2.tsv .tmp/run/3.tsv
```

### One class, one test

```
cd Lucene.Tests/bin/Release/net11.0
./Lucene.Tests.exe -class Lucene.Index.TestIndexWriter -noColor -noLogo
./Lucene.Tests.exe -method Lucene.Documents.TestDoubleRange.TestToString -noColor -noLogo
```

Each run draws a codec, a directory, a locale and a time zone. Environment variables fix them. Their names have dots, so in Git Bash only `env` can set them:

```
env tests.locale=de-DE tests.directory=NIOFSDirectory ./Lucene.Tests.exe -method ...
```

`tests.locale=de-DE` turns a culture bug from a random failure into a certain one.

A failing test prints `Reproduce with: TESTS_SEED=<number>`. With that variable set, the same test makes the same random choices again. The library takes part: from the seed come its hashes, the ids of the segments and, in tests only, the byte order it calls native.

### What comes from xunit

`dotnet test --project Lucene.Tests.Queries` works too, and so does the Test Explorer of Visual Studio: a whole project in one process.

xunit finds the tests, starts them and reports. That a public method named `Test...` is one, what runs before a class, how a dead thread or a leaked file fails it, all this is ours: `LuceneJUnit3MethodProvider.cs` derives six of xunit's runner classes, and the tests themselves call `JUnitAssert`. So a new version of xunit is one number in `Directory.Build.props` and perhaps some arguments in that file. After it, `Lucene.Tests.TestFramework` shows whether failures, skips and time limits still come out as before.

We looked at others in December 2026. NUnit, MSTest and TUnit want an attribute on every test, which Java's do not have, or a runner derived from theirs in the same way. Nothing would be gained.

### The nightly tests

311 tests in 145 classes run only with `tests.nightly=true`, and others then do ten times as much:

```
env tests.nightly=true tests.timeout=3600000 node tools/port/run-tests.mjs run . Lucene.Tests .tmp/run/nightly.tsv --jobs 8 --timeout 3600
```

`tests.timeout` is the limit of one test in milliseconds, `--timeout` that of a class in seconds. Without them they are 300 and 600 seconds at night, which is too little for six classes; the longest, `TestLucene90DocValuesFormatMergeInstance`, takes 35 minutes. On 2026-12-26 all of them ran to their end on Linux: 3,623 tests passed, none failed.

### The monsters

26 tests go beyond 2 GB or two billion entries, where a translation error in the arithmetic would show. Java marks them `@Monster`, with the time or the space they need, and so do we. `tests.monster=true` lets them run, one at a time:

```
env tests.monster=true ./Lucene.Tests.exe -method Lucene.Index.Test4GBStoredFields.Test -noColor -noLogo
```

24 of them pass, the other two need more disk or memory than we had ([port/STATUS.md](port/STATUS.md)). Run them on a server: some write 100 GB, and some take two hours. What a test draws can make it ten times as long: `TestIndexWriterMaxDocs.TestExactlyAtTrueLimit` does not end in six hours when its two billion documents get term vectors. With `TESTS_SEED=1 tests.codec=Lucene104 tests.directory=MMapDirectory` it takes 30 minutes.

### What is skipped

In December 2026 we compared the reason of every skipped test with the Java. Of 484 in a normal run

| Tests | Reason |
| --- | --- |
| 311 | Nightly |
| 26 | Monsters |
| 71 | Do not apply to the format, the kind of directory or the size that this run or class has |
| 33 | `@Ignore` or `@AwaitsFix` in Java |
| 25 | Need the Thai dictionary of the JDK, which .NET does not have |
| 12 | Need collections of Hunspell dictionaries, in Java too |
| 6 | Another operating system, a setting, or a condition by chance |

A reason that the Java does not have hides something, and so does a `Skip = "..."` on a test itself. The last one had kept a nightly test from ever running, and that test found a fault.

### On Linux

`bash tools/port/server.sh sync <name>` and `... tests <name>` build a commit on a Linux server, run all projects there in about eight minutes and compare them with the baseline ([workspace.md](workspace.md)). In Docker on this machine:

```
export MSYS_NO_PATHCONV=1
docker run -d --rm --name lucene-linux-tests -e TEMP=/tmp --cpus 8 --memory 3g --init mcr.microsoft.com/dotnet/sdk:11.0-resolute sleep 14400
docker exec lucene-linux-tests mkdir -p /tests
docker cp Lucene.Tests/bin/Release/net11.0/. lucene-linux-tests:/tests/Lucene.Tests
node tools/port/run-tests.mjs run . Lucene.Tests .tmp/run/linux.tsv --jobs 6 --timeout 150 --container lucene-linux-tests
docker rm -f lucene-linux-tests
```

`Lucene.Tests` takes 7 to 14 minutes this way. Give the runner relative paths: with `MSYS_NO_PATHCONV` set, `/c/x` becomes the folder `C:\c\x`.

### On GitHub

`.github/workflows/build.yml` does all of this for every pull request and every push to `main`: the build without a warning, all test projects and both gate programs on Linux and Windows, the two comparisons with Java, `tidy.cs` and the package. It takes about a quarter of an hour. What the runner wrote, and the package, are at the end of the page of the run.

## Judging a failure

1. **Is it new?** Ask `compare`, not your memory.
2. **Does it repeat?** Run the class a few times. Build the old code in a second worktree and run both side by side, under the same load.
3. **Was the machine busy?** A class that needs 15 seconds runs into its limit when several suites and builds run at once. The runner repeats alone, with twice the time, what ran out of it. When all classes that ran at the same moment time out together, Docker's machine was out of memory, and `dmesg` there says so: six jobs in a container, not ten.
4. **Is it the harness?** More often than not it is. The usual signs:

| Sign | Cause |
| --- | --- |
| `Expected exception ... but no exception was thrown`, now and then | The test makes an operation fail when it finds a certain method on the stack, and .NET had inlined it by then. Run the test alone |
| `was not present in the dictionary` in `Lucene.Tests.*` | A lookup that may miss, translated as `map[key]` |
| A null reference in an `Anonymous...` class of a test | An outer field nobody sets (CS0649), often hidden by a local of the same name |
| No hit at all where one is expected | Input built wrongly, such as `Split(" +")` for Java's `split(" +")` |
| `0,1` for `0.1`, `was not in a correct format` | The random locale. This one can be the library too |
| `Could not find file`, `classpath resource not found` | A resource that was not copied from the Java tree |
| `Test only works when...`, `test only works for...` | An assumption that should skip the test |
| The tests pass, the process never ends | A thread pool the harness left running |
| `Captured an uncaught exception in thread ...`, reported for the class | A thread the test started has died. Java's runner fails the test for it too |

   Repair it all the same: until then the test cannot find what it was written for.

5. Only then the library: [fixing-bugs.md](fixing-bugs.md).

A stuck process tells where it hangs: `dotnet tools/port/stacks.cs <process id>` prints the stack of every thread that runs our code. Do that before you guess.

## What the tests do not see

- **Effects nobody asserts.** For almost two years no commit reached the disk, and every test passed. When a call has an effect outside the process, measure the effect: Linux counts the flushes of each disk in `/proc/diskstats`.
- **Code that never ran.** A test passes when its threads, its failures or its checks are silently skipped. That was the case for every test that makes the writer fail, until December 2026. When you repair a test, make it fail once.
- **Memory, and long uptime.** `writer-check readers` holds the one leak that was found.
- **The other operating system.** Error codes, folder handles, temporary paths and file locks differ.
- **The other processor.** A branch behind `AdvSimd.IsSupported`, or the one that is left when `Ssse3.IsSupported` is false, never runs here. Compile a copy of the class in which every `IsSupported` is false and compare it with the scalar class, with the largest values and thousands of dimensions. That found sums that did not fit into 16 bits.
