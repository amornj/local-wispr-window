# Local Wispr for Windows

Local dictation for Windows 10/11 x64. Hold **Right Ctrl**, speak, then release to insert cleaned text at the cursor. The app runs in the system tray and supports English, Thai and automatic language detection.

Open the app and Wispr is already on. Speech and Qwen load automatically, with a clear ready indicator when you can start speaking. Models stay in memory while the app is open, including when paused or closed to the tray.

- **Speech:** faster-whisper with the multilingual Whisper small model, running offline on the CPU.
- **Cleanup:** Qwen 3.5 0.8B through a local llama.cpp-compatible server.
- **Interface:** native C# Windows Forms on .NET Framework 4.8.
- **Privacy:** no paid API, account, cloud fallback or transcript history. Models must be installed before use.

## Build

Clone this repository on Windows and run:

```powershell
git clone https://github.com/amornj/local-wispr-window.git
cd local-wispr-window
.\scripts\build-windows.ps1 -Test
.\dist\LocalWispr-Windows\LocalWispr.exe
```

You can also run `Build-Windows.cmd -Test`. Both Windows PowerShell 5.1 and PowerShell 7 are supported. The build uses the C# compiler included with .NET Framework; no .NET SDK is required.

The executable needs a Python speech runtime, downloaded speech weights, and a local Qwen server/model. Follow the [Windows setup and usage guide](windows/README.md) before dictating. The build creates an application folder, not a self-contained installer.

## Repository

| Path | Contents |
| --- | --- |
| `windows/` | Windows application, speech worker and Python requirements |
| `scripts/` | Windows build and icon generation |
| `Tests/` | Automated checks and optional local model/speech checks |
| `.github/workflows/windows.yml` | Windows builds and tests in both PowerShell versions |

Generated applications, Python environments, downloaded runtimes and model weights are ignored by Git. This Windows fork was adapted from the [original macOS project](https://github.com/amornj/local-wispr); its Swift sources and Apple build scripts remain in Git history.

This is an independent personal project, not affiliated with Wispr Flow. Third-party runtimes and model weights have their own licenses and are not redistributed in this source repository.
