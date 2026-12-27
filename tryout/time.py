"""DYD-4871, throwaway. Interleaved medians of a Read and a `git status --short` through two dydos."""
import json
import os
import random
import shutil
import statistics
import subprocess
import sys
import time

programs = {name: shutil.which(os.path.abspath(path)) for name, path in zip(("3.6.0", "new"), sys.argv[1:])}
calls = {"Read": ("Read", {"file_path": os.path.abspath("README.md")}), "git status": ("Bash", {"command": "git status --short"})}
rows = [(p, c) for p in programs for c in calls]
kept = {row: [] for row in rows}
for number in range(17):
    random.shuffle(rows)
    for row in rows:
        tool, given = calls[row[1]]
        data = json.dumps({"session_id": "s", "cwd": os.getcwd(), "hook_event_name": "PreToolUse", "tool_name": tool, "tool_input": given}).encode()
        start = time.perf_counter()
        subprocess.run([programs[row[0]], "guard"], input=data, capture_output=True, check=True)
        if number > 1:
            kept[row].append((time.perf_counter() - start) * 1000)
for (program, call), walls in sorted(kept.items(), key=lambda x: x[0][::-1]):
    print(f"{call:<11} {program:<6} median {statistics.median(walls):6.1f} ms  min {min(walls):6.1f}")
