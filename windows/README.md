# Windows setup and usage

Local Wispr runs on Windows 10/11 x64 with .NET Framework 4.8. Build from the repository root using Windows PowerShell 5.1 or PowerShell 7:

```powershell
.\scripts\build-windows.ps1 -Test
```

The application is written to `dist\LocalWispr-Windows`. Keep `speech_worker.py` and `LocalWispr.exe.config` beside `LocalWispr.exe`. Python, the speech model and the cleanup server/model are external dependencies.

## Install the speech runtime

Install 64-bit Python with the Windows Python launcher, then run these commands from the repository root. This downloads packages and the speech model once; runtime speech recognition stays offline.

```powershell
py -3 -m venv .venv
.\.venv\Scripts\python.exe -m pip install -r windows\requirements.txt
.\.venv\Scripts\python.exe -c "from huggingface_hub import snapshot_download; snapshot_download('Systran/faster-whisper-small', local_dir='models/faster-whisper-small')"
```

The app finds `.venv\Scripts\python.exe` and `models\faster-whisper-small` beside the application or in the source checkout above `dist`. It also searches the active `VIRTUAL_ENV`, Python on `PATH`, standard Windows Python installation folders, and the Hugging Face model cache. Existing valid paths saved in Settings take priority. Hugging Face cache discovery honors `HF_HUB_CACHE`, `HUGGINGFACE_HUB_CACHE` and `HF_HOME`.

In **Settings**, select the Python executable and speech folder if needed. A complete speech folder contains `model.bin`, `config.json`, `tokenizer.json` and `vocabulary.txt`. The worker uses CPU int8 inference, leaving the GPU available for cleanup.

## Install the cleanup model and server

1. Install [Ollama](https://ollama.com/download/windows) and download the text weights once:

   ```powershell
   ollama pull qwen3.5:0.8b
   ```

2. Download a Windows x64 server build from [llama.cpp releases](https://github.com/ggml-org/llama.cpp/releases). Extract it, keeping its DLLs together, and choose `llama-server.exe` in Settings. A compatible Unsloth server can also be selected. Use a build that supports Qwen 3.5 and the server arguments used in `LocalModel.cs`.
3. Run `dist\LocalWispr-Windows\LocalWispr.exe`. Speech and Qwen load automatically; the window shows their progress and switches to **Ready when you are** when both are loaded.

The app reuses `qwen3.5:0.8b` text GGUF weights from the Ollama cache; Ollama does not need to be running. `OLLAMA_MODELS` is honored. A separately downloaded Qwen 3.5 0.8B GGUF can also be selected in Settings. Vision projectors and draft-model layers are excluded from discovery.

The server executable is discovered beside the app, under `tools\llama` in the checkout, on `PATH`, or in the existing per-user Unsloth installation. Saved valid paths take priority. The dedicated server binds to `127.0.0.1:18392`, uses a 4096-token context and automatic GPU placement, and disables reasoning and idle sleep. Qwen stays in memory while Wispr is open, paused or in the tray. Quitting stops only the processes the app started.

Alternatively, enter an existing local llama.cpp-compatible Qwen server's `/v1` address and model ID. **Find model IDs** queries `/v1/models`. Optional API keys use Windows DPAPI protection for the current user. Remote hosts and redirects are rejected, and requests ignore system HTTP proxies.

## Dictate

1. Open Local Wispr. Wispr is already on, and both models load together. Wait for **Ready when you are**; no start or activation step is needed.
2. Click a text field in another app, hold **Right Ctrl**, speak, then release.
3. Keep the field and cursor in place until recognition and cleanup finish.

The microphone button records a preview inside Wispr. **Copy text** copies the displayed result. The **Tools** menu contains **Test cleanup**, which checks a fixed phrase without recording, and **Test typing…**, which gives you five seconds to focus another text field before inserting a fixed sentence.

Closing the window keeps the app in the system tray with both models ready. Right-click the tray icon and choose **Quit Local Wispr** to exit. Click **Wispr is on** to pause the shortcut, or **Resume Wispr** to turn it back on immediately. Each fresh launch starts enabled. Turning Wispr on enables the shortcut; the microphone records only while holding the shortcut or using the preview button.

If a dependency cannot load, the main window explains the problem and shows **Retry setup**. Correct its paths or endpoint in **Settings**, then save; the app retries automatically. An existing configured local server is reused. A custom endpoint that is unavailable is reported instead of being replaced with the dedicated server.

## Keyboard and microphone

In **Settings**, choose the language, microphone and hold-to-speak key. The default shortcut is Right Ctrl; Right Shift, F8, F9 and F13 are also available.

For Fn, choose **Detect key**, then press and release Fn during the ten-second test. Many keyboards handle Fn internally and never report it to Windows. On those keyboards, use another key or remap Fn to F13 with the keyboard's vendor/firmware tools. Fn+F8 can work when the keyboard reports F8.

The selected key is reserved for dictation while Wispr is active. Detection observes the next key event and does not record typed text. If recording fails, check the input device and enable microphone access for desktop apps in Windows Settings.

## Behavior and limitations

- Recognition and cleanup start after recording, with a two-minute recording limit. English, Thai and automatic language detection are selectable.
- Audio passes to the speech worker through a pipe and stays in memory. The app creates no recordings, transcript history or transcript logs. Preferences persist in `%LOCALAPPDATA%\LocalWispr`.
- Failed cleanup displays an **UNCLEANED TRANSCRIPT**, kept in memory for retry or copying. It is never inserted automatically. External servers may have their own logging policies.
- Cleanup uses Qwen ChatML through `/v1/completions`, with a non-thinking assistant prefix and escaped transcript data. A generation cutoff triggers one retry with a larger budget; partial output is rejected.
- Automatic insertion requires a writable Windows UI Automation field exposing text and selection. Moving focus or the cursor cancels insertion. Password fields are excluded. Some custom editors need manual copying, and administrator apps may block typing from an ordinary user app.
- Insertion sends Unicode keyboard events without using the clipboard or pressing Enter. Newlines, tabs and other control characters are never typed automatically. Partial or unverified sends are never retried automatically. A green confirmation requires exact readback from the destination.
- Clipboard copying is manual by default; automatic copying is opt-in. The original Mac app's experimental acoustic emphasis and spoken Markdown commands are not included.
- Speech recognition and cleanup can change names, numbers or specialist terms. Review the result before using it.

## Checks and development

```powershell
# Compile and run fixture tests without downloaded models or Python.
.\scripts\build-windows.ps1 -Test -Integration

# Optional checks using the installed local dependencies.
.\.build\windows-tests\WindowsTests.exe --speech
.\.build\windows-tests\WindowsTests.exe --voice
.\.build\windows-tests\WindowsTests.exe --model

# Verify automatic startup and pause/resume using the real local dependencies.
.\.build\windows-tests\WindowsTests.exe --startup

# Optional visible runner: starts Qwen and tests English, Thai and generated speech.
.\.build\windows-tests\WindowsVerification.exe
```

The fixture tests cover endpoint restrictions, Unicode event encoding, API handling, configuration migration, dependency discovery and model cache discovery. `--speech` checks offline loading and silence; `--voice` checks speech synthesized with a built-in Windows voice; `--model` checks real Qwen cleanup. These checks use fixed fixtures and do not record the microphone. Live dictation still needs testing with your own microphone, keyboard and target editor.

Quit the main app before overwriting its executable, or use `-OutputDirectory dist\LocalWispr-Windows-candidate`. Relative output paths are resolved from the repository root. CI builds and runs fixture tests with both PowerShell versions.

Speech uses faster-whisper/CTranslate2 and Whisper weights; Qwen and the chosen server have their own licenses. This build does not redistribute third-party binaries or weights. Local Wispr is not affiliated with Wispr Flow.
