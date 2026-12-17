import hashlib
import tarfile
import tempfile
import unittest
import zipfile
from pathlib import Path
from unittest.mock import patch

import package


class PortableArchiveTest(unittest.TestCase):
    def test_rejects_external_runtime(self):
        with tempfile.TemporaryDirectory() as tmp:
            source = Path(tmp)
            for runtime, library in (("win-x64", "coreclr.dll"), ("linux-x64", "libcoreclr.so"),
                                     ("osx-arm64", "libcoreclr.dylib")):
                with self.subTest(runtime=runtime):
                    host = "SixLauncher.exe" if runtime == "win-x64" else "SixLauncher"
                    with (source / host).open("wb") as stream:
                        stream.truncate(10_000_000)
                    (source / library).touch()
                    with self.assertRaisesRegex(SystemExit, "fichier unique"):
                        package.package(source, runtime, "1.0.0", source)
                    (source / library).unlink()

    def test_portable_defaults_without_local_templates(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            (root / "LICENSE").write_bytes(b"license")
            source = root / "publish"
            source.mkdir()
            license_path = root / "src/Assets/Anton/OFL.txt"
            license_path.parent.mkdir(parents=True)
            license_path.write_bytes(b"font license")
            for name in ("debug.pdb", "six-launcher.ini", "apps/local", "data/local"):
                path = source / name
                path.parent.mkdir(exist_ok=True)
                path.write_bytes(b"local")

            with patch.object(package, "ROOT", root), patch.object(package.subprocess, "run"):
                for runtime in package.RUNTIMES:
                    with self.subTest(runtime=runtime):
                        extension = "tar.gz" if runtime.startswith("linux-") else "zip"
                        host = "SixLauncher.exe" if runtime == "win-x64" else "SixLauncher"
                        with (source / host).open("wb") as stream:
                            stream.truncate(10_000_000)
                        package.package(source, runtime, "1.0.0", root)
                        archive = root / f"SixLauncher-v1.0.0-{runtime}.{extension}"
                        digest = hashlib.sha256(archive.read_bytes()).hexdigest()
                        self.assertEqual(Path(str(archive) + ".sha256").read_text().strip(),
                                         f"{digest}  {archive.name}")
                        if extension == "zip":
                            with zipfile.ZipFile(archive) as bundle:
                                bundle.extractall(root / runtime)
                        else:
                            with tarfile.open(archive) as bundle:
                                bundle.extractall(root / runtime, filter="data")
                        staging = root / runtime / "six-launcher"
                        expected = {"LICENSE", "Anton-OFL.txt", "six-launcher.ini",
                                    "apps/.gitignore", "data/.gitignore"}
                        if runtime.startswith("osx-"):
                            expected.update({"SixLauncher.app/Contents/Info.plist",
                                             "SixLauncher.app/Contents/MacOS/SixLauncher"})
                        else:
                            expected.add("six-launcher.exe" if runtime == "win-x64" else "SixLauncher")
                        self.assertEqual({p.relative_to(staging).as_posix()
                                          for p in staging.rglob("*") if p.is_file()}, expected)
                        self.assertEqual((staging / "LICENSE").read_bytes(), b"license")
                        self.assertEqual((staging / "six-launcher.ini").read_text(), "larp-amd\n")
                        for folder in ("apps", "data"):
                            self.assertEqual([p.name for p in (staging / folder).iterdir()], [".gitignore"])
