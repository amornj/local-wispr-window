# Local Wispr Lightweight

Download the [complete Windows ZIP](https://github.com/amornj/local-wispr-window/releases/latest/download/LocalWispr-Lightweight-Windows-x64.zip), extract all files, and open `LocalWispr.exe`. Windows 10/11 x64 with .NET Framework 4.8 is required; no administrator install, Python, Ollama or model-site access is needed. The application is unsigned.

## Included in the download

| Component | Bundled files |
| --- | --- |
| Native Windows application | `LocalWispr.exe`, configuration, icon and speech worker |
| Cleanup | Qwen 2.5 0.5B Instruct Q4_K_M GGUF |
| Speech | Multilingual Whisper tiny model |
| Speech runtime | Private CPython and faster-whisper/CTranslate2 dependencies |
| Cleanup runtime | CPU llama.cpp server and required DLLs |
| Notices | Upstream licenses, package list and patch notice |

Models and runtimes are packaged on the build computer before distribution. The hospital computer does not download anything on first run or in the background. Keep the whole extracted folder together; open the EXE after extraction.

## Use

Wispr opens enabled and loads speech and Qwen together. The window shows loading progress and **Ready when you are** when both models are available. Hold **Right Ctrl** in another app's text field to record, then release to recognize, clean and insert the text. Keep the field and cursor in place until processing finishes.

Click the microphone for a preview inside Wispr. **Copy text** copies the result. **Settings** selects English, Thai or automatic language detection, the microphone, and the hold-to-speak key. **Tools** contains fixed typing/cleanup checks and a quit command.

Click **Wispr is on** to pause the shortcut. **Resume Wispr** resumes immediately with both models still loaded. Closing the window keeps it in the tray; quitting ends the app's own speech/model processes. Each fresh launch starts enabled. Being enabled does not record continuously: recording starts only with the shortcut or preview button.

## Keyboard and insertion

Right Ctrl is the default shortcut. Right Shift, F8, F9 and F13 are also available. Fn works only when the keyboard reports a Windows key event; use **Detect key** or remap Fn with the keyboard's vendor tools.

Automatic insertion needs a writable Windows UI Automation field exposing text and selection. Changing focus or moving the cursor cancels insertion. Password fields are excluded. Some custom editors need manual copying, and administrator apps may block typing from an ordinary user app. Unicode is inserted without using the clipboard or pressing Enter. Multiline results require manual copying.

## Local data and model behavior

Audio and transcripts remain in memory and are passed to a private speech worker through a pipe. No recordings, transcript history or transcript logs are created. Preferences are stored in `%LOCALAPPDATA%\LocalWisprLightweight`, separately from the main edition. Bundled paths are stored relatively so the extracted folder can move.

Qwen uses the dedicated loopback endpoint `127.0.0.1:18393`. The CPU server has idle sleep disabled so its model stays loaded while the app is open, paused or in the tray. Only Qwen 2.5 0.5B Instruct GGUF metadata is accepted; larger variants and Qwen 3.5 are rejected. Settings do not expose arbitrary cleanup APIs or model IDs.

Cleanup uses Qwen 2.5 ChatML without thinking tokens. A generation cutoff triggers one bounded retry; partial text is rejected. Failed cleanup is shown as **UNCLEANED TRANSCRIPT** for copying or retry and is never inserted automatically. Clipboard copying is manual unless explicitly enabled.

Whisper tiny favors download size and CPU speed over accuracy. Review Thai, specialist terms, names, numbers and doses. Both speech recognition and the small cleanup model can change wording. Recording has a two-minute limit, with processing after you release the shortcut.

## If setup needs attention

Re-extract the complete ZIP if bundled files are missing. The main window explains failures and provides **Retry setup**. Check the selected microphone and Windows microphone access for desktop apps if recording fails. The **Tools** menu can test typing or cleanup without recording.

The source tree and a developer-only EXE build do not include weights. Distribute the complete release ZIP to end users.

## Build the offline ZIP

On an internet-connected Windows build computer with Python 3.14 x64:

```powershell
py -3.14 -m venv .venv-release
.\.venv-release\Scripts\python.exe -m pip install --only-binary=:all: --no-deps -r windows\requirements-lightweight.txt
.\scripts\package-lightweight.ps1 -PythonPath .\.venv-release\Scripts\python.exe -DownloadAssets
```

The packager downloads the pinned assets in `assets-lightweight.json`, verifies checksums, builds and tests the application, packages an isolated Python runtime, verifies the real bundled models, and creates:

- `dist/LocalWispr-Lightweight-Windows-x64.zip`
- `dist/LocalWispr-Lightweight-Windows-x64.zip.sha256`

The package must pass verification and remain below 800 MB before it can be published. Model weights and generated binaries belong in GitHub Releases. The release workflow builds a new downloadable ZIP from this branch; users follow the download link in the branch README.

To compile only the application and fixture tests:

```powershell
.\scripts\build-windows.ps1 -Test
```

`PortableSmoke.exe` in the complete package checks that all runtime/model paths resolve inside the extracted folder, validates the Qwen identity, loads offline speech, rejects silence, and checks English/Thai cleanup. It uses fixed test phrases and does not record the microphone.

The private speech runtime supplies in-memory PCM directly. Its faster-whisper file decoder is imported lazily so the ZIP can omit unused PyAV/FFmpeg binaries. Original notices and the patch description are included. See `THIRD-PARTY-NOTICES.md` and `runtime/python/PACKAGES.json` for component details.
