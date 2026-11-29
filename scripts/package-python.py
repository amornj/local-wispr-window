"""Build an isolated, relocatable speech runtime from installed Python wheels.

Only installed distribution records are copied, never user caches or configuration.
Local Wispr supplies PCM arrays, so PyAV/FFmpeg file decoding is not bundled.
"""
import argparse
import importlib.metadata as metadata
import json
import re
import shutil
import sys
import zipfile
from pathlib import Path

from packaging.markers import default_environment
from packaging.requirements import Requirement


def package(destination):
    destination = Path(destination).resolve()
    if destination.exists() and any(destination.iterdir()):
        raise RuntimeError("Use an empty Python runtime output folder.")
    destination.mkdir(parents=True, exist_ok=True)
    source = Path(sys.base_prefix)
    for pattern in ("python.exe", "python3.dll", "python3*.dll", "vcruntime*.dll", "LICENSE.txt"):
        for item in source.glob(pattern):
            shutil.copy2(item, destination / item.name)
    shutil.copytree(source / "DLLs", destination / "DLLs", ignore=shutil.ignore_patterns("_tkinter.pyd", "*.pdb"))
    version = f"python{sys.version_info.major}{sys.version_info.minor}"
    with zipfile.ZipFile(destination / f"{version}.zip", "w", zipfile.ZIP_DEFLATED) as archive:
        for item in (source / "Lib").rglob("*.py"):
            relative = item.relative_to(source / "Lib")
            if any(p in {"site-packages", "test", "tests", "idlelib", "tkinter", "ensurepip", "__pycache__"} for p in relative.parts):
                continue
            archive.write(item, relative.as_posix())
    site = destination / "Lib" / "site-packages"
    site.mkdir(parents=True)
    todo, seen, packages = ["faster-whisper"], set(), []
    environment = default_environment()
    environment["extra"] = ""
    while todo:
        name = todo.pop()
        normalized = re.sub(r"[-_.]+", "-", name.lower())
        if normalized in seen or normalized == "av":
            continue
        seen.add(normalized)
        distribution = metadata.distribution(name)
        for recorded in distribution.files or []:
            relative = Path(str(recorded))
            if relative.is_absolute() or ".." in relative.parts or "__pycache__" in relative.parts or relative.suffix == ".pyc" or relative.name == "direct_url.json":
                continue
            original = Path(distribution.locate_file(recorded))
            if not original.is_file():
                continue
            target = site / relative
            target.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(original, target)
        packages.append({"name": distribution.metadata["Name"], "version": distribution.version,
                         "license": distribution.metadata.get("License-Expression") or distribution.metadata.get("License", "See included license")})
        for required in distribution.requires or []:
            requirement = Requirement(required)
            if requirement.marker is None or requirement.marker.evaluate(environment):
                todo.append(requirement.name)
    audio = site / "faster_whisper" / "audio.py"
    text = audio.read_text(encoding="utf-8")
    if text.count("\nimport av\n") != 1 or text.count("    resampler = av.audio.resampler.AudioResampler(") != 1:
        raise RuntimeError("Unexpected faster-whisper audio decoder. Review the PCM-only patch before building.")
    text = text.replace("\nimport av\n", "\nav = None  # Local Wispr: optional file decoder is imported only when needed.\n")
    text = text.replace("    resampler = av.audio.resampler.AudioResampler(",
                        "    global av\n    import av  # Not used for Local Wispr's in-memory PCM arrays.\n\n    resampler = av.audio.resampler.AudioResampler(")
    audio.write_text(text, encoding="utf-8")
    (destination / f"{version}._pth").write_text(f".\n{version}.zip\nDLLs\nLib/site-packages\nimport site\n", encoding="ascii")
    (destination / "PACKAGES.json").write_text(json.dumps(packages, indent=2), encoding="utf-8")
    (destination / "PATCHES.txt").write_text(
        "Local Wispr PCM-only distribution: faster_whisper/audio.py imports PyAV inside decode_audio() instead of at module import.\n"
        "The application supplies NumPy arrays directly. PyAV, FFmpeg and compressed-file decoding are not included.\n"
        "All original faster-whisper copyright/license notices are preserved in its dist-info directory.\n", encoding="utf-8")
    print(json.dumps({"packages": len(packages), "python": sys.version.split()[0], "bytes": sum(p.stat().st_size for p in destination.rglob("*") if p.is_file())}))


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("output")
    package(parser.parse_args().output)
