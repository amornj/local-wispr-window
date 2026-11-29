using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace LocalWispr {
    public static class Theme {
        public static readonly Color Paper = Color.FromArgb(246, 245, 240);
        public static readonly Color Ink = Color.FromArgb(43, 48, 46);
        public static readonly Color Muted = Color.FromArgb(120, 124, 117);
        public static readonly Color Accent = Color.FromArgb(192, 83, 42);
        public static readonly Color Line = Color.FromArgb(220, 221, 211);
        public static readonly Color Ready = Color.FromArgb(55, 112, 76);
        public static readonly Color ReadySurface = Color.FromArgb(232, 241, 231);
        public static Button Button(string text) {
            return new Button { Text = text, AutoSize = true, MinimumSize = new Size(96, 34), FlatStyle = FlatStyle.Flat,
                BackColor = Color.White, ForeColor = Ink, Cursor = Cursors.Hand,
                FlatAppearance = { BorderColor = Line, BorderSize = 1 }, Padding = new Padding(8, 3, 8, 3) };
        }
    }
    public sealed class MicButton : Button {
        public bool Recording;
        public float Level;
        public MicButton() { FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0; Size = new Size(116, 116); Cursor = Cursors.Hand; AccessibleName = "Start or stop preview recording"; }
        protected override void OnPaint(PaintEventArgs e) {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.Clear(Theme.Paper);
            int outer = Recording ? (int)(103 + 10 * Level) : 103;
            if (Recording) using (var halo = new SolidBrush(Color.FromArgb(239, 218, 205))) e.Graphics.FillEllipse(halo, (Width - outer) / 2, (Height - outer) / 2, outer, outer);
            using (var brush = new SolidBrush(Enabled ? (Recording ? Theme.Accent : Theme.Ink) : Theme.Muted)) e.Graphics.FillEllipse(brush, 13, 13, 90, 90);
            using (var pen = new Pen(Color.White, 3)) {
                if (Recording) e.Graphics.FillRectangle(Brushes.White, 47, 47, 22, 22);
                else {
                    e.Graphics.DrawEllipse(pen, 51, 37, 14, 28);
                    e.Graphics.DrawArc(pen, 43, 45, 30, 29, 0, 180);
                    e.Graphics.DrawLine(pen, 58, 74, 58, 81); e.Graphics.DrawLine(pen, 49, 81, 67, 81);
                }
            }
        }
    }
    public sealed class MainForm : Form {
        private readonly Settings settings;
        private readonly LocalModel model;
        private readonly SpeechWorker speech = new SpeechWorker();
        private readonly AudioRecorder recorder = new AudioRecorder();
        private readonly KeyboardMonitor keyboard = new KeyboardMonitor();
        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        private readonly Label headline, hint, status, error, detail, outputLabel, emptyState, modelStatus;
        private readonly TextBox output;
        private readonly Button activate, retrySetup, settingsButton, retry, clearButton, copyButton, toolsButton;
        private readonly ToolStripMenuItem toggleMenu, testTypingMenu, testCleanupMenu;
        private readonly MicButton mic;
        private readonly NotifyIcon tray;
        private readonly Icon idleIcon, recordingIcon, processingIcon, insertedIcon;
        private readonly System.Windows.Forms.Timer timer;
        private bool enabled = true, startingModel = true, loadingSpeech = true;
        private bool busy, modelReady, fromShortcut, exiting, settingsOpen, testing;
        private string speechError, modelError, keyboardError;
        private bool balloonShown;
        private DateTime recordStart, indicatorUntil;
        private string phase = "", pendingTranscript;
        private TextDestination destination;
        private int focusTick;
        public MainForm(Settings settings) {
            this.settings = settings; model = new LocalModel(settings);
            Text = "Local Wispr Lightweight"; BackColor = Theme.Paper; ForeColor = Theme.Ink;
            Font = new Font("Segoe UI", 10); ClientSize = new Size(920, 660); MinimumSize = new Size(800, 600);
            AutoScaleMode = AutoScaleMode.Dpi; StartPosition = FormStartPosition.CenterScreen;
            idleIcon = MakeIcon(Theme.Ink); recordingIcon = MakeIcon(Theme.Accent);
            processingIcon = MakeIcon(Color.FromArgb(199, 150, 51)); insertedIcon = MakeIcon(Color.FromArgb(65, 133, 86));
            Icon = idleIcon;
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(40, 28, 40, 22), ColumnCount = 1, RowCount = 8 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 160));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 1));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            Controls.Add(layout);
            var header = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4 };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 112));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 94));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 142));
            header.Controls.Add(new Label { Text = "Local Wispr", Font = new Font("Segoe UI", 23, FontStyle.Bold), AutoSize = true, ForeColor = Theme.Ink }, 0, 0);
            header.Controls.Add(new Label { Text = "●  Offline", ForeColor = Theme.Muted, AutoSize = true, Anchor = AnchorStyles.Right }, 1, 0);
            settingsButton = Theme.Button("Settings"); settingsButton.MinimumSize = new Size(85, 34); settingsButton.Click += OpenSettings;
            header.Controls.Add(settingsButton, 2, 0);
            activate = Theme.Button("●  Wispr is on"); activate.Name = "wisprToggle"; activate.Click += delegate { SetEnabled(!enabled); };
            header.Controls.Add(activate, 3, 0); layout.Controls.Add(header, 0, 0);
            var control = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(0, 18, 0, 14) };
            control.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 142)); control.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            mic = new MicButton { Name = "microphone" }; mic.Click += delegate { if (recorder.Recording) FinishRecording(); else StartRecording(false); }; control.Controls.Add(mic, 0, 0);
            var controlText = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(0, 12, 0, 0) };
            headline = new Label { Name = "headline", AutoSize = true, Font = new Font("Segoe UI", 24), Margin = new Padding(0, 0, 0, 10) };
            hint = new Label { AutoSize = true, ForeColor = Theme.Muted, MaximumSize = new Size(620, 0), Margin = new Padding(0, 0, 0, 8) };
            status = new Label { Name = "status", AutoSize = true, ForeColor = Theme.Muted, Font = new Font("Segoe UI", 9) };
            controlText.Controls.AddRange(new Control[] { headline, hint, status }); control.Controls.Add(controlText, 1, 0);
            layout.Controls.Add(control, 0, 1); layout.Controls.Add(new Panel { Dock = DockStyle.Fill, BackColor = Theme.Line }, 0, 2);
            var tools = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, Padding = new Padding(0, 8, 0, 0) };
            tools.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < 3; i++) tools.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 106));
            outputLabel = new Label { Text = "CLEANED TEXT", AutoSize = true, ForeColor = Theme.Muted, Font = new Font("Segoe UI", 9, FontStyle.Bold), Anchor = AnchorStyles.Left };
            tools.Controls.Add(outputLabel, 0, 0);
            retry = Theme.Button("Retry cleanup"); retry.Click += Retry; tools.Controls.Add(retry, 1, 0);
            clearButton = Theme.Button("Clear"); clearButton.Click += delegate { if (!busy && !recorder.Recording) { output.Clear(); outputLabel.Text = "CLEANED TEXT"; pendingTranscript = null; destination = null; error.Text = ""; RefreshState(); } };
            tools.Controls.Add(clearButton, 2, 0);
            copyButton = Theme.Button("Copy text"); copyButton.Click += delegate { CopyText(); }; tools.Controls.Add(copyButton, 3, 0);
            layout.Controls.Add(tools, 0, 3);
            var workspace = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(24), Margin = new Padding(0, 0, 0, 12) };
            output = new TextBox { Name = "output", Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
                BorderStyle = BorderStyle.None, BackColor = Color.White, ForeColor = Theme.Ink, Font = new Font("Segoe UI", 19) };
            emptyState = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Theme.Muted,
                Font = new Font("Segoe UI", 14), Text = "Your words will appear here.\n\nSpeak with the shortcut in another app,\nor click the microphone for a preview." };
            workspace.Controls.Add(output); workspace.Controls.Add(emptyState);
            layout.Controls.Add(workspace, 0, 4);
            error = new Label { Name = "error", Dock = DockStyle.Fill, AutoSize = true, ForeColor = Theme.Accent, MaximumSize = new Size(840, 0), Padding = new Padding(0, 4, 0, 12) };
            error.TextChanged += delegate { error.Visible = error.Text.Length > 0; };
            layout.Controls.Add(error, 0, 5);
            var footer = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3 };
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            modelStatus = new Label { Name = "modelStatus", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, ForeColor = Theme.Muted };
            retrySetup = Theme.Button("Retry setup"); retrySetup.Name = "retrySetup";
            retrySetup.Click += async delegate { if (!startingModel && !loadingSpeech && !busy && !recorder.Recording && !testing) await InitializeModels(); };
            toolsButton = Theme.Button("Tools");
            var diagnostics = new ContextMenuStrip();
            testTypingMenu = new ToolStripMenuItem("Test typing…", null, TestTyping);
            testCleanupMenu = new ToolStripMenuItem("Test cleanup", null, TestCleanup);
            diagnostics.Items.Add(testTypingMenu); diagnostics.Items.Add(testCleanupMenu);
            diagnostics.Items.Add(new ToolStripSeparator());
            diagnostics.Items.Add("Quit Local Wispr", null, delegate { exiting = true; Close(); });
            toolsButton.Click += delegate { diagnostics.Show(toolsButton, new Point(0, toolsButton.Height)); };
            footer.Controls.Add(modelStatus, 0, 0); footer.Controls.Add(retrySetup, 1, 0); footer.Controls.Add(toolsButton, 2, 0); layout.Controls.Add(footer, 0, 6);
            detail = new Label { Dock = DockStyle.Fill, ForeColor = Theme.Muted, Font = new Font("Segoe UI", 9), Padding = new Padding(0, 7, 0, 0), AutoEllipsis = true };
            layout.Controls.Add(detail, 0, 7);
            var menu = new ContextMenuStrip();
            menu.Items.Add("Open Local Wispr", null, delegate { Restore(); });
            toggleMenu = new ToolStripMenuItem("Pause Wispr", null, delegate { SetEnabled(!enabled); }); menu.Items.Add(toggleMenu);
            menu.Items.Add("Quit Local Wispr", null, delegate { exiting = true; Close(); });
            tray = new NotifyIcon { Icon = idleIcon, Text = "Local Wispr", Visible = true, ContextMenuStrip = menu };
            tray.DoubleClick += delegate { Restore(); };
            keyboard.Key = settings.Hotkey;
            keyboard.Changed += delegate(bool down) {
                if (!IsDisposed) BeginInvoke((Action)delegate {
                    if (down && enabled && !settingsOpen) StartRecording(true);
                    else if (!down && recorder.Recording && fromShortcut) FinishRecording();
                });
            };
            try { keyboard.Start(); } catch (Exception ex) { keyboardError = ex.Message; }
            timer = new System.Windows.Forms.Timer { Interval = 100 };
            timer.Tick += Tick; timer.Start();
            Shown += async delegate { await InitializeModels(); };
            FormClosing += HandleClosing;
            output.TextChanged += delegate { RefreshState(); };
            RefreshState();
        }
        private static Icon MakeIcon(Color color) {
            return AppIcon.Create(color);
        }
        private void SetEnabled(bool value) {
            if (recorder.Recording && !value) FinishRecording();
            enabled = value; RefreshState();
        }
        private async Task InitializeModels() {
            error.Text = ""; speechError = null; modelError = null;
            await Task.WhenAll(InitializeSpeech(), InitializeModel());
            if (exiting) return;
            error.Text = String.Join(" ", new[] { keyboardError, speechError, modelError }.Where(message => !String.IsNullOrEmpty(message)));
            RefreshState();
        }
        private async Task InitializeSpeech() {
            loadingSpeech = true; RefreshState();
            try { if (!speech.Ready) await speech.Load(settings); }
            catch (Exception ex) { if (!exiting) speechError = ex.Message; }
            finally { loadingSpeech = false; if (!exiting) RefreshState(); }
        }
        private async Task InitializeModel() {
            startingModel = true; modelReady = false; RefreshState();
            try {
                using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token)) {
                    timeout.CancelAfter(TimeSpan.FromMinutes(4));
                    await model.EnsureReady(timeout.Token);
                }
                if (!exiting) modelReady = true;
            } catch (OperationCanceledException) { if (!exiting) modelError = "Qwen took too long to load. Check Settings, then choose Retry setup."; }
            catch (Exception ex) { if (!exiting) modelError = ex.Message; }
            finally { startingModel = false; if (!exiting) RefreshState(); }
        }
        private void StartRecording(bool shortcut) {
            if (busy || startingModel || loadingSpeech || recorder.Recording || testing || settingsOpen) return;
            if (!speech.Ready || !modelReady) { error.Text = "Wispr is getting ready. Check Settings if setup needs attention."; return; }
            try {
                destination = shortcut && settings.AutoInsert ? TextInsertion.Capture() : null;
                recorder.Start(settings.Microphone);
                fromShortcut = shortcut; recordStart = DateTime.UtcNow; pendingTranscript = null;
                error.Text = ""; indicatorUntil = DateTime.MinValue; phase = "Listening to you"; RefreshState();
            } catch (Exception ex) { destination = null; error.Text = ex.Message; }
        }
        private async void FinishRecording() {
            if (!recorder.Recording || busy) return;
            byte[] pcm = recorder.Stop();
            busy = true; phase = "Recognizing speech…"; RefreshState();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            try {
                string raw = await speech.Transcribe(pcm, settings.Language);
                Array.Clear(pcm, 0, pcm.Length);
                if (String.IsNullOrWhiteSpace(raw)) throw new InvalidOperationException("No speech detected. Try speaking closer to the microphone.");
                pendingTranscript = raw; await Cleanup();
                detail.Text = "Processed locally in " + clock.Elapsed.TotalSeconds.ToString("0.0") + " s  ·  " + LanguageName() + "  ·  Qwen 2.5 0.5B";
            } catch (Exception ex) {
                if (!exiting) {
                    error.Text = ex.Message;
                    if (!String.IsNullOrWhiteSpace(pendingTranscript)) {
                        output.Text = pendingTranscript;
                        outputLabel.Text = "UNCLEANED TRANSCRIPT · Cleanup failed";
                    }
                }
                destination = null; // Retrying cleanup is preview-only.
            } finally {
                Array.Clear(pcm, 0, pcm.Length); busy = false; phase = "";
                if (!exiting) RefreshState();
            }
        }
        private async Task Cleanup() {
            phase = "Cleaning with Qwen…"; RefreshState();
            string clean = await model.Clean(pendingTranscript, lifetime.Token);
            if (exiting) return;
            output.Text = clean; outputLabel.Text = "CLEANED TEXT"; pendingTranscript = null;
            if (destination != null) {
                TextDestination target = destination; destination = null;
                try {
                    bool confirmed = await TextInsertion.Insert(clean, target);
                    if (confirmed) { error.Text = ""; outputLabel.Text = "CLEANED TEXT  ·  INSERTED ✓"; indicatorUntil = DateTime.UtcNow.AddSeconds(4); }
                    else error.Text = "Text sent. This editor did not confirm the result; check the destination before trying again.";
                } catch (Exception ex) { error.Text = ex.Message; }
            }
            if (settings.AutoCopy) CopyText();
        }
        private async void Retry(object sender, EventArgs args) {
            if (String.IsNullOrEmpty(pendingTranscript) || busy || recorder.Recording) return;
            destination = null; busy = true; error.Text = "";
            try { await Cleanup(); } catch (Exception ex) { error.Text = ex.Message; }
            finally { busy = false; phase = ""; if (!exiting) RefreshState(); }
        }
        private void CopyText() {
            if (output.TextLength == 0) return;
            try { Clipboard.SetText(output.Text); outputLabel.Text = (String.IsNullOrEmpty(pendingTranscript) ? "CLEANED TEXT" : "UNCLEANED TRANSCRIPT") + "  ·  COPIED"; }
            catch (Exception) { error.Text = "Windows could not update the clipboard. Select and copy the text manually."; }
        }
        private async void OpenSettings(object sender, EventArgs args) {
            if (busy || recorder.Recording || startingModel || loadingSpeech || testing) return;
            settingsOpen = true; keyboard.Enabled = false;
            string oldPython = settings.PythonPath, oldSpeech = settings.SpeechModelPath;
            string oldServer = settings.ServerPath, oldWeights = settings.ModelPath, oldEndpoint = settings.ApiBase, oldModelId = settings.ModelId;
            using (var dialog = new SettingsForm(settings, keyboard)) {
                dialog.ShowDialog(this);
                keyboard.Key = settings.Hotkey;
                settingsOpen = false;
                if (dialog.Saved) {
                    if (oldPython != settings.PythonPath || oldSpeech != settings.SpeechModelPath) speech.Dispose();
                    if (oldServer != settings.ServerPath || oldWeights != settings.ModelPath || oldEndpoint != settings.ApiBase || oldModelId != settings.ModelId) model.Stop();
                    await InitializeModels();
                }
            }
            RefreshState();
        }
        private async void TestTyping(object sender, EventArgs args) {
            if (busy || recorder.Recording || testing) return;
            testing = true; RefreshState();
            try {
                for (int i = 5; i > 0; i--) {
                    error.Text = "Typing test in " + i + " s. Click an empty text field in another app. Close Wispr from the tray to cancel.";
                    await Task.Delay(1000, lifetime.Token);
                }
                var target = TextInsertion.Capture();
                if (target == null) throw new InvalidOperationException("Click a text field in another app before the test ends.");
                bool result = await TextInsertion.Insert("Local Wispr typing works.", target);
                error.Text = result ? "Typing test confirmed in the destination field." : "Test sent. Check the destination field.";
            } catch (Exception ex) { if (!exiting) error.Text = ex.Message; }
            finally { testing = false; if (!exiting) RefreshState(); }
        }
        private async void TestCleanup(object sender, EventArgs args) {
            if (busy || recorder.Recording || testing || startingModel) return;
            testing = true; error.Text = "Testing Qwen with a fixed three-word phrase…"; RefreshState();
            try {
                string clean = await model.Clean("hello good morning", lifetime.Token);
                if (!exiting) error.Text = "Cleanup test passed: " + clean + " (" + model.LastResponseInfo + ")";
            } catch (Exception ex) {
                if (!exiting) error.Text = ex.Message + " " + model.LastResponseInfo;
            } finally { testing = false; if (!exiting) RefreshState(); }
        }
        private void Tick(object sender, EventArgs args) {
            if (recorder.Recording) {
                mic.Level = recorder.Level; mic.Invalidate();
                TimeSpan elapsed = DateTime.UtcNow - recordStart;
                status.Text = String.Format("●  Listening  {0:00}:{1:00}", (int)elapsed.TotalMinutes, elapsed.Seconds);
                if (elapsed.TotalSeconds >= 120) FinishRecording();
            }
            if (destination != null && ++focusTick % 3 == 0 && !TextInsertion.StillFocused(destination)) {
                destination = null; error.Text = "The destination changed. The result will stay in Local Wispr for you to copy.";
            }
            if (indicatorUntil != DateTime.MinValue && DateTime.UtcNow >= indicatorUntil) {
                indicatorUntil = DateTime.MinValue; outputLabel.Text = "CLEANED TEXT"; RefreshState();
            }
        }
        private string LanguageName() { return settings.Language == "th" ? "Thai" : settings.Language == "" ? "Auto language" : "English"; }
        private void RefreshState() {
            if (exiting || IsDisposed) return;
            bool recording = recorder.Recording;
            bool loading = loadingSpeech || startingModel;
            bool ready = speech.Ready && modelReady && !loading;
            headline.Text = recording ? "Listening to you" : busy ? "Finding your words" : loading ? "Getting ready…" : !ready ? "Let's finish setup" :
                enabled ? "Hold " + settings.HotkeyName + " to speak" : "Wispr is paused";
            hint.Text = recording ? "Release your shortcut key, or click stop, when finished." : busy ? phase : loading ? "Your local models are loading. You'll be ready to speak in a moment." :
                !ready ? "Open Settings to check your local models, then retry setup." : !enabled ? "Resume Wispr to use your shortcut, or click the microphone for a preview." :
                "Click a text field in another app. Hold to record; release to insert.";
            if (!recording) status.Text = loading ? "Loading " + (loadingSpeech && startingModel ? "speech and Qwen…" : loadingSpeech ? "speech…" : "Qwen…") :
                busy ? phase : !ready ? "Setup needs attention" : enabled ? "●  Ready when you are  ·  " + LanguageName() : "Shortcut paused  ·  Models stay ready";
            status.ForeColor = ready && enabled && !busy ? Theme.Ready : Theme.Muted;
            keyboard.Enabled = enabled && ready && !settingsOpen && !testing && keyboardError == null;
            mic.Enabled = recording || (!busy && ready && !testing);
            mic.Recording = recording; mic.Invalidate();
            activate.Text = enabled ? "●  Wispr is on" : "Resume Wispr";
            activate.AccessibleName = enabled ? "Pause Wispr" : "Resume Wispr";
            activate.ForeColor = enabled ? Theme.Ready : Theme.Ink;
            activate.BackColor = enabled ? Theme.ReadySurface : Color.White;
            toggleMenu.Text = enabled ? "Pause Wispr" : "Resume Wispr";
            settingsButton.Enabled = !busy && !recording && !loading && !testing;
            retrySetup.Visible = !loading && !ready;
            retrySetup.Enabled = !busy && !recording && !testing;
            modelStatus.Text = (loadingSpeech ? "Speech loading…" : speech.Ready ? "Speech ready" : "Speech needs setup") + "  ·  " +
                (startingModel ? "Qwen loading…" : modelReady ? "Qwen ready in memory" : "Qwen needs setup");
            modelStatus.ForeColor = ready ? Theme.Ready : Theme.Muted;
            retry.Visible = !String.IsNullOrEmpty(pendingTranscript);
            retry.Enabled = !busy && !recording && !String.IsNullOrEmpty(pendingTranscript);
            copyButton.Enabled = output.TextLength > 0;
            clearButton.Enabled = output.TextLength > 0 && !busy && !recording;
            emptyState.Visible = output.TextLength == 0;
            if (emptyState.Visible) emptyState.BringToFront();
            error.Visible = error.Text.Length > 0;
            testTypingMenu.Enabled = !busy && !recording && !testing && !loading;
            testCleanupMenu.Enabled = testTypingMenu.Enabled && modelReady;
            toolsButton.Enabled = testTypingMenu.Enabled;
            tray.Icon = recording ? recordingIcon : busy || loading ? processingIcon : indicatorUntil > DateTime.UtcNow ? insertedIcon : idleIcon;
            tray.Text = recording ? "Local Wispr · Listening" : loading ? "Local Wispr · Loading models" : busy ? "Local Wispr · Processing" :
                !ready ? "Local Wispr · Setup needed" : "Local Wispr · " + (enabled ? "Ready" : "Paused");
            if (!busy && !recording && !detail.Text.StartsWith("Processed")) detail.Text = "On this PC  ·  Audio stays in memory  ·  Close to keep Wispr in the tray";
        }
        private void Restore() { Show(); WindowState = FormWindowState.Normal; Activate(); }
        private void HandleClosing(object sender, FormClosingEventArgs args) {
            if (!exiting && args.CloseReason == CloseReason.UserClosing) {
                args.Cancel = true; Hide();
                if (!balloonShown) { tray.ShowBalloonTip(2500, "Local Wispr is in the tray", "Your shortcut stays available. Right-click the tray icon to quit.", ToolTipIcon.Info); balloonShown = true; }
                return;
            }
            exiting = true; lifetime.Cancel(); keyboard.Dispose(); timer.Dispose(); recorder.Dispose(); speech.Dispose(); model.Dispose();
            tray.Visible = false; tray.Dispose(); idleIcon.Dispose(); recordingIcon.Dispose(); processingIcon.Dispose(); insertedIcon.Dispose();
        }
    }
}
