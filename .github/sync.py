#!/usr/bin/env python3
"""Copies new versions of Watchlist from the repository where it is developed.

Watchlist is maintained in Maomao63/jellyfin-plugin-anime-season. For every version this repository
does not have yet, the same zip is released here and added to manifest.json. The source code follows
the newest version. Usage: sync.py <checkout of the other repository>
"""
import hashlib
import json
import os
import pathlib
import re
import shutil
import subprocess
import sys
import tempfile
import urllib.request

GUID = "941c7fff-f84c-452c-9d64-80d6b0ff62e6"
HERE = pathlib.Path(__file__).resolve().parent.parent
REPOSITORY = os.environ.get("GITHUB_REPOSITORY", "Maomao63/jellyfin-plugin-watchlist")
DRY_RUN = "--dry-run" in sys.argv


def find(manifest):
    return next(plugin for plugin in manifest if plugin["guid"] == GUID)


def number(version):
    return tuple(int(part) for part in version["version"].split("."))


def release(version):
    """Publishes one version here and returns its manifest entry."""
    name = version["version"]
    if not re.fullmatch(r"\d+(\.\d+){3}", name):
        sys.exit(f"Unexpected version {name!r}")
    data = urllib.request.urlopen(version["sourceUrl"], timeout=60).read()
    if hashlib.md5(data).hexdigest() != version["checksum"]:
        sys.exit(f"{name}: the checksum does not match")
    tag = f"v{name}"
    with tempfile.TemporaryDirectory() as folder:
        archive = pathlib.Path(folder) / f"watchlist_{name}.zip"
        archive.write_bytes(data)
        exists = subprocess.run(["gh", "release", "view", tag, "--repo", REPOSITORY], capture_output=True).returncode == 0
        if not exists and not DRY_RUN:
            subprocess.run(["gh", "release", "create", tag, archive, "--repo", REPOSITORY, "--title", f"Watchlist {name}", "--notes", version["changelog"]], check=True)
    return version | {"sourceUrl": f"https://github.com/{REPOSITORY}/releases/download/{tag}/watchlist_{name}.zip"}


def main():
    other = pathlib.Path(sys.argv[1])
    theirs = find(json.loads((other / "manifest.json").read_text()))
    path = HERE / "manifest.json"
    manifest = json.loads(path.read_text())
    ours = find(manifest)
    known = {version["version"] for version in ours["versions"]}
    new = sorted((v for v in theirs["versions"] if v["version"] not in known), key=number)
    if not new:
        print("Up to date")
        return
    for version in new:
        ours["versions"].insert(0, release(version))
        print("Added", version["version"])
    ours |= {key: theirs[key] for key in ("name", "description", "overview", "owner", "category")}
    path.write_text(json.dumps(manifest, indent=2, ensure_ascii=False) + "\n")
    for name in ("src", "tests", "assets"):
        shutil.rmtree(HERE / name, ignore_errors=True)
        shutil.copytree(other / "watchlist" / name, HERE / name)
    for name in ("logo.png", "build.json"):
        shutil.copy(other / "watchlist" / name, HERE / name)


if __name__ == "__main__":
    main()
