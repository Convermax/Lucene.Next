# The Lucene port

Goal: a C# Lucene that follows current Java Lucene, and for which catching up with a new Java release is routine work.

| Page | Holds |
| --- | --- |
| [STATUS.md](STATUS.md) | Where the work stands, with numbers. Update it in the change that moves them |
| [delta.tsv](delta.tsv) | The ledger: every commit of the Java branch we mirror, with its status |
| [upstream.md](upstream.md) | Following Java from week to week, and taking its changes before it does |
| [upstream.tsv](upstream.tsv) | The log for that: every open issue and pull request of Java Lucene, with our verdict |
| [new-module.md](new-module.md) | How to port another module of Java Lucene |

[AGENTS.md](../../AGENTS.md) lists the pages on how the code works, how to test it and how to chase a bug. Read [../java-to-csharp.md](../java-to-csharp.md) before you port anything.

## Direction

**Target: `branch_11x`, pinned at `02ea8d1dd88` (2026-12-22), and reached.** Newest Java release: 10.6.1 (2026-12-03). Our code was cut from Java `main`, never from a 10.x branch, so 11.x is the straight line forward: fixes in 10.x releases are backported from it, and following it means applying commits in order. Going to 10.6.1 would mean undoing the 11-only changes first. Java `main` is already 12.0 and moves daily; it is not a target, but we take from it what helps us now ([upstream.md](upstream.md)). When Java releases 11.0.0, move the pin to its tag: `tools/port/delta.cs` adds the commits in between to the ledger.

**Port commit by commit, not by converting again.** The code was converted wholesale again for each jump (October 2024, June 2026), and each time hand repairs were lost and had to be redone. The 294 commits from June to December 2026 were ported one by one instead, tests included, within days, because a tool does the typing. It stays that easy if we keep up: [upstream.md](upstream.md) describes the weekly round.

Commits that regenerate the Snowball stemmers are not ported by hand: `tools/port/snowball2cs.cs` translates what Java's generator wrote.

## Catching up with newer Java

1. `git fetch` in the Java checkout, and choose the new pin: a release tag, or the tip of `branch_11x`.
2. `dotnet tools/port/delta.cs <lucene> 0be06f9fe01 <new pin>` appends the new commits to the ledger.
3. Port them in order, as below.
4. Change the pin in [AGENTS.md](../../AGENTS.md), [README.md](../../README.md), `.github/workflows/build.yml`, [../workspace.md](../workspace.md), [STATUS.md](STATUS.md) and on this page, run the full round ([../testing.md](../testing.md)) and renew the baseline.

## Porting one Java commit

1. Take the next row, not any row: a later commit often builds on an earlier one. Read the Java diff: `git -C <lucene> show <commit>`.
2. Apply it to the C# twin by hand, keeping the file, the member order and the names. Do not regenerate a whole file: that loses the repairs. `dotnet tools/port/apply-java.cs <lucene> <commit>` does most of it: it translates each Java file before and after the commit, puts the difference into ours, keeps our wording where the lines differ, creates new files and prints what it could not place. It saves the typing, not the reading: compare `git diff` with the Java, then the compiler and the tests. `dotnet tools/port/port-commit.cs <lucene> <commit>...` goes on from there, commit after commit: it builds, repairs what the compiler says exactly, runs the test classes of what changed, marks the ledger and commits. It stops where a person is needed.

   Files have only the using lines they need. `port-commit.cs` first gives the changed ones the usual set, so that the compiler complains about the code only, and takes the rest out again when it compiles. By hand that is `dotnet tools/port/tidy.cs --wide <file>...` before and `dotnet tools/port/tidy.cs <file>...` after.
3. Port the tests of the same commit.
4. Check what you wrote against the tables in [../java-to-csharp.md](../java-to-csharp.md) and run the checkers ([../fixing-bugs.md](../fixing-bugs.md), "Checkers").
5. Run the gate and the affected test classes, and compare with the baseline ([../testing.md](../testing.md)).
6. In the same commit set the row's `status` in [delta.tsv](delta.tsv) (`todo`, `ported`, `skipped`, `reverted`), with a reason in `note` for the last two. A commit and its later revert are both marked `reverted`, and neither is ported.

It helps to have the Java at both ends as folders: `0be06f9fe01`, which the code was converted from in June 2026, and `02ea8d1dd88`, what it mirrors now. [../workspace.md](../workspace.md) says how to extract them.

## Not ported

`backward-codecs` (reading indexes written by older versions), `join`, `highlighter`, `suggest`, `grouping`, `sandbox`, `expressions`, `memory`, `monitor`, `spatial*`, `replicator`. Nobody here has needed them. Without `backward-codecs` a codec change means reindexing. Parts of the ported modules are left out of the build too: [STATUS.md](STATUS.md) lists them.

## Faults elsewhere

What we found on the way and have not reported yet:

- **.NET 11.0.1:** a thread that is interrupted in `Monitor.Wait` may come back without the lock, and `Thread.Join` may miss an interrupt ([../java-to-csharp.md](../java-to-csharp.md), "Stand-ins").
- **Java Lucene, sloppy phrases** (#13520, an open question there): with a repeated word some matches count twice and others not at all. Our repair is in `SloppyPhraseMatcher`.
- **Java Lucene, impacts without frequencies.** `termsEnum.impacts(PostingsEnum.NONE)` ends in a `NullPointerException` where a field has frequencies and a word is in 256 documents or more: `level0SerializedImpacts` is only made with `needsFreq`. Nothing in Lucene asks that way.
- **Java Lucene, segments that are all but full.** Since #14998 the deletions of a segment with more than 2,147,482,624 documents cannot be written, because the offset in `Lucene90LiveDocsFormat.writeBits` overflows. And where a term is in all of the last 8,192 documents, `docIDRunEnd()` of its postings is -2,147,483,648 there, so `CheckIndex` calls the index broken. Java's own monster tests `testOverflow` and `test2BDocs` fail for them. Both are repaired here.
- **Java Lucene, a flush beside a commit.** `DocumentsWriterFlushControl.nextPendingFlush` reads `fullFlush` under the lock, gives the lock back and then checks out a writer. If a full flush begins in between, a writer of the time after it is flushed before it is over, and documents may get into a commit that began before them. The assert `expected: ... but was: ...` in `DocumentsWriter.doFlush` shows it. Repaired here.
