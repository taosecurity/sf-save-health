"""Build the sf-save-health release zip and its checksum from this checkout (the CI release job runs this).

usage: python -I build_release.py [--tag v0.7.5] [--out dist]

Reads the version from src/SaveHealth.csproj. With --tag, refuses a tag that isn't v<that version>.
Runs `dotnet publish` (Release, net10.0, framework-dependent) into `publish/`, then writes
<out>/sf-save-health-<version>.zip and <out>/sf-save-health-<version>.zip.sha256 (LF line endings).
The zip holds every publish file except .pdb and .xml, plus README.md, AGENTS.md, PRIVACY.md, LICENSE, NOTICE and the
parser's licence as licenses/sf-save-reader-LICENSE.txt. It refuses a README or AGENTS.md sample whose report banner
shows another version, and any save, plugin, script or archive file in the zip.
Needs the sf-save-reader submodule (clone with --recursive, or run git submodule update --init).
"""
import argparse
import hashlib
import re
import shutil
import subprocess
import sys
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent
BAD_EXT = {".sfs", ".pdb", ".psc", ".pex", ".esm", ".esp", ".esl", ".ba2", ".gzf"}


def fail(msg):
    sys.exit(f"build_release: {msg}")


def csproj_version():
    text = (ROOT / "src" / "SaveHealth.csproj").read_text(encoding="utf-8")
    m = re.search(r"<Version>(\d+\.\d+\.\d+)</Version>", text)
    if not m:
        fail("src/SaveHealth.csproj has no <Version>x.y.z</Version>")
    return m.group(1)


def stale_banners(version):
    """Report banner lines (`sf-save-health X.Y.Z:` and the solo/check forms) in README.md and AGENTS.md that show
    another version. Prose such as "since sf-save-health 0.7.0" isn't a banner and passes."""
    found = []
    for name in ("README.md", "AGENTS.md"):
        text = (ROOT / name).read_text(encoding="utf-8")
        # Banner lines, and the `--version` output shown in backticks ("prints `sf-save-health 0.7.5`").
        for m in re.finditer(r"sf-save-health (\d+\.\d+\.\d+)(?:-[0-9A-Za-z.]+)?(?: \(?(?:solo|check)\)?)?(?: report)?(?::|`)", text):
            if m.group(1) != version:
                found.append(f"{name}:{text.count(chr(10), 0, m.start()) + 1}: {m.group(0)}")
    return found


def unreleased_headings():
    """CHANGELOG headings that still say "unreleased": a release is dated before it ships."""
    text = (ROOT / "CHANGELOG.md").read_text(encoding="utf-8")
    return [line for line in text.splitlines() if line.startswith("#") and "unreleased" in line.lower()]


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--tag", help="the version tag being released, for example v0.7.5")
    ap.add_argument("--out", default="dist", help="output folder (default dist)")
    args = ap.parse_args()

    version = csproj_version()
    if args.tag is not None and args.tag != f"v{version}":
        fail(f"tag {args.tag!r} doesn't match the csproj version {version} (expected v{version})")
    if bad := stale_banners(version):
        fail(f"stale version banner(s) (the build is {version}): " + "; ".join(bad))

    if bad := unreleased_headings():
        fail("CHANGELOG.md has an unreleased heading (date it first): " + "; ".join(bad))

    extras = [(ROOT / n, n) for n in ("README.md", "AGENTS.md", "PRIVACY.md", "LICENSE", "NOTICE")]
    extras.append((ROOT / "external" / "sf-save-reader" / "LICENSE", "licenses/sf-save-reader-LICENSE.txt"))
    if missing := [str(p) for p, _ in extras if not p.is_file()]:
        fail("missing input file(s): " + "; ".join(missing) + " (clone with --recursive?)")

    pub = ROOT / "publish"
    if pub.exists():
        shutil.rmtree(pub)
    dotnet = shutil.which("dotnet") or fail("dotnet not found")
    subprocess.run([dotnet, "publish", str(ROOT / "src" / "SaveHealth.csproj"), "-c", "Release", "-f", "net10.0",
                    "--self-contained", "false", "-o", str(pub)], check=True)
    if not (pub / "sf-save-health.dll").is_file():
        fail("dotnet publish made no sf-save-health.dll")

    top = f"sf-save-health-{version}"
    files = [(p, p.relative_to(pub).as_posix()) for p in sorted(pub.rglob("*"))
             if p.is_file() and p.suffix.lower() not in (".pdb", ".xml")] + extras
    bad = [n for _, n in files if Path(n).suffix.lower() in BAD_EXT]
    if bad:
        fail("refusing save, plugin, script or archive files in the zip: " + ", ".join(bad))

    out = (ROOT / args.out)
    out.mkdir(parents=True, exist_ok=True)
    zip_path = out / f"{top}.zip"
    sum_path = out / f"{top}.zip.sha256"
    zip_path.unlink(missing_ok=True)
    sum_path.unlink(missing_ok=True)
    with zipfile.ZipFile(zip_path, "w", zipfile.ZIP_DEFLATED) as z:
        for src, name in files:
            z.write(src, f"{top}/{name}")
    digest = hashlib.sha256(zip_path.read_bytes()).hexdigest()
    sum_path.write_bytes(f"{digest}  {zip_path.name}\n".encode("ascii"))
    print(f"{zip_path} ({zip_path.stat().st_size:,} bytes, {len(files)} files)")
    print(f"sha256 {digest}")


main()
