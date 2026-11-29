using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace LocalWispr {
    // Keep machine-specific discovery separate from saved user preferences.
    internal static class RuntimePaths {
        private static IEnumerable<string> LocalDirectories(string applicationDirectory) {
            var directory = new DirectoryInfo(applicationDirectory);
            // Also find dependencies beside a source checkout's dist/<app> build.
            for (int i = 0; directory != null && i < 3; i++, directory = directory.Parent)
                yield return directory.FullName;
        }

        internal static string FindOnPath(string searchPath, string executable) {
            foreach (string entry in (searchPath ?? "").Split(Path.PathSeparator)) {
                string directory = entry.Trim().Trim('"');
                if (directory.Length == 0) continue;
                try {
                    string candidate = Path.Combine(directory, executable);
                    // The Microsoft Store alias is not an installed Python interpreter.
                    if (candidate.IndexOf(@"\Microsoft\WindowsApps\", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    if (File.Exists(candidate)) return candidate;
                } catch (ArgumentException) { }
            }
            return "";
        }

        internal static string FindPython(string applicationDirectory, string home, string searchPath, string virtualEnvironment) {
            foreach (string directory in LocalDirectories(applicationDirectory)) {
                string candidate = Path.Combine(directory, ".venv", "Scripts", "python.exe");
                if (File.Exists(candidate)) return candidate;
            }
            if (!String.IsNullOrWhiteSpace(virtualEnvironment)) {
                string candidate = Path.Combine(virtualEnvironment, "Scripts", "python.exe");
                if (File.Exists(candidate)) return candidate;
            }
            string onPath = FindOnPath(searchPath, "python.exe");
            if (onPath.Length > 0) return onPath;
            foreach (string root in new[] {
                Path.Combine(home, "AppData", "Local", "Programs", "Python"),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Path.GetPathRoot(Environment.SystemDirectory)
            }) {
                if (!Directory.Exists(root)) continue;
                try {
                    foreach (string directory in Directory.GetDirectories(root, "Python*").OrderByDescending(Directory.GetLastWriteTimeUtc)) {
                        string candidate = Path.Combine(directory, "python.exe");
                        if (File.Exists(candidate)) return candidate;
                    }
                } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
            return "";
        }

        internal static string HubDirectory(string home, string hubCache, string legacyCache, string hfHome) {
            if (!String.IsNullOrWhiteSpace(hubCache)) return hubCache;
            if (!String.IsNullOrWhiteSpace(legacyCache)) return legacyCache;
            if (!String.IsNullOrWhiteSpace(hfHome)) return Path.Combine(hfHome, "hub");
            return Path.Combine(home, ".cache", "huggingface", "hub");
        }

        internal static bool IsSpeechModel(string directory) {
            return !String.IsNullOrWhiteSpace(directory) &&
                new[] { "model.bin", "config.json", "tokenizer.json", "vocabulary.txt" }
                    .All(name => File.Exists(Path.Combine(directory, name)));
        }

        internal static string FindSpeechModel(string applicationDirectory, string hub) {
            foreach (string directory in LocalDirectories(applicationDirectory)) {
                string candidate = Path.Combine(directory, "models", "faster-whisper-small");
                if (IsSpeechModel(candidate)) return candidate;
            }
            string model = FindSnapshot(hub, "models--Systran--faster-whisper-small", "model.bin");
            return IsSpeechModel(model) ? model : "";
        }

        internal static string FindServer(string applicationDirectory, string home, string searchPath) {
            foreach (string directory in LocalDirectories(applicationDirectory)) {
                foreach (string relative in new[] { "llama-server.exe", Path.Combine("tools", "llama", "llama-server.exe") }) {
                    string candidate = Path.Combine(directory, relative);
                    if (File.Exists(candidate)) return candidate;
                }
            }
            string onPath = FindOnPath(searchPath, "llama-server.exe");
            if (onPath.Length > 0) return onPath;
            string unsloth = Path.Combine(home, ".unsloth", "llama.cpp", "build", "bin", "Release", "llama-server.exe");
            return File.Exists(unsloth) ? unsloth : "";
        }

        internal static string FindSnapshot(string hub, string repo, string pattern) {
            string root = Path.Combine(hub, repo, "snapshots");
            if (!Directory.Exists(root)) return "";
            try {
                string match = Directory.GetFiles(root, pattern, SearchOption.AllDirectories)
                    .Where(p => pattern == "model.bin" ? IsSpeechModel(Path.GetDirectoryName(p)) :
                        Path.GetFileName(p).IndexOf("mmproj", StringComparison.OrdinalIgnoreCase) < 0 &&
                        Path.GetFileName(p).IndexOf("draft", StringComparison.OrdinalIgnoreCase) < 0)
                    .OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
                return match == null ? "" : (pattern == "model.bin" ? Path.GetDirectoryName(match) : match);
            } catch (IOException) { return ""; } catch (UnauthorizedAccessException) { return ""; }
        }
    }
}
