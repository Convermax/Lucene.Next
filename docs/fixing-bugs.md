# Finding and fixing a bug

## The way that works

1. **Reproduce it in a small program**, outside the test framework: a console project that references `Lucene.Next`. Copy [`writer-check.csproj`](../tools/port/writer-check/writer-check.csproj) to `.tmp/repro/repro.csproj` and take one `../` out of its path. It builds against this checkout, or against a published package with `-p:LucenePackage=<version>`. If only a ported test shows the problem, suspect the harness first ([testing.md](testing.md), "Judging a failure").
2. **Put the C# next to the Java** of the right commit ([workspace.md](workspace.md), "The Java source"). Where they differ, check the difference against [java-to-csharp.md](java-to-csharp.md). Where they read the same, the fault is in what they call: a stand-in ([java-to-csharp.md](java-to-csharp.md), "Stand-ins"), or a .NET method that only sounds like Java's.
3. **Repair it as the Java has it.** If a stand-in is wrong, repair the stand-in, not its caller.
4. **Run the same program again**, on the old and the new build. Build it into two folders, `-o .tmp/old` before the repair and `-o .tmp/new` after it, and keep both. It must fail on the old one; if it does not, you have not reproduced the bug yet. Then run the gate and the ported classes of what you touched.
5. **Look for the whole class.** What the converter did once it did everywhere. Search both branches for the pattern, with a compiler rule or a few lines of Roslyn if text search is too coarse.
6. **Write it down.** A new kind of defect gets a row in java-to-csharp.md; if the next ported Java can bring it back, a check in `tools/port/` too. A bug that the gate let through gets a case in `query-check` or `writer-check`, one that is certain to show it.
7. **Carry it over** to the other branch, see below.

## What a symptom meant here

| You see | Look at |
| --- | --- |
| `InvalidOperationException` whose message is code, like `group==null` | A translated assert. The state went wrong earlier: read what the condition protects, then who breaks it |
| `this IndexWriter is closed` after some earlier error | The first error, not this one: `GetTragicException()`, or the first failure in the log. Only a fatal error may close a writer |
| `found a stale DWPT`, `flushingBytes has unexpected value`, `pendingNumDocs ... != ...`, a commit that hangs, lost documents | The writer's bookkeeping of its per-thread writers. `Lucene.Index.TestApproximatePriorityQueue`, which takes two seconds, and `writer-check documents rejected` |
| Another error in every run: `must have exclusive access`, `Index was outside the bounds`, `Destination array was not long enough` | A plain collection shared by threads, behind a stand-in that does not lock |
| `AggregateException`, or a `TimeoutException` nobody caught | `Task.Result` or `Wait` where Java catches a named exception |
| `The given key was not present in the dictionary` | `map[key]` for `map.get(key)` |
| `NullReferenceException` in an `Anonymous...` or another inner class | `pclass` was never assigned |
| A process that hangs | `stacks.py` says where. Twice it was a stand-in: a latch that starts at zero, a thread whose `Run` was hidden |
| `The method or operation is not implemented` | A stand-in or a member nobody ported: `find-stubs` lists the ones a library can reach |
| Too many hits, too few, or phrases that match words apart | A labeled jump or an initializer that got lost. `query-check` says which query shape |
| `fields out of order`, results that depend on the machine | Order or parsing by culture. Try `tests.locale=de-DE` |
| The process ends with `Stack overflow`, or without a word | A method that calls itself where Java calls `super`; `Trace.Fail`. Neither can be caught |
| Memory grows with every reopened reader | Something holds readers strongly where Java holds them weakly |
| `MockDirectoryWrapper: cannot close: there are still N open files` | Who opened them. Java's report says so; in .NET an exception that was never thrown has no stack trace. For the time of the search, wrap the one made in `AddFileHandle` in `ExceptionDispatchInfo.SetCurrentStackTrace(...)` |
| Text that ends too early | A loop that takes a short read for the end of the reader |
| Right on Windows, wrong on Linux | Error codes, folders opened as files, the temporary folder, culture |
| `expected: DWDQ: [ generation: ...` | The same bookkeeping. Only when it comes about once in hundreds of runs under extreme load is it the race that Java has too: `DocumentsWriterFlushControl.nextPendingFlush` reads `fullFlush` without the lock |

## Checkers

Run them after porting or repairing more than a few lines. Usage is in the first lines of each; most need a built checkout.

**None of them is at zero**, least of all on `main`, and not everything they print is wrong. Run them before and after your change and look at what is new.

| Tool in `tools/port/` | Finds |
| --- | --- |
| `find-translator-defects.py` | Labeled jumps, lost initializers, rethrows, fatal errors: compares each file with its Java |
| `find-silent-defects` | Decimal casts, `Math.Round`, methods that call themselves, collections compared by reference, type tests that are never true, strings in the order of the culture, fields used in place of captured locals, dictionaries read as if a missing key gave null, iterators that move on twice, an end passed for a length, stand-ins that ignore what they are asked |
| `find-stubs` | Unported members a library can reach |
| `find-dead-overrides` | Overrides of interface defaults that never run |
| `apply-java.py`, `java2cs.py`, `port-commit.py` | Not checks: put a Java commit into the C# files, translate a piece of Java, take such a commit through build, tests and ledger. Run on a commit that is ported already, from its parent, the first one shows what a reviewer should look at |
| `tidy.py` | Not a check: takes out the using lines a file does not need and puts its white space in order. For the port; `main` was never swept |
| `throw-asserts.py` | Not a check: rewrites asserts that would end the process or do nothing |
| `compare-branches.py` | Repairs one branch has and the other lost |
| `stacks.py` | Not a check: prints where a hanging process waits |
| The compiler | CS0114 (method hidden, not overridden), CS0649 (outer instance never set), CS0472 (null check on a value type), CA1310 (text by culture), CA1304 (upper and lower case by culture), CA1305 (numbers by culture), CA2241 (format strings) |

The projects switch warnings off. To see them: `dotnet build <project> -c Release --no-incremental --no-dependencies -p:WarningLevel=4 -p:NoWarn=`. An analyzer rule is switched on for one build with a `.globalconfig` file next to the project, not to be committed:

```
is_global = true
dotnet_diagnostic.CA1310.severity = warning
```

and `dotnet build <project> -c Release --no-incremental -p:EnableNETAnalyzers=true`.

## Mistakes that cost us time

- **Testing the wrong build.** The first version of `query-check` passed for every branch, because it loaded the same `Lucene.dll` each time. Look at the version line. It names the commit and not what you changed since, so for that compare the assembly with `cmp`: a repair in a stand-in is in `Lucene.Support.dll` (`Dummy.dll` on `main`), not in `Lucene.dll`.
- **Trusting a check that finds nothing.** Prove it on code that has the defect: an older package, or a deliberate mistake.
- **Describing a bug from the code alone.** "Set queries are never found in the cache" was true only for sets of more than 16 terms, and "the writer closes when a file cannot be deleted" only when Windows denies access, not while a reader has the file open. Run the old package before you write down what it does.
- **Taking a stack trace for the cause.** A "race" in `CachingMergeContext` was a test passing null as a key.
- **Calling a difference random without repeating it**, and calling a timeout a hang without looking at the load.
- **Shrugging off a test that fails because of the harness.** `TestApproximatePriorityQueue` had always failed on a wrong comparison of numbers. It was written to catch exactly the bug that made writers fail under load, and would have caught it at once. Repair the harness first; then the test can speak.
- **Relying on a race to show itself.** On the same broken code, one stress program failed 58 times out of 60 in the evening and once out of 180 later that night. Another, which added empty and invalid documents, failed thousands of times in every run. Look for the case that is certain.
- **Bending a test to a bug.** The test of a program had been changed to expect a false match, so the package that caused it looked fine. When a test starts to fail, ask first whether it was right.
- **Rating a bug before checking who can reach it.** Follow the calls from the public classes first.

## Carrying a fix over

A fix goes to both branches, `main` first when a shipped package has the bug.

```
git cherry-pick <commit>
```

The files that differ most are `IndexWriter.cs`, the postings and vector codecs, and the test framework, where most of `LuceneTestCase` has moved to `LuceneTestCaseParent` on the port. Then run the gate there as well.

Three things on `main` do not go to the port, or not back:

- `IndexReader` holds its parent readers weakly on `main`. Newer Java has no such list.
- `main` sorts field names by culture, the port by code unit. That order is on disk: changing it on `main` would leave old segments out of order for the next merge.
- `main` believes that it never runs on Linux (`Constants.LINUX`). See java-to-csharp.md, "Stand-ins".

`python tools/port/compare-branches.py <lucene> main dab731175c8 port/lucene-11 02ea8d1dd88` lists the files whose Java is the same in both and whose C# is not. When the port still mirrored the Java of June 2026 there were 80 of 1,961, and in each the port was right.
