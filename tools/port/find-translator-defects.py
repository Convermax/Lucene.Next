"""List places where the Java-to-C# translation is known to change behaviour silently.

usage: python tools/port/find-translator-defects.py <java tree> <C# checkout>

The Java tree is an extract of the commit the C# mirrors (docs/workspace.md).
"""
import collections
import pathlib
import re
import sys

MODULES = {
    'core': 'Lucene', 'codecs': 'Lucene.Codecs', 'misc': 'Lucene.Misc', 'queries': 'Lucene.Queries',
    'queryparser': 'Lucene.QueryParser', 'analysis/common': 'Lucene.Analysis', 'test-framework': 'Lucene.TestFramework',
}
JUMP = re.compile(r'\b(?:break|continue)\s+([A-Za-z_]\w*)\s*;')
INITIALIZER = re.compile(r'^[ \t]+(?:private )?(Anonymous\w+)\(\)\r?\n[ \t]+\{\r?\n(?=[ \t]+[^\s}])', re.M)
CONSTRUCTOR = r'(?:public|internal) %s\([^)]+\)[^{]*'
ERROR = re.compile(r'catch \((?:final )?Error \w+\)|\binstanceof Error\b')
THROWN = re.compile(r'\bnew (?:[\w.]+\.)?(\w+(?:Exception|Error))\s*\(')
CAUGHT = re.compile(r'catch \((?:[\w.]+\.)?(\w+(?:Exception|Error))\b')
OWN = re.compile(r'class (\w+(?:Exception|Error))\s*:\s*(?:[\w.]+\.)?(\w+)')
HARMLESS = {'CloneNotSupportedException', 'SecurityException', 'ReflectiveOperationException',
            'PatternSyntaxException', 'UnknownHostException', 'UnsupportedEncodingException'}
RETHROW = re.compile(r'catch \([\w.]+ (\w+)\)\s*\{(?:(?!catch|\bfinally\b)[\s\S]){0,400}?\bthrow \1;')


def main(java, checkout):
    java, checkout = pathlib.Path(java), pathlib.Path(checkout)
    found = collections.defaultdict(list)
    for module, project in MODULES.items():
        sources = collections.defaultdict(list)
        for path in (checkout / project).rglob('*.cs'):
            if not {'obj', 'bin'} & set(path.parts):
                sources[path.parent.name.lower(), path.stem.lower()].append(path)
                text = path.read_text(encoding='utf-8-sig')
                for match in INITIALIZER.finditer(text):
                    name = match.group(1)
                    others = re.findall(CONSTRUCTOR % re.escape(name), text)
                    if others and not any(re.search(r':\s*this\(\)', other) for other in others):
                        found['initializer block never runs'].append((path, text.count('\n', 0, match.start()) + 1, name))
                for match in RETHROW.finditer(text):
                    line = text.count('\n', 0, match.end()) + 1
                    found['rethrow loses the stack trace'].append((path, line, f'throw {match.group(1)};'))
        for path in (java / 'lucene' / module / 'src/java').rglob('*.java'):
            code = re.sub(r'/\*[\s\S]*?\*/|//.*', '', path.read_text(encoding='utf-8'))
            jumps = JUMP.findall(code)
            errors = len(ERROR.findall(code))
            for twin in sources.get((path.parent.name.lower(), path.stem.lower()), []) if errors else []:
                bad = twin.read_text(encoding='utf-8-sig').count('IsBad()')
                if bad < errors:
                    found['an Error is caught as any exception'].append((twin, 0, f'Java has {errors}, C# has {bad} IsBad'))
            for twin in sources.get((path.parent.name.lower(), path.stem.lower()), []) if jumps else []:
                gotos = len(re.findall(r'\bgoto (?!case|default)\w+', twin.read_text(encoding='utf-8-sig')))
                if gotos < len(jumps):
                    found['labeled jump became a plain jump'].append((twin, 0, f'Java has {len(jumps)}, C# has {gotos} goto'))
    found['a stand-in is caught that nothing throws'] = never_thrown(checkout)
    for kind, places in found.items():
        print(f'== {kind}: {len(places)}')
        for path, line, note in sorted(places):
            print(f'{path.relative_to(checkout).as_posix()}:{line} {note}')



def never_thrown(checkout):
    texts = {}
    for project in ['Lucene.Support', *MODULES.values()]:
        for path in (checkout / project).rglob('*.cs'):
            if not {'obj', 'bin'} & set(path.parts):
                texts[path] = re.sub(r'//.*', '', path.read_text(encoding='utf-8-sig'))
    parents = {name: parent for text in texts.values() for name, parent in OWN.findall(text)}
    live = set()
    for text in texts.values():
        for name in THROWN.findall(text):
            while name in parents and name not in live:
                live.add(name)
                name = parents[name]
    return [(path, text.count('\n', 0, match.start()) + 1, match.group(1))
            for path, text in texts.items() for match in CAUGHT.finditer(text)
            if match.group(1) in parents and match.group(1) not in live | HARMLESS]


main(*sys.argv[1:3])
