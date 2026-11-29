using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace LocalWispr {
    internal static class PortableSmoke {
        [STAThread]
        private static int Main(string[] args) {
            try { Run(args.Contains("--voice")).GetAwaiter().GetResult(); return 0; }
            catch (Exception ex) { Console.Error.WriteLine("Portable verification failed: " + ex.Message); return 1; }
        }
        private static async Task Run(bool voice) {
            string root = Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory).TrimEnd('\\') + "\\";
            var settings = new Settings(); settings.Discover();
            foreach (string path in new[] { settings.PythonPath, settings.ServerPath, settings.ModelPath, settings.SpeechModelPath }) {
                if (String.IsNullOrWhiteSpace(path) || !Path.GetFullPath(path).StartsWith(root, StringComparison.OrdinalIgnoreCase))
                    throw new Exception("A runtime or model came from outside the extracted app.");
            }
            ModelWeights.Validate(settings.ModelPath);
            // Test our own bundled server without disturbing an open copy of the app.
            var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
            listener.Start();
            int port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            settings.ApiBase = "http://127.0.0.1:" + port + "/v1";
            using (var speech = new SpeechWorker(true))
            using (var model = new LocalModel(settings))
            using (var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(4))) {
                await Task.WhenAll(speech.Load(settings), model.Start(timeout.Token));
                if (!speech.Ready || await speech.Transcribe(new byte[32000], "en") != "")
                    throw new Exception("Bundled offline speech recognition failed the silence check.");
                if (voice) {
                    byte[] pcm;
                    using (var synth = new System.Speech.Synthesis.SpeechSynthesizer())
                    using (var stream = new MemoryStream()) {
                        synth.SetOutputToAudioStream(stream, new System.Speech.AudioFormat.SpeechAudioFormatInfo(16000,
                            System.Speech.AudioFormat.AudioBitsPerSample.Sixteen, System.Speech.AudioFormat.AudioChannel.Mono));
                        synth.Speak("The appointment is on Friday. Please bring your documents."); pcm = stream.ToArray();
                    }
                    string words = await speech.Transcribe(pcm, "en");
                    Array.Clear(pcm, 0, pcm.Length);
                    if (!words.ToLowerInvariant().Contains("friday") || !words.ToLowerInvariant().Contains("documents"))
                        throw new Exception("Bundled Whisper did not recognize the generated speech fixture.");
                    Console.WriteLine("PASS: bundled Whisper recognizes generated English speech.");
                }
                string english = await model.Clean("um the appointment is on friday please bring your documents", timeout.Token);
                if (!english.ToLowerInvariant().Contains("friday") || !english.ToLowerInvariant().Contains("documents"))
                    throw new Exception("Qwen did not preserve the English fixture.");
                string thai = await model.Clean("\u0e2a\u0e27\u0e31\u0e2a\u0e14\u0e35\u0e04\u0e23\u0e31\u0e1a", timeout.Token);
                if (!thai.Any(c => c >= '\u0E00' && c <= '\u0E7F'))
                    throw new Exception("Qwen did not preserve Thai text.");
                Console.WriteLine("PASS: isolated bundled paths, Qwen model identity, offline speech, silence, English and Thai cleanup.");
            }
        }
    }
}
