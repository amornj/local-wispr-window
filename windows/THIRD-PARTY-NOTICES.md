# Bundled components

Qwen 2.5 0.5B Instruct is provided under Apache 2.0. The Q4_K_M conversion is by
bartowski; upstream model: https://huggingface.co/Qwen/Qwen2.5-0.5B-Instruct .
Exact download URLs and model checksums are recorded in `assets-lightweight.json`.

Whisper weights are MIT licensed, copyright OpenAI; the CTranslate2 conversion is
by Systran: https://huggingface.co/Systran/faster-whisper-tiny .

llama.cpp is MIT licensed, copyright the ggml authors. This CPU runtime comes from
Unsloth's published build. Its source revision and asset checksum are pinned in the
asset manifest. `licenses/` contains the upstream and third-party notices.

The private CPython runtime includes its PSF license as `runtime/python/LICENSE.txt`.
Python dependency versions are in `runtime/python/PACKAGES.json`; their original
licenses are preserved in the bundled package metadata and package directories.
`runtime/python/PATCHES.txt` describes the PCM-only faster-whisper import change.
PyAV, FFmpeg and their codecs are not bundled.

App-local Microsoft Visual C++ runtime DLLs are copyright Microsoft Corporation.
These runtime components retain their original Microsoft licenses; they are used
only to run the packaged native components. No system settings or PATH changes are
made by Local Wispr.

The app does not redistribute any CUDA runtime, vision model or Inkling weights.
This independent project is not affiliated with Wispr Flow.
