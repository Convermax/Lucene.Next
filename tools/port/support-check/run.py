#!/usr/bin/env python3
"""Compare Lucene.Support stand-ins against JDK 21."""

import os
import re
import subprocess
import sys
import time
from pathlib import Path

HERE = Path(__file__).resolve().parent
JAVA_DIR = HERE / "java"
JAVA_OUT = HERE / "obj" / "java-cls"
CSPROJ = HERE / "support-check.csproj"
DLL = HERE / "bin" / "Release" / "net11.0" / "support-check.dll"

ALL_GROUPS = ["group1", "group2", "group3", "group4", "group5", "group6"]
DONE_RE = re.compile(r"^DONE (\S+) calls=(\d+)$")


def run_checked(cmd, env=None):
    res = subprocess.run(cmd, env=env, capture_output=True, text=True, encoding="utf-8", errors="replace")
    if res.returncode != 0:
        if res.stdout:
            sys.stdout.write(res.stdout)
        if res.stderr:
            sys.stderr.write(res.stderr)
        sys.exit(res.returncode)
    return res.stdout


def build_all():
    JAVA_OUT.mkdir(parents=True, exist_ok=True)
    for old in JAVA_OUT.glob("*.class"):
        old.unlink()
    java_files = sorted(str(p) for p in JAVA_DIR.glob("*.java"))
    t0 = time.perf_counter()
    run_checked(["javac", "--release", "21", "-encoding", "UTF-8", "-d", str(JAVA_OUT), *java_files])
    t_java = (time.perf_counter() - t0) * 1000.0

    env = os.environ.copy()
    env["MSBUILDDISABLENODEREUSE"] = "1"
    env["DOTNET_CLI_USE_MSBUILD_SERVER"] = "0"
    t0 = time.perf_counter()
    run_checked(["dotnet", "build", str(CSPROJ), "-c", "Release", "--nologo", "-v", "q"], env=env)
    t_cs = (time.perf_counter() - t0) * 1000.0
    print(f"build: javac={t_java:.0f}ms dotnet={t_cs:.0f}ms")


def parse_sections(lines):
    sections = []
    cur_name = None
    cur_lines = []
    for line in lines:
        if line.startswith("SECTION "):
            cur_name = line[len("SECTION "):]
            cur_lines = []
        elif cur_name is not None:
            m = DONE_RE.match(line)
            if m and m.group(1) == cur_name:
                sections.append((cur_name, int(m.group(2)), cur_lines))
                cur_name = None
                cur_lines = []
            else:
                cur_lines.append(line)
        else:
            sections.append(("<root>", 0, [line]))
    if cur_name is not None:
        sections.append((cur_name, -1, cur_lines))
    return sections


def compare_group(group):
    t0 = time.perf_counter()
    java_out = run_checked(["java", "-Dfile.encoding=UTF-8", "-Dstdout.encoding=UTF-8", "-Duser.language=en", "-Duser.country=US", "-cp", str(JAVA_OUT), "Main", group])
    java_ms = (time.perf_counter() - t0) * 1000.0

    t0 = time.perf_counter()
    cs_out = run_checked(["dotnet", str(DLL), group])
    cs_ms = (time.perf_counter() - t0) * 1000.0

    j_lines = java_out.replace("\r\n", "\n").splitlines()
    c_lines = cs_out.replace("\r\n", "\n").splitlines()

    j_secs = parse_sections(j_lines)
    c_secs = parse_sections(c_lines)

    j_map = {name: (calls, body) for name, calls, body in j_secs}
    c_map = {name: (calls, body) for name, calls, body in c_secs}

    order = [name for name, _, _ in j_secs] + [name for name, _, _ in c_secs if name not in j_map]
    total_calls = 0
    diffs = []
    print(f"\n=== {group} (java={java_ms:.0f}ms, csharp={cs_ms:.0f}ms) ===")
    for name in order:
        if name not in j_map or name not in c_map:
            diffs.append(f"[{name}] missing in {'java' if name not in j_map else 'csharp'}")
            print(f"  {name:34s} MISSING")
            continue
        jc, jb = j_map[name]
        cc, cb = c_map[name]
        total_calls += jc
        sec_diffs = 0
        max_len = max(len(jb), len(cb))
        for i in range(max_len):
            jl = jb[i] if i < len(jb) else "<EOF>"
            cl = cb[i] if i < len(cb) else "<EOF>"
            if jl != cl:
                sec_diffs += 1
                if len(diffs) < 80:
                    diffs.append(f"[{name}:{i}] java={jl!r}  cs={cl!r}")
        if jc != cc:
            sec_diffs += 1
            if len(diffs) < 80:
                diffs.append(f"[{name}] calls java={jc} cs={cc}")
        status = "OK" if sec_diffs == 0 else f"DIFF ({sec_diffs})"
        print(f"  {name:34s} calls={jc:8d}  {status}")

    print(f"  TOTAL {group:28s} calls={total_calls:8d}  java={java_ms:.0f}ms  cs={cs_ms:.0f}ms")
    return diffs, java_ms + cs_ms


def main():
    groups = sys.argv[1:] if len(sys.argv) > 1 else ALL_GROUPS
    build_all()
    all_diffs = []
    total_run_ms = 0.0
    for g in groups:
        diffs, run_ms = compare_group(g)
        all_diffs.extend(diffs)
        total_run_ms += run_ms

    print(f"\ntotal run time: {total_run_ms / 1000.0:.2f}s")
    if all_diffs:
        print(f"\nMISMATCHES ({len(all_diffs)} shown):")
        for d in all_diffs:
            print("  " + d)
        sys.exit(1)
    print("ALL OK")


if __name__ == "__main__":
    main()
