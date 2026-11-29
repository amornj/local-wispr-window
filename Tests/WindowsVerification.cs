// Interactive integration runner for environments whose command sandbox blocks localhost.
// Starts the selected local model and sends only fixed public test phrases.
using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace LocalWispr {
    internal static class WindowsVerification {
        [STAThread]
        private static void Main() {
            Application.EnableVisualStyles();
            var window = new Form { Text = "Local Wispr · Integration checks", ClientSize = new Size(720, 440), StartPosition = FormStartPosition.CenterScreen };
            var result = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Font = new Font("Segoe UI", 12) };
            window.Controls.Add(result);
            window.Shown += async delegate {
                var settings = Settings.Load();
                using (var api = new LocalModel(settings))
                using (var speech = new SpeechWorker())
                using (var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3))) {
                    try {
                        result.AppendText("Starting Qwen 3.5 0.8B…\r\n");
                        await api.EnsureReady(timeout.Token); result.AppendText("PASS: Qwen 3.5 0.8B API ready.\r\n");
                        var clock = System.Diagnostics.Stopwatch.StartNew();
                        result.AppendText("Testing three-word dictation…\r\n");
                        string text = await api.Clean("hello good morning", timeout.Token);
                        result.AppendText("PASS: Three words: " + text + " (" + api.LastResponseInfo + ", " + clock.Elapsed.TotalSeconds.ToString("0.0") + " s)\r\n");
                        clock.Restart();
                        text = await api.Clean("um the appointment is on friday please bring your documents", timeout.Token);
                        if (!text.ToLowerInvariant().Contains("friday") || !text.ToLowerInvariant().Contains("documents")) throw new Exception("English cleanup did not preserve the fixture meaning.");
                        result.AppendText("PASS: English cleanup: " + text + " (" + api.LastResponseInfo + ")\r\n");
                        clock.Restart();
                        text = await api.Clean("วันนี้ผมจะไปโรงพยาบาลตอนเก้าโมงเช้า", timeout.Token);
                        if (!text.Any(c => c >= '\u0e00' && c <= '\u0e7f')) throw new Exception("Thai cleanup did not preserve the language.");
                        result.AppendText("PASS: Thai cleanup: " + text + " (" + api.LastResponseInfo + ", " + clock.Elapsed.TotalSeconds.ToString("0.0") + " s)\r\n");
                        await speech.Load(settings);
                        if (await speech.Transcribe(new byte[32000], "en") != "") throw new Exception("Silence recognition hallucinated text.");
                        result.AppendText("PASS: Offline speech loading and silence rejection.\r\n");
                        byte[] pcm;
                        using (var voice = new System.Speech.Synthesis.SpeechSynthesizer())
                        using (var stream = new MemoryStream()) {
                            voice.SetOutputToAudioStream(stream, new System.Speech.AudioFormat.SpeechAudioFormatInfo(16000,
                                System.Speech.AudioFormat.AudioBitsPerSample.Sixteen, System.Speech.AudioFormat.AudioChannel.Mono));
                            voice.Speak("The appointment is on Friday. Please bring your documents."); pcm = stream.ToArray();
                        }
                        text = await speech.Transcribe(pcm, "en");
                        if (!text.ToLowerInvariant().Contains("friday") || !text.ToLowerInvariant().Contains("documents")) throw new Exception("Voice fixture recognition failed.");
                        result.AppendText("PASS: Speech fixture: " + text + "\r\n");
                        text = await api.Clean(text, timeout.Token);
                        result.AppendText("PASS: Speech → Qwen: " + text + "\r\n\r\nAll integration checks passed. No user audio was recorded.");
                    } catch (Exception ex) { result.AppendText("CHECK FAILED: " + ex.Message + "\r\n" + api.LastResponseInfo); }
                }
            };
            Application.Run(window);
        }
    }
}
