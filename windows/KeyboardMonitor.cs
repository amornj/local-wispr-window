using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace LocalWispr {
    public sealed class KeyboardMonitor : IDisposable {
        private delegate IntPtr HookProc(int code, IntPtr message, IntPtr data);
        [StructLayout(LayoutKind.Sequential)]
        private struct KeyData { public uint key, scan, flags, time; public UIntPtr extra; }
        [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetWindowsHookEx(int type, HookProc callback, IntPtr module, uint thread);
        [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);
        [DllImport("kernel32.dll", CharSet = CharSet.Auto)] private static extern IntPtr GetModuleHandle(string module);
        private IntPtr hook;
        private readonly HookProc callback;
        private bool held;
        private bool enabled;
        public bool Enabled {
            get { return enabled; }
            set { enabled = value; if (!value) held = false; }
        }
        public bool Detecting;
        public int Key = 0xA3;
        public event Action<bool> Changed;
        public event Action<int> Detected;
        public KeyboardMonitor() { callback = OnKey; }
        public void Start() {
            if (hook != IntPtr.Zero) return;
            using (Process process = Process.GetCurrentProcess())
            using (ProcessModule module = process.MainModule) hook = SetWindowsHookEx(13, callback, GetModuleHandle(module.ModuleName), 0);
            if (hook == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error(), "Windows could not register the dictation key.");
        }
        private IntPtr OnKey(int code, IntPtr message, IntPtr pointer) {
            if (code >= 0) {
                KeyData data = (KeyData)Marshal.PtrToStructure(pointer, typeof(KeyData));
                if ((data.flags & 0x10) == 0) { // Ignore synthesized input, including our own typing.
                    bool down = message.ToInt64() == 0x100 || message.ToInt64() == 0x104;
                    bool up = message.ToInt64() == 0x101 || message.ToInt64() == 0x105;
                    if (Detecting && down) {
                        Detecting = false;
                        if (Detected != null) Detected((int)data.key);
                        return new IntPtr(1);
                    }
                    if (Enabled && data.key == Key) {
                        if (down && !held) { held = true; if (Changed != null) Changed(true); }
                        if (up && held) { held = false; if (Changed != null) Changed(false); }
                        return new IntPtr(1); // Reserve only the selected key while Wispr is on.
                    }
                }
            }
            return CallNextHookEx(hook, code, message, pointer);
        }
        public static string Name(int key) {
            switch (key) {
                case 0xA3: return "Right Ctrl";
                case 0xA2: return "Left Ctrl";
                case 0xA1: return "Right Shift";
                case 0xA0: return "Left Shift";
                case 0xA5: return "Right Alt";
                case 0xA4: return "Left Alt";
                default: return Enum.IsDefined(typeof(Keys), key) ? ((Keys)key).ToString() : "Key 0x" + key.ToString("X2");
            }
        }
        public void Dispose() { if (hook != IntPtr.Zero) UnhookWindowsHookEx(hook); hook = IntPtr.Zero; held = false; }
    }
}
