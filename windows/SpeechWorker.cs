using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace LocalWispr {
    public sealed class SpeechWorker : IDisposable {
        private Process worker;
        private readonly bool diagnostics;
        public SpeechWorker() : this(false) { }
        internal SpeechWorker(bool diagnostics) { this.diagnostics = diagnostics; }
        private readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 8000000 };
        public bool Ready { get; private set; }
        private async Task<Dictionary<string, object>> Read(TimeSpan timeout) {
            Task<string> read = worker.StandardOutput.ReadLineAsync();
            if (await Task.WhenAny(read, Task.Delay(timeout)).ConfigureAwait(false) != read) {
                Dispose(); throw new InvalidOperationException("Speech recognition timed out. Reload speech in Settings.");
            }
            string line = await read.ConfigureAwait(false);
            if (line == null) { Dispose(); throw new InvalidOperationException("The speech worker stopped. Reload speech in Settings."); }
            var data = json.Deserialize<Dictionary<string, object>>(line);
            if (data.ContainsKey("error")) throw new InvalidOperationException(Convert.ToString(data["error"]));
            return data;
        }
        public async Task Load(Settings settings) {
            Dispose();
            if (!File.Exists(settings.PythonPath) || !RuntimePaths.IsSpeechModel(settings.SpeechModelPath))
                throw new InvalidOperationException("Choose Python and the cached faster-whisper model folder in Settings.");
            string script = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "speech_worker.py");
            var start = new ProcessStartInfo(settings.PythonPath,
                (Directory.GetFiles(Path.GetDirectoryName(settings.PythonPath), "python*._pth").Length > 0 ? "-I -B -u " : "-B -u ") +
                LocalModel.Quote(script) + " " + LocalModel.Quote(settings.SpeechModelPath) + (diagnostics ? " --diagnostics" : ""));
            start.UseShellExecute = false; start.CreateNoWindow = true;
            start.RedirectStandardInput = true; start.RedirectStandardOutput = true; start.RedirectStandardError = true;
            start.StandardOutputEncoding = Encoding.UTF8; start.StandardErrorEncoding = Encoding.UTF8;
            start.EnvironmentVariables["HF_HUB_OFFLINE"] = "1";
            start.EnvironmentVariables["HF_HUB_DISABLE_TELEMETRY"] = "1";
            start.EnvironmentVariables["DO_NOT_TRACK"] = "1";
            start.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";
            worker = new Process { StartInfo = start };
            worker.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs args) {
                // Enabled only by the fixed-fixture portable verifier, never the dictation UI.
                if (diagnostics && !String.IsNullOrEmpty(args.Data)) Console.Error.WriteLine(args.Data);
            };
            worker.Start(); worker.BeginErrorReadLine();
            try {
                var data = await Read(TimeSpan.FromSeconds(90)).ConfigureAwait(false);
                Ready = data.ContainsKey("ready") && Convert.ToBoolean(data["ready"]);
                if (!Ready) throw new InvalidOperationException("The speech worker did not become ready.");
            } catch { Dispose(); throw; }
        }
        public async Task<string> Transcribe(byte[] pcm, string language) {
            if (!Ready || worker == null || worker.HasExited) throw new InvalidOperationException("Reload speech in Settings first.");
            string request = json.Serialize(new { pcm = Convert.ToBase64String(pcm), language = language });
            await worker.StandardInput.WriteLineAsync(request).ConfigureAwait(false);
            await worker.StandardInput.FlushAsync().ConfigureAwait(false);
            var data = await Read(TimeSpan.FromSeconds(180)).ConfigureAwait(false);
            return Convert.ToString(data["text"]);
        }
        public void Dispose() {
            Ready = false;
            if (worker != null) {
                try { if (!worker.HasExited) { worker.Kill(); worker.WaitForExit(2000); } } catch (InvalidOperationException) { }
                worker.Dispose(); worker = null;
            }
        }
    }
}
