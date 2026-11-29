using System;
using System.Drawing;
using System.Windows.Forms;

namespace LocalWispr {
    public sealed class SettingsForm : Form {
        private readonly Settings settings;
        private readonly KeyboardMonitor keyboard;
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
            Text = "Local Wispr Lightweight · Settings"; ClientSize = new Size(690, 540); MinimumSize = new Size(650, 520);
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
            AddHeading("Included and ready offline");
            Wide(new Label { AutoSize = true, ForeColor = Theme.Muted, MaximumSize = new Size(590, 0),
                Text = "Qwen 2.5 0.5B and multilingual speech are included in this app. They load automatically and stay ready while Wispr is open. No model download or account is needed." });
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
        private void Save(object sender, EventArgs args) {
            try {
                settings.ApiBase = Settings.CleanupApiBase; settings.ModelId = Settings.CleanupModelId; settings.SetApiKey("");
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
