"""Verify the actual private runtime's pipe protocol with fixed silence fixtures."""
import base64
import json
import os
from pathlib import Path
import subprocess
import sys


def main():
    model, worker = map(Path, sys.argv[1:])
    silence = base64.b64encode(bytes(32000)).decode("ascii")
    requests = [
        {"pcm": silence, "language": "en"},
        {"pcm": "invalid PCM!", "language": "en"},
        {"pcm": silence, "language": "th"},
    ]
    # Simulate .NET Framework's first-write BOM, then ensure later requests stay aligned.
    payload = "\ufeff" + "\n".join(json.dumps(value) for value in requests) + "\n"
    environment = dict(os.environ, HF_HUB_OFFLINE="1", HF_HUB_DISABLE_TELEMETRY="1", DO_NOT_TRACK="1")
    result = subprocess.run(
        [sys.executable, "-I", "-B", str(worker), str(model), "--diagnostics"],
        input=payload, capture_output=True, encoding="utf-8", timeout=120, env=environment,
    )
    if result.returncode:
        raise RuntimeError("Speech protocol worker failed: " + result.stderr)
    messages = [json.loads(line) for line in result.stdout.splitlines()]
    assert len(messages) == 4 and messages[0].get("ready") is True, messages
    assert messages[1] == {"text": "", "language": "en"}, messages[1]
    assert "error" in messages[2], messages[2]
    assert messages[3] == {"text": "", "language": "th"}, messages[3]
    print("PASS: private-runtime UTF-8 BOM, silence, invalid PCM and subsequent request recovery.")


if __name__ == "__main__":
    main()
