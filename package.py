"""Bundle a self-contained dotnet publish directory for GitHub Releases."""
import argparse
import hashlib
import plistlib
import re
import shutil
import subprocess
import sys
import tarfile
import tempfile
import zipfile
from pathlib import Path


RUNTIMES = ("win-x64", "osx-arm64", "osx-x64", "linux-x64", "linux-arm64")
ROOT = Path(__file__).resolve().parent
STAGING_NAME = "six-launcher"
PORTABLE_FOLDERS = ("apps", "data")
SELECTOR = "six-launcher.ini"


def copy_publish(source, target):
    def ignore(directory, names):
        excluded = shutil.ignore_patterns("*.pdb")(directory, names)
        if Path(directory) == source:
            excluded.update(name for name in names if name.lower() in (*PORTABLE_FOLDERS, SELECTOR))
        return excluded

    shutil.copytree(source, target, dirs_exist_ok=True, ignore=ignore)


def bundle_mac(source, target, version):
    app = target / "SixLauncher.app"
    contents = app / "Contents"
    copy_publish(source, contents / "MacOS")
    (contents / "MacOS/SixLauncher").chmod(0o755)
    with (contents / "Info.plist").open("wb") as stream:
        plistlib.dump(
            {
                "CFBundleIdentifier": "io.github.lambirou.six-launcher",
                "CFBundleExecutable": "SixLauncher",
                "CFBundleName": "SixLauncher",
                "CFBundlePackageType": "APPL",
                "CFBundleVersion": version.split("-", 1)[0],
                "CFBundleShortVersionString": version.split("-", 1)[0],
                "NSHighResolutionCapable": True,
            },
            stream,
        )
    if sys.platform == "darwin":
        subprocess.run(["codesign", "--force", "--deep", "--sign", "-", str(app)], check=True)


def portable_layout(staging):
    """Generate portable defaults independently of any local installation."""
    (staging / SELECTOR).write_text("larp-amd\n", encoding="utf-8", newline="\n")
    shutil.copy2(ROOT / "LICENSE", staging / "LICENSE")
    for folder in PORTABLE_FOLDERS:
        target = staging / folder
        target.mkdir()
        (target / ".gitignore").write_text("*\n!.gitignore\n", encoding="utf-8", newline="\n")


def package(source, runtime, version, output):
    apphost = "SixLauncher.exe" if runtime.startswith("win-") else "SixLauncher"
    is_mac = runtime.startswith("osx-")
    dependencies = (apphost,) if is_mac else (apphost, "SixLauncher.dll", "SixLauncher.runtimeconfig.json")
    for dependency in dependencies:
        if not (source / dependency).is_file():
            raise SystemExit(f"Fichier de publication manquant : {dependency}")
    runtime_library = {"win": "coreclr.dll", "linux": "libcoreclr.so"}
    if is_mac and ((source / apphost).stat().st_size < 10_000_000 or any(source.glob("*.dll"))):
        raise SystemExit("Le bundle macOS requiert un exécutable autonome à fichier unique.")
    if not is_mac and not (source / runtime_library[runtime.split("-")[0]]).is_file():
        raise SystemExit("La publication doit embarquer le runtime .NET.")

    output.mkdir(parents=True, exist_ok=True)
    is_linux = runtime.startswith("linux-")
    extension = ".tar.gz" if is_linux else ".zip"
    name = f"SixLauncher-v{version}-{runtime}{extension}"
    destination = output / name
    with tempfile.TemporaryDirectory(prefix="sixlauncher-package-", dir=output) as temp:
        scratch = Path(temp)
        staging = scratch / STAGING_NAME
        staging.mkdir()
        portable_layout(staging)
        if runtime.startswith("osx-"):
            bundle_mac(source, staging, version)
            shutil.copy2(ROOT / "src/Assets/Anton/OFL.txt", staging / "Anton-OFL.txt")
        else:
            copy_publish(source, staging)
            if runtime.startswith("win-"):
                (staging / apphost).replace(staging / "six-launcher.exe")
            if is_linux:
                (staging / apphost).chmod(0o755)

        archive = scratch / name
        if is_linux:
            with tarfile.open(archive, "w:gz", compresslevel=6) as stream:
                def set_apphost_mode(entry):
                    if entry.name == f"{staging.name}/{apphost}":
                        entry.mode = 0o755
                    return entry

                stream.add(staging, arcname=staging.name, filter=set_apphost_mode)
        else:
            with zipfile.ZipFile(archive, "w", zipfile.ZIP_DEFLATED, compresslevel=6) as stream:
                for path in sorted(staging.rglob("*")):
                    name_in_zip = path.relative_to(scratch).as_posix()
                    if runtime.startswith("osx-") and name_in_zip.endswith("/MacOS/SixLauncher"):
                        entry = zipfile.ZipInfo.from_file(path, name_in_zip)
                        entry.create_system = 3
                        entry.external_attr = 0o100755 << 16
                        stream.writestr(entry, path.read_bytes(), compress_type=zipfile.ZIP_DEFLATED)
                    else:
                        stream.write(path, name_in_zip)

        with archive.open("rb") as stream:
            digest = hashlib.file_digest(stream, "sha256").hexdigest()
        archive.replace(destination)
        (scratch / "checksum").write_text(f"{digest}  {name}\n", encoding="ascii")
        (scratch / "checksum").replace(output / (name + ".sha256"))
    print(destination)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("publish", type=Path)
    parser.add_argument("runtime", choices=RUNTIMES)
    parser.add_argument("version")
    parser.add_argument("--output", type=Path, default=ROOT / "dist")
    args = parser.parse_args()
    if not re.fullmatch(r"[0-9]+\.[0-9]+\.[0-9]+(?:-[0-9A-Za-z]+(?:[.-][0-9A-Za-z]+)*)?", args.version):
        parser.error("version attendue : 3.0.0 ou 3.0.0-preview.1")
    package(args.publish, args.runtime, args.version, args.output)


if __name__ == "__main__":
    main()
