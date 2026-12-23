"""Show where a hanging process waits: the stack of each thread that runs our code.

usage: python tools/port/stacks.py <process id>

Needs dotnet-dump: dotnet tool install -g dotnet-dump
"""
import pathlib
import re
import subprocess
import sys
import tempfile

OURS = re.compile(r'\b(?:Lucene|J2N|Special)\.')


def main(process):
    with tempfile.TemporaryDirectory() as folder:
        dump = pathlib.Path(folder, 'hang.dmp')
        subprocess.run(['dotnet-dump', 'collect', '-p', process, '--type', 'Heap', '-o', str(dump)], check=True, stdout=subprocess.DEVNULL)
        text = subprocess.run(['dotnet-dump', 'analyze', str(dump), '-c', 'clrstack -all', '-c', 'exit'],
                              check=True, capture_output=True, encoding='utf-8', errors='replace').stdout
    for thread in text.split('OS Thread Id: ')[1:]:
        name, _, *frames = thread.split('\n')
        frames = [re.sub(r'^\S+\s+\S+\s+', '', frame).strip() for frame in frames if frame.strip()]
        frames = [re.sub(r' \[.*?([^\\/]+\.cs) @ (\d+)\]', r'  \1:\2', frame) for frame in frames if not frame.startswith('[')]
        if any(OURS.search(frame) for frame in frames):
            print(f'thread {name.strip()}')
            print('\n'.join(f'    {frame}' for frame in frames[:25]))


main(sys.argv[1])
