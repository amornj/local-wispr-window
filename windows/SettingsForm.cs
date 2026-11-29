using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace LocalWispr {
    public sealed class SettingsForm : Form {
        private readonly Settings settings;
        private readonly KeyboardMonitor keyboard;
        private readonly TextBox python, speech, server, gguf, endpoint, modelId, apiKey;
        private readonly ComboBox language, microphone, shortcut;
        private readonly CheckBox insert, copy;
        private readonly Label detectStatus;
        private readonly Button detect;
        private readonly System.Windows.Forms.Timer timer;
        private int detectedKey;
        private DateTime detectUntil;
        public bool Saved { get; private set; }
        private readonly TableLayoutPanel table;
        public SettingsForm(Settings settings, KeyboardMonitor keyboard) {
            this.settings = settings; this.keyboard = keyboard;
            detectedKey = settings.Hotkey;
            Text = "Local Wispr · Settings"; ClientSize = new Size(750, 790); MinimumSize = new Size(720, 680);
            BackColor = Theme.Paper; Font = new Font("Segoe UI", 10); AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterParent;
            var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(26, 20, 26, 12) };
            Controls.Add(scroll);
            table = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 3, BackColor = Theme.Paper };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 135));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 115));
            scroll.Controls.Add(table);
            AddHeading("Speak on this PC");
            language = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
            language.Items.AddRange(new object[] { "English", "Thai", "Auto detect" });
            language.SelectedIndex = settings.Language == "th" ? 1 : settings.Language == "" ? 2 : 0;
            Row("Language", language, null);
            microphone = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
            microphone.Items.AddRange(AudioRecorder.Devices());
            microphone.SelectedIndex = Math.Min(Math.Max(0, settings.Microphone + 1), microphone.Items.Count - 1);
            Row("Microphone", microphone, null);
            shortcut = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
            shortcut.Items.AddRange(new object[] { "Right Ctrl", "Right Shift", "F8", "F9", "F13", "Detected key" });
            int[] keys = { 0xA3, 0xA1, 0x77, 0x78, 0x7C };
            int selected = Array.IndexOf(keys, settings.Hotkey); shortcut.SelectedIndex = selected < 0 ? 5 : selected;
            detect = Theme.Button("Detect key"); detect.Click += BeginDetection;
            Row("Hold to speak", shortcut, detect);
            detectStatus = new Label { AutoSize = true, MaximumSize = new Size(630, 0), ForeColor = Theme.Muted,
                Text = "Fn works only if your keyboard reports it to Windows. Click Detect key, then press Fn. If nothing appears, choose another key or remap Fn in your keyboard's firmware." };
            Wide(detectStatus);
            insert = new CheckBox { Text = "Insert at the cursor after shortcut recording", Checked = settings.AutoInsert, AutoSize = true };
            copy = new CheckBox { Text = "Also copy completed text to the clipboard", Checked = settings.AutoCopy, AutoSize = true };
            Wide(insert); Wide(copy);
            AddHeading("Local Qwen 3.5 0.8B model");
            endpoint = Input(settings.ApiBase); Row("API address", endpoint, null);
            modelId = Input(settings.ModelId);
            var find = Theme.Button("Find model IDs"); find.Click += FindModels; Row("Model ID", modelId, find);
            apiKey = Input(settings.GetApiKey()); apiKey.UseSystemPasswordChar = true; Row("API key (optional)", apiKey, null);
            var hint = new Label { AutoSize = true, ForeColor = Theme.Muted, MaximumSize = new Size(630, 0),
                Text = "Qwen loads automatically when Wispr opens and stays in memory until you quit. Existing Ollama weights are detected automatically; Ollama itself does not need to be running. The dedicated server needs no API key." };
            Wide(hint);
            server = Input(settings.ServerPath); Row("llama-server.exe", server, Browse(server, false, "Executable|*.exe"));
            gguf = Input(settings.ModelPath); Row("Qwen 0.8B weights", gguf, Browse(gguf, false, "Model weights|*.gguf;sha256-*|All files|*.*"));
            AddHeading("Offline speech recognition");
            python = Input(settings.PythonPath); Row("Python executable", python, Browse(python, false, "Python|python.exe"));
            speech = Input(settings.SpeechModelPath); Row("Whisper folder", speech, Browse(speech, true, ""));
            Wide(new Label { AutoSize = true, ForeColor = Theme.Muted, MaximumSize = new Size(630, 0),
                Text = "Multilingual faster-whisper small · CPU int8. The model folder contains model.bin, config.json, tokenizer.json and vocabulary.txt. The app uses cached files and never downloads models during dictation." });
            var save = Theme.Button("Save settings"); save.BackColor = Theme.Ink; save.ForeColor = Color.White;
            save.Click += Save; Wide(save);
            timer = new System.Windows.Forms.Timer { Interval = 250 };
            timer.Tick += delegate {
                if (keyboard.Detecting && DateTime.UtcNow > detectUntil) {
                    keyboard.Detecting = false; detect.Enabled = true;
                    detectStatus.Text = "No key event received. If you pressed Fn, this keyboard does not report it as a normal Windows key. Choose another key or remap it in keyboard firmware.";
                }
            };
            keyboard.Detected += OnDetected;
            FormClosed += delegate { keyboard.Detecting = false; keyboard.Detected -= OnDetected; timer.Dispose(); };
        }
        private TextBox Input(string text) { return new TextBox { Text = text, Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle }; }
        private void AddHeading(string text) { Wide(new Label { Text = text, Font = new Font("Segoe UI", 13, FontStyle.Bold), AutoSize = true, Margin = new Padding(0, 16, 0, 8) }); }
        private void Row(string name, Control input, Control action) {
            int row = table.RowCount++; table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.Controls.Add(new Label { Text = name, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 7, 8, 8) }, 0, row);
            input.Margin = new Padding(0, 4, 8, 4); table.Controls.Add(input, 1, row);
            if (action != null) { action.Dock = DockStyle.Top; table.Controls.Add(action, 2, row); }
        }
        private void Wide(Control control) {
            int row = table.RowCount++; table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            control.Margin = new Padding(0, 6, 0, 8); table.Controls.Add(control, 0, row); table.SetColumnSpan(control, 3);
        }
        private Button Browse(TextBox target, bool folder, string filter) {
            var button = Theme.Button("Browse…"); button.Click += delegate {
                if (folder) { using (var dialog = new FolderBrowserDialog()) { dialog.SelectedPath = target.Text; if (dialog.ShowDialog(this) == DialogResult.OK) target.Text = dialog.SelectedPath; } }
                else { using (var dialog = new OpenFileDialog { Filter = filter }) { if (dialog.ShowDialog(this) == DialogResult.OK) target.Text = dialog.FileName; } }
            }; return button;
        }
        private void BeginDetection(object sender, EventArgs args) {
            keyboard.Detecting = true; detectUntil = DateTime.UtcNow.AddSeconds(10); detect.Enabled = false;
            detectStatus.Text = "Press and release Fn now (10 seconds). If Windows reports a key, it will appear here.";
            timer.Start();
        }
        private void OnDetected(int key) {
            BeginInvoke((Action)delegate {
                detectedKey = key; shortcut.SelectedIndex = 5; detect.Enabled = true;
                detectStatus.Text = "Detected: " + KeyboardMonitor.Name(key) + ". Save to use it for hold-to-speak.";
            });
        }
        private async void FindModels(object sender, EventArgs args) {
            try {
                var temporary = new Settings { ApiBase = endpoint.Text.Trim(), ModelId = modelId.Text.Trim() };
                temporary.SetApiKey(apiKey.Text);
                using (var api = new LocalModel(temporary))
                using (var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(8))) {
                    string[] models = await api.Models(cancellation.Token);
                    if (models.Length == 1) modelId.Text = models[0];
                    else MessageBox.Show(this, String.Join(Environment.NewLine, models), "Available local model IDs");
                }
            } catch (Exception ex) { MessageBox.Show(this, ex.Message, "Cannot connect to the local API"); }
        }
        private void Save(object sender, EventArgs args) {
            try {
                LocalModel.ValidateBase(endpoint.Text.Trim());
                if (!File.Exists(python.Text.Trim()) || !RuntimePaths.IsSpeechModel(speech.Text.Trim()))
                    throw new InvalidOperationException("Choose an existing Python executable and a Whisper folder containing model.bin, config.json, tokenizer.json and vocabulary.txt.");
                if (String.IsNullOrWhiteSpace(modelId.Text)) throw new InvalidOperationException("Enter a model ID.");
                settings.PythonPath = python.Text.Trim(); settings.SpeechModelPath = speech.Text.Trim();
                settings.ServerPath = server.Text.Trim(); settings.ModelPath = gguf.Text.Trim();
                settings.ApiBase = endpoint.Text.Trim(); settings.ModelId = modelId.Text.Trim(); settings.SetApiKey(apiKey.Text);
                settings.Language = language.SelectedIndex == 1 ? "th" : language.SelectedIndex == 2 ? "" : "en";
                settings.Microphone = microphone.SelectedIndex - 1;
                int[] keys = { 0xA3, 0xA1, 0x77, 0x78, 0x7C };
                settings.Hotkey = shortcut.SelectedIndex < 5 ? keys[shortcut.SelectedIndex] : detectedKey;
                settings.HotkeyName = KeyboardMonitor.Name(settings.Hotkey);
                settings.AutoInsert = insert.Checked; settings.AutoCopy = copy.Checked;
                settings.Save(); Saved = true; Close();
            } catch (Exception ex) { MessageBox.Show(this, ex.Message, "Check settings"); }
        }
    }
}
