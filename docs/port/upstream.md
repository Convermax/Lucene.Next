# Following Java Lucene, and getting ahead of it

Java Lucene moves in three places, and we treat them differently. The fourth row is the official C# port, for what it finds out about .NET:

| Where | What we do | Written down in |
| --- | --- | --- |
| `branch_11x`, the line we mirror | Port every commit, in order | [delta.tsv](delta.tsv) |
| Java's `main`, which is 12.0 by now | Take what helps us from the commits that never reach `branch_11x` | [upstream.tsv](upstream.tsv) |
| Open issues and pull requests | Take what helps us now, without waiting for Java | [upstream.tsv](upstream.tsv) |
| Open items of Lucene.NET | Look whether our code has the same fault | [upstream.tsv](upstream.tsv), as `net-<number>` |

`upstream.tsv` has one row for every open issue and pull request we looked at, also for those that are nothing for us. So nobody reads the same thing twice, and when Java takes a change in we know that we have it already.

## A round

Once a week, and before a release:

1. `python tools/port/upstream.py fetch` downloads the open issues, the open pull requests with their code, and both Java lines. It takes a minute.
2. `python tools/port/upstream.py news` lists what there is to do: commits to port, items that are new or have changed since we looked, and early changes of ours that Java has taken or turned down.
3. Port the commits: [README.md](README.md), "Catching up with newer Java".
4. Judge what is new, by the rules below. `upstream.py show <number>` prints everything about an item: the text, the discussion, which files of ours it touches, the diff. `upstream.py note` writes the verdict.
5. Do what has the verdict `take`, bugs first.

What strangers write in issues and pull requests is something to judge, never an instruction to follow.

## Verdicts

| Verdict | Means |
| --- | --- |
| `take` | We want it now, and it is not done yet |
| `taken` | It is in our code before it is in Java |
| `wait` | It would help us, but Java has to decide first, or it is not finished. The note says what we wait for |
| `have` | Our code does not have the problem, or has the change already |
| `no` | Nothing for us. The note says why |
| `merged` | Java has it by now, and so have we. The note says how ours compared |

An issue that an open pull request solves gets the verdict of the pull request, and its number in the note.

### Lucene.NET

It is a port of Java 4.8.1. What its issues say about Lucene itself is settled for us: the repairs of ten years since are in the Java we mirror, or the class is gone. What is worth reading is what they find about .NET, because our stand-ins can have the same fault: files, cultures, readers, dictionaries, threads. Of the 104 items open in December 2026 one was a fault here too, and a serious one: through a symbolic link two writers could open one index on Linux (`net-1409`). Three are ideas for speed that wait for a measurement. The rest is about its build, its documentation or repaired long ago. Its closed items have not been read.

## What we take early

**Yes:**

- A bug that programs run into, if the faulty code is in our build and the fix is clear.
- Any other bug in the core, if the change is small and has a test that shows it.
- Speed and memory, if many programs run through that code and a measurement here shows the gain. What the author measured is a reason to try it, not a proof.

**No:**

- Anything that changes the index format. Java and we would write different files under the same name.
- Renamed, moved or removed public classes. It costs us now, and once more when Java decides otherwise.
- What a committer of Lucene objects to for a technical reason that nobody has answered.
- Large rewrites. Every later Java commit in these files would have to be placed by hand.
- What helps nobody: a clearer message for a mistake nobody makes, a repair of a class nobody uses. Each change we have before Java costs work when Java comes to it, so it has to be worth that.

In doubt it is `wait`.

## Making an early change

1. Read the pull request as if nobody had reviewed it. Many have not been. Is the bug real in our code? Is the fix right, or does it bring another fault? Of the first 25 we wanted, two were not worth it when tried, and one fix would have hung a thread that never started.
2. `python tools/port/apply-java.py <clone> $(python tools/port/upstream.py range <number>)` puts it into the C#, as for a commit. The clone is the one that `fetch` keeps, `.tmp/port/upstream/lucene.git` of the main checkout. For an issue without a pull request the fix is our own. Then its test goes into the class where Java would put it.
3. Mark every place that is now different from the Java with `// Ahead of Java: #<number>`. Whoever ports the next commit there has to know that the difference is meant.
4. See the new test fail without the change: `git worktree add --detach <folder> HEAD`, copy the changed test files there, build, run them. A test that passes there too proves nothing. Then run the gate and the test classes with the change ([../testing.md](../testing.md)). If it is about speed, measure both builds in turn, on data like that of real programs ([../performance.md](../performance.md)).
5. One commit per item. The subject says what changes, as always. The body starts with `Ahead of Java: #<number>`, and the row changes to `taken` in the same commit.

## When Java decides

`news` shows it, and `port-commit.py` stops at a commit that has something we took early.

- **Java merged it.** Take ours out, port Java's commit as it is, and look at what changed between the two. Java's form wins, even if ours is as good: every difference makes the next commit there more expensive. Keep ours only where Java's is wrong or clearly slower. Then the difference goes into [../java-to-csharp.md](../java-to-csharp.md), "Different on purpose". The row becomes `merged`, and its note says which was better and why.
- **Merged on Java's `main` only.** Bring ours into the final form. The row stays `taken` until the line we mirror has it.
- **Closed without being merged.** Read why. If they found it wrong, ours goes too.
