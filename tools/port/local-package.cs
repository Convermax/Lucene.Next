#!/usr/bin/env dotnet
#:include shared/Tool.cs

// Copies a package under a version nobody can publish, so that trying it leaves no false copy of the real one in the NuGet cache.
// The assemblies stay the same to the byte.
//
// usage: dotnet tools/port/local-package.cs <Lucene.Next.X.nupkg> <number> <output folder>      writes Lucene.Next.X.local<number>.nupkg

using System.IO.Compression;

if (args is not [var package, var number, var folder]) throw Usage();
string version = Path.GetFileNameWithoutExtension(package)["Lucene.Next.".Length..], local = $"{version}.local{number}";
string target = Path.Combine(Directory.CreateDirectory(folder).FullName, $"Lucene.Next.{local}.nupkg");
File.Copy(package, target, overwrite: true);
using (ZipArchive copy = ZipFile.Open(target, ZipArchiveMode.Update))
{
    ZipArchiveEntry old = copy.Entries.Single(entry => entry.FullName.EndsWith(".nuspec"));
    string name = old.FullName, text;
    using (StreamReader reader = new(old.Open())) text = reader.ReadToEnd();
    old.Delete();
    using StreamWriter writer = new(copy.CreateEntry(name).Open());
    writer.Write(text.Replace($"<version>{version}</version>", $"<version>{local}</version>"));
}
Console.WriteLine(target);
