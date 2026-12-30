"""provision-dotnet-runtime.ps1 against a loopback server that resets, stalls, ends short and answers wrong, with stand-ins for `dotnet` and
Microsoft's installer."""
import ctypes
import errno
import os
import re
import shutil
import socket
import struct
import subprocess
import sys
import tempfile
import threading
import unittest
from pathlib import Path

from workflow_fixtures import ROOT

WINDOWS = sys.platform == "win32"
SCRIPT = ROOT / ".github/workflows/provision-dotnet-runtime.ps1"
TRIES = 4
# The system's own words for a reset connection, which the reason has to carry.
RESET = (ctypes.FormatError(10054) if WINDOWS else os.strerror(errno.ECONNRESET)).strip(" .\r\n")
# Like the real one: it takes a folder that is there for a whole runtime, and one that fails has already copied a part.
INSTALLER = {False: """#!/usr/bin/env bash
echo run >> "$STAND/runs"
runtime="$6/shared/Microsoft.NETCore.App/$4" host="$6/host/fxr/$4"
if [ -d "$runtime" ]; then echo "already installed"; exit 0; fi
mkdir -p "$runtime"
[ -d "$host" ] || { mkdir -p "$host"; echo PART > "$host/state"; }
echo PART > "$runtime/state"
""", True: """param($Runtime, $Version, $InstallDir, [switch]$NoPath, [switch]$SkipNonVersionedFiles)
Add-Content "$env:STAND/runs" run
$runtime = "$InstallDir/shared/Microsoft.NETCore.App/$Version"; $fxr = "$InstallDir/host/fxr/$Version"
if (Test-Path $runtime) { return }
New-Item -ItemType Directory $runtime | Out-Null
if (-not (Test-Path $fxr)) { New-Item -ItemType Directory $fxr | Out-Null; Set-Content "$fxr/state" PART }
Set-Content "$runtime/state" PART
"""}[WINDOWS]
HALF = INSTALLER.replace("PART", "half") + ("throw 'the archive ended early'\n" if WINDOWS else "exit 1\n")
WHOLE = INSTALLER.replace("PART", "whole")
# A runtime that cannot be removed: Windows keeps an open file, Linux and macOS a folder nobody may write to.
STUCK = INSTALLER.replace("PART", "half") + ("""$script:open = [IO.File]::Open("$runtime/open", 'Create', 'Write', 'None')
throw 'the archive ended early'
""" if WINDOWS else 'chmod 555 "$runtime"\nexit 1\n')
DOTNET = {False: """#!/bin/sh
[ "$1" = --version ] && echo 10.0.303
if [ "$1" = --list-runtimes ] && [ -d "$DOTNET_ROOT/shared/Microsoft.NETCore.App/10.0.16" ]; then echo "Microsoft.NETCore.App 10.0.16 [here]"; fi
exit 0
""", True: """@echo off
if "%1"=="--version" echo 10.0.303
if "%1"=="--list-runtimes" if exist "%DOTNET_ROOT%\\shared\\Microsoft.NETCore.App\\10.0.16" echo Microsoft.NETCore.App 10.0.16 [here]
exit /b 0
"""}[WINDOWS]


class Server:
    """Answers one request after the other on loopback, each with the next of its methods in `answers`; the last one repeats."""

    def __init__(self, answers):
        self.answers, self.asked, self.held, self.ending = answers, [], [], False
        self.listener = socket.create_server(("127.0.0.1", 0))
        self.address = f"http://127.0.0.1:{self.listener.getsockname()[1]}/v1"
        self.thread = threading.Thread(target=self.serve, daemon=True)

    def __enter__(self):
        self.thread.start()
        return self

    def __exit__(self, *_):
        # Closing the listener does not wake a thread that waits in accept() on Linux; one more connection does, everywhere.
        self.ending = True
        socket.create_connection(self.listener.getsockname()).close()
        self.thread.join(5)
        for connection in (self.listener, *self.held):
            connection.close()
        if self.thread.is_alive():
            raise AssertionError("the server's thread did not end")

    def serve(self):
        while True:
            connection, _ = self.listener.accept()
            if self.ending:
                connection.close()
                return
            request = b""
            while b"\r\n\r\n" not in request and (more := connection.recv(4096)):
                request += more
            answer = self.answers[min(len(self.asked), len(self.answers) - 1)]
            self.asked.append(request.split(b" ")[1].decode())
            answer(self, connection)

    @staticmethod
    def send(connection, body, status="200 OK", length=None):
        head = f"HTTP/1.1 {status}\r\nConnection: close\r\n" + ("" if length is False else f"Content-Length: {length or len(body)}\r\n")
        connection.sendall(head.encode() + b"\r\n" + body.encode())

    def whole(self, connection):
        self.send(connection, WHOLE)
        connection.close()

    def half(self, connection):
        self.send(connection, HALF)
        connection.close()

    def stuck(self, connection):
        self.send(connection, STUCK)
        connection.close()

    def reset(self, connection):
        connection.setsockopt(socket.SOL_SOCKET, socket.SO_LINGER, struct.pack("hh" if WINDOWS else "ii", 1, 0))
        connection.close()

    def reset_midway(self, connection):
        self.send(connection, WHOLE[:60], length=len(WHOLE))
        self.reset(connection)

    def silent(self, connection):
        self.held.append(connection)

    def stall(self, connection):
        self.send(connection, WHOLE[:60], length=len(WHOLE))
        self.held.append(connection)

    def short(self, connection):
        self.send(connection, WHOLE[:60], length=len(WHOLE))
        connection.close()

    def error(self, connection):
        self.send(connection, "busy", status="503 Service Unavailable")
        connection.close()

    def page(self, connection):
        self.send(connection, "<!DOCTYPE html>\n<html><body>(Sign in)</body></html>\n")
        connection.close()

    def nothing(self, connection):
        self.send(connection, "# cut\n", length=False)
        connection.close()


@unittest.skipIf(not shutil.which("pwsh") and "GITHUB_ACTIONS" not in os.environ, "pwsh is not on PATH")
class ProvisionDotnetTests(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.stand = Path(folder.name)
        self.root = self.stand / "dotnet"
        for path in (self.stand / "bin", self.stand / "temp", self.root):
            path.mkdir()
        tool = self.stand / "bin" / ("dotnet.cmd" if WINDOWS else "dotnet")
        tool.write_text(DOTNET, encoding="utf-8")
        tool.chmod(0o755)

    def provision(self, *answers):
        environment = {**os.environ, "STAND": str(self.stand), "DOTNET_ROOT": str(self.root), "RUNNER_TEMP": str(self.stand / "temp"),
                       "PATH": f"{self.stand / 'bin'}{os.pathsep}{os.environ['PATH']}", "NO_COLOR": "1"}
        with Server(answers) as server:
            # As a workflow step runs it.
            command = f". '{SCRIPT}' -Source '{server.address}' -Pauses 0,0,0 -Patience 2"
            run = subprocess.run(["pwsh", "-NoProfile", "-NonInteractive", "-command", command], env=environment, capture_output=True,
                                 text=True, encoding="utf-8", errors="replace", timeout=120, check=False)
        self.asked, self.address = server.asked, f"{server.address}/dotnet-install.{'ps1' if WINDOWS else 'sh'}"
        # PowerShell wraps an error at the width of its console, with a bar before each line.
        self.said = re.sub(r"[\s|]+", " ", re.sub(r"\x1b\[[0-9;]*m", "", run.stdout + run.stderr))
        return run.returncode

    def installed(self):
        states = [self.root / "shared/Microsoft.NETCore.App/10.0.16/state", self.root / "host/fxr/10.0.16/state"]
        return [state.read_text(encoding="utf-8").strip() if state.exists() else None for state in states]

    def test_a_download_that_fails_is_tried_again(self):
        """Job: trap: DYD-5171, one reset connection to dot.net failed a release check, with no second try."""
        for fault in (Server.reset, Server.reset_midway, Server.silent, Server.stall, Server.short, Server.error, Server.page, Server.half):
            with self.subTest(fault=fault.__name__):
                shutil.rmtree(self.root)
                self.root.mkdir()
                self.assertEqual(0, self.provision(fault, fault, Server.whole), self.said)
                self.assertEqual(["whole", "whole"], self.installed())
                self.assertEqual(3, len(self.asked))
                self.assertIn(f"Try 2 to install the .NET runtime from {self.address} failed in the ", self.said)

    def test_a_download_that_keeps_failing_fails_with_its_address_and_reason(self):
        """Job: contract: DYD-5171, after the last try the step fails, names the address and the reason, and leaves no part of a runtime."""
        for fault, step, reason in ((Server.reset, "download", re.escape(RESET)), (Server.silent, "download", "(?i:time|cancel)"),
                                    (Server.stall, "download", "(?i:time|cancel)"), (Server.short, "download", "(?i:ended|premature)"),
                                    (Server.error, "download", "503"), (Server.page, "install", r"\w+"),
                                    (Server.half, "install", "exit code 1|the archive ended early")):
            with self.subTest(fault=fault.__name__):
                self.assertEqual(1, self.provision(fault), self.said)
                self.assertEqual(TRIES, len(self.asked))
                self.assertRegex(self.said, f"did not install from {re.escape(self.address)}. Try {TRIES} was the last and failed in the {step}: .*({reason})")
                self.assertEqual([None, None], self.installed())

    def test_a_part_that_cannot_be_removed_ends_the_tries_and_hides_nothing(self):
        """Job: trap: DYD-5177, the error of removing a half runtime took the place of the one that says why the install failed."""
        self.assertEqual(1, self.provision(Server.stuck, Server.whole), self.said)
        self.assertEqual(1, len(self.asked))
        self.assertRegex(self.said, f"did not install from {re.escape(self.address)}. Try 1 was the last and failed in the install: "
                                    r".*(exit code 1|the archive ended early).* What it left could not be removed: \w+")

    def test_an_installer_that_is_cut_off_unseen_still_fails(self):
        """Job: edge: DYD-5171, an answer without a length can end early and look whole; the runtime is then missing, and that is an error."""
        self.assertEqual(1, self.provision(Server.nothing), self.said)
        self.assertIn("Expected Microsoft.NETCore.App 10.0.16 in the selected .NET installation.", self.said)

    def test_a_runtime_that_was_there_stays(self):
        """Job: edge: DYD-5171, a failed try takes away only what it added."""
        there = self.root / "host/fxr/10.0.16"
        there.mkdir(parents=True)
        (there / "state").write_text("before", encoding="utf-8")
        self.assertEqual(0, self.provision(Server.half, Server.whole), self.said)
        self.assertEqual(["whole", "before"], self.installed())


if __name__ == "__main__":
    unittest.main()
