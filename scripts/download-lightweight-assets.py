"""Build-time downloads only. End users receive these files inside the ZIP."""
import argparse
import hashlib
import json
import shutil
import urllib.request
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def sha256(path):
    with Path(path).open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def download(url, target, expected=None):
    target = Path(target)
    target.parent.mkdir(parents=True, exist_ok=True)
    if target.exists() and expected and sha256(target) == expected:
        return
    temporary = target.with_suffix(target.suffix + ".part")
    print(f"Downloading {target.name}", flush=True)
    request = urllib.request.Request(url, headers={"User-Agent": "LocalWispr-ReleaseBuilder/1"})
    with urllib.request.urlopen(request, timeout=90) as response, temporary.open("wb") as stream:
        shutil.copyfileobj(response, stream, 1024 * 1024)
    if expected and sha256(temporary) != expected:
        raise RuntimeError(f"Checksum mismatch for {target.name}; release stopped.")
    temporary.replace(target)


def prepare(destination):
    destination = Path(destination).resolve()
    lock = json.loads((ROOT / "windows" / "assets-lightweight.json").read_text())
    download(lock["qwen"]["url"], destination / "models" / lock["qwen"]["file"], lock["qwen"]["sha256"])
    speech = lock["speech"]
    for name in speech["files"]:
        download(f"https://huggingface.co/{speech['repo']}/resolve/{speech['revision']}/{name}",
                 destination / "models" / "whisper-tiny" / name,
                 speech["model_sha256"] if name == "model.bin" else None)
    archive = destination / "llama-cpu.zip"
    download(lock["llama"]["url"], archive, lock["llama"]["sha256"])
    extracted = destination / "llama-source"
    extracted.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(archive) as zipped:
        for entry in zipped.infolist():
            resolved = (extracted / entry.filename).resolve()
            if not resolved.is_relative_to(extracted):
                raise RuntimeError("Unsafe path in the runtime archive.")
        zipped.extractall(extracted)
    licenses = destination / "licenses"
    download("https://huggingface.co/Qwen/Qwen2.5-0.5B-Instruct/resolve/main/LICENSE", licenses / "Qwen-Apache-2.0.txt")
    download("https://raw.githubusercontent.com/openai/whisper/main/LICENSE", licenses / "Whisper-MIT.txt")
    shutil.copy2(extracted / "LICENSE", licenses / "llama.cpp-MIT.txt")
    source = lock["llama"]["source_commit"]
    download(f"https://raw.githubusercontent.com/unslothai/llama.cpp/{source}/licenses/LICENSE-jsonhpp", licenses / "jsonhpp-MIT.txt")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("output")
    prepare(parser.parse_args().output)
