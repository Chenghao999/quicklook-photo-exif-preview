#!/usr/bin/env python3
"""One-command release for QuickLook Photo EXIF Preview.

Syncs the version in QuickLook.Plugin.Metadata.config, both .csproj files, README and docs, runs
the unit tests and pack.sh, commits and pushes main, creates the draft GitHub release, lets the
GitHub Actions build job attach the packages and SHA256SUMS.txt, fills the checksums into the
release notes, and publishes the release as latest.

Prerequisites: gh CLI logged in with repo write access; run from anywhere inside the repository;
clean working tree; a release-notes Markdown file (English first, then 简体中文, with a
``PENDING_SHA256`` placeholder in the checksum block).

Usage:
  python3 tools/release.py 1.6.3 --notes-file /tmp/release-v1.6.3-notes.md
  python3 tools/release.py 1.6.3 --notes-file notes.md --title "v1.6.3 — QuickLook Photo EXIF Preview (...)"
"""

import argparse
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
VERSION_FILES = [
    "packaging/QuickLook.Plugin.Metadata.config",
    "src/PhotoExifPreview.Core/PhotoExifPreview.Core.csproj",
    "src/QuickLook.Plugin.PhotoExifPreview/QuickLook.Plugin.PhotoExifPreview.csproj",
    "README.md",
    "README.zh-CN.md",
    "docs/ROADMAP.md",
    "docs/ROADMAP.zh-CN.md",
    "docs/SUPPORT.md",
    "docs/SUPPORT.zh-CN.md",
    "docs/TESTING.md",
    "docs/TESTING.zh-CN.md",
]


def run(args, check=True, capture=False):
    print("$", " ".join(args), flush=True)
    return subprocess.run(args, cwd=ROOT, check=check, text=True,
                          stdout=subprocess.PIPE if capture else None,
                          stderr=subprocess.STDOUT if capture else None)


def read(path):
    with open(os.path.join(ROOT, path), encoding="utf-8") as f:
        return f.read()


def write(path, text):
    with open(os.path.join(ROOT, path), "w", encoding="utf-8") as f:
        f.write(text)


def current_version():
    match = re.search(r"<Version>([^<]+)</Version>", read(VERSION_FILES[0]))
    if not match:
        sys.exit("Cannot read the current version from " + VERSION_FILES[0])
    return match.group(1).strip()


def main():
    parser = argparse.ArgumentParser(description=__doc__,
                                     formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("version", help="new version, e.g. 1.6.3")
    parser.add_argument("--notes-file", required=True, help="release notes Markdown file (with PENDING_SHA256)")
    parser.add_argument("--title", default=None, help="release title (default: v<version> — QuickLook Photo EXIF Preview)")
    parser.add_argument("--skip-tests", action="store_true", help="skip dotnet test before building")
    parser.add_argument("--skip-push", action="store_true", help="do not push main (for local testing)")
    args = parser.parse_args()

    new_version = args.version.strip().lstrip("v")
    if not re.fullmatch(r"\d+\.\d+\.\d+", new_version):
        sys.exit("Version must look like X.Y.Z, got: " + args.version)
    old_version = current_version()
    if old_version == new_version:
        sys.exit("Version is already " + old_version)
    notes_path = os.path.abspath(args.notes_file)
    if not os.path.isfile(notes_path):
        sys.exit("Notes file not found: " + notes_path)
    notes = open(notes_path, encoding="utf-8").read()
    if "PENDING_SHA256" not in notes:
        sys.exit("Notes file must contain PENDING_SHA256 in the checksum block.")
    if not shutil.which("gh"):
        sys.exit("gh CLI is required.")

    status = run(["git", "status", "--porcelain"], capture=True).stdout.strip()
    if status:
        sys.exit("Working tree is not clean; commit or stash changes first:\n" + status)

    print("==> Bumping version %s -> %s" % (old_version, new_version))
    for path in VERSION_FILES:
        full = os.path.join(ROOT, path)
        if not os.path.exists(full):
            continue
        text = open(full, encoding="utf-8").read()
        # ROADMAP files keep historical vX.Y.Z mentions (Windows regressions, implemented-in
        # notes); only the current-status header should follow the release version.
        if path.startswith("docs/ROADMAP"):
            pattern = r"^((?:Status|状态)[:：]?\s*v?)" + re.escape(old_version)
            updated, count = re.subn(pattern, r"\g<1>" + new_version, text, count=1, flags=re.M)
            if count:
                write(path, updated)
                print("  updated", path, "(status line only)")
        elif old_version in text:
            write(path, text.replace(old_version, new_version))
            print("  updated", path)

    if not args.skip_tests:
        print("==> Running unit tests")
        if run(["dotnet", "test", "tests/PhotoExifPreview.Tests/PhotoExifPreview.Tests.csproj",
                "-c", "Release", "--verbosity", "minimal"]).returncode != 0:
            sys.exit("Unit tests failed; changes remain uncommitted in the working tree.")

    print("==> Packing .qlplugin")
    if run(["bash", "packaging/pack.sh"]).returncode != 0:
        sys.exit("pack.sh failed; changes remain uncommitted in the working tree.")

    print("==> Committing release")
    run(["git", "add", "-A"])
    run(["git", "commit", "-m", "chore: release v" + new_version])
    commit = run(["git", "rev-parse", "HEAD"], capture=True).stdout.strip()
    print("  commit", commit[:7])

    tag = "v" + new_version
    title = args.title or (tag + " — QuickLook Photo EXIF Preview")
    print("==> Creating draft release", tag)
    run(["gh", "release", "create", tag, "--draft", "--target", "main",
         "--title", title, "--notes-file", notes_path])

    if not args.skip_push:
        print("==> Pushing main (CI will attach packages to the draft release)")
        pushed = False
        for attempt in range(1, 4):
            result = run(["git", "push", "origin", "main"], check=False)
            if result.returncode == 0:
                pushed = True
                break
            print("  push attempt %d failed; retrying..." % attempt)
        if not pushed:
            sys.exit("git push failed. Draft release %s exists; push main manually so CI can attach the packages, then edit release notes and publish." % tag)

        print("==> Waiting for the build workflow to attach assets")
        run_id = None
        for _ in range(30):
            listed = run(["gh", "run", "list", "--workflow", "build.yml", "--limit", "10",
                          "--json", "databaseId,headSha,event,status"], capture=True).stdout
            for item in json.loads(listed or "[]"):
                if item.get("headSha") == commit and item.get("event") == "push":
                    run_id = item["databaseId"]
                    break
            if run_id:
                break
        if not run_id:
            sys.exit("Could not find the push workflow run for %s; check GitHub Actions." % commit[:7])
        run(["gh", "run", "watch", str(run_id), "--exit-status", "--interval", "5"])

    print("==> Fetching checksums from the draft release")
    temp_dir = tempfile.mkdtemp(prefix="photoexif-release-")
    sums = None
    try:
        for _ in range(10):
            try:
                run(["gh", "release", "download", tag, "--pattern", "SHA256SUMS.txt",
                     "-D", temp_dir, "--clobber"])
                candidate = os.path.join(temp_dir, "SHA256SUMS.txt")
                if os.path.isfile(candidate):
                    sums = open(candidate, encoding="utf-8").read().strip()
                    break
            except subprocess.CalledProcessError:
                pass
        if not sums:
            sys.exit("SHA256SUMS.txt was not attached to release %s." % tag)
    finally:
        shutil.rmtree(temp_dir, ignore_errors=True)

    updated_notes = notes.replace("PENDING_SHA256", sums)
    updated_path = os.path.join(tempfile.gettempdir(), "release-%s-notes-final.md" % tag)
    with open(updated_path, "w", encoding="utf-8") as f:
        f.write(updated_notes)

    print("==> Publishing release as latest")
    run(["gh", "release", "edit", tag, "--draft=false", "--latest", "--notes-file", updated_path])
    print("Done: " + run(["gh", "release", "view", tag, "--json", "url", "--jq", ".url"],
                         capture=True).stdout.strip())
    print("Checksums:\n" + sums)


if __name__ == "__main__":
    main()
