#!/usr/bin/env python3
# Copyright (c) Cratis. All rights reserved.
# Licensed under the MIT license. See LICENSE file in the project root for full license information.

from pathlib import Path
import shutil
import subprocess
import tempfile
import zipfile


harness = Path(__file__).resolve().parent
# Build from a clean npm tree every time; no installed files from the checkout enter the archive.
with tempfile.TemporaryDirectory(prefix="cratis-harness-") as work:
    root = Path(work)
    for name in ("package.json", "package-lock.json", "verify.mjs", "THIRD-PARTY.md"):
        shutil.copyfile(harness / name, root / name)
    shutil.copytree(harness / "licenses", root / "licenses")
    subprocess.run(
        ["npm", "ci", "--omit=dev", "--omit=optional", "--ignore-scripts", "--no-bin-links", "--no-audit", "--no-fund"],
        cwd=root,
        check=True,
    )
    with zipfile.ZipFile(harness / "harness.zip", "w") as archive:
        for path in sorted(root.rglob("*")):
            if path.is_symlink():
                raise ValueError(f"Refusing a symbolic link in the harness: {path.relative_to(root)}")
            if path.is_file() and path.name != ".package-lock.json":
                entry = zipfile.ZipInfo(path.relative_to(root).as_posix())
                entry.create_system = 3
                entry.external_attr = 0o100644 << 16
                archive.writestr(entry, path.read_bytes(), zipfile.ZIP_DEFLATED, compresslevel=9)
