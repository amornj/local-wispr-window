using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Security.Cryptography;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace LocalWispr {
    public sealed class Settings {
        public const string CleanupModelId = "local-wispr-qwen2.5-0.5b";
        public const int ServerPort = 18393;
        public const string CleanupApiBase = "http://127.0.0.1:18393/v1";
        public int ConfigurationVersion = 0;
        public string PythonPath = "";
        public string SpeechModelPath = "";
        public string ServerPath = "";
        public string ModelPath = "";
        public string ApiBase = CleanupApiBase;
        public string ModelId = CleanupModelId;
        public string ProtectedApiKey = "";
        public string Language = "en";
        public int Hotkey = 0xA3;
        public string HotkeyName = "Right Ctrl";
        public bool AutoInsert = true;
        public bool AutoCopy = false;
        public int Microphone = -1;

        public static string DataDirectory {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LocalWisprLightweight"); }
        }
        public static Settings Load() {
            Settings result = new Settings();
            string path = Path.Combine(DataDirectory, "settings.json");
            if (File.Exists(path)) {
                try { result = new JavaScriptSerializer().Deserialize<Settings>(File.ReadAllText(path)) ?? result; }
                catch (Exception) { /* A damaged preferences file must not prevent startup. */ }
            }
            result.MigrateCleanupModel();
            result.Discover();
            return result;
        }
        internal void MigrateCleanupModel() {
            if (ConfigurationVersion >= 3) { ApiBase = CleanupApiBase; ModelId = CleanupModelId; ProtectedApiKey = ""; return; }
            // Replace the previous cleanup backend while preserving speech/input preferences.
            ApiBase = CleanupApiBase; ModelId = CleanupModelId;
            ModelPath = ""; ProtectedApiKey = "";
            ConfigurationVersion = 3;
        }
        public void Discover() {
            Discover(AppDomain.CurrentDomain.BaseDirectory, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        }
        internal void Discover(string applicationDirectory, string home) {
            PythonPath = Resolve(PythonPath, applicationDirectory);
            SpeechModelPath = Resolve(SpeechModelPath, applicationDirectory);
            ServerPath = Resolve(ServerPath, applicationDirectory);
            ModelPath = Resolve(ModelPath, applicationDirectory);
            string hub = RuntimePaths.HubDirectory(home, Environment.GetEnvironmentVariable("HF_HUB_CACHE"),
                Environment.GetEnvironmentVariable("HUGGINGFACE_HUB_CACHE"), Environment.GetEnvironmentVariable("HF_HOME"));
            if (!File.Exists(PythonPath)) {
                PythonPath = Path.Combine(applicationDirectory, "runtime", "python", "python.exe");
                if (!File.Exists(PythonPath)) PythonPath = RuntimePaths.FindPython(applicationDirectory, home,
                    Environment.GetEnvironmentVariable("PATH"), Environment.GetEnvironmentVariable("VIRTUAL_ENV"));
            }
            if (!RuntimePaths.IsSpeechModel(SpeechModelPath)) {
                SpeechModelPath = Path.Combine(applicationDirectory, "models", "whisper-tiny");
                if (!RuntimePaths.IsSpeechModel(SpeechModelPath))
                    SpeechModelPath = RuntimePaths.FindSnapshot(hub, "models--Systran--faster-whisper-tiny", "model.bin");
                if (String.IsNullOrEmpty(SpeechModelPath))
                    SpeechModelPath = RuntimePaths.FindSnapshot(hub, "models--Systran--faster-whisper-small", "model.bin");
            }
            if (!File.Exists(ModelPath)) {
                ModelPath = Path.Combine(applicationDirectory, "models", "qwen2.5-0.5b-instruct-q4_k_m.gguf");
                if (!File.Exists(ModelPath)) ModelPath = FindQwenModel(home);
            }
            if (!File.Exists(ServerPath)) {
                ServerPath = Path.Combine(applicationDirectory, "runtime", "llama", "llama-server.exe");
                if (!File.Exists(ServerPath))
                ServerPath = Path.Combine(home, ".unsloth", "llama.cpp", "build", "bin", "Release", "llama-server.exe");
            }
        }
        private static string Resolve(string path, string directory) {
            return String.IsNullOrWhiteSpace(path) || Path.IsPathRooted(path) ? path : Path.Combine(directory, path);
        }
        internal static string FindQwenModel(string home) {
            string ollama = Environment.GetEnvironmentVariable("OLLAMA_MODELS");
            if (String.IsNullOrWhiteSpace(ollama)) ollama = Path.Combine(home, ".ollama", "models");
            string manifest = Path.Combine(ollama, "manifests", "registry.ollama.ai", "library", "qwen2.5", "0.5b");
            if (File.Exists(manifest)) {
                try {
                    var data = new JavaScriptSerializer().DeserializeObject(File.ReadAllText(manifest)) as Dictionary<string, object>;
                    foreach (var layer in ((IEnumerable)data["layers"]).Cast<Dictionary<string, object>>()) {
                        if (Convert.ToString(layer["mediaType"]) != "application/vnd.ollama.image.model") continue;
                        string digest = Convert.ToString(layer["digest"]);
                        if (!Regex.IsMatch(digest, @"\Asha256:[a-fA-F0-9]{64}\z")) continue;
                        string path = Path.Combine(ollama, "blobs", digest.Replace(':', '-'));
                        if (File.Exists(path)) return path;
                    }
                } catch (Exception) { /* Try a separately cached GGUF instead. */ }
            }
            string hub = Path.Combine(home, ".cache", "huggingface", "hub");
            foreach (string quant in new[] { "*q4_k_m*.gguf", "*q8_0*.gguf", "*.gguf" }) {
                string match = FindSnapshot(hub, "models--Qwen--Qwen2.5-0.5B-Instruct-GGUF", quant);
                if (!String.IsNullOrEmpty(match)) return match;
            }
            return "";
        }
        private static string FindSnapshot(string hub, string repo, string pattern) {
            string root = Path.Combine(hub, repo, "snapshots");
            if (!Directory.Exists(root)) return "";
            try {
                string match = Directory.GetFiles(root, pattern, SearchOption.AllDirectories)
                    .Where(p => pattern == "model.bin" || (Path.GetFileName(p).IndexOf("mmproj", StringComparison.OrdinalIgnoreCase) < 0 && Path.GetFileName(p).IndexOf("draft", StringComparison.OrdinalIgnoreCase) < 0))
                    .OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
                return match == null ? "" : (pattern == "model.bin" ? Path.GetDirectoryName(match) : match);
            } catch (IOException) { return ""; } catch (UnauthorizedAccessException) { return ""; }
        }
        public string GetApiKey() {
            if (String.IsNullOrEmpty(ProtectedApiKey)) return "";
            try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(ProtectedApiKey), null, DataProtectionScope.CurrentUser)); }
            catch (Exception) { return ""; }
        }
        public void SetApiKey(string key) {
            ProtectedApiKey = String.IsNullOrWhiteSpace(key) ? "" : Convert.ToBase64String(
                ProtectedData.Protect(Encoding.UTF8.GetBytes(key.Trim()), null, DataProtectionScope.CurrentUser));
        }
        public void Save() {
            Directory.CreateDirectory(DataDirectory);
            string path = Path.Combine(DataDirectory, "settings.json");
            string temp = path + ".tmp";
            var serializer = new JavaScriptSerializer();
            var data = serializer.Deserialize<Dictionary<string, object>>(serializer.Serialize(this));
            string directory = Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory).TrimEnd('\\') + "\\";
            foreach (string key in new[] { "PythonPath", "SpeechModelPath", "ServerPath", "ModelPath" }) {
                string storedPath = Convert.ToString(data[key]);
                if (!String.IsNullOrEmpty(storedPath) && storedPath.StartsWith(directory, StringComparison.OrdinalIgnoreCase))
                    data[key] = storedPath.Substring(directory.Length);
            }
            File.WriteAllText(temp, serializer.Serialize(data), new UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(temp, path, null); else File.Move(temp, path);
        }
    }
}
