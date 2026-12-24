"""Puts the changes of a Java commit into the C# files.

Translates each Java file before and after the commit in the same way (java2cs.py), so that the difference is a patch in C#, and
applies it where our file has the same lines, apart from blanks, brackets and type arguments. Writes the files and prints what
it could not place, with the old lines, the new ones and ours. It saves the typing, not the reading: compare `git diff` with the
Java, then the compiler and the tests.

usage: python tools/port/apply-java.py <lucene checkout> <commit or a..b> [part of a path]...      from the root of this checkout
"""
import collections
import difflib
import pathlib
import re
import subprocess
import sys

import java2cs

MODULES = {
    'core': 'Lucene', 'codecs': 'Lucene.Codecs', 'misc': 'Lucene.Misc', 'queries': 'Lucene.Queries',
    'queryparser': 'Lucene.QueryParser', 'analysis/common': 'Lucene.Analysis', 'test-framework': 'Lucene.TestFramework',
}
ANONYMOUS = re.compile(r'\bAnonymous[A-Za-z]\w*')


def git(repository, *arguments):
    return subprocess.run(['git', '-C', repository, *arguments], check=True, capture_output=True).stdout.decode('utf-8', 'replace')


def project(path):
    for module, name in MODULES.items():
        if path.startswith(f'lucene/{module}/src/java/'): return name
        if path.startswith(f'lucene/{module}/src/test/'): return 'Lucene.Tests' + name.removeprefix('Lucene')
    return None


def home(path, found):
    """where a new file goes: its path, its namespace, and a file of ours whose using lines it can have"""
    name, below = project(path), path.split('/src/')[1].split('/')[4:-1]
    module = path.split('/src/')[0].removeprefix('lucene/')
    if module != 'core' and below: below = below[1:]
    def shared(p):
        parts, n = [part.lower() for part in p.split('/')[:-1]], 0
        while n < min(len(parts), len(below)) and parts[-1 - n] == below[-1 - n].lower(): n += 1
        return n
    near = max((p for (pr, _, _), ps in found.items() for p in ps if pr == name), key=shared, default=None)
    if near and not shared(near): near = None
    folder = near.rsplit('/', 1)[0] if near else '/'.join([name] + [part.capitalize() for part in below])
    sibling = near or next(ps[0] for (pr, _, _), ps in found.items() if pr == name)
    space = re.search(r'(?m)^namespace ([\w.]+)', open(near, encoding='utf-8-sig').read()).group(1) if near else '.'.join([MODULES[module].replace('TestFramework', 'Tests')] + [part.capitalize() for part in below])
    return f'{folder}/{path.split("/")[-1][:-5]}.cs', space, sibling


def twins():
    found = collections.defaultdict(list)
    for path in git('.', 'ls-files', '*.cs').splitlines():
        folder, name = path.split('/')[0], path.split('/')[-1][:-3].lower()
        if path.count('/') > 1: found[folder, path.split('/')[-2].lower(), name].append(path)
        elif '/' in path: found[folder, folder.removeprefix('Lucene.Tests').removeprefix('Lucene').lstrip('.').lower() or 'lucene', name].append(path)
    return found


def key(line):
    """what two spellings of the same line have in common"""
    line = line.strip()
    if line.startswith('//'): return re.sub(r'\W+', '', line).lower()
    line = re.sub(r'\bthis\.', '', re.sub(r'\s//.*', '', line))
    line = re.sub(r'\b(?:Lucene|System)\.(?:[A-Z]\w*\.)+', '', re.sub(r'\bnew \w+\[\]', 'new[]', line))
    while re.search(r'<[^<>()]*>', line): line = re.sub(r'<[^<>()]*>', '', line)
    return re.sub(r'[\s()@]+|(?<=\d)[_F](?=\W|\d|$)|\b(this|internal|virtual|sealed)\b', '', line).lower()


def blocks(lines):
    """the anonymous classes of a text: name -> its lines as keys, without the names"""
    found = {}
    for i, line in enumerate(lines):
        m = re.match(r'(\s*)private sealed class (Anonymous\w+)', line)
        if m:
            end = next((k for k in range(i + 1, len(lines)) if lines[k].startswith(m.group(1) + '}')), len(lines))
            found[m.group(2)] = collections.Counter(filter(None, (key(ANONYMOUS.sub('', l)) for l in lines[i + 1:end])))
    return found


def stem(name): return re.sub(r'\d+$', '', name)


def places(lines):
    """where a text creates its anonymous classes: name -> (stem, the class and the method, how many of its kind stand before it there)"""
    found, seen, member, inside = {}, collections.Counter(), '', []
    for line in lines:
        m = re.match(r'(\s*)[^=(/]*\b(?:class|interface|enum|struct) (\w+)', line)
        if m and not m.group(2).startswith('Anonymous'): inside = [c for c in inside if c[0] < len(m.group(1))] + [(len(m.group(1)), m.group(2))]
        m = re.match(r'\s*(?:(?:public|protected|internal|private|static|virtual|override|sealed|abstract|readonly|async|unsafe) )+.*?(\w+)(?:\(| =|;)', line)
        if m and 'private sealed class Anonymous' not in line: member = m.group(1) if '(' in line.split(' = ')[0] else line.split(' = ')[0].split()[-1]
        for name in re.findall(r'\bnew (Anonymous\w+)', line):
            around = tuple(c[1] for c in inside if c[0] < len(line) - len(line.lstrip()))
            if name not in found: found[name] = (stem(name), around, member, seen[stem(name), around, member]); seen[stem(name), around, member] += 1
    return found


def rename(lines, like, avoid=()):
    """gives the anonymous classes of a text the names that the same ones have in another: those in the same method first"""
    mine, theirs, names = blocks(lines), blocks(like), {}
    at = {place: name for name, place in places(like).items()}
    for name, place in places(lines).items():
        if place in at: names[name] = at[place]
    pairs = []
    for i, (a, x) in enumerate(mine.items()):
        for j, (b, y) in enumerate(theirs.items()):
            if a not in names and b not in names.values() and (stem(a).lower() in stem(b).lower() or stem(b).lower() in stem(a).lower()):
                pairs.append((-sum((x & y).values()) / max(1, sum((x | y).values())), abs(i - j), a, b))
    for same, _, a, b in sorted(pairs):
        if a not in names and b not in names.values() and same < -0.5: names[a] = b
    taken = set(theirs) | set(avoid) | set(names.values())
    for a in mine:
        if a not in names:
            names[a] = next(n for n in [a] + [stem(a) + str(k) for k in range(1, 1000)] if n not in taken); taken.add(names[a])
    return [ANONYMOUS.sub(lambda m: names.get(m.group(), m.group()), l) for l in lines]


def tokens(line): return re.findall(r'\w+|"(?:\\.|[^"\\])*"|\s+|.', line)


def captured(base, new, ours):
    """an anonymous class that captures more, or less, than before: its head and the place that makes it, where ours may have an order of its own"""
    cut = re.compile(r'(.*\b(class|new) Anonymous\w+\()(.*?)(\)(?: : .*|;|\)+;?.*)?)$')
    found = [cut.match(l) for l in (base, new, ours)]
    if not all(found) or found[0].group(2) != found[1].group(2): return None
    def parts(text):
        out, depth = [''], 0
        for c in text:
            depth += (c in '(<[') - (c in ')>]')
            if c == ',' and depth == 0: out.append('')
            else: out[-1] += c
        return [p.strip() for p in out if p.strip()]
    lists = [parts(m.group(3)) for m in found]; name = (lambda p: p.split()[-1]) if found[0].group(2) == 'class' else (lambda p: p)
    if any(depth.count('(') != depth.count(')') for depth in (m.group(3) for m in found)) or found[0].group(4) != found[1].group(4): return None
    before, after = [name(p) for p in lists[0]], [name(p) for p in lists[1]]
    return found[2].group(1) + ', '.join([p for p in lists[2] if name(p) not in before or name(p) in after] + [p for p in lists[1] if name(p) not in before]) + found[2].group(4)


def merge_line(base, new, ours):
    """the change from base to new in a line of ours that is not quite base, or None"""
    if (changed := captured(base, new, ours)) and changed != ours: return changed
    b, n, o = tokens(base.strip()), tokens(new.strip()), tokens(ours.strip())
    where = {}
    for m in difflib.SequenceMatcher(None, b, o, autojunk=False).get_matching_blocks():
        for k in range(m.size): where[m.a + k] = m.b + k
    out, shift = list(o), 0
    for tag, i1, i2, j1, j2 in difflib.SequenceMatcher(None, b, n, autojunk=False).get_opcodes():
        if tag == 'equal': continue
        at = [where.get(k) for k in range(i1, i2)]
        if None in at or at != list(range(at[0], at[0] + len(at))) if at else where.get(i1 - 1) is None or where.get(i1, where[i1 - 1] + 1) != where[i1 - 1] + 1: return None
        start = at[0] if at else where[i1 - 1] + 1
        out[start + shift:start + shift + len(at)] = n[j1:j2]; shift += (j2 - j1) - len(at)
    merged = ours[:len(ours) - len(ours.lstrip())] + ''.join(out)
    balanced = all(merged.count(a) == merged.count(b) for a, b in ('()', '[]', '{}')) or ours.count('(') != ours.count(')')
    return None if re.search(r'\bLucene\.(\w+\.)*[a-z]', merged) or not balanced else merged


def logical(lines):
    """the lines with text as (first, last, text); an array written over several lines is one"""
    found, i = [], 0
    while i < len(lines):
        first, line = i, lines[i]
        if line.rstrip().endswith('[]') and i + 1 < len(lines) and lines[i + 1].strip() == '{':
            pad = line[:len(line) - len(line.lstrip())]
            i = next((k for k in range(i + 2, len(lines)) if lines[k].startswith(pad + '}')), i)
        if line.strip(): found.append((first, i, ' '.join([line] + [l.strip() for l in lines[first + 1:i + 1]])))
        i += 1
    return found


def alike(a, b):
    """how much two lines resemble each other, 0 to 1; giant lines, the tables of generated code, only when they are equal"""
    if a == b: return 1
    if max(len(a), len(b)) > 2000 or min(len(a), len(b)) * 3 < max(len(a), len(b)): return 0
    m = difflib.SequenceMatcher(None, a, b, autojunk=False)
    return m.ratio() if m.quick_ratio() > 0.55 else 0


def finer(change, base, new):
    """splits a replacement of a few lines by more or fewer into the lines that resemble each other and the rest"""
    tag, a, b, c, d = change
    if tag != 'replace' or b - a == d - c or (b - a) * (d - c) > 2000: return [change]
    best = max((alike(base[i], new[j]), -i, -j) for i in range(a, b) for j in range(c, d))
    if best[0] < 0.6: return [change]
    i, j = -best[1], -best[2]
    def rest(a, b, c, d): return [] if a == b and c == d else finer(('replace' if a < b and c < d else 'delete' if a < b else 'insert', a, b, c, d), base, new)
    return rest(a, i, c, j) + [('replace', i, i + 1, j, j + 1)] + rest(i + 1, b, j + 1, d)


def parameters(text):
    """[(type, name)] of a parameter list"""
    found, part, level = [], '', 0
    for c in text + ',':
        level += (c in '<([') - (c in '>)]')
        if c == ',' and level == 0:
            if part.strip(): found.append(tuple(part.strip().rsplit(' ', 1)))
            part = ''
        else: part += c
    return found


def recapture(lines, was, now):
    """gives an anonymous class of ours, which keeps what it captures in fields, the parameters it needs now"""
    head = re.compile(r'\s*private sealed class (Anonymous\w+)\((.*?)\) : ')
    a, b = head.match(was), head.match(now)
    if not (a and b): return False
    old, new, name = parameters(a.group(2)), parameters(b.group(2)), a.group(1)
    start = next((i for i, l in enumerate(lines) if re.search(rf'\bclass {name}\b', l)), None)
    if start is None or head.match(lines[start]): return False
    pad = lines[start][:depth(lines[start])]; end = next(i for i in range(start, len(lines)) if lines[i].startswith(pad + '}'))
    maker = next((i for i in range(start, end) if re.match(rf'\s*public {name}\(', lines[i])), None)
    gone, fresh = {n for _, n in old} - {n for _, n in new}, [(t, n) for t, n in new if n not in {m for _, m in old}]
    if maker is None:
        lines[end:end] = [''] + [f'{pad}    private readonly {t} {n};' for t, n in fresh] + [f'{pad}    public {name}({", ".join(f"{t} {n}" for t, n in fresh)})', pad + '    {'] + [f'{pad}        this.{n} = {n};' for _, n in fresh] + [pad + '    }']
        return True
    brace = next(i for i in range(maker, end) if lines[i].strip() == '{')
    if brace > maker + 1:  # a head over several lines, with a stray comment in it
        lines[maker:brace] = [' '.join([re.sub(r'\s*//.*', '', lines[maker])] + [re.sub(r'\s*//.*', '', l).strip() for l in lines[maker + 1:brace]])]; end -= brace - maker - 1
    m = re.match(rf'(\s*public {name}\()(.*?)(\)(?: : base\(.*\))?)$', lines[maker]); have = [p for p in parameters(m.group(2)) if p[1] not in gone]
    for t, n in fresh:
        order = [x for _, x in new]; before = next((x for x in reversed(order[:order.index(n)]) if x in [y for _, y in have]), None)
        have.insert([y for _, y in have].index(before) + 1 if before else 0, (t, n))
        at = next((i for i in range(maker, end) if before and re.match(rf'\s*this\.{re.escape(before)} = ', lines[i])), maker + 1); lines.insert(at + 1, f'{pad}        this.{n} = {n};')
        lines.insert(maker, f'{pad}    private readonly {t} {n};'); maker += 1; end += 2
    lines[maker] = m.group(1) + ', '.join(f'{t} {n}' for t, n in have) + m.group(3)
    for n in gone:
        for i in range(end, start, -1):
            if re.match(rf'\s*(private readonly \S.* {re.escape(n)};|this\.{re.escape(n)} = {re.escape(n)};)$', lines[i]): del lines[i]
    return True


def depth(line): return len(line) - len(line.lstrip())


def within(lines, at):
    """the classes around a place between two lines, the innermost last: name, line and depth of each"""
    around, depth, name = [], 0, None
    for i, l in enumerate(lines[:at]):
        code = re.sub(r'"(?:\\.|[^"\\])*"|\'(?:\\.|[^\'\\])\'|//.*', '', l)
        if m := re.search(r'\b(?:class|record|struct|interface) (\w+)', code): name = (m.group(1), i)
        for c in code:
            if c == '{':
                depth += 1
                if name: around.append((*name, depth)); name = None
            elif c == '}':
                if around and around[-1][2] == depth: around.pop()
                depth -= 1
    return around


def merge(ours, base, new):
    """puts the difference between base and new into ours; returns the lines, and what found no place"""
    sb, so, sn = logical(base), logical(ours), logical(new)
    kb, ko = [key(x[2]) for x in sb], [key(x[2]) for x in so]
    where = {}
    for tag, a, b, c, d in difflib.SequenceMatcher(None, kb, ko, autojunk=False).get_opcodes():
        if tag == 'equal': where.update(zip(range(a, b), range(c, d)))
        elif tag == 'replace':
            k = c
            for i in range(a, b):
                best = max(((alike(kb[i], ko[j]), -j) for j in range(k, min(d, k + 12))), default=(0, 0))
                if best[0] > 0.75: where[i] = -best[1]; k = where[i] + 1
    lines, left, done = list(ours), [], 0

    def exact(x): return x[2] if re.fullmatch(r'[\s{}();]*', x[2]) else x[2].strip()
    eb, en = [exact(x) for x in sb], [exact(x) for x in sn]
    changes = [part for change in difflib.SequenceMatcher(None, eb, en, autojunk=False).get_opcodes() for part in finer(change, eb, en)]
    for tag, a, b, c, d in changes:
        for i, j in zip(range(a, b), range(c, d)) if tag == 'equal' else ():
            deeper = depth(sn[j][2]) - depth(sb[i][2])
            for k in range(so[where[i]][0], so[where[i]][1] + 1) if deeper and i in where else ():
                if lines[k].strip(): lines[k] = ' ' * max(0, depth(lines[k]) + deeper) + lines[k].lstrip()
    bare = lambda l: re.sub(r'\s*(//.*|/\*.*?\*/)\s*$', '', l)
    for tag, a, b, c, d in reversed(changes):
        if tag == 'equal': continue
        old, text = [x[2] for x in sb[a:b]], new[sn[c][0]:sn[d - 1][1] + 1] if d > c else []
        at = [where.get(i) for i in range(a, b)]
        if len(old) == 1 and d - c == 1 and recapture(lines, old[0], sn[c][2]): done += 1; continue
        if at and None not in at and b - a == d - c and all(bare(sb[a + k][2]) == bare(sn[c + k][2]) and bare(so[at[k]][2]) == so[at[k]][2].rstrip() for k in range(b - a)): done += 1; continue  # a comment ours never had
        remark = lambda l: l.lstrip().startswith('//')
        code = [i for i in range(a, b) if not remark(sb[i][2])]; mine = [where.get(i) for i in code]
        if at and code and None not in mine and mine == sorted(mine) and at != list(range(at[0] or 0, (at[0] or 0) + len(at))) and all(remark(so[i][2]) for i in range(mine[0], mine[-1] + 1) if i not in mine) and all(key(bare(sb[i][2])) == key(bare(so[j][2])) for i, j in zip(code, mine)):
            # the same but for comments, which ours has in lines of their own
            lo, hi = mine[0], mine[-1]
            if lo and remark(so[lo - 1][2]) and so[lo - 1][2].strip().lstrip('/ ') in sb[code[0]][2] and '//' in sb[code[0]][2]: lo -= 1
            move = depth(so[mine[0]][2]) - depth(sb[code[0]][2])
            lines[so[lo][0]:so[hi][1] + 1] = [' ' * max(0, depth(l) + move) + l.strip() if l.strip() else '' for l in text]; done += 1; continue
        if at and not text:
            # what Java deletes goes, however we spelled it: the code lines decide, the comment and the attributes above them follow
            about = lambda l: l.lstrip().startswith(('//', '['))
            code = [i for i in range(a, b) if not about(sb[i][2])]; ours_too = [where[i] for i in code if i in where]
            if len(code) > 2 and len(ours_too) >= len(code) * 0.9 - 1 and ours_too == sorted(ours_too):
                lo, hi = ours_too[0], ours_too[-1]
                if sum(not about(so[i][2]) for i in range(lo, hi + 1)) - len(ours_too) <= 2 + len(code) // 10:
                    while about(sb[a][2]) and lo and about(so[lo - 1][2]): lo -= 1
                    lines[so[lo][0]:so[hi][1] + 1] = []; done += 1
                    if so[lo][0] and so[lo][0] < len(lines) and not lines[so[lo][0]].strip() and not lines[so[lo][0] - 1].strip(): del lines[so[lo][0]]
                    continue
        if at and (None in at or at != list(range(at[0], at[0] + len(at)))):
            near = next((where[i] for i in range(a, -1, -1) if i in where), None)
            left.append((so[near][0] + 1 if near is not None else 1, old, text, [x[2] for x in so[near:near + (b - a) + 2]] if near is not None else [])); continue
        if any(sb[i][2].strip() != so[where[i]][2].strip() for i in range(a, b)):
            merged = [merge_line(sb[a + k][2], sn[c + k][2], so[where[a + k]][2]) for k in range(b - a)] if b - a == d - c else [None]
            same = all(kb[i] == ko[where[i]] for i in range(a, b))
            nearly = min(difflib.SequenceMatcher(None, tokens(sb[i][2].strip()), tokens(so[where[i]][2].strip())).ratio() for i in range(a, b))
            if None in merged and not same and nearly < 0.7: left.append((so[at[0]][0] + 1, old, text, [x[2] for x in so[at[0]:at[-1] + 1]])); continue
            if None not in merged:
                for k in reversed(range(len(merged))): lines[so[at[k]][0]:so[at[k]][1] + 1] = [merged[k]]
                done += 1; continue
        if at: start, end = so[at[0]][0], so[at[-1]][1] + 1
        else:
            before, after = where.get(a - 1), where.get(a)
            if before is None and after is None: left.append((1, old, text, [])); continue
            start = end = so[before][1] + 1 if before is not None else so[after][0]
            member = r'\s*(///|\[|public|internal|protected|private)'  # one between two members is where it belongs
            if before is not None and after is not None and after != before + 1 and not (so[before][2].strip() == '}' and re.match(member, text[0]) and re.match(member, so[before + 1][2])): left.append((start, ['(put in after this line, but ours goes on differently)'], text[:3], [x[2] for x in so[before:before + 3]]))
            if c and sn[c][0] > sn[c - 1][1] + 1 and before is not None and so[before][2].strip() != '{': text = [''] + text
            if d < len(sn) and sn[d][0] > sn[d - 1][1] + 1 and start < len(lines) and lines[start].strip() and not text[-1].lstrip().startswith('///'): text = text + ['']
        # the depth of our lines, not the translator's
        ourself = so[at[0]] if at else so[before] if before is not None else so[after]
        like = sb[a] if at or before is None else sb[a - 1]
        move = depth(ourself[2]) - depth(like[2])
        leave, first = None, next((l for l in text if l.strip()), '')
        if not at and first and (inner := within(lines, start)):
            mine, theirs = [x[0] for x in inner], [x[0] for x in within(new, sn[c][0])]
            if re.match(member, first) and theirs and theirs[-1] in mine[:-1]: leave = inner[max(i for i, x in enumerate(mine) if x == theirs[-1]) + 1]
            elif mine[-1].startswith('Anonymous') and mine[-1] not in theirs: leave = inner[-1]
        if leave:
            # ours has a class of the member before, which Java has inside of it: the new member goes after it
            while leave in within(lines, start): start += 1
            end, move = start, depth(lines[leave[1]]) - depth(first)
            text = ([''] if text[0].strip() else []) + text + ([''] if start < len(lines) and lines[start].strip() not in ('', '}') and text[-1].strip() else [])
            while text[-1:] == [''] and start < len(lines) and lines[start].strip() in ('', '}'): text.pop()
        elif not at and re.match(r'\s*(///|\[|public|internal|protected|private)', first):
            # Java's class around it and ours should have the same base
            of = [next(iter(re.findall(r'(?:class|record) .*? : ([\w.]+)', some[w[-1][1]])), '').split('.')[-1] if (w := within(some, k)) else '' for some, k in ((new, sn[c][0]), (lines, start))]
            if of[0] != of[1]: left.append((start, [f'(Java has this in a {of[0] or "class of its own"}, here it went into a {of[1] or "class of its own"})'], text[:4], [x[2] for x in so[before:before + 3]] if before is not None else []))
        if not text and start and end < len(lines) and not lines[end].strip() and (not lines[start - 1].strip() or lines[start - 1].strip() == '{'): end += 1
        lines[start:end] = [' ' * max(0, depth(l) + move) + l.strip() if l.strip() else '' for l in text]
        done += 1
    had = {(l.strip(), n.strip()) for l, n in zip(ours, ours[1:])}
    for i in range(len(lines) - 2, 0, -1):  # no gap between a comment and what it describes
        if lines[i].strip() == '' and lines[i - 1].lstrip().startswith('///') and lines[i + 1].strip() and (lines[i - 1].strip(), '') not in had: del lines[i]
    return lines, left[::-1], done


def imports(before, after, lines, found):
    """adds the using lines for the classes the Java imports now; one for a nested class or a static member names the class around it"""
    def names(text): return set(re.findall(r'(?m)^import (?:static )?org\.apache\.lucene\.([\w.*]+);', text))
    if 'import static org.hamcrest.' in after and 'import static org.hamcrest.' not in before:
        for line in ('using static System.MatcherAssert.Matchers;', 'using static System.MatcherAssert;'):
            if line not in lines: lines.insert(max((i for i, l in enumerate(lines) if l.startswith('using ')), default=-1) + 1, line)
    for name in sorted(names(after) - names(before)):
        parts = name.split('.'); outer = next((i for i, part in enumerate(parts) if part[0].isupper()), None)
        if outer is None: continue
        folder, leaf, inner = parts[outer - 1] if outer else 'lucene', parts[outer], parts[outer + 1:-1]
        for (_, f, n), paths in found.items():
            if (f, n) == (folder.lower(), leaf.lower()):
                space = next((l[10:-1] for l in open(paths[0], encoding='utf-8-sig').read().replace('\r\n', '\n').split('\n') if l.startswith('namespace ') and l.endswith(';')), None)
                line = f'using static {".".join([space or "", leaf, *inner])};' if outer < len(parts) - 1 else f'using {space};'
                if space and line not in lines and f'namespace {space};' not in lines or space and line.startswith('using static') and line not in lines:
                    at = max((i for i, l in enumerate(lines) if re.match(r'using (static )?Lucene\.[\w.]+;', l)), default=-1)
                    lines.insert(at + 1, line)
                    if line.startswith('using static') and f'using {space};' not in lines and f'namespace {space};' not in lines: lines.insert(at + 1, f'using {space};')  # its extension methods
                break


def spelled(lines, ours):
    """names of types as our file spells them: where it always writes Lucene.Util.LongValues, so do the new lines"""
    code = '\n'.join(l for l in ours if not l.lstrip().startswith(('//', 'using ', 'namespace ')))
    full = {}
    for m in re.finditer(r'(?<![\w.])((?:Lucene|System)(?:\.\w+)*\.)([A-Z]\w*)\b(?!\.[A-Z]\w*\.)', code): full.setdefault(m.group(2), m.group(1))
    full = {n: f for n, f in full.items() if not re.search(rf'(?<![\w.]){n}\b(?!\s*[;,)=(])', code)}
    if not full: return lines
    any = '|'.join(full)
    names = re.compile(rf'"(?:\\.|[^"\\])*"|(?<![\w."])(?:(?<=new )({any})\b(?=[\s.<>(),\[])|({any})\b(?=[\s.<>),\[]))')  # a method may have the name of a type
    return [l if l.lstrip().startswith('//') else names.sub(lambda m: full[n] + n if (n := m.group(1) or m.group(2)) else m.group(), l) for l in lines]


def translate(java):
    return java2cs.translate(java, level=0).rstrip('\n').split('\n')


def main(java, commit, *parts):
    found = twins()
    known = set(re.findall(r'\binterface (\w+)', git('.', 'grep', '-hoE', r'\binterface \w+', '--', '*.cs')))
    java2cs.existing.update(known)
    start, commit = commit.split('..') if '..' in commit else (commit + '^', commit)  # a..b: what came of several commits
    declared = git('.', 'grep', '-hoE', r'\b(class|interface) \w+<?', '--', '*.cs').split('\n')
    java2cs.plain.update({l.split()[1] for l in declared if l and not l.endswith('<')} & {l.split()[1][:-1] for l in declared if l.endswith('<')})
    fresh = {}
    def finish():  # the using lines of the new files, once all of them are there
        for target, text in fresh.items():
            lines = open(target, encoding='utf-8').read().split('\n'); imports('', text, lines, found); open(target, 'w', encoding='utf-8', newline='\n').write('\n'.join(lines))
        fresh.clear()
    for line in sorted(git(java, 'diff', '--name-status', '-M', start, commit).splitlines(), key=lambda l: l[0] != 'A'):
        if line[0] != 'A' and fresh: finish()
        status, old, *more = line.split('\t'); path = more[0] if more else old
        if not path.endswith('.java') or parts and not any(p in path for p in parts): continue
        if project(path) is None or path.endswith(('/module-info.java', '/package-info.java')): print(f'--   not ported here: {path}'); continue
        name = (project(old), old.split('/')[-2].lower(), old.split('/')[-1][:-5].lower())
        if status == 'D': print(f'{path}\n     deleted in Java; ours: {found[name]}'); continue
        text = git(java, 'show', f'{commit}:{path}')
        java2cs.interfaces.clear(); java2cs.interfaces.update(known - set(re.findall(r'\bclass (\w+)', text)) | set(re.findall(r'\binterface (\w+)', text)))
        try: after = translate(text)
        except Exception as e: print(f'{path}\n     cannot be translated: {e!r}'[:300]); continue
        if status == 'A':
            target, space, sibling = home(path, found)
            text = open(sibling, encoding='utf-8-sig').read().replace('\r\n', '\n')
            head = text[:re.search(r'(?m)^namespace ', text).start()] + f'namespace {space};\n\n'
            pathlib.Path(target).parent.mkdir(parents=True, exist_ok=True)
            open(target, 'w', encoding='utf-8', newline='\n').write(head + '\n'.join(after) + '\n'); print(f'{target}\n     new, {len(after)} lines')
            fresh[target] = git(java, 'show', f'{commit}:{path}'); found.setdefault(name, []).append(target); continue
        if not found[name]: print(f'--   not here: {path}'); continue
        for target in found[name]:
            raw = open(target, 'rb').read().decode('utf-8'); mark = '\ufeff' if raw.startswith('\ufeff') else ''; crlf = '\r\n' in raw
            ours = raw.removeprefix('\ufeff').replace('\r\n', '\n').split('\n')
            base = rename(spelled(translate(git(java, 'show', f'{start}:{old}')), ours), ours)
            new = rename(spelled(after, ours), base, blocks(ours))
            lines, left, done = merge(ours, base, new)
            imports(git(java, 'show', f'{start}:{old}'), git(java, 'show', f'{commit}:{path}'), lines, found)
            open(target, 'wb').write((mark + ('\r\n' if crlf else '\n').join(lines)).encode('utf-8'))
            words = [x for x in left if all(l.lstrip().startswith(('//', '(')) for l in [*x[1], *x[2]])]; left = [x for x in left if x not in words]
            print(f'{target}\n     {done} changes in, {len(left)} by hand' + (f', {len(words)} in comments that ours does not have' if words else ''))
            left += [x for x in words if x[3] and x[3][0].lstrip().startswith('//')]
            for at, was, now, mine in left:
                print(f'     line {at}', *(f'        {mark} {l.strip()}' for mark, some in (('-', was), ('+', now), ('=', mine)) for l in [*some[:14], *([f'.. {len(some) - 14} more'] if len(some) > 14 else [])]), sep='\n')
    finish()


if __name__ == '__main__':
    sys.stdout.reconfigure(encoding='utf-8')
    if len(sys.argv) < 3: sys.exit(__doc__)
    main(*sys.argv[1:])
