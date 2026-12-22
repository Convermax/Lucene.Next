"""Write docs/port/delta.tsv: the Java commits between the port's base and its target that touch a ported module.

usage: python tools/port/delta.py <java repository> <base commit> <target commit> docs/port/delta.tsv

Run again with a newer target to append commits; the status and note of known commits are kept.
"""
import collections
import csv
import pathlib
import subprocess
import sys

MODULES = ['core', 'codecs', 'misc', 'queries', 'queryparser', 'analysis/common', 'test-framework']
COLUMNS = ['commit', 'date', 'modules', 'main_lines', 'test_lines', 'status', 'note', 'title']


def main(repository, base, target, out):
    def git(*arguments):
        return subprocess.run(['git', '-C', repository, *arguments], capture_output=True, encoding='utf-8', check=True).stdout

    out = pathlib.Path(out)
    known = {}
    if out.exists():
        with out.open(encoding='utf-8', newline='') as file:
            known = {row['commit']: row for row in csv.DictReader(file, delimiter='\t')}
    paths = [f'lucene/{module}/src' for module in MODULES]
    log = git('log', '--reverse', '--no-merges', '--numstat', '--format=@%h%x09%cs%x09%s', f'{base}..{target}', '--', *paths)
    rows = []
    for line in log.splitlines():
        if line.startswith('@'):
            commit, date, title = line[1:].split('\t', 2)
            row = dict(known.get(commit, {'status': 'todo', 'note': ''}), commit=commit, date=date, title=title)
            row.update(modules=set(), main_lines=0, test_lines=0)
            rows.append(row)
        elif line:
            added, removed, path = line.split('\t', 2)
            lines = 0 if added == '-' else int(added) + int(removed)
            row['test_lines' if '/src/test' in path or path.startswith('lucene/test-framework') else 'main_lines'] += lines
            row['modules'].update(module for module in MODULES if path.startswith(f'lucene/{module}/'))
    for row in rows:
        row['modules'] = ','.join(sorted(row['modules']))
    with out.open('w', encoding='utf-8', newline='') as file:
        writer = csv.DictWriter(file, COLUMNS, delimiter='\t', lineterminator='\n')
        writer.writeheader()
        writer.writerows(rows)
    count = collections.Counter(row['status'] for row in rows)
    print(f"{len(rows)} commits, {sum(r['main_lines'] for r in rows)} main lines, {sum(r['test_lines'] for r in rows)} test lines; {dict(count)}")


main(*sys.argv[1:5])
