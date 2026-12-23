"""Copy a package under a version nobody can publish, so that trying it leaves no false copy of the real one in the NuGet cache.

The assemblies stay the same to the byte.

usage: python tools/port/local-package.py <Lucene.Next.X.nupkg> <number> <output folder>     writes Lucene.Next.X.local<number>.nupkg
"""
import pathlib
import sys
import zipfile


def main(package, number, folder):
    package = pathlib.Path(package)
    version = package.stem.removeprefix('Lucene.Next.')
    local = f'{version}.local{number}'
    target = pathlib.Path(folder) / f'Lucene.Next.{local}.nupkg'
    target.parent.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(package) as source, zipfile.ZipFile(target, 'w', zipfile.ZIP_DEFLATED) as copy:
        for name in source.namelist():
            data = source.read(name)
            if name.endswith('.nuspec'):
                data = data.replace(f'<version>{version}</version>'.encode(), f'<version>{local}</version>'.encode())
            copy.writestr(name, data)
    print(target)


main(*sys.argv[1:4])
