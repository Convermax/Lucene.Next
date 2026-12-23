"""Ports Java commits one after the other: puts their changes in with apply-java.py, builds, repairs what the compiler says exactly,
runs the test classes of what changed, marks the row of the ledger and commits under Java's subject. It stops at the first commit
that needs a person: finish that one by hand and go on with a + before its name. Read every difference against the Java before it
is taken in: this program sees that it compiles and passes, not that it means the same.

usage, in a clean checkout of the port: python tools/port/port-commit.py <lucene checkout> [+]<commit>...
       python tools/port/port-commit.py --repair <build log>    only the repairs, after a build of your own
JOBS (4) is the number of build processes and of test classes at a time, SUBJECT replaces a subject that is too long,
NOTE goes into the ledger
"""
import collections
import os
import pathlib
import re
import subprocess
import sys
import time

LOG = '.tmp/port-commit.log'
TESTS = ['Lucene.Tests', 'Lucene.Tests.Analysis', 'Lucene.Tests.Codecs', 'Lucene.Tests.Queries', 'Lucene.Tests.QueryParser', 'Lucene.Tests.Misc', 'Lucene.Tests.TestFramework']
OWN = {'Lucene': 'Lucene.Tests', 'Lucene.TestFramework': 'Lucene.Tests', 'Dummy': 'Lucene.Tests', 'Dummy.Test': 'Lucene.Tests'}
JOBS = os.environ.get('JOBS', '4')


def run(*command, **more): return subprocess.run(command, capture_output=True, text=True, encoding='utf-8', errors='replace', **more)


def git(*command):
    done = run('git', *command)
    if done.returncode: sys.exit(done.stdout + done.stderr)
    return done.stdout


def renamed(lines, at, name):
    """a local that Java may declare in an inner block and later in an outer one: the inner one gets another name to the end of its block"""
    text, depth = '\n'.join(lines), 0
    new = next(name + str(k) for k in range(1, 99) if not re.search(rf'\b{name}{k}\b', text))
    header = re.match(r'\s*(for|foreach|using|catch)\b', lines[at])
    for i in range(at, len(lines)):
        depth += lines[i].count('{') - lines[i].count('}')
        lines[i] = re.sub(rf'"(?:\\.|[^"\\])*"|(?<![\w.@]){name}\b(?!\s*:)', lambda m: new if m.group() == name else m.group(), lines[i])
        if depth < 0 or header and depth == 0 and i > at and '}' in lines[i]: return


def repair(log):
    """repairs the errors of a build log whose message leaves one answer only, and returns how many"""
    files, count = collections.defaultdict(set), 0
    for m in re.finditer(r'([A-Z]:\\[^\r\n(]+?|/[^\r\n(]+?)\((\d+),(\d+)\): error (CS\d+): ([^\r\n]*)', log): files[m.group(1)].add((int(m.group(2)), int(m.group(3)), m.group(4), m.group(5)))
    for path, errors in files.items():
        raw = open(path, 'rb').read(); mark = raw[:3] if raw[:3] == b'\xef\xbb\xbf' else b''; text = raw.decode('utf-8-sig'); end = '\r\n' if '\r\n' in text else '\n'; lines = text.split(end)
        for line, column, code, says in sorted(errors, reverse=True):
            l = lines[line - 1]; before, after, was = l[:column - 1], l[column - 1:], l
            nested = re.findall(r'private sealed class (Anonymous\w+)(?:\((\w+ pclass)?)?', '\n'.join(lines[:line]))
            if code == 'CS0120' and nested and re.search(rf'\b{nested[-1][0]}\((?:\S+ )*?\S+ pclass|class {nested[-1][0]}\([^)]*pclass', '\n'.join(lines)): l = before + 'pclass.' + after
            elif code == 'CS0115' and re.search(r'[(,] ?Dictionary<', l): l = re.sub(r'(?<=[(, ])Dictionary<', 'IDictionary<', l)
            elif code == 'CS0115' and nested and 'private sealed class Anonymous' in '\n'.join(lines[max(0, line - 60):line]): l = l.replace(' override ', ' ', 1)
            elif code == 'CS0507' and (m := re.search(r"overriding '([a-z ]+)' inherited", says)): l = re.sub(r'\b(public|protected internal|protected|internal|private)\b', m.group(1), l, count=1)
            elif code == 'CS0549': l = l.replace(' virtual ', ' ', 1)
            elif code == 'CS0221' and re.match(r'\(\w+\)\s*0x', after): l = before + re.sub(r'^(\(\w+\)\s*0x[0-9a-fA-F]+)', r'unchecked(\1)', after)
            elif code == 'CS0030' and re.search(r"type 'T' to|to 'T'", says) and re.match(r'\([\w\[\]]+\)', after): l = before + re.sub(r'^(\([\w\[\]]+\))', r'\1(object)', after)
            elif code == 'CS0136' and (m := re.search(r"named '(\w+)'", says)): renamed(lines, line - 1, m.group(1)); l = lines[line - 1]
            elif code == 'CS0103' and re.match(r'\s*(case )?[A-Z][A-Z0-9_]*(:| =>)', l):
                # a constant of an enum in a switch: qualified as its nearest neighbour is
                near = sorted((abs(i - line + 1), m.group(1)) for i in range(max(0, line - 60), min(len(lines), line + 60)) if (m := re.match(r'\s*(?:case )?((?:[A-Z]\w*\.)+)[A-Z][A-Z0-9_]*(?::| =>)', lines[i])))
                if near: l = before + near[0][1] + after
            count += l != was; lines[line - 1] = l
        open(path, 'wb').write(mark + end.join(lines).encode('utf-8'))
    return count


def build(project):
    pathlib.Path('.tmp').mkdir(exist_ok=True)
    for turn in range(5):
        log = run('dotnet', 'build', f'{project}/{project}.csproj', '-c', 'Release', f'-m:{JOBS}', '-p:EnableSourceLink=false', '-clp:ErrorsOnly', '-v:q')
        pathlib.Path(LOG).write_text(log.stdout, encoding='utf-8')
        if log.returncode == 0: return True
        done = repair(log.stdout)
        if not done: break
        print(f'  {done} repaired')
    print(*sorted({re.sub(r' \[[^\[]*$', '', l.strip()) for l in log.stdout.splitlines() if ': error ' in l})[:40], sep='\n')
    return False


def test(project, classes):
    out = '.tmp/port-commit.tsv'
    line = run('node', 'tools/port/run-tests.mjs', 'run', '.', project, out, '--jobs', JOBS, '--timeout', '240', '--filter', r'\.(' + '|'.join(classes) + ')$').stdout.strip().split('\n')[-1]
    print(line)
    if re.search(r'timeout 0, crash 0; .*failed 0, over their own time limit 0', line): return True
    for row in [l.split('\t') for l in open(out, encoding='utf-8')][1:]:
        if row[1] != 'done' or row[3] != '0' or row[4] != '0': print(' ', *row)
    return False


def touched(changed):
    """the test projects of the changed files, with the test classes that belong to them"""
    known = {}
    for project in TESTS:
        for path in git('ls-files', '-co', '--exclude-standard', project + '/*.cs').splitlines(): known.setdefault(pathlib.PurePosixPath(path).stem, project)
    want = collections.defaultdict(set)
    for path in changed:
        top, name = path.split('/')[0], pathlib.PurePosixPath(path).stem
        if not path.endswith('.cs'): continue
        project = top if top in TESTS else OWN.get(top, top.replace('Lucene.', 'Lucene.Tests.', 1))
        if project in TESTS: want[project]
        for t in {name, 'Test' + name, 'Test' + re.sub(r'^Lucene\d+', '', name), 'Test' + name.replace('DocValuesProducer', 'DocValuesFormat')}:
            if t.startswith('Test') and t in known: want[known[t]].add(t)
        if top in ('Lucene.TestFramework', *TESTS) and not name.startswith('Test') and os.path.exists(path):
            for p in run('git', 'grep', '-lE', rf'class Test\w+.*: *{name}\b', '--', 'Lucene.Tests*').stdout.split(): want[p.split('/')[0]].add(pathlib.PurePosixPath(p).stem)
    return want


def commit(java, name):
    ledger = pathlib.Path('docs/port/delta.tsv'); rows = [l.split('\t') for l in ledger.read_text(encoding='utf-8').split('\n')]
    row = next(r for r in rows if r[0] == name)
    if row[5] != 'todo': sys.exit(f'{name} is {row[5]} in the ledger')
    row[5] = 'ported'; row[6] = os.environ.get('NOTE', row[6]); ledger.write_text('\n'.join('\t'.join(r) for r in rows), encoding='utf-8', newline='\n')
    subject = run('git', '-C', java, 'log', '-1', '--format=%s', name).stdout.strip(); number = re.search(r'(?:\s*\(#(\d+)\))+$', subject)  # the last one, where a commit was picked over
    subject = os.environ.get('SUBJECT') or re.sub(' +', ' ', subject[:number.start()] if number else subject).rstrip('.')
    subject = subject[0].upper() + subject[1:]
    if len(subject) > 72: print(f'the subject has {len(subject)} characters, shorten it: {subject}')
    git('add', '--', *[l[3:].strip('"') for l in git('status', '--porcelain', '-uall').splitlines()])
    git('commit', '-q', '-m', f'{subject}\n\nJava: {name}' + (f' (#{number.group(1)})' if number else ''))
    print(git('log', '-1', '--format=%h %s').strip())


def main(java, *names):
    here = pathlib.Path(__file__).parent
    for name in names:
        by_hand, name, start = name.startswith('+'), name.lstrip('+'), time.time()
        print('####', run('git', '-C', java, 'log', '-1', '--format=%h %s', name).stdout.strip())
        if not by_hand:
            if git('status', '--porcelain').strip(): sys.exit('the checkout is not clean')
            done = run(sys.executable, str(here / 'apply-java.py'), java, name); print(re.sub(r'(?m)^\S+\n +0 changes in, 0 by hand\n?', '', done.stdout).strip())
            if done.returncode: sys.exit(done.stderr)
        changed = [l[3:].strip('"') for l in git('status', '--porcelain', '-uall').splitlines()]
        if not changed: sys.exit('nothing has changed: is there anything of ours in it?')
        if not by_hand and re.search(r'[1-9]\d* by hand|cannot be translated|not here|deleted in Java', done.stdout): sys.exit('STOP: finish this one by hand')
        for project, classes in sorted(touched(changed).items()):
            print(project, *sorted(classes))
            if not build(project) or classes and not test(project, sorted(classes)): sys.exit('STOP: it does not build or pass')
        commit(java, name); print(f'{time.time() - start:.0f} s')


if __name__ == '__main__':
    sys.stdout.reconfigure(encoding='utf-8', line_buffering=True)
    os.environ.update(DOTNET_CLI_USE_MSBUILD_SERVER='0', MSBUILDDISABLENODEREUSE='1')
    if len(sys.argv) == 3 and sys.argv[1] == '--repair': print(repair(open(sys.argv[2], encoding='utf-8', errors='replace').read()), 'repaired')
    elif len(sys.argv) > 2: main(*sys.argv[1:])
    else: sys.exit(__doc__)
