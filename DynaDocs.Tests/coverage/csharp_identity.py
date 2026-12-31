"""The exact identities of the C# campaign: its assemblies, their methods and the AltCover template map."""
import hashlib
import json
import subprocess
import xml.etree.ElementTree as ET
from collections import Counter
from pathlib import Path


ASSEMBLY_NAMES = {"dydo", "DynaDocs.Tests", "GateMetrics"}
ASSEMBLY_PROJECTS = {
    "dydo": "DynaDocs.csproj",
    "DynaDocs.Tests": "DynaDocs.Tests/DynaDocs.Tests.csproj",
    "GateMetrics": "DynaDocs.Tests/coverage/metrics/GateMetrics.csproj",
}


def _assembly_facts(root, producer, assembly):
    project = root / ASSEMBLY_PROJECTS[assembly.stem]
    row = subprocess.run(["dotnet", str(producer), "--assembly", str(assembly), "--root", str(root),
                          "--project", str(project)],
                         cwd=root, text=True, encoding="utf-8", errors="strict", capture_output=True)
    if row.returncode != 0:
        raise ValueError(f"Assembly identity failed for {assembly}: {row.stderr.strip()}")
    facts = json.loads(row.stdout)
    facts["sha1"] = hashlib.sha1(assembly.read_bytes()).hexdigest()
    return facts


def _equivalence_key(facts):
    identity = {"documents": facts["documents"], "methods": [
        {"token": row["token"], "identity": row["identity"], "points": row["points"]}
        for row in facts["methods"]]}
    method_hash = hashlib.sha256(json.dumps(identity, sort_keys=True, separators=(",", ":"))
                                 .encode("utf-8")).hexdigest()
    return (facts["assembly_name"], facts["sha256"], facts["pdb_sha256"], facts["module_id"], method_hash)


def identity_classes(root, producer, paths):
    classes = {}
    for path in paths:
        facts = _assembly_facts(root, producer, path)
        key = _equivalence_key(facts)
        if any(existing[0] == key[0] and existing != key for existing in classes):
            raise ValueError(f"Conflicting same-name assembly identity: {key[0]}")
        row = classes.setdefault(key, {"facts": facts, "aliases": []})
        row["aliases"].append(path.resolve().relative_to(root).as_posix())
    result = []
    for row in classes.values():
        row["aliases"].sort()
        row["canonical"] = row["aliases"][0]
        result.append(row)
    return sorted(result, key=lambda row: row["canonical"])


def candidate_assemblies(root):
    directories = [root / "bin/Debug/net10.0", root / "DynaDocs.Tests/bin/Debug/net10.0",
                   root / "DynaDocs.Tests/coverage/metrics/bin/Debug/net10.0"]
    paths = [path for directory in directories for path in directory.glob("*.dll")
             if path.stem in ASSEMBLY_NAMES and path.with_suffix(".pdb").is_file()]
    if {path.stem for path in paths} != ASSEMBLY_NAMES:
        raise ValueError("Missing exact C# campaign assemblies")
    return sorted(set(paths))


def same_instrumented_map(before, after):
    fields = ("path", "origin", "checksum_algorithm", "checksum", "line", "column",
              "end_line", "end_column")
    def points(facts):
        values = []
        for method in facts["methods"]:
            for point in method["points"]:
                if any(field not in point for field in fields):
                    return None
                values.append(tuple(point[field] for field in fields))
        return Counter(values)
    before_points, after_points = points(before), points(after)
    documents = before["documents"]
    return (before["assembly_name"] == after["assembly_name"]
            and before["module_id"] == after["module_id"]
            and before["pdb_sha256"] == after["pdb_sha256"]
            and documents == after["documents"]
            and len(documents) == len(set(documents.values()))
            and before_points is not None and before_points == after_points)


def altcover_aliases(aliases):
    aliases = sorted(set(aliases))
    saved = [(Path(alias).parent / "__Saved" / Path(alias).name).as_posix()
             for alias in aliases]
    return sorted(set([*aliases, *saved]))


def _template_module(root, modules, original):
    facts, aliases = original["facts"], sorted(set(original["aliases"]))
    matching = [module for module in modules
                if module.findtext("ModuleName") == facts["assembly_name"]]
    if len(matching) != 1:
        raise ValueError(f"Missing or ambiguous template module: {facts['assembly_name']}")
    module = matching[0]
    module_path = Path(module.findtext("ModulePath"))
    module_path = module_path if module_path.is_absolute() else root / module_path
    try:
        report_alias = module_path.resolve().relative_to(root).as_posix()
    except ValueError as error:
        raise ValueError(f"Template module outside campaign root: {module_path}") from error
    if report_alias not in altcover_aliases(aliases):
        raise ValueError(f"Unknown template module alias: {module_path}")
    module_hash = module.attrib.get("hash", "").replace("-", "").lower()
    if module_hash != facts["sha1"].lower():
        raise ValueError("Original template module hash mismatch")
    return module


def _original_method_identities(facts):
    methods = {}
    for row in facts["methods"]:
        methods.setdefault(row["token"], []).append(row["identity"])
    return methods


def _template_method_map(module, facts):
    methods = _original_method_identities(facts)
    mapped = {}
    for method in module.findall("./Classes/Class/Methods/Method"):
        token_text, name = method.findtext("MetadataToken"), method.findtext("Name")
        if not token_text or not token_text.isdecimal():
            raise ValueError("Missing template MethodDef token")
        token = int(token_text)
        if token in mapped:
            raise ValueError(f"Duplicate template MethodDef token: {token}")
        matches = methods.get(token, [])
        if not matches:
            raise ValueError(f"Missing original MethodDef token: {token}")
        if len(matches) != 1:
            raise ValueError(f"Duplicate original MethodDef token: {token}")
        if name != matches[0]:
            raise ValueError(f"Template signature mismatch for token {token}")
        mapped[token] = name
    return mapped


def template_original_map(opencover, root, originals):
    """Bind each template token/signature pair to one staged original method."""
    root = Path(root).resolve()
    modules = ET.fromstring(opencover).findall("./Modules/Module")
    result = {}
    for original in originals:
        module = _template_module(root, modules, original)
        result[original["canonical"]] = _template_method_map(module, original["facts"])
    if len(modules) != len(result):
        raise ValueError("Template module missing original identity")
    return result


def source_facts(root, producer, name, result_root=None):
    project = root / ASSEMBLY_PROJECTS[name]
    row = subprocess.run(["dotnet", str(producer), "--project", str(project), "--root", str(root)],
                         cwd=root, text=True, encoding="utf-8", capture_output=True)
    if row.returncode:
        raise ValueError(f"Source identity failed for {name}: {row.stderr.strip()}")
    if result_root is not None:
        (Path(result_root) / f"source-facts-{name}.json").write_text(row.stdout, encoding="utf-8")
    return json.loads(row.stdout)
