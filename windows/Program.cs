using System;
using System.Threading;
using System.Windows.Forms;

namespace LocalWispr {
    internal static class Program {
        [STAThread]
        private static void Main() {
            bool first;
            using (var mutex = new Mutex(true, @"Local\LocalWispr.Lightweight", out first)) {
                if (!first) { MessageBox.Show("Local Wispr is already running. Open it from the system tray.", "Local Wispr"); return; }
                Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
                try { Application.Run(new MainForm(Settings.Load())); }
                catch (Exception) { MessageBox.Show("Local Wispr could not start. Check the Windows build and local model paths.", "Local Wispr"); }
            }
        }
    }
}
