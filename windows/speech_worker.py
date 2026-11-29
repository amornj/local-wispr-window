"""Offline speech worker. Audio crosses stdin/stdout only; never written to disk."""
import base64
import contextlib
import json
import sys
import traceback


def emit(value):
    print(json.dumps(value, ensure_ascii=True), flush=True)


def main():
    # Redirected Windows pipes must not depend on the machine's console code page.
    sys.stdin.reconfigure(encoding="utf-8-sig")
    sys.stdout.reconfigure(encoding="utf-8")
    try:
        with contextlib.redirect_stdout(sys.stderr):
            import numpy as np
            from faster_whisper import WhisperModel
            model = WhisperModel(sys.argv[1], device="cpu", compute_type="int8",
                                 cpu_threads=6, local_files_only=True)
        emit({"ready": True})
    except Exception:
        if "--diagnostics" in sys.argv[2:]:
            traceback.print_exc(file=sys.stderr)
        emit({"error": "Cannot load offline speech recognition. Check Python, faster-whisper and the cached model folder in Settings."})
        return 1
    for line in sys.stdin:
        try:
            # .NET Framework may prefix the first redirected stdin write with a UTF-8 BOM.
            request = json.loads(line.lstrip("\ufeff"))
            raw = base64.b64decode(request["pcm"], validate=True)
            if len(raw) % 2 or len(raw) > 16000 * 2 * 121:
                raise ValueError("Invalid PCM")
            audio = np.frombuffer(raw, dtype="<i2").astype(np.float32) / 32768.0
            if len(audio) < 3200 or float(np.sqrt(np.mean(audio * audio))) < 0.003:
                emit({"text": "", "language": request.get("language", "en")})
                continue
            with contextlib.redirect_stdout(sys.stderr):
                segments, info = model.transcribe(
                    audio, language=request.get("language") or None,
                    task="transcribe", beam_size=3, vad_filter=True,
                    condition_on_previous_text=False,
                    vad_parameters={"min_silence_duration_ms": 500})
                text = " ".join(s.text.strip() for s in segments
                                if s.no_speech_prob < 0.7).strip()
            emit({"text": text, "language": info.language})
        except Exception:
            if "--diagnostics" in sys.argv[2:]:
                traceback.print_exc(file=sys.stderr)
            # Do not log transcripts, audio, or potentially sensitive exception details.
            emit({"error": "Speech recognition failed. Check the speech model and try recording again."})
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
