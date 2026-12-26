# AGENTS.md - Lucene.Next

A C# port of Apache Lucene, published as the NuGet package `Lucene.Next`. A converter translated the Java; since then it has been repaired by hand, and the converter is no longer available.

**That it compiles proves little.** Most bugs here were translated lines, or stand-ins for JDK classes, that compile and quietly do something else than the Java.

**This repository is public.** What concerns one program, company or machine does not belong in a file, a commit message or the name of a branch. `internal/` in the main checkout, the first line of `git worktree list`, is the place for such notes, and git ignores it: if it is there, read its `README.md` first.

## What it mirrors

`main` is Java's `branch_11x` at `02ea8d1dd88` (2026-12-22, before 11.0), with a few changes that Java does not have yet. It is the only line we keep. A development branch is short, is rebased onto `main` and ends there. [docs/port/STATUS.md](docs/port/STATUS.md) says where the work stands.

The alphas came from a line before it, which mirrored Java 10.0. Nobody maintains it, and it is not in this repository.

## Read first

| To | Read |
| --- | --- |
| Change or review ported code | [docs/java-to-csharp.md](docs/java-to-csharp.md) |
| Run tests, judge a failure | [docs/testing.md](docs/testing.md) |
| Chase a bug | [docs/fixing-bugs.md](docs/fixing-bugs.md) |
| Find out why something is slow, or make it faster | [docs/performance.md](docs/performance.md) |
| Build, try or publish the package | [docs/releasing.md](docs/releasing.md) |
| Move code from Lucene 4.8 to this library | [docs/from-lucene-4.8.md](docs/from-lucene-4.8.md) |
| Find the Java source, use a server, or when a command behaves oddly | [docs/workspace.md](docs/workspace.md) |
| Port what is new in Java | [docs/port/README.md](docs/port/README.md) |
| See what is new in Java Lucene, or take a change before Java does | [docs/port/upstream.md](docs/port/upstream.md) |

## Rules

- **The Java at that commit is the specification.** A deliberate difference goes into [docs/java-to-csharp.md](docs/java-to-csharp.md), a change we have before Java is marked `// Ahead of Java: #<number>`; any other difference is a bug.
- Port tests with the code. Never weaken, skip or delete a ported test to get a green run.
- Keep the file, the member order and the names of the Java. No restructuring: the two must stay comparable, file by file. Except where the time of a search or a merge is spent: there .NET leads, and [docs/performance.md](docs/performance.md), "Hot code", lists the places and says how a change of Java gets into them.
- Run `dotnet tools/port/tidy.cs <file>...` on the C# you changed: it takes out the using lines nobody needs and puts white space in order.
- An index that the last published package wrote must stay readable. We have no `backward-codecs`, so when Java changes the format, every program has to build its indexes anew: say so before you port it.
- What a program notices goes into [CHANGELOG.md](CHANGELOG.md), in the same commit.
- Say what a run showed, not what it should show. Name the build that was tested.
- Commit locally as needed. Push and publish only when a maintainer asks.
- A build prints no warning. Repair the code, or decide about the rule in `.editorconfig`: [docs/fixing-bugs.md](docs/fixing-bugs.md).
- LF line endings.

## Commits

- **History is linear: no merge commits.** Rebase a branch; it is taken in with `git merge --ff-only`.
- One logical change per commit, and every commit builds.
- Subject: what changes in the library, imperative, capitalised, no prefix, no full stop, 72 characters at most. Like `Release shared mmap arenas by reference count, not on first close`.
- Body, only where the change needs a why: what went wrong and why this is right, wrapped at 72.
- A ported Java commit is one commit here. Its subject is Java's without the pull request number; its body starts with `Java: <hash> (#<pull request>)`. Its row in `docs/port/delta.tsv` changes in the same commit.
- A change we take before Java has a body that starts with `Ahead of Java: #<issue or pull request>`. Its row in `docs/port/upstream.tsv` changes in the same commit.
- No task numbers, no mention of who asked, reviewed or helped, no co-author or attribution lines.
- Stage an explicit file list, never `git add -A`.

## Map

| Path | Holds |
| --- | --- |
| `Lucene/` | Java `lucene/core` |
| `Lucene.Analysis/`, `Lucene.Codecs/`, `Lucene.Facet/`, `Lucene.Grouping/`, `Lucene.Highlighter/`, `Lucene.Join/`, `Lucene.Memory/`, `Lucene.Misc/`, `Lucene.Queries/`, `Lucene.QueryParser/`, `Lucene.Suggest/` | The Java modules of these names. `Snowball/` holds the generated stemmers |
| `Lucene.TestFramework/`, `Lucene.Tests*/` | The Java test framework and tests |
| `Lucene.Extensions/` | Our own helpers, no Java counterpart |
| `Lucene.Support/` | Stand-ins for the JDK classes the library calls, in folders by topic. Ships with the package |
| `Lucene.TestSupport/` | The same for JUnit, the randomized test runner, and what only tests call |
| `docs/`, `tools/port/` | These pages, and the programs that test and check the port |

A file in a project folder is not always part of the build: each `.csproj` leaves some out with `<Compile Remove>`. Not ported at all, among others: `backward-codecs`, `sandbox`, `expressions`, `monitor`, `spatial*`, `replicator`.

## Commands

```
dotnet build Lucene.sln -c Release
dotnet tools/port/query-check.cs
dotnet tools/port/writer-check.cs
node tools/port/run-tests.mjs run . Lucene.Tests <out.tsv> --jobs 8 --timeout 150
node tools/port/run-tests.mjs compare tools/port/baseline/Lucene.Tests.tsv <out.tsv>
```

The two checks take about a minute each. They and the test classes of what you touched are the gate for every change to the core.
