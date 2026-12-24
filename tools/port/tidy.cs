#!/usr/bin/env dotnet
#:include shared/Tool.cs
#:include shared/Tidy.cs

// Takes out the using lines that the compiler does not need, sorts the rest, and puts white space in order.
//
// Only text changes, what the compiler makes of it stays the same. Left alone are the generated stemmers, tools/, and the using
// lines of files that are not part of the build, because nobody can say what those need.
//
// usage: dotnet tools/port/tidy.cs [path]...            from the root of this checkout; without a path: everything
//        dotnet tools/port/tidy.cs --wide <path>...     gives files the usual using lines, for code that is still being written

if (args is ["--wide", _, ..]) Tidy.Widen(Tidy.Sources(args[1..]));
else if (args.Any(argument => argument.StartsWith('-'))) throw Usage();
else Tidy.Clean(Tidy.Sources(args));
string changed = Git("diff", "--shortstat").Trim();
Console.WriteLine(changed == "" ? "nothing to do" : changed);
