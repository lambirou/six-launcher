import hashlib
import tarfile
import tempfile
import unittest
import zipfile
from pathlib import Path
from unittest.mock import patch

import package


class PortableArchiveTest(unittest.TestCase):
    def test_portable_defaults_without_local_templates(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            (root / "LICENSE").write_bytes(b"license")
            source = root / "publish"
            source.mkdir()
            for name in ("SixLauncher", "SixLauncher.exe", "SixLauncher.dll",
                         "SixLauncher.runtimeconfig.json", "coreclr.dll", "libcoreclr.so",
                         "six-launcher.ini", "apps/local", "data/local"):
                path = source / name
                path.parent.mkdir(exist_ok=True)
                path.write_bytes(b"local")

            with patch.object(package, "ROOT", root):
                for runtime, extension in (("win-x64", "zip"), ("linux-x64", "tar.gz")):
                    with self.subTest(runtime=runtime):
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
                        self.assertEqual((staging / "LICENSE").read_bytes(), b"license")
                        self.assertEqual((staging / "six-launcher.ini").read_text(), "larp-amd\n")
                        for folder in ("apps", "data"):
                            self.assertEqual([p.name for p in (staging / folder).iterdir()], [".gitignore"])
