"""Takes out the using lines that the compiler does not need, sorts the rest, and puts white space in order.

Only text changes, what the compiler makes of it stays the same. Left alone are the generated stemmers, tools/, and the using
lines of files that are not part of the build, because nobody can say what those need.

usage: python tools/port/tidy.py [path]...           from the root of this checkout; without a path: everything
       python tools/port/tidy.py --wide <path>...    gives files the usual using lines, for code that is still being written
"""
import collections
import os
import re
import subprocess
import sys

USUAL = ['J2N', 'J2N.Collections', 'J2N.IO', 'J2N.Numerics', 'J2N.Text', 'J2N.Threading', 'J2N.Threading.Atomic', 'System', 'System.Collections.Concurrent',
         'System.Collections.Generic', 'System.Collections.ObjectModel', 'System.Diagnostics', 'System.Globalization', 'System.Linq', 'System.Numerics',
         'System.Text', 'System.Text.RegularExpressions', 'System.Threading']
LEFT_ALONE = ('tools/', 'Snowball/Algorithms/')
USING = re.compile(r'\s*using\s+(static\s+)?[\w.<>]+(\s*=\s*[\w.<>, ]+)?\s*;')
MEMBER = re.compile(r'(///|\[|(?:public|protected|internal|private)\b(?!\s+(?:get|set|init|add|remove)\b))')


def run(*command): return subprocess.run(command, capture_output=True, text=True, encoding='utf-8', errors='replace')


def sources(*paths):
    listed = run('git', 'ls-files', '-co', '--exclude-standard', '--', *(paths or ['.'])).stdout.splitlines()
    return [f for f in listed if f.endswith('.cs') and not f.startswith(LEFT_ALONE) and os.path.exists(f)]


def read(path): return open(path, encoding='utf-8-sig', newline='').read().replace('\r\n', '\n')


def write(path, text):
    if text.encode('utf-8') != open(path, 'rb').read(): open(path, 'w', encoding='utf-8', newline='').write(text); return True


def unneeded(files):
    """file -> the numbers of the lines from which the compiler needs nothing"""
    found, projects = collections.defaultdict(set), sorted({f.split('/')[0] for f in files})
    flags = ['-c', 'Release', '-v:q', '-nologo', '-p:EnableSourceLink=false']
    for project in projects if len(projects) < 7 else ['']:
        target = f'{project}/{project}.csproj' if project else 'Lucene.sln'
        if project and run('dotnet', 'build', target, *flags).returncode: sys.exit(f'{project} does not build')
        log = run('dotnet', 'build', target, *(['--no-dependencies'] if project else []), *flags, '-t:Rebuild', '-clp:NoSummary', '-p:WarningLevel=4', '-p:GenerateDocumentationFile=true',
                  '-p:EnforceCodeStyleInBuild=true', '-p:ErrorEndLocation=true')
        if log.returncode: sys.exit(f'{target} does not build')
        for m in re.finditer(r'(?m)^\s*(.+?)\((\d+),\d+,(\d+),\d+\): warning (?:IDE0005|CS0105)', log.stdout):
            found[os.path.relpath(m.group(1)).replace(os.sep, '/')].update(range(int(m.group(2)), int(m.group(3)) + 1))
    return {f: found[f] for f in files if f in found}


def order(line):
    """System first, then the others; static ones and aliases last"""
    name = re.sub(r'^using\s+(static\s+)?', '', line.strip()).rstrip(';')
    return 2 if '=' in line else 1 if re.match(r'using\s+static\b', line) else 0, name != 'System' and not name.startswith('System.'), name.lower(), name


def without(text, numbers):
    """the text without these using lines and the comments among them, the others sorted"""
    lines = []
    for i, line in enumerate(text.split('\n'), 1):
        if i not in numbers: lines.append(line)
        elif not USING.match(line) and line.strip() and not line.lstrip().startswith('//'): sys.exit(f'no using line: {line}')
    while lines and not lines[0].strip(): lines.pop(0)
    top = next((i for i, l in enumerate(lines) if not re.match(r'using\s[^(]*;\s*$', l)), len(lines))
    if not any(USING.match(l) for l in lines[top:top + 40]): lines[:top] = sorted(lines[:top], key=order)  # else something stands between them
    return '\n'.join(lines)


def inside(text):
    """the lines that begin in a string literal, and those that begin in a block comment"""
    strings, comments, i, line = set(), set(), 0, 0
    def after(what, start, plus=None):
        at = text.find(what, start); return len(text) if at < 0 else at + (len(what) if plus is None else plus)
    def go(end, where):
        nonlocal i, line
        for _ in range(text.count('\n', i, end)): line += 1; where.add(line)
        i = end
    while i < len(text):
        if text[i] == '\n': line += 1; i += 1
        elif text.startswith('//', i): i = after('\n', i, 0)
        elif text.startswith('/*', i): go(after('*/', i + 2), comments)
        elif m := re.compile(r"'(?:\\.[^']*|[^'\\\n])'").match(text, i): i = m.end()
        elif m := re.compile(r'(\$*@?\$?)("+)').match(text, i):
            quotes = len(m.group(2))
            if '@' in m.group(1): go(re.compile(r'(?:[^"]|"")*"?').match(text, m.start(2) + 1).end(), strings)
            elif quotes >= 3: go(after('"' * quotes, m.end()), strings)
            elif quotes == 2: i = m.end()
            else: i = re.compile(r'(?:\\.|[^"\\\n])*"?').match(text, m.end()).end()
        else: i += 1
    return strings, comments


def polish(text):
    """what dotnet format leaves: blanks at the ends of lines, stray blank lines, members without a blank line between them"""
    strings, comments = inside(text); lines, out = text.split('\n'), []
    for i, line in enumerate(lines):
        if i + 1 not in strings: line = line.rstrip()
        free, last = i not in strings and i not in comments and i + 1 not in strings, out[-1] if out else ''
        if free and not line and (not last or last.endswith('{') and i - 1 not in comments and not last.lstrip().startswith('//')): continue
        if free and re.match(r'\s*\}', line) and out and not last: out.pop()
        if free and (last.strip() == '}' and len(line) - len(line.lstrip()) == len(last) - 1 and MEMBER.match(line.lstrip())
                     or re.match(r'using [^(]*;$', last) and line and not line.startswith(('using ', '#', '//'))
                     or re.match(r'namespace [\w.]+;$', last) and line): out.append('')
        out.append(line)
    return '\n'.join(out).rstrip('\n') + '\n'


def tidy(files):
    lines = unneeded(files)
    for f, numbers in lines.items(): write(f, without(read(f), numbers))
    for f in files: write(f, polish(read(f)))
    done = run('dotnet', 'format', 'whitespace', '.', '--folder', *(['--include', *files] if len(files) < 200 else ['--exclude', *LEFT_ALONE]))
    if done.returncode: sys.exit(done.stderr or done.stdout)
    for f in files: write(f, polish(read(f)))


def wide(files):
    """the usual using lines for files in work, so that the compiler complains about the code only"""
    for f in files:
        text = read(f); has = set(re.findall(r'(?m)^using ([\w.]+);', text)) | set(re.findall(r'(?m)^namespace ([\w.]+)', text))
        write(f, ''.join(f'using {name};\n' for name in USUAL if name not in has) + text)


if __name__ == '__main__':
    os.environ.update(DOTNET_CLI_USE_MSBUILD_SERVER='0', MSBUILDDISABLENODEREUSE='1')
    if sys.argv[1:2] == ['--wide'] and sys.argv[2:]: wide(sources(*sys.argv[2:]))
    elif any(a.startswith('-') for a in sys.argv[1:]): sys.exit(__doc__)
    else: tidy(sources(*sys.argv[1:]))
    print(run('git', 'diff', '--shortstat').stdout.strip() or 'nothing to do')
