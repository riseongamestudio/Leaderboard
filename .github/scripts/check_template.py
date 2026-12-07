"""Exercise the actual GUID-free skeleton through the pinned init and validator."""
import argparse
import hashlib
import json
import os
import re
from pathlib import Path
import subprocess
import sys
import tempfile
import urllib.request

ROOT = Path(__file__).resolve().parents[2]
UTILS_TOOLS = Path(os.environ.get("RISEON_UTILS_TOOLS", ROOT.parent / "Utils/tools"))
sys.path.insert(0, str(UTILS_TOOLS))
from process_progress import run_process


def run(args, cwd=ROOT):
    result = run_process(list(map(str, args)), cwd=cwd, capture_output=True, check=True)
    if result.stderr:
        sys.stderr.write(result.stderr.decode("utf-8", "replace"))
    return result.stdout


def fixture_meta(root, folder):
    package = root if folder == "." else root / folder
    # These GUIDs exist only in disposable static fixtures. Unity import/compile
    # remains a separate sandbox check with the project's licensed SDKs.
    leaves = [p for p in package.rglob("*") if p.is_file()
              and not any(part.startswith((".", "~")) or part.endswith("~") for part in p.relative_to(package).parts)
              and p.relative_to(package).as_posix() not in ("riseon-pack.json", "riseon-tooling.json", "CONTRIBUTING.md")
              and not p.relative_to(package).as_posix().startswith("tools/")]
    paths = set(leaves)
    for path in leaves:
        paths.update(p for p in path.parents if p != package and package in p.parents)
    for path in paths:
        identity = root.name + "/" + path.relative_to(root).as_posix()
        guid = hashlib.sha256(identity.encode()).hexdigest()[:32]
        Path(str(path) + ".meta").write_bytes(("fileFormatVersion: 2\nguid: " + guid + "\n").encode())


def check_standards(contributing, pin, tooling_root, documents):
    links = re.findall(r"https://github.com/riseongamestudio/upm/blob/([^/)]+)/([^\s)#]+)", contributing)
    assert links, "CONTRIBUTING must link to immutable RiseOn standards"
    assert all(sha == pin["commit"] for sha, _ in links), "Standards links differ from the tooling pin"
    assert (pin["commit"], "CONTRIBUTING.md") in links

    # Read committed documents, never an unrelated working tree or main.
    for relative in dict.fromkeys([path for _, path in links] +
                                 ["CONTRIBUTING.md", "docs/standards/code.md", "docs/standards/documentation.md"]):
        if relative in documents:
            continue
        if tooling_root:
            source = run(["git", "-C", tooling_root, "show", pin["commit"] + ":" + relative])
        else:
            url = "https://raw.githubusercontent.com/" + pin["repository"] + "/" + pin["commit"] + "/" + relative
            with urllib.request.urlopen(url, timeout=30) as response:
                source = response.read(1024 * 1024 + 1)
            assert len(source) <= 1024 * 1024, "Standards document exceeds budget"
        documents[relative] = source.decode("utf-8")
    entry = documents["CONTRIBUTING.md"]
    for relative in ("docs/standards/code.md", "docs/standards/documentation.md"):
        assert "](" + relative in entry, "Canonical entry must lead to " + relative
    for phrase in ("Mặc định không thêm dòng `Co-Authored-By`", "Chỉ dẫn trực tiếp", "trailer cụ thể"):
        assert phrase in entry, "Commit standard is incomplete: " + phrase
    code = documents["docs/standards/code.md"]
    for phrase in ("Runtime/", "interface", "base abstract", "Concretes/", "SetupEditor", "Reset",
                   "`virtual`", "protected virtual", "`protected`", "đối xứng",
                   "UpcaseFirst", "DowncaseFirst", "UpcaseLast", "DowncaseLast"):
        assert phrase in code, "Code standard is incomplete: " + phrase
    documentation = documents["docs/standards/documentation.md"]
    for phrase in ("`package.json.description` dùng tiếng Anh Mỹ", "About bằng tiếng Việt",
                   "topic chức năng thực tế", "không dùng tên dependency"):
        assert phrase in documentation, "Documentation standard is incomplete: " + phrase


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--tooling-root", type=Path)
    args = parser.parse_args()
    launcher = [sys.executable, "-B", ROOT / "tools/riseon.py"]
    if args.tooling_root:
        launcher += ["--tooling-root", args.tooling_root]
    pin = json.loads((ROOT / "riseon-tooling.json").read_bytes())
    for kind in ("lint", "release"):
        caller = (ROOT / ".github/workflows" / (kind + ".yml")).read_text(encoding="utf-8")
        assert ".yml@" + pin["commit"] in caller and "tooling-sha: " + pin["commit"] in caller
    documents = {}
    check_standards((ROOT / "CONTRIBUTING.md").read_text(encoding="utf-8"), pin, args.tooling_root, documents)
    assert not run(["git", "ls-files", "*.meta"]).strip(), "Skeleton must stay GUID-free"
    bundle = json.loads(run(launcher + ["bootstrap"]))
    run([sys.executable, "-m", "pip", "install", "-r", bundle["requirements"]])
    if not args.tooling_root:
        assert json.loads(run(launcher + ["check-tooling-pin", "--root", ROOT]))["state"] == "PUBLIC_TOOLING_VERIFIED"
    template_sha = run(["git", "rev-parse", "HEAD"]).decode().strip()
    with tempfile.TemporaryDirectory(prefix="template-fixtures-") as temp:
        for layout, folders in (("root", ["."]), ("mono", ["Core", "RemoteConfig"])):
            destination = Path(temp) / layout
            for i, folder in enumerate(folders):
                leaf = "fixture" if folder in (".", "Core") else "fixture.remoteconfig"
                namespace = "RiseOn.Fixture" if i == 0 else "RiseOn.Fixture.RemoteConfig"
                init = ["init", "--root", destination, "--repo", "riseongamestudio/TemplateFixture", "--package", "com.riseon." + leaf,
                        "--namespace", namespace, "--path", folder, "--description", "Exercises package initialization.",
                        "--template-root", ROOT, "--template-sha", template_sha, "--tooling-sha", pin["commit"], "--apply"]
                if i:
                    init.append("--add-package")
                state = json.loads(run(launcher + init))
                assert state["state"] == "COMPLETE", state
                check_standards((destination / "CONTRIBUTING.md").read_text(encoding="utf-8"), pin, args.tooling_root, documents)
                for kind in ("lint", "release"):
                    caller = (destination / ".github/workflows" / (kind + ".yml")).read_text(encoding="utf-8")
                    assert ".yml@" + pin["commit"] in caller and "tooling-sha: " + pin["commit"] in caller
                fixture_meta(destination, folder)
            for folder in folders:
                leaf = "fixture" if folder in (".", "Core") else "fixture.remoteconfig"
                namespace = "RiseOn.Fixture.RemoteConfig" if folder == "RemoteConfig" else "RiseOn.Fixture"
                rerun = ["init", "--root", destination, "--repo", "riseongamestudio/TemplateFixture", "--package", "com.riseon." + leaf,
                         "--namespace", namespace, "--path", folder, "--description", "Exercises package initialization.",
                         "--template-root", ROOT, "--template-sha", template_sha, "--tooling-sha", pin["commit"], "--apply"]
                assert json.loads(run(launcher + rerun))["state"] == "ALREADY_INITIALIZED"
            run(["git", "init", "-q"], cwd=destination)
            run(["git", "add", "--", "."], cwd=destination)
            run(["git", "-c", "user.name=Fixture", "-c", "user.email=fixture@example.invalid", "commit", "-qm", "Initialized fixture"], cwd=destination)
            for source in (["--worktree"], ["--ref", "HEAD"]):
                report = json.loads(run(launcher + ["check", "--root", destination, "--all", "--repository", "riseongamestudio/TemplateFixture"] + source))
                assert report["ok"], report
            print(layout + ": init, pinned standards and callers, GUID fixtures, idempotent rerun, worktree and Git validation passed", flush=True)


if __name__ == "__main__":
    try:
        main()
    except Exception as error:
        print(str(error), file=sys.stderr)
        sys.exit(1)
