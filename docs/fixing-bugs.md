# Finding and fixing a bug

## The way that works

1. **Reproduce it in a small program**, outside the test framework: a file `.tmp/repro.cs` that begins with the line `#:project ../Lucene/Lucene.csproj`. `dotnet .tmp/repro.cs` builds and runs it against this checkout, `dotnet run --file .tmp/repro.cs -p:LucenePackage=<version>` against a published package. If only a ported test shows the problem, suspect the harness first ([testing.md](testing.md), "Judging a failure").
2. **Put the C# next to the Java** of the right commit ([workspace.md](workspace.md), "The Java source"). Where they differ, check the difference against [java-to-csharp.md](java-to-csharp.md). Where they read the same, the fault is in what they call: a stand-in ([java-to-csharp.md](java-to-csharp.md), "Stand-ins"), or a .NET method that only sounds like Java's.
3. **Repair it as the Java has it.** If a stand-in is wrong, repair the stand-in, not its caller.
4. **Run the same program again**, on the old and the new build. Build it into two folders, `dotnet build .tmp/repro.cs -o .tmp/old` before the repair and `-o .tmp/new` after it, and keep both. It must fail on the old one; if it does not, you have not reproduced the bug yet. Then run the gate and the ported classes of what you touched.
5. **Look for the whole class.** What the converter did once it did everywhere. Search the whole code for the pattern, with a compiler rule or a few lines of Roslyn if text search is too coarse.
6. **Write it down.** A new kind of defect gets a row in java-to-csharp.md; if the next ported Java can bring it back, a check in `tools/port/` too. A bug that the gate let through gets a case in `query-check` or `writer-check`, one that is certain to show it.

## What a symptom meant here

| You see | Look at |
| --- | --- |
| `InvalidOperationException` whose message is code, like `group==null` | A translated assert. The state went wrong earlier: read what the condition protects, then who breaks it |
| `this IndexWriter is closed` after some earlier error | The first error, not this one: `TragicException`, or the first failure in the log. Only a fatal error may close a writer |
| `found a stale DWPT`, `flushingBytes has unexpected value`, `pendingNumDocs ... != ...`, a commit that hangs, lost documents | The writer's bookkeeping of its per-thread writers. `Lucene.Index.TestApproximatePriorityQueue`, which takes two seconds, and `writer-check documents rejected` |
| Another error in every run: `must have exclusive access`, `Index was outside the bounds`, `Destination array was not long enough` | A plain collection shared by threads, behind a stand-in that does not lock |
| `AggregateException`, or a `TimeoutException` nobody caught | `Task.Result` or `Wait` where Java catches a named exception |
| `The given key was not present in the dictionary` | `map[key]` for `map.get(key)` |
| `NullReferenceException` in an `Anonymous...` or another inner class | `pclass` was never assigned |
| A process that hangs | `stacks.cs` says where. Twice it was a stand-in: a latch that starts at zero, a thread whose `Run` was hidden |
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

Run them after porting or repairing more than a few lines: `dotnet tools/port/find-stubs.cs`. Usage is in the first lines of each; most need a built checkout.

**None of them is at zero**, and not everything they print is wrong. Run them before and after your change and look at what is new.

| Tool in `tools/port/` | Finds |
| --- | --- |
| `find-translator-defects.cs` | Labeled jumps, lost initializers, rethrows, fatal errors: compares each file with its Java |
| `find-silent-defects.cs` | Decimal casts, `Math.Round`, methods that call themselves, collections compared by reference, type tests that are never true, strings in the order of the culture, fields used in place of captured locals, dictionaries read as if a missing key gave null, iterators that move on twice, an end passed for a length, texts that show the name of a type, stand-ins that ignore what they are asked |
| `find-stubs.cs` | Unported members a library can reach |
| `find-dead-overrides.cs` | Overrides of interface defaults that never run |
| `apply-java.cs`, `java2cs.cs`, `port-commit.cs` | Not checks: put a Java commit into the C# files, translate a piece of Java, take such a commit through build, tests and ledger. Run on a commit that is ported already, from its parent, the first one shows what a reviewer should look at |
| `tidy.cs` | Not a check: takes out the using lines a file does not need and puts its white space in order. |
| `stacks.cs` | Not a check: prints where a hanging process waits |

### The compiler and the analyzers

**A build prints no warning.** If one appears, repair the code, or decide about the rule in `.editorconfig`, not with a `#pragma` in the code.

- **Errors** are the rules that have found real slips of the translation: a member hidden instead of overridden, a field nobody sets, a test that has only one answer, text and numbers by the culture of the machine, `throw e`, a short `Stream.Read`, a pattern of `string.Format`. One is there for the looks: an underscore in a public name (CA1707), which .NET leaves off by default.
- **Silent** are the rules that object to how Java does things, and all questions about `null` (CS86xx, `Nullable` is `annotations`): Java does not say what can be null, so they were 87 percent of 7,000 warnings and no help.

To try a rule, set its severity in `.editorconfig` and build with `--no-incremental`.

**No analyzer packages.** In December 2026 we ran eight over the whole code: Roslynator, SonarAnalyzer, Meziantou, ErrorProne.NET, IDisposableAnalyzers, SharpSource, AsyncFixer and the one for threading of Visual Studio. They reported 129,000 places by 555 rules. We held the 1,481 that looked like bugs against the Java: about 50 were slips, none of them a wrong result or a damaged index. Most of the rest is Java's style. What our own rules had missed was one kind, texts that show the name of a type, and `find-silent-defects` looks for that now.

## Mistakes that cost us time

- **Testing the wrong build.** The first version of `query-check` passed for every build, because it loaded the same `Lucene.dll` each time. Look at the version line. It names the commit and not what you changed since, so for that compare the assembly with `cmp`: a repair in a stand-in is in `Lucene.Support.dll`, not in `Lucene.dll`.
- **Trusting a check that finds nothing.** Prove it on code that has the defect: an older package, or a deliberate mistake.
- **Describing a bug from the code alone.** "Set queries are never found in the cache" was true only for sets of more than 16 terms, and "the writer closes when a file cannot be deleted" only when Windows denies access, not while a reader has the file open. Run the old package before you write down what it does.
- **Taking a stack trace for the cause.** A "race" in `CachingMergeContext` was a test passing null as a key.
- **Calling a difference random without repeating it**, and calling a timeout a hang without looking at the load.
- **Shrugging off a test that fails because of the harness.** `TestApproximatePriorityQueue` had always failed on a wrong comparison of numbers. It was written to catch exactly the bug that made writers fail under load, and would have caught it at once. Repair the harness first; then the test can speak.
- **Relying on a race to show itself.** On the same broken code, one stress program failed 58 times out of 60 in the evening and once out of 180 later that night. Another, which added empty and invalid documents, failed thousands of times in every run. Look for the case that is certain.
- **Bending a test to a bug.** The test of a program had been changed to expect a false match, so the package that caused it looked fine. When a test starts to fail, ask first whether it was right.
- **Rating a bug before checking who can reach it.** Follow the calls from the public classes first.
