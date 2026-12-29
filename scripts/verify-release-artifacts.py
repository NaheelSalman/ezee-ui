"""Fail closed on unexpected candidate metadata, dependencies, package payloads, or versions."""
import hashlib
import json
import pathlib
import sys
import tarfile
import xml.etree.ElementTree as ET
import zipfile

VERSION = "0.1.0-preview.1"
REPO = "https://github.com/NaheelSalman/ezee-ui"
LICENSE_TEXT = pathlib.Path(__file__).resolve().parents[1].joinpath("LICENSE").read_text(encoding="utf-8")
FRAMEWORK_REFS = {"EzeeUI.Core": set(), "EzeeUI.Wpf": {"Microsoft.WindowsDesktop.App.WPF"},
                  "EzeeUI.Blazor": {"Microsoft.AspNetCore.App"}, "EzeeUI.Export": {"Microsoft.AspNetCore.App"}}
PACKAGES = {
    "EzeeUI.Core": ({"net45", "net48", "net10.0"}, set()),
    "EzeeUI.Wpf": ({"net48", "net10.0-windows7.0"}, {"EzeeUI.Core"}),
    "EzeeUI.Blazor": ({"net10.0"}, {"EzeeUI.Core"}),
    "EzeeUI.Export": ({"net10.0"}, {"EzeeUI.Core"}),
}


def require(condition, message):
    if not condition:
        raise AssertionError(message)


def nuspec(archive):
    entries = [n for n in archive.namelist() if n.endswith(".nuspec")]
    require(len(entries) == 1, "Expected exactly one nuspec.")
    root = ET.fromstring(archive.read(entries[0]))
    for node in root.iter():
        node.tag = node.tag.split("}")[-1]
    return root.find("metadata")


def verify_nuget(path, package, frameworks, expected_project_dependencies):
    with zipfile.ZipFile(path) as archive:
        metadata = nuspec(archive)
        entries = set(archive.namelist())
        require(metadata.findtext("id") == package, f"{package}: invalid package ID")
        require(metadata.findtext("version") == VERSION, f"{package}: invalid version")
        require(metadata.findtext("authors") == "NaheelSalman and Ezee UI contributors", f"{package}: invalid authors")
        require(metadata.findtext("projectUrl") == REPO, f"{package}: invalid project URL")
        repo = metadata.find("repository")
        require(repo is not None and repo.get("type") == "git" and repo.get("url") == REPO, f"{package}: missing repo")
        license = metadata.find("license")
        require(license is not None and license.get("type") == "expression" and license.text == "MIT", f"{package}: missing MIT")
        require(metadata.findtext("readme") == "README.md" and "README.md" in entries and "LICENSE" in entries, f"{package}: missing license/README files")
        require(archive.read("LICENSE").decode().replace("\r\n", "\n") == LICENSE_TEXT, f"{package}: license text differs from repository")
        require({x.get("name") for x in metadata.findall(".//frameworkReference")} == FRAMEWORK_REFS[package], f"{package}: wrong framework references")
        actual_frameworks = {e.split("/")[1] for e in entries if e.startswith("lib/") and e.endswith("/" + package + ".dll")}
        require(actual_frameworks == frameworks, f"{package}: mismatched library frameworks {actual_frameworks}")
        groups = metadata.findall("./dependencies/group")
        actual_project_dependencies = {d.get("id") for d in metadata.findall(".//dependency") if d.get("id", "").startswith("EzeeUI.")}
        require(actual_project_dependencies == expected_project_dependencies, f"{package}: mistaken local project dependencies")
        if expected_project_dependencies:
            require(len(groups) == len(frameworks), f"{package}: missing dependency target groups")
            for group in groups:
                found = {d.get("id"): d.get("version") for d in group.findall("dependency") if d.get("id", "").startswith("EzeeUI.")}
                require(set(found) == expected_project_dependencies, f"{package}: missing target-specific project dependency")
                require(all(v in (VERSION, f"[{VERSION}]") for v in found.values()), f"{package}: wrong project dependency version")
        if package == "EzeeUI.Export":
            deps = {d.get("id"): d.get("version") for d in metadata.findall(".//dependency")}
            for dependency, version in {"DocumentFormat.OpenXml": "3.3.0", "PDFsharp": "6.2.4", "System.Security.Cryptography.Pkcs": "10.0.16"}.items():
                require(deps.get(dependency) in (version, f"[{version}]"), f"Unexpected export dependency {dependency}")
        if package == "EzeeUI.Blazor":
            require(any("staticwebassets" in e.lower() and e.endswith(".css") for e in entries), "Blazor package is missing CSS static assets")
    print(f"Verified {path.name}: MIT, version, metadata, frameworks and dependencies")


def verify_symbol(path, package):
    with zipfile.ZipFile(path) as archive:
        metadata = nuspec(archive)
        require(metadata.findtext("id") == package and metadata.findtext("version") == VERSION, f"{package}: wrong symbol metadata")
        require(any(n.endswith("/" + package + ".pdb") for n in archive.namelist()), f"{package}: missing portable PDB")
    print(f"Verified {path.name}: matching symbol metadata and PDB")


def verify_angular(path):
    with tarfile.open(path, "r:gz") as archive:
        entries = set(archive.getnames())
        package = json.load(archive.extractfile("package/package.json"))
        require(package.get("name") == "ezee-ui-angular" and package.get("version") == VERSION, "Wrong Angular name/version")
        require(package.get("license") == "MIT" and package.get("private") is False, "Missing MIT or staged private marker")
        require(package.get("repository", {}).get("url") == REPO + ".git", "Wrong Angular repo")
        require(package.get("peerDependencies") == {"@angular/common": ">=21.0.0 <23.0.0", "@angular/core": ">=21.0.0 <23.0.0"}, "Incorrect Angular peer contract")
        require(package.get("dependencies") == {"tslib": "^2.8.1"}, "Unexpected runtime dependencies")
        for entry in ("package/README.md", "package/LICENSE", "package/" + package["module"], "package/" + package["typings"]):
            require(entry in entries, f"Angular package missing {entry}")
        require(not any("/node_modules/" in n or "/src/" in n or "/demo/" in n or n.endswith("package-lock.json") for n in entries), "Angular package includes development inputs")
        require(archive.extractfile("package/LICENSE").read().decode().replace("\r\n", "\n") == LICENSE_TEXT, "Angular license text differs from repository")
        require(package["exports"]["."]["types"].removeprefix("./") == package["typings"], "Angular types export mismatch")
        require(package["exports"]["."]["default"].removeprefix("./") == package["module"], "Angular module export mismatch")
    print(f"Verified {path.name}: MIT, identity, peer range, entry points and payload")


def main(folder):
    expected = {f"{p}.{VERSION}.{extension}" for p in PACKAGES for extension in ("nupkg", "snupkg")}
    angular = f"ezee-ui-angular-{VERSION}.tgz"
    expected.add(angular)
    actual = {p.name for p in folder.iterdir() if p.suffix in (".nupkg", ".snupkg", ".tgz")}
    require(actual == expected, f"Unexpected release files: missing={expected - actual}, extra={actual - expected}")
    for package, (frameworks, deps) in PACKAGES.items():
        verify_nuget(folder / f"{package}.{VERSION}.nupkg", package, frameworks, deps)
        verify_symbol(folder / f"{package}.{VERSION}.snupkg", package)
    verify_angular(folder / angular)
    manifest = "".join(f"{hashlib.sha256((folder / name).read_bytes()).hexdigest()}  {name}\n" for name in sorted(expected))
    (folder / "SHA256SUMS.txt").write_text(manifest, encoding="utf-8", newline="\n")
    print(f"Verified all {len(expected)} package artifacts and recorded SHA-256 checksums.")


if __name__ == "__main__":
    main(pathlib.Path(sys.argv[1] if len(sys.argv) > 1 else "artifacts/packages"))
