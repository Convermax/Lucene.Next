# Workspace

What you need to work on this code, and what to know about the tools.

## What you need

.NET SDK 11, Node and git; Docker for the checks on Linux; `dotnet-dump` for `stacks.cs`. `support-check` compares our stand-ins with a JDK 21, and Java Lucene 11 itself needs a JDK 25.

And a checkout of [Apache Lucene](https://github.com/apache/lucene), the Java. The pages call it `<lucene>`. It moves, so always name a commit.

Scratch output goes to `.tmp/` in the checkout, which git ignores.

## The Java source

`Lucene/Index/IndexWriter.cs` is `lucene/core/src/java/org/apache/lucene/index/IndexWriter.java`. The commit is `02ea8d1dd88`:

```
git -C <lucene> show 02ea8d1dd88:lucene/core/src/java/org/apache/lucene/index/IndexWriter.java
git -C <lucene> grep -n "catch (Error" 02ea8d1dd88 -- lucene/core/src/java
```

Checkers that compare with the Java want a folder. To make one:

```
mkdir -p .tmp/java && git -C <lucene> archive 02ea8d1dd88 lucene/core lucene/codecs lucene/misc lucene/queries lucene/queryparser lucene/analysis/common lucene/test-framework | tar x -C .tmp/java
```

## The tools

Every program in `tools/port` is one C# file. `dotnet tools/port/<name>.cs <arguments>` builds it if it has changed and runs it, and the comment at its top says what for. What several of them need is in `tools/port/shared`; a program names the files it takes with `#:include`. Write new ones the same way. The three that are none are older or have to run without .NET: `run-tests.mjs`, `server.sh` and `profile.sh`.

`dotnet build tools/port/<name>.cs -o <folder>` makes a program to take elsewhere, into a container or to another build of the library: `dotnet <folder>/<name>.dll`.

## A busy machine

Too much at once does not only slow things down: tests run into their time limit and look like hangs, and builds lose their worker processes.

- One test suite at a time, 6 to 9 jobs, no build beside it.
- Containers get `--cpus` and `--memory`.
- `MSB4166: Child node exited prematurely` usually means that somebody else stopped the shared build workers. Give your builds their own: `export MSBUILDDISABLENODEREUSE=1 DOTNET_CLI_USE_MSBUILD_SERVER=0`.
- `Error writing to source link file` usually means that two builds share an `obj` folder, or that a compiler server holds the file. Build once more, or with `-p:EnableSourceLink=false`.

## A server for the heavy work

Builds, test rounds and measurements need not run on your own machine. `tools/port/server.sh` does them on a Linux server, also on one that has other work to do. Copy `.env.example` to `.env` in the main checkout and name the server there. It needs git, Docker and systemd, and lets you in as root with a key.

Everything runs in containers under `lucene.slice`, which stands behind all other programs there: only on the processors that `.env` names, at the lowest weight for processor and disk, with a limit for memory and without swap. Temporary files stay in memory. Nothing outside the folder that `.env` names is touched.

```
bash tools/port/server.sh sync new               # HEAD becomes the checkout "new" there
bash tools/port/server.sh tests new              # builds, the gate, all test projects, the comparison with the baseline
bash tools/port/server.sh sync before HEAD~3
bash tools/port/server.sh speed before new 3     # both builds in turn, three times
bash tools/port/server.sh run new 'any command'
bash tools/port/server.sh drop before
```

- Only what is committed goes there.
- Measurements have a core for themselves, tests and builds the others: both can run at the same time. The processor clocks lower when all cores work, so compare only what ran in turn.
- A measurement that other programs disturbed is repeated, for up to 40 minutes.

## Traps of the shell

- Git Bash rewrites arguments that look like Unix paths. For Docker, `export MSYS_NO_PATHCONV=1`.
- `git blame --ignore-revs-file .git-blame-ignore-revs <file>` looks through the commits that only changed how the code looks. GitHub does so by itself.
- A `-p:TargetFramework=...` on the command line does not work with package restore. To build an old commit for another framework, change the project in a throwaway worktree.
- `git worktree remove` may leave files behind that a build server still holds.
