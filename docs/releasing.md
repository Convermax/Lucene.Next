# Releasing the package

`Lucene.Next` is one package with all libraries: `Lucene`, `Lucene.Support` (`Dummy` up to beta.1), `Snowball` and `Lucene.Analysis`, `.Codecs`, `.Extensions`, `.Facet`, `.Grouping`, `.Highlighter`, `.Join`, `.Memory`, `.Misc`, `.Queries`, `.QueryParser`, `.Suggest`. Of the documentation only `README.md` goes with it.

**Publishing is the maintainers' decision.** Everything before it can be done and checked on your machine.

## What fits together

- **alpha.8 and older return wrong results**: exact phrases match words that are apart, and conjunctions return documents without a required term. **alpha.9 and alpha.10** return the right ones, but no commit reaches the disk, one failed commit closes the writer for good, and closed readers stay in memory. Use a newer one. `dotnet package search Lucene.Next --exact-match --prerelease` shows what is published.
- The betas mirror Java 11, the alphas mirrored 10.0. They cannot read each other's indexes: the codecs are `Lucene104` and `Lucene100`, and `backward-codecs` is not ported. Moving from an alpha to a beta means building every index again. There will be no more alphas.
- Since alpha.11 the package targets `net11.0` only. Older ones target `net9.0` and load on .NET 11 as well.

## How the package is made

`Lucene.Next/Lucene.Next.csproj` bundles the libraries that it refers to, with their documentation and symbols, into one package. A library that is missing, or a package that one of them uses and the project does not list, is a build error. The version is given when packing and not kept in the tree, so an ordinary build says 1.0.0 and cannot be taken for a release.

The workflow takes the version and refuses one that is no beta of 11.0.0. When Java releases 11.0, that line in `nuget-publish.yml` changes with it.

## Steps

From Git Bash, in a checkout of `main`. `FEED` is an empty folder outside the repository, `V` the next number that `dotnet package search` does not show yet. Empty the folder before you pack again: a package that is there already stays as it is.

```
export MSYS_NO_PATHCONV=1
FEED=C:/temp/lucene-feed
V=11.0.0-beta.3
```

**1. Be ready.** Everything for the release is committed, [CHANGELOG.md](../CHANGELOG.md) has the version with today's date, and the gate and all test projects pass on Windows and Linux ([testing.md](testing.md)).

**2. Make the package.**

```
dotnet pack Lucene.Next -c Release -p:PackageVersion=$V -o $FEED
```

**3. Check the package, not the checkout.** `RestorePackagesPath` keeps the unpublished version out of the machine's NuGet cache, where it would hide the real one later.

```
for check in query-check writer-check; do
  dotnet build tools/port/$check.cs -o $FEED/$check -p:LucenePackage=$V -p:RestoreAdditionalProjectSources=$FEED -p:RestorePackagesPath=$FEED/cache
  dotnet $FEED/$check/$check.dll
done
```

The first line of each must name the version. The workflow does the same on Linux before it publishes.

**4. Try it in a program that uses the library.** Under a version nobody can publish, for the same reason:

```
dotnet tools/port/local-package.cs $FEED/Lucene.Next.$V.nupkg 1 $FEED/local
```

Let the program refer to `$V.local1`, build it with `-p:RestoreAdditionalProjectSources=$FEED/local` and run its tests. Afterwards delete `~/.nuget/packages/lucene.next/$V.local1`, so that nobody is left with a package that exists nowhere.

**5. Publish.** What is on nuget.org cannot be taken back.

```
git push origin main
gh workflow run nuget-publish.yml --repo Convermax/Lucene.Next --ref main -f version=$V
```

When it is there, mark the commit and tell those who watch the repository. `notes.md` is the section of the change log, with full links.

```
git tag -a v$V -m "Lucene.Next $V"
git push origin v$V
gh release create v$V --repo Convermax/Lucene.Next --verify-tag --prerelease --title $V --notes-file notes.md
```

**6. Move the programs** that need what is new. Coming from `11.0.0-beta.1` or older, most names are new: the first table of [java-to-csharp.md](java-to-csharp.md) has the rules.
