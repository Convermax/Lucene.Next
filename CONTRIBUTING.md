# Contributing

Reports of bugs and pull requests are welcome.

## Reporting a bug

Open an [issue](https://github.com/Convermax/Lucene.Next/issues/new/choose) with the version of the package and, best of all, a small program that shows it. If you know what Java's Lucene does in the same case, say so: where the two differ, the Java is right and we have a bug.

What somebody could use to attack a program does not belong in an issue. [SECURITY.md](.github/SECURITY.md) says where to write.

## What we take

- **Repairs**, where the C# does something else than the Java, or takes longer than it has to.
- **What is new in Java:** the next commits of `branch_11x`, and changes from Java's `main` that help already. [docs/port/README.md](docs/port/README.md) says how to port one, and most of the typing a tool does.
- **A module that is missing**, such as `facet` or `highlighter`. Please open an issue first: it has to come with its tests, and needs somebody who keeps it up.

**Not a new way for Lucene to work.** That belongs in [Java Lucene](https://github.com/apache/lucene). Once it is in there, it comes here too.

## How the code is kept

Every file mirrors a file of the Java, with the same members in the same order. That is why the next Java commit can be applied within minutes, so please do not restructure, rename or tidy up on the way. The names follow the rules in [docs/java-to-csharp.md](docs/java-to-csharp.md), which also lists where a translation compiles and then does something else. Tests are ported with the code, and none is weakened or skipped to get a green run.

[AGENTS.md](AGENTS.md) has all the rules, for people as much as for coding agents, and leads to the other pages.

## Before a pull request

You need the .NET 11 SDK and Node.js.

```
dotnet build Lucene.sln -c Release
dotnet tools/port/query-check.cs
dotnet tools/port/writer-check.cs
node tools/port/run-tests.mjs run . Lucene.Tests .tmp/run/Lucene.Tests.tsv --filter <regex: the test classes of what you changed>
dotnet tools/port/tidy.cs <the files you changed>
```

[docs/testing.md](docs/testing.md) says more, also how to judge a test that fails. GitHub then runs all tests on Linux and Windows, and compares the library with Java's own.

One logical change per commit, with a subject that says what changes in the library: `Release shared mmap arenas by reference count, not on first close`. What a program notices goes into [CHANGELOG.md](CHANGELOG.md) too. The history is linear, so we rebase a pull request and do not merge it.

Your work comes under the [Apache License 2.0](LICENSE), like the rest.
