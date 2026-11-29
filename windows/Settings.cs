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
        public const string CleanupModelId = "local-wispr-qwen-0.8b";
        public const string CleanupApiBase = "http://127.0.0.1:18392/v1";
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
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LocalWispr"); }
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
            if (ConfigurationVersion >= 2) return;
            // Replace the previous cleanup backend while preserving speech/input preferences.
            ApiBase = CleanupApiBase; ModelId = CleanupModelId;
            ModelPath = ""; ProtectedApiKey = "";
            ConfigurationVersion = 2;
        }
        public void Discover() {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string application = AppDomain.CurrentDomain.BaseDirectory;
            string searchPath = Environment.GetEnvironmentVariable("PATH");
            if (!File.Exists(PythonPath))
                PythonPath = RuntimePaths.FindPython(application, home, searchPath, Environment.GetEnvironmentVariable("VIRTUAL_ENV"));
            if (!RuntimePaths.IsSpeechModel(SpeechModelPath))
                SpeechModelPath = RuntimePaths.FindSpeechModel(application, HubDirectory(home));
            if (!File.Exists(ModelPath))
                ModelPath = FindQwenModel(home);
            if (!File.Exists(ServerPath))
                ServerPath = RuntimePaths.FindServer(application, home, searchPath);
        }
        private static string HubDirectory(string home) {
            return RuntimePaths.HubDirectory(home, Environment.GetEnvironmentVariable("HF_HUB_CACHE"),
                Environment.GetEnvironmentVariable("HUGGINGFACE_HUB_CACHE"), Environment.GetEnvironmentVariable("HF_HOME"));
        }
        internal static string FindQwenModel(string home) {
            string ollama = Environment.GetEnvironmentVariable("OLLAMA_MODELS");
            if (String.IsNullOrWhiteSpace(ollama)) ollama = Path.Combine(home, ".ollama", "models");
            string manifest = Path.Combine(ollama, "manifests", "registry.ollama.ai", "library", "qwen3.5", "0.8b");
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
            string hub = HubDirectory(home);
            foreach (string quant in new[] { "*Q8_0*.gguf", "*Q4_K_M*.gguf", "*Q4*.gguf", "*.gguf" }) {
                string match = RuntimePaths.FindSnapshot(hub, "models--unsloth--Qwen3.5-0.8B-GGUF", quant);
                if (!String.IsNullOrEmpty(match)) return match;
            }
            return "";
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
            File.WriteAllText(temp, new JavaScriptSerializer().Serialize(this), new UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(temp, path, null); else File.Move(temp, path);
        }
    }
}
