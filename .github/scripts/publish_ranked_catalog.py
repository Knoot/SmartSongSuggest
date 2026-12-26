"""Publish the two validated export files together, then read them as a client would."""
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import time
from datetime import datetime, timezone
from urllib.error import URLError
from urllib.request import urlopen


CATALOG = Path("TaohSongSuggest/Configuration/InitialData/RankedCatalog")
PUBLIC_URL = "https://raw.githubusercontent.com/Knoot/SmartSongSuggest/master/" + CATALOG.as_posix()
LIBRARY = "SongLibrary.json"
MANIFEST = "SongLibrary.meta"


def git(*args):
    return subprocess.check_output(["git", *args], text=True).strip()


def validate_pair(manifest, library):
    digest = hashlib.sha256(library).hexdigest()
    if (manifest["schemaVersion"] != 1 or manifest["scoreSaberRealmId"] != 2
            or manifest["revision"] != digest or manifest["sha256"] != digest
            or manifest["size"] != len(library)):
        raise ValueError("Ranked catalog manifest and JSON do not match")
    return digest


def publish(candidate, reviewed_revision):
    report = json.loads((candidate / "report.json").read_bytes())
    manifest = json.loads((candidate / MANIFEST).read_bytes())
    revision = validate_pair(manifest, (candidate / LIBRARY).read_bytes())
    if report["Revision"] != revision or report["replay"]:
        raise ValueError("Expected a verified live export for this revision")
    current = json.loads((CATALOG / MANIFEST).read_bytes())
    active = validate_pair(current, (CATALOG / LIBRARY).read_bytes())
    if active == revision:
        return current, report, "Unchanged"
    if report["input"] != active:
        raise ValueError("Catalog changed since export; run again from the current seed")
    if report["newIncomplete"] and reviewed_revision != revision:
        raise ValueError("New BeatSaver metadata gaps; review report.json before publishing " + revision)
    for filename in (LIBRARY, MANIFEST):
        shutil.copyfile(candidate / filename, CATALOG / filename)
    git("add", "--", str(CATALOG / LIBRARY), str(CATALOG / MANIFEST))
    git("-c", "user.name=github-actions[bot]", "-c", "user.email=41898282+github-actions[bot]@users.noreply.github.com",
        "commit", "--only", "-m", "Update ranked catalog to " + revision[:12],
        "--", str(CATALOG / LIBRARY), str(CATALOG / MANIFEST))
    # A normal fast-forward push also rejects a branch update between checkout and commit.
    git("push", "origin", "HEAD:refs/heads/master")
    return manifest, report, "Published"


def verify_public(expected):
    # Separate raw URLs may briefly be served from different CDN generations.
    deadline = time.monotonic() + 360
    while True:
        try:
            with urlopen(f"{PUBLIC_URL}/{MANIFEST}", timeout=25) as response:
                manifest = json.load(response)
            if manifest != expected:
                raise ValueError("Public manifest differs from the selected generation")
            with urlopen(f"{PUBLIC_URL}/{LIBRARY}", timeout=30) as response:
                validate_pair(manifest, response.read())
            return
        except (OSError, URLError, ValueError) as error:
            if time.monotonic() >= deadline:
                raise
            print(f"Retrying client URLs: {error}", flush=True)
            time.sleep(15)


def main():
    manifest, report, result = publish(Path(sys.argv[1]), os.environ.get("REVIEWED_REVISION", ""))
    verify_public(manifest)
    published = datetime.fromisoformat(git("log", "-1", "--format=%cI", "--", str(CATALOG / MANIFEST)))
    age = datetime.now(timezone.utc) - published
    lines = [
        f"### {result} · {report['mode']}",
        f"- Verified both client URLs for `{manifest['revision']}` ({manifest['size']:,} bytes).",
        f"- Catalog commit date: {published.isoformat()} ({age.days} days ago). Export checked: {report['checkedAtUtc']}.",
        f"- Difficulties: {manifest['total']} total, {manifest['scoreSaber']} SS, {manifest['beatLeader']} BL, {manifest['shared']} shared.",
        f"- Added rows: {len(report['added'])}. Ranked/rating changes: {len(report['changes'])}. "
        f"Incomplete rows: {len(report['incomplete'])} ({len(report['newIncomplete'])} new).",
        "", "| Service | Requests | Retries | Status counts | Time (s) |", "|---|---:|---:|---|---:|"
    ]
    for service, stats in report["services"].items():
        lines.append(f"| {service} | {stats['requests']} | {stats['retries']} | {stats['statuses']} | {stats['ms'] / 1000:.1f} |")
    summary = "\n".join(lines)
    print(summary)
    with open(os.environ["GITHUB_STEP_SUMMARY"], "a", encoding="utf-8") as output:
        print(summary, file=output)


if __name__ == "__main__":
    main()
