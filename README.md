# Local Wispr Lightweight for Windows

**[Download the complete Windows app](https://github.com/amornj/local-wispr-window/releases/latest/download/LocalWispr-Lightweight-Windows-x64.zip)**

A portable offline dictation app for Windows 10/11 x64. This branch supports **Qwen 2.5 0.5B Instruct only**. The download includes the app, Qwen weights, Whisper tiny speech weights, and both runtimes. No Python installation, Ollama, account, API key or separate model download is needed.

1. Download the ZIP above and extract the entire folder.
2. Open **LocalWispr.exe**. Wispr is already on; speech and Qwen load automatically.
3. Wait for **Ready when you are**, click a text field, hold **Right Ctrl**, speak, then release.

Models stay ready in memory while paused or in the tray. Use **Wispr is on** to pause, **Resume Wispr** to resume, or **Tools → Quit Local Wispr** to exit. Keep the `runtime` and `models` folders beside the EXE.

The branch contains source code. The ready-to-run app is the GitHub Release ZIP linked above, with a SHA-256 checksum on the [release page](https://github.com/amornj/local-wispr-window/releases/latest).

Audio and transcripts stay on the computer. The app keeps no recordings or transcript history. Clipboard copying is manual by default. Windows microphone permission may need to be enabled for desktop apps.

Whisper tiny favors a smaller download and CPU speed. Review the result, especially Thai, medical terms, names, numbers and doses.

See the [Windows guide](windows/README.md) for details or [build a complete offline ZIP](windows/README.md#build-the-offline-zip). The [main branch](https://github.com/amornj/local-wispr-window/tree/main) retains the Qwen 3.5 edition with external model/runtime setup.

Third-party licenses and notices are included in the app download. This is an independent project, not affiliated with Wispr Flow.
