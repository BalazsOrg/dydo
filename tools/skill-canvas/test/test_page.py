"""The page embeds library text as JSON inside a script element; no text may end or reshape that element."""
import json
import re
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))

from skillcanvas import page  # noqa: E402

HOSTILE = "Before <!--<script> inside </script> after </SCRIPT> & > \u2028 \u2029 end"


def embedded(html):
    m = re.search(r'<script id="data" type="application/json">(.*?)</script>', html, re.S)
    return m.group(1)


class EmbeddedDataTests(unittest.TestCase):
    def setUp(self):
        self.libs = [dict(key="k", label="k", nodes=[dict(id="a", text=HOSTILE)], edges=[])]
        self.html = page.html(self.libs)

    def test_no_markup_character_survives_in_the_data(self):
        data = embedded(self.html)
        for ch in "<>&\u2028\u2029":
            self.assertNotIn(ch, data)

    def test_the_script_keeps_no_module_line(self):
        self.assertIn("function prep(", self.html)
        self.assertIsNone(re.search(r"(?m)^(?:import|export)\b", self.html))

    def test_data_parses_back_to_the_same_text(self):
        self.assertEqual(self.libs, json.loads(embedded(self.html)))


if __name__ == "__main__":
    unittest.main()
