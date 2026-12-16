"""The c8 join reads only V8 dumps the campaign waited for (DYD-3258).

A process that writes into the campaign's V8 dump directory and that nobody waits for can still be
writing, or be killed mid-write, when the join reads: its dump arrives cut, at a page-cache folio
boundary such as 65,536 bytes."""
import json
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

TOOLS = Path(__file__).resolve().parents[1]

# The test command: it waits, bounded, until no other live process writes into its own V8 dump
# directory, so any such process has written its whole dump before the command exits; then it
# records the two processes that are the test command, itself and the suite wrapper above it.
SUITE = r"""
const fs = require('node:fs');
const dumps = `NODE_V8_COVERAGE=${process.env.NODE_V8_COVERAGE}`;
const own = new Set([process.pid, process.ppid]);
const writes = pid => {
  try { return fs.readFileSync(`/proc/${pid}/environ`, 'latin1').split('\0').includes(dumps); }
  catch { return false; }
};
const others = () => fs.readdirSync('/proc').filter(name => /^\d+$/.test(name))
  .map(Number).filter(pid => !own.has(pid) && writes(pid));
const deadline = Date.now() + 10000;
while (others().length && Date.now() < deadline) Atomics.wait(new Int32Array(new SharedArrayBuffer(4)), 0, 0, 20);
fs.writeFileSync(process.argv[2], JSON.stringify([...own]));
"""


@unittest.skipUnless(sys.platform == 'linux', 'reads other processes through /proc')
class C8CampaignDumpTests(unittest.TestCase):

    def test_the_join_reads_only_dumps_of_the_test_command_it_waited_for(self):
        """Job: contract: DYD-3258, every V8 dump a c8 campaign joins comes from its test command's
        own processes, which the campaign waits for, so none can be cut; one is over 64 KiB"""
        with tempfile.TemporaryDirectory() as folder:
            root, output, pids = Path(folder) / 'repo', Path(folder) / 'out', Path(folder) / 'pids.json'
            (root / 'lib').mkdir(parents=True)
            (root / 'lib' / 'a.js').write_text('module.exports = 1;\n', encoding='utf-8')
            (root / 'suite.js').write_text(SUITE, encoding='utf-8')
            campaign = subprocess.run(['node', str(TOOLS / 'javascript_coverage.cjs'), '--root', str(root),
                                       '--output', str(output), '--targets-json', json.dumps(['lib/a.js']),
                                       '--command-json', json.dumps(['{node}', 'suite.js', str(pids)])],
                                      capture_output=True, text=True, timeout=120)
            self.assertEqual(0, campaign.returncode, campaign.stderr)
            dumps = sorted((output / 'tmp').glob('coverage-*.json'))
            writers = {int(dump.name.split('-')[1]) for dump in dumps}
            self.assertLessEqual(writers, set(json.loads(pids.read_text(encoding='utf-8'))),
                                 [dump.name for dump in dumps])
            self.assertGreater(max(dump.stat().st_size for dump in dumps), 65536)
            self.assertTrue((output / 'joined.json').is_file())


if __name__ == '__main__':
    unittest.main()
