"""Inert ownership checks for the Linux facade fixture."""
import errno
from io import BytesIO
import os
from pathlib import Path
import selectors
import signal
import subprocess
import sys
import unittest
from unittest.mock import patch

from facade_fixture import FacadeRepository


@unittest.skipUnless(sys.platform == "linux", "facade launches require Linux")
class FacadeOwnershipTests(unittest.TestCase):
    def setUp(self):
        self.enterContext(patch.object(subprocess, "run"))
        self.launch = self.enterContext(patch.object(subprocess, "Popen", side_effect=AssertionError("launch")))
        self.send = self.enterContext(patch.object(signal, "pidfd_send_signal"))
        for name in ("kill", "killpg"):
            self.enterContext(patch.object(os, name, side_effect=AssertionError("numeric signal")))
        self.reader, self.writer = os.pipe()
        self.addCleanup(os.close, self.reader)
        self.addCleanup(os.close, self.writer)
        self.handles = {}

        def pin(pid):
            self.handles[pid] = os.dup(self.reader)
            return self.handles[pid]

        self.enterContext(patch.object(os, "pidfd_open", pin))
        self.facade = FacadeRepository(self)
        self.marker = b"CHILD_SCRATCH=" + os.fsencode(self.facade.scratch) + b"\0"

    def test_unavailable_ownership_reads_prevent_launch(self):
        """Job: trap: DYD-3660, a working pidfd alone cannot establish access to ownership markers"""
        for error in (PermissionError, FileNotFoundError):
            with self.subTest(error=error), patch.object(Path, "open", side_effect=error("private input")):
                with self.assertRaises(OSError) as caught:
                    self.facade.run("all", wait=False)
                self.assertNotIn("private input", str(caught.exception))
                self.launch.assert_not_called()

    def test_a_later_read_denial_stops_launch_even_when_open_succeeds(self):
        """Job: trap: DYD-3660, access to ownership data can fail at read even after a previous successful check"""
        with patch.object(Path, "open", return_value=BytesIO(b"available")):
            with self.assertRaisesRegex(AssertionError, "launch"):
                self.facade.run("--help")
        self.launch.assert_called_once()
        self.launch.reset_mock()
        with patch.object(Path, "open") as opened:
            opened.return_value.__enter__.return_value.read.side_effect = PermissionError("private input")
            with self.assertRaises(OSError) as caught:
                self.facade.run("all", wait=False)
            self.assertNotIn("private input", str(caught.exception))
            self.launch.assert_not_called()

    def cleanup_pair(self, observations):
        candidate, verified = sys.maxsize, sys.maxsize - 1
        os.write(self.writer, b"x")
        self.send.reset_mock()
        self.handles.clear()

        def observe(path, *args, **kwargs):
            if path == Path(f"/proc/{verified}/environ"):
                return BytesIO(self.marker)
            self.assertEqual(Path(f"/proc/{candidate}/environ"), path)
            value = next(observations)
            if isinstance(value, OSError):
                raise value
            return BytesIO(value)

        with patch.object(os, "listdir", return_value=[str(candidate), str(verified)]), patch.object(Path, "open", observe):
            try:
                self.facade.end_owned()
            finally:
                self.assertIn(verified, self.handles)
                self.send.assert_called_once_with(self.handles[verified], signal.SIGKILL)

    def test_failed_ownership_read_is_reported_after_verified_cleanup(self):
        """Job: trap: DYD-3660, an unreadable registered member was silently dropped before or after pinning"""
        for prefix in ([], [self.marker]):
            for failure in (PermissionError(errno.EACCES, "private input"), OSError(errno.EIO, "private input")):
                with self.subTest(after_pin=bool(prefix), error=failure.errno):
                    with self.assertRaises(OSError) as caught:
                        self.cleanup_pair(iter([*prefix, failure]))
                    self.assertIn(str(sys.maxsize), str(caught.exception))
                    self.assertNotIn("private input", str(caught.exception))

    def test_vanished_and_foreign_targets_are_left_alone(self):
        """Job: trap: DYD-3660, an exited member or a recycled number must not cause a signal or a cleanup error"""
        other = self.marker[:-1] + b"-other\0"
        for prefix in ([], [self.marker]):
            for observation in (FileNotFoundError(), ProcessLookupError(), other):
                with self.subTest(after_pin=bool(prefix), observation=type(observation)):
                    self.cleanup_pair(iter([*prefix, observation]))

    def test_non_utf8_scratch_bytes_identify_only_the_exact_marker(self):
        """Job: trap: DYD-3665, strict UTF-8 lost the scratch bytes passed to POSIX children"""
        parent = self.facade.scratch / os.fsdecode(b"area-\xff")
        parent.mkdir()
        self.facade = FacadeRepository(self, parent=parent)
        value = os.fsencode(self.facade.environment["CHILD_SCRATCH"])
        self.assertIn(b"/area-\xff/", value)
        self.marker = b"CHILD_SCRATCH=" + value + b"\0"
        for other in (b"OTHER_" + self.marker, self.marker[:-1] + b"-other\0"):
            self.cleanup_pair(iter([other, self.marker]))
            self.cleanup_pair(iter([self.marker, other]))

    def test_missing_exit_confirmation_keeps_the_ownership_diagnostic(self):
        """Job: trap: DYD-3660, a verified member timing out must not hide an unreadable peer"""
        with patch.object(selectors.DefaultSelector, "select", return_value=[]):
            with self.assertRaises(TimeoutError) as caught:
                self.cleanup_pair(iter([PermissionError(errno.EACCES, "private input")]))
        self.assertIn(str(sys.maxsize - 1), str(caught.exception))
        notes = getattr(caught.exception, "__notes__", [])
        self.assertIn(str(sys.maxsize), " ".join(notes))
        self.assertNotIn("private input", " ".join(notes))


if __name__ == "__main__":
    unittest.main()
