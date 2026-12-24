"""Ports Java commits one after the other: puts their changes in with apply-java.py, builds, repairs what the compiler says exactly,
runs the test classes of what changed, marks the row of the ledger and commits under Java's subject. It stops at the first commit
that needs a person: finish that one by hand and go on with a + before its name. Read every difference against the Java before it
is taken in: this program sees that it compiles and passes, not that it means the same.

usage, in a clean checkout of the port: python tools/port/port-commit.py <lucene checkout> [+]<commit>...
       python tools/port/port-commit.py --repair <build log>    only the repairs, after a build of your own
JOBS (4) is the number of build processes and of test classes at a time, SUBJECT replaces a subject that is too long,
NOTE goes into the ledger, and where we had judged the change before, into docs/port/upstream.tsv
"""
import collections
import datetime
import os
import pathlib
import re
import subprocess
import sys
import time

import tidy
import upstream

LOG = '.tmp/port-commit.log'
TESTS = ['Lucene.Tests', 'Lucene.Tests.Analysis', 'Lucene.Tests.Codecs', 'Lucene.Tests.Queries', 'Lucene.Tests.QueryParser', 'Lucene.Tests.Misc', 'Lucene.Tests.TestFramework']
OWN = {'Lucene': 'Lucene.Tests', 'Lucene.TestFramework': 'Lucene.Tests', 'Lucene.Support': 'Lucene.Tests', 'Lucene.TestSupport': 'Lucene.Tests'}
JOBS = os.environ.get('JOBS', '4')
CHANCE = {'TestThreadInterruptDeadlock'}  # fail now and then for a reason docs/java-to-csharp.md gives, "Different on purpose"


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


def outer(lines, at, name):
    """gives an anonymous class the instance around it, whose inherited member it uses; false where it was written in another way"""
    head = next((i for i in range(at, -1, -1) if f'private sealed class {name}(' in lines[i]), None)
    if head is None or 'pclass' in lines[head]: return False
    deep = len(lines[head]) - len(lines[head].lstrip())
    around = next((m.group(1) for i in range(head, -1, -1) if len(lines[i]) - len(lines[i].lstrip()) < deep and (m := re.search(r'\b(?:class|record) (\w+(?:<[\w, ]+>)?)', lines[i]))), None)
    if not around: return False
    for i, l in enumerate(lines): lines[i] = l.replace(f'class {name}()', f'class {name}({around} pclass)').replace(f'class {name}(', f'class {name}({around} pclass, ').replace(f'({around} pclass, {around} pclass)', f'({around} pclass)').replace(f'new {name}()', f'new {name}(this)').replace(f'new {name}(', f'new {name}(this, ').replace(f'new {name}(this, this)', f'new {name}(this)')
    return True


def enum(constants, known={}):
    """the one enum of ours that has all these constants"""
    if not known:
        for path in git('grep', '-lE', '--untracked', r'\benum [A-Z]', '--', 'Lucene*.cs').split():
            for m in re.finditer(r'\benum (\w+)[^{;]*\{(.*?)\}', re.sub(r'//[^\n]*|/\*.*?\*/', '', open(path, encoding='utf-8-sig').read(), flags=re.S), re.S): known.setdefault(m.group(1), set()).update(re.findall(r'\b[A-Z][A-Z0-9_]*\b', m.group(2)))
    fit = [name for name, has in known.items() if set(constants) <= has]
    return fit[0] if constants and len(fit) == 1 else None


def component(record, method):
    """whether a record of ours has a component of the name of a Java accessor"""
    name = method[0].lower() + method[1:]
    if re.search(rf'\brecord (?:class |struct )?{record}\b[^(]*\([^)]*\b{name}\b', run('git', 'grep', '-hE', '--untracked', rf'\brecord (class |struct )?{record}\b', '--', '*.cs').stdout): return True
    files = run('git', 'grep', '-lE', '--untracked', rf'\bclass {record}\b', '--', '*.cs').stdout.split()
    return any(re.search(rf'\b(public|internal) readonly [\w.<>\[\]]+ {name};', open(f, encoding='utf-8-sig').read()) for f in files)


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
            elif code == 'CS0120' and nested and outer(lines, line - 1, nested[-1][0]): l = before + 'pclass.' + after
            elif code == 'CS0115' and '(MergeTrigger ' in l: l = l.replace('(MergeTrigger ', '(MergeTrigger? ')  # null in Java, too
            elif code == 'CS0115' and re.search(r'[(,] ?Dictionary<', l): l = re.sub(r'(?<=[(, ])Dictionary<', 'IDictionary<', l)
            elif code == 'CS0115' and nested and re.search(rf'private sealed class {nested[-1][0]}(?:\(.*\))? : [\w.<>, \[\]]+$', '\n'.join(lines[max(0, line - 60):line]), re.M): l = l.replace(' override ', ' ', 1)  # of an interface; the base class is called with ()
            elif code == 'CS0507' and (m := re.search(r"overriding '([a-z ]+)' inherited", says)): l = re.sub(r'\b(public|protected internal|protected|internal|private)\b', m.group(1), l, count=1)
            elif code == 'CS0549': l = l.replace(' virtual ', ' ', 1)
            elif code == 'CS0029' and "ReentrantReadWriteLock.Lock' to 'System.Threading.Lock'" in says: l = re.sub(r'(?<![\w.])Lock ', 'ReentrantReadWriteLock.Lock ', l, count=1)
            elif code == 'CS7036' and (m := re.search(r"\b(\w+)\.\1\(", says)) and re.match(rf'(new )?{m.group(1)}\(', after) and (of := re.search(rf'\b{m.group(1)}\((\w+(?:<[\w, ]+>)?) pclass\b', '\n'.join(lines))):  # an inner class: its instance around
                deep, around = len(l) - len(l.lstrip()), None
                for x in reversed(lines[:line - 1]):
                    if x.strip() and len(x) - len(x.lstrip()) < deep:
                        deep = len(x) - len(x.lstrip())
                        if c := re.search(r'\bclass (\w+)', x): around = c.group(1); break
                l = before + after.replace('(', '(this' if around == of.group(1).split('<')[0] else '(pclass', 1).replace('(this', '(this, ', 1).replace('(pclass', '(pclass, ', 1).replace(', )', ')', 1)
            elif code == 'CS0407' and re.search(r', ([\w.@]+)\);', l): l = re.sub(r', ([\w.@]+)\);', r', () => \1());', l, count=1)  # a method that returns something, where a delegate without a result is wanted
            elif code == 'CS0452' and 'JUnitAssert.AssertSame' in says: l = l.replace('AssertSame(', 'AssertEquals(', 1)  # values have no identity
            elif code == 'CS0122' and (m := re.match(r"'(?:[\w.<>]+\.)?(\w+)(?:<.*?>)?\.(\w+)(?:\(.*\))?' is inaccessible", says)):  # Java's outer class sees the private members of a nested one
                head = next((i for i, x in enumerate(lines) if re.search(rf'\b(class|record|struct) {m.group(1)}\b', x)), None)
                field = head is not None and next((i for i in range(head, len(lines)) if re.match(rf'\s*private .*\b{m.group(2)}\b\s*(?:[;=(]|$)', lines[i])), None)
                if field: lines[field] = lines[field].replace('private ', 'internal ', 1); count += 1; l = lines[line - 1]; was = l
                elif head is None:  # and its whole package sees the protected ones
                    for other in run('git', 'grep', '-lE', '--untracked', rf'\b(class|record|struct) {m.group(1)}\b', '--', 'Lucene*.cs').stdout.split():
                        b = open(other, 'rb').read(); c = re.sub(rf'(?m)^([ \t]*)protected (?!internal\b)(?=[^\n]*\b{m.group(2)}\b[ \t]*(?:[;=(]|\r?$))'.encode(), rb'\1protected internal ', b)
                        if c != b: open(other, 'wb').write(c); count += 1
            elif code in ('CS0050', 'CS0051', 'CS0052', 'CS0053') and (m := re.search(r"(?:type|parameter type) '(?:[\w.<>]+\.)?(\w+)(?:<.*?>)?' is less accessible", says)):  # the type of a member that was opened to its package
                head = next((i for i, x in enumerate(lines) if re.search(rf'^\s*protected (?!internal\b).*\b(class|record|struct|interface|enum) {m.group(1)}\b', x)), None)
                if head is not None: lines[head] = lines[head].replace('protected ', 'protected internal ', 1); count += 1; l = lines[line - 1]; was = l
            elif code == 'CS0411' and (m := re.search(r'Matchers\.(\w+)<T>\(params T\[\]\)', says)) and after.startswith(m.group(1) + '('): l = f'{before}{m.group(1)}<object>{after[len(m.group(1)):]}'  # of several types
            elif code == 'CS0411' and "'Set.Of<T>" in says and after.startswith('Of()'): l = before + 'Of<object>()' + after[4:]
            elif code == 'CS0411' and re.search(r"'(ListUtils|Set)\.Of<T>", says) and after.startswith('Of(') and (m := re.match(r'\s*(?:(return )|(?:I?List|I?Set)<([^=]*)> \w+ = )(?:ListUtils|Set)\.$', before)):  # the type its receiver has
                kind = m.group(2) or next((x.group(1) for i in range(line - 1, max(0, line - 40), -1) if (x := re.match(r'\s*(?:(?:public|internal|protected|private|static|override|virtual) )+(?:I?List|I?Set)<(.*)> \w+\(', lines[i - 1]))), None)
                if kind: l = f'{before}Of<{kind}>{after[2:]}'
            elif code == 'CS0411' and 'IOContext.Hints<T>' in says and (m := re.search(r'(\w+)\.Hints\(typeof\((\w+)\)\)\.FindFirst\(\)\.OrElse\(null\)', l)):
                l = l.replace(m.group(), f'{m.group(1)}.Hints().OfType<{m.group(2)}>().Select(hint => ({m.group(2)}?)hint).FirstOrDefault()')
                for i in range(line - 1, max(0, line - 6), -1): lines[i - 1] = re.sub(rf'\b{m.group(2)}(?= \w+\(\))', m.group(2) + '?', lines[i - 1])
            elif code == 'CS0266' and after.startswith('return ') is False and re.match(r'\s*return ', l) and (m := re.search(r"to '(?:System\.Collections\.Generic\.)?(Dictionary|HashSet|List)<", says)):
                for i in range(line - 1, max(0, line - 40), -1):
                    if re.search(rf'(?<![\w.]){m.group(1)}<[^=]*\w+\([^=;]*\)$', lines[i - 1]): lines[i - 1] = re.sub(rf'(?<![\w.]){m.group(1)}<', {'Dictionary': 'IDictionary<', 'HashSet': 'ISet<', 'List': 'IList<'}[m.group(1)], lines[i - 1], count=1); count += 1; break
            elif code == 'CS0572' and "'Context'" in says and re.match(r'Context\b(?:\(\))?', after): l = before + 'DoContext()' + re.sub(r'^Context(?:\(\))?', '', after)  # IOContext.context()
            elif code == 'CS0117' and (m := re.match(r"'(?:[\w.]+\.)?(\w+)' does not contain", says)) and before.endswith(m.group(1) + '.') and run('git', 'grep', '-lE', rf'class {m.group(1)}Utils\b', '--', '*.cs').stdout: l = before[:-1] + 'Utils.' + after  # the methods of an enum
            elif code == 'CS0060' and (m := re.search(r"base class '(?:[\w.]+\.)?(\w+)", says)):  # Java's package-private base of a public class
                for other in run('git', 'grep', '-lE', '--untracked', rf'^internal (abstract )?class {m.group(1)}\b', '--', '*.cs').stdout.split():
                    if os.path.abspath(other) != os.path.abspath(path): b = open(other, 'rb').read(); open(other, 'wb').write(re.sub(rf'(?m)^internal ((?:abstract )?class {m.group(1)}\b)'.encode(), rb'public \1', b)); count += 1
            elif code == 'CS1061' and (m := re.match(r"'(?:[\w.]+\.)?(\w+)(?:<.*?>)?' does not contain a definition for '(\w+)'", says)) and after.startswith(m.group(2) + '()') and component(m.group(1), m.group(2)): l = before + m.group(2)[0].lower() + m.group(2)[1:] + after[len(m.group(2)) + 2:]
            elif (code == 'CS1501' or code == 'CS1061' and re.match(r"'(?:[\w.]+\.)?\w*Dictionary<", says)) and after.startswith('Get(') and "'Get'" in says: l = before + 'GetValueOrDefault(' + after[4:]  # of a map; the next one undoes it for a list
            elif code == 'CS1061' and after.startswith('Size()') and re.match(r"'(?:[\w.]+\.)?(?:I?List|I?Collection|(?:I|Concurrent|Sorted)?Dictionary|HashSet|ISet|Queue|LinkedList)<", says): l = before + 'Count' + after[6:]
            elif (code == 'CS1929' and "'GetValueOrDefault'" in says or code == 'CS0411' and 'CollectionUtils.GetValueOrDefault<' in says) and 'GetValueOrDefault(' in after and (m := re.search(r'(\w+)\.$', before + after.split('GetValueOrDefault(')[0])) and re.search(rf'Dictionary<[^;=()]*>\??\s+{m.group(1)}\b', '\n'.join(lines)): l = before + after.replace('GetValueOrDefault(', 'GetValueOrDefaultNullable(', 1)
            elif (code == 'CS1929' and "'GetValueOrDefault'" in says or code == 'CS0411' and 'CollectionUtils.GetValueOrDefault<' in says) and after.startswith('GetValueOrDefault('): l = before.rstrip('.') + re.sub(r'^GetValueOrDefault\(((?:[^()]|\([^()]*\))*)\)', r'[\1]', after)
            elif code == 'CS1929' and "'GetValueOrDefault'" in says and '.GetValueOrDefault(' in after: l = before + re.sub(r'\.GetValueOrDefault\(((?:[^()]|\([^()]*\))*)\)', r'[\1]', after, count=1)
            elif code == 'CS0453' and (m := re.match(r"The type '(?:[\w.]+\.)?(\w+)' must be .*'EnumUtils\.(\w+)<", says)) and component(m.group(1), m.group(2)) and after.startswith(m.group(2) + '()'): l = before + m.group(2)[0].lower() + m.group(2)[1:] + after[len(m.group(2)) + 2:]
            elif code == 'CS1955' and (m := re.match(r"Non-invocable member '(?:[\w.]+\.)?(\w+)(?:<.*?>)?\.(\w+)'", says)) and after.startswith(m.group(2) + '()'):
                l = before + (m.group(2)[0].lower() if component(m.group(1), m.group(2)) else m.group(2)[0]) + m.group(2)[1:] + after[len(m.group(2)) + 2:]
            elif code in ('CS0266', 'CS0029') and (m := re.search(r"to '(?:System\.Collections\.Generic\.)?(Dictionary|HashSet|List)<", says)) and re.match(rf'[^=(]*(?<![\w.]){m.group(1)}<[^=(]*=', l):
                l = re.sub(rf'(?<![\w.]){m.group(1)}<', {'Dictionary': 'IDictionary<', 'HashSet': 'ISet<', 'List': 'IList<'}[m.group(1)], l, count=1)  # declared as the interface
            elif code == 'CS1503' and re.match(r'new \w+<>\(', after) and (m := re.search(r"to '(?:[\w.]+\.)?\w+<([\w.<>, ]+)>'", says)): l = before + after.replace('<>', '<' + re.sub(r'\b\w+\.', '', m.group(1)) + '>', 1)  # the diamond of an argument
            elif code == 'CS1503' and "from 'Lucene.Support.Future<Lucene.Support.JavaVoid>' to 'Lucene.Support.Future<object>'" in says:  # what a Runnable gives: Future<?>
                deep = len(l) - len(l.lstrip())
                for i, x in enumerate(lines):
                    if 'Future<object>' in x and abs(i - line) < 60 and len(x) - len(x.lstrip()) >= 8: lines[i] = x.replace('Future<object>', 'Future<JavaVoid>'); count += 1
                l = lines[line - 1]; was = l
            elif code == 'CS1503' and after.startswith('Set.Of<object>()') and (m := re.search(r"to 'System\.Collections\.Generic\.(?:HashSet|ISet)<(.+)>'", says)): l = f'{before}Set.Of<{m.group(1)}>(){after[16:]}'
            elif code == 'CS1503' and "from 'method group' to 'System.IDisposable'" in says and (m := re.match(r'[\w.@]+(?=[,)])', after)): l = f'{before}WrapperUtils.Create({m.group()}){after[m.end():]}'
            elif code == 'CS0266' and (m := re.match(r"Cannot implicitly convert type 'object' to '([^']+)'", says)) and '.Clone()' in after: l = f'{before}({m.group(1)}){after}'
            elif code == 'CS1929' and (m := re.match(r"'(long|int|float|double)' does not contain a definition for '(\w+)Value'", says)) and m.group(1) == m.group(2).lower(): l = before + after.replace(f'.{m.group(2)}Value()', '', 1)
            elif code == 'CS0221' and re.match(r'\(\w+\)\s*(0x|\(?-\d)', after): l = before + re.sub(r'^(\(\w+\)\s*(?:0x[0-9a-fA-F]+|-\d+|\(-\d+\)))', r'unchecked(\1)', after)
            elif code == 'CS0030' and re.search(r"type 'T' to|to 'T'", says) and re.match(r'\([\w\[\]]+\)', after): l = before + re.sub(r'^(\([\w\[\]]+\))', r'\1(object)', after)
            elif code == 'CS0136' and (m := re.search(r"named '(\w+)'", says)): renamed(lines, line - 1, m.group(1)); l = lines[line - 1]
            elif code == 'CS0103' and re.match(r'\s*(case )?[A-Z][A-Z0-9_]*(:| =>)', l):
                # a constant of an enum in a switch: qualified as its nearest neighbour is
                near = sorted((abs(i - line + 1), m.group(1)) for i in range(max(0, line - 60), min(len(lines), line + 60)) if (m := re.match(r'\s*(?:case )?((?:[A-Z]\w*\.)+)[A-Z][A-Z0-9_]*(?::| =>)', lines[i])))
                around = [m.group(1) for x in lines[max(0, line - 12):line + 12] if (m := re.match(r'\s*(?:case )?([A-Z][A-Z0-9_]*)(?::| =>)', x))]
                if near: l = before + near[0][1] + after
                elif enum(around): l = before + enum(around) + '.' + after
            count += l != was; lines[line - 1] = l
        open(path, 'wb').write(mark + end.join(lines).encode('utf-8'))
    return count


def build(project):
    pathlib.Path('.tmp').mkdir(exist_ok=True)
    for turn in range(12):
        log = run('dotnet', 'build', f'{project}/{project}.csproj', '-c', 'Release', f'-m:{JOBS}', '-p:EnableSourceLink=false', '-clp:ErrorsOnly', '-v:q')
        pathlib.Path(LOG).write_text(log.stdout, encoding='utf-8')
        if log.returncode == 0: return True
        done = repair(log.stdout)
        if not done: break
        print(f'  {done} repaired')
    errors = sorted({re.sub(r' \[[^\[]*$', '', l.strip()).replace(os.getcwd() + os.sep, '') for l in log.stdout.splitlines() if ': error ' in l})
    print(*(l[:230] for l in errors[:25]), *([f'.. {len(errors) - 25} more'] if len(errors) > 25 else []), sep='\n')
    return False


def test(project, classes):
    out = '.tmp/port-commit.tsv'
    line = run('node', 'tools/port/run-tests.mjs', 'run', '.', project, out, '--jobs', JOBS, '--timeout', '240', '--filter', r'\.(' + '|'.join(classes) + ')$').stdout.strip().split('\n')[-1]
    print(line)
    if re.search(r'timeout 0, crash 0; .*failed 0, over their own time limit 0', line): return True
    rows = [l.rstrip('\n').split('\t') for l in open(out, encoding='utf-8')][1:]
    bad = [r for r in rows if r[1] != 'done' or r[3] != '0' or r[4] != '0']
    for row in bad: print(' ', *row)
    return all(r[1] == 'done' and r[4] == '0' and set(r[7].split('|')) <= CHANCE for r in bad)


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
    subject = run('git', '-C', java, 'log', '-1', '--format=%s', name).stdout.strip(); number = re.search(r'(?:\s*\((?:GH|GITHUB)?#(\d+)\)|\s+#(\d+))+$', subject)  # the last one, where a commit was picked over
    subject = os.environ.get('SUBJECT') or re.sub(' +', ' ', re.sub(r'^GITHUB#\d+: *', '', subject[:number.start()] if number else subject)).rstrip('.')
    subject = subject[0].upper() + subject[1:]
    if len(subject) > 72: print(f'the subject has {len(subject)} characters, shorten it: {subject}')
    judged = upstream.rows(); known = number and judged.get(number.group(1) or number.group(2))
    if known and known['verdict'] != 'merged': known.update(verdict='merged', reviewed=str(datetime.date.today()), version=name, note=os.environ.get('NOTE') or 'ported with the ledger'); upstream.save(judged)
    git('add', '--', *[l[3:].strip('"') for l in git('status', '--porcelain', '-uall').splitlines()])
    git('commit', '-q', '-m', f'{subject}\n\nJava: {name}' + (f' (#{number.group(1) or number.group(2)})' if number else ''))
    print(git('log', '-1', '--format=%h %s').strip())


def main(java, *names):
    here = pathlib.Path(__file__).parent
    for name in names:
        by_hand, name, start = name.startswith('+'), name.lstrip('+'), time.time()
        print('####', run('git', '-C', java, 'log', '-1', '--format=%h %s', name).stdout.strip())
        if not by_hand:
            if git('status', '--porcelain').strip(): sys.exit('the checkout is not clean')
            early = [n for n in re.findall(r'#(\d+)', run('git', '-C', java, 'log', '-1', '--format=%s %b', name).stdout) if upstream.rows().get(n, {}).get('verdict') == 'taken']
            if early: sys.exit(f'STOP: we took #{early[0]} before Java did. docs/port/upstream.md, "When Java decides", says how to go on; then + before the name')
            done = run(sys.executable, str(here / 'apply-java.py'), java, name); print(re.sub(r'(?m)^\S+\n +0 changes in, 0 by hand\n?', '', done.stdout).strip())
            if done.returncode: sys.exit(done.stderr)
            for path in re.findall(r"deleted in Java; ours: \['([^']+)'\]", done.stdout):  # where it was the only one of its name; the build shows whether something still needs it
                if not run('git', 'grep', '-l', '--', pathlib.PurePosixPath(path).name, '*.csproj').stdout: os.remove(path); done.stdout = done.stdout.replace(f"deleted in Java; ours: ['{path}']", f'deleted: {path}')
        changed = [l[3:].strip('"') for l in git('status', '--porcelain', '-uall').splitlines()]
        if not changed: sys.exit('nothing has changed: is there anything of ours in it?')
        ours = [f for f in changed if f.endswith('.cs') and os.path.exists(f)]
        if not by_hand: tidy.wide(ours)  # until it compiles; tidy() takes out again what is not needed
        if not by_hand and re.search(r'[1-9]\d* by hand|cannot be translated|not here|deleted in Java', done.stdout): sys.exit('STOP: finish this one by hand')
        want = sorted(touched(changed).items())
        for project, _ in want:
            if not build(project): sys.exit('STOP: it does not build')
        tidy.tidy(ours)
        for project, classes in want:
            print(project, *sorted(classes))
            if not build(project) or classes and not test(project, sorted(classes)): sys.exit('STOP: it does not build or pass')
        commit(java, name); print(f'{time.time() - start:.0f} s')


if __name__ == '__main__':
    sys.stdout.reconfigure(encoding='utf-8', line_buffering=True)
    os.environ.update(DOTNET_CLI_USE_MSBUILD_SERVER='0', MSBUILDDISABLENODEREUSE='1')
    if len(sys.argv) == 3 and sys.argv[1] == '--repair': print(repair(open(sys.argv[2], encoding='utf-8', errors='replace').read()), 'repaired')
    elif len(sys.argv) > 2: main(*sys.argv[1:])
    else: sys.exit(__doc__)
