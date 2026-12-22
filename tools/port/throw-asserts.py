"""Turn translated Java asserts into exceptions: `Trace.Fail(msg)` / `Debug.Fail(msg)` -> `throw new InvalidOperationException(msg)`.

usage: python tools/port/throw-asserts.py <folder or file>...
"""
import pathlib
import re
import sys

CALL = re.compile(r'(?<![\w.])(?:System\.Diagnostics\.)?(?:Trace|Debug)\.Fail\(')


def rewrite(text):
    out, start, count = [], 0, 0
    for match in CALL.finditer(text):
        i, depth, quote = match.end(), 1, None
        while depth:
            c = text[i]
            if quote:
                if c == '\\':
                    i += 1
                elif c == quote:
                    quote = None
            elif c in '"\'':
                quote = c
            elif c in '([{':
                depth += 1
            elif c in ')]}':
                depth -= 1
            i += 1
        argument = text[match.end():i - 1].strip()
        out += [text[start:match.start()], f'throw new InvalidOperationException({argument})']
        start, count = i, count + 1
    return ''.join(out) + text[start:], count


total = files = 0
for root in map(pathlib.Path, sys.argv[1:]):
    for path in [root] if root.is_file() else root.rglob('*.cs'):
        if {'obj', 'bin'} & set(path.parts):
            continue
        raw = path.read_bytes().decode('utf-8')
        text, count = rewrite(raw)
        if count:
            path.write_bytes(text.encode('utf-8'))
            total, files = total + count, files + 1
print(f'{total} asserts in {files} files')
