"""Find repairs that one line of this repository has and the other lost.

Where a Java file is the same at both base commits, its two C# translations should be the same too.
Prints every such pair that differs, with the lines ("-" is the first branch, "+" the second).

usage: python tools/port/compare-branches.py <Java repository> <branch> <its Java commit> <other branch> <its Java commit>
"""
import collections
import difflib
import re
import subprocess
import sys

MODULES = {
    'core': 'Lucene', 'codecs': 'Lucene.Codecs', 'misc': 'Lucene.Misc', 'queries': 'Lucene.Queries',
    'queryparser': 'Lucene.QueryParser', 'analysis/common': 'Lucene.Analysis', 'test-framework': 'Lucene.TestFramework',
}
FOLDERS = {f'lucene/{module}/src/java/': project for module, project in MODULES.items()}
FOLDERS |= {f'lucene/{module}/src/test/': f'Lucene.Tests{project.removeprefix("Lucene")}' for module, project in MODULES.items()}


def git(repository, *arguments):
    return subprocess.run(['git', '-C', repository, *arguments], check=True, capture_output=True).stdout.decode('utf-8', 'replace')


def blobs(repository, commit, *folders):
    lines = git(repository, 'ls-tree', '-r', commit, '--', *folders).splitlines()
    return {line.split('\t')[1]: line.split()[2] for line in lines}


def code(branch, path):
    lines = (re.sub(r'\s+|//.*', '', line) for line in git('.', 'show', f'{branch}:{path}').splitlines())
    return [line for line in lines if line and not line.startswith('using')]


def main(java, branch, commit, other_branch, other_commit):
    old, new = blobs(java, commit, *FOLDERS), blobs(java, other_commit, *FOLDERS)
    ours, theirs = blobs('.', branch), blobs('.', other_branch)
    twins = collections.defaultdict(list)
    for path in ours.keys() & theirs.keys():
        if path.endswith('.cs') and path.count('/') > 1:
            project, *_, folder, name = path.split('/')
            twins[project, folder.lower(), name[:-3].lower()].append(path)
    same = [path for path in old if path.endswith('.java') and new.get(path) == old[path]]
    found = 0
    for path in same:
        project = next(project for folder, project in FOLDERS.items() if path.startswith(folder))
        for twin in twins[project, path.split('/')[-2].lower(), path.split('/')[-1][:-5].lower()]:
            if ours[twin] == theirs[twin]:
                continue
            changes = list(difflib.unified_diff(code(branch, twin), code(other_branch, twin), n=0, lineterm=''))[2:]
            if changes:
                found += 1
                print(twin, *(f'    {line}' for line in changes if not line.startswith('@@')), '', sep='\n')
    print(f'{found} of {len(same)} files whose Java is the same differ between {branch} and {other_branch}')


sys.stdout.reconfigure(encoding='utf-8')
main(*sys.argv[1:6])
