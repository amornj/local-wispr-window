using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace LocalWispr {
    public sealed class AudioRecorder : IDisposable {
        [StructLayout(LayoutKind.Sequential, Pack = 2)]
        private struct WaveFormat {
            public ushort tag, channels; public uint rate, bytesPerSecond;
            public ushort blockAlign, bits, extra;
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct WaveHeader {
            public IntPtr data; public uint length, recorded; public UIntPtr user;
            public uint flags, loops; public IntPtr next; public UIntPtr reserved;
        }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WaveCaps {
            public ushort manufacturer, product; public uint version;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string name;
            public uint formats; public ushort channels, reserved;
        }
        private delegate void WaveCallback(IntPtr wave, uint message, UIntPtr instance, IntPtr header, UIntPtr other);
        [DllImport("winmm.dll")] private static extern uint waveInOpen(out IntPtr handle, uint device, ref WaveFormat format, WaveCallback callback, UIntPtr instance, uint flags);
        [DllImport("winmm.dll")] private static extern uint waveInPrepareHeader(IntPtr handle, IntPtr header, uint size);
        [DllImport("winmm.dll")] private static extern uint waveInUnprepareHeader(IntPtr handle, IntPtr header, uint size);
        [DllImport("winmm.dll")] private static extern uint waveInAddBuffer(IntPtr handle, IntPtr header, uint size);
        [DllImport("winmm.dll")] private static extern uint waveInStart(IntPtr handle);
        [DllImport("winmm.dll")] private static extern uint waveInStop(IntPtr handle);
        [DllImport("winmm.dll")] private static extern uint waveInReset(IntPtr handle);
        [DllImport("winmm.dll")] private static extern uint waveInClose(IntPtr handle);
        [DllImport("winmm.dll")] private static extern uint waveInGetNumDevs();
        [DllImport("winmm.dll", CharSet = CharSet.Unicode)] private static extern uint waveInGetDevCapsW(UIntPtr device, out WaveCaps caps, uint size);
        private readonly List<IntPtr> headers = new List<IntPtr>();
        private readonly List<IntPtr> buffers = new List<IntPtr>();
        private readonly object sync = new object();
        private readonly WaveCallback callback;
        private MemoryStream audio;
        private IntPtr handle;
        private volatile bool running;
        private volatile float level;
        public float Level { get { return level; } }
        public bool Recording { get { return handle != IntPtr.Zero; } }
        private static uint HeaderSize { get { return (uint)Marshal.SizeOf(typeof(WaveHeader)); } }
        public AudioRecorder() { callback = OnData; }
        public static string[] Devices() {
            var result = new List<string> { "Windows default microphone" };
            for (uint i = 0; i < waveInGetNumDevs(); i++) {
                WaveCaps caps;
                result.Add(waveInGetDevCapsW(new UIntPtr(i), out caps, (uint)Marshal.SizeOf(typeof(WaveCaps))) == 0 ? caps.name : "Microphone " + i);
            }
            return result.ToArray();
        }
        private static void Check(uint result) {
            if (result != 0) throw new InvalidOperationException("Cannot open the microphone (Windows audio code " + result + "). Check the input device and Windows microphone privacy settings.");
        }
        public void Start(int device) {
            if (Recording) throw new InvalidOperationException("Already recording.");
            var format = new WaveFormat { tag = 1, channels = 1, rate = 16000, bytesPerSecond = 32000, blockAlign = 2, bits = 16 };
            audio = new MemoryStream(); level = 0;
            try {
                Check(waveInOpen(out handle, unchecked((uint)device), ref format, callback, UIntPtr.Zero, 0x30000));
                for (int i = 0; i < 6; i++) {
                    IntPtr buffer = Marshal.AllocHGlobal(3200); buffers.Add(buffer);
                    IntPtr header = Marshal.AllocHGlobal((int)HeaderSize); headers.Add(header);
                    Marshal.StructureToPtr(new WaveHeader { data = buffer, length = 3200 }, header, false);
                    Check(waveInPrepareHeader(handle, header, HeaderSize));
                    Check(waveInAddBuffer(handle, header, HeaderSize));
                }
                running = true; Check(waveInStart(handle));
            } catch { Dispose(); throw; }
        }
        private void OnData(IntPtr wave, uint message, UIntPtr instance, IntPtr pointer, UIntPtr other) {
            if (message != 0x3C0 || pointer == IntPtr.Zero) return; // WIM_DATA
            try {
                WaveHeader header = (WaveHeader)Marshal.PtrToStructure(pointer, typeof(WaveHeader));
                if (header.recorded > 0) {
                    byte[] bytes = new byte[header.recorded]; Marshal.Copy(header.data, bytes, 0, bytes.Length);
                    double sum = 0;
                    for (int i = 0; i + 1 < bytes.Length; i += 2) {
                        double sample = (short)(bytes[i] | (bytes[i + 1] << 8)) / 32768.0; sum += sample * sample;
                    }
                    level = (float)Math.Min(1, Math.Sqrt(sum / Math.Max(1, bytes.Length / 2)) * 8);
                    lock (sync) {
                        if (audio != null && audio.Length + bytes.Length <= 32000 * 121) audio.Write(bytes, 0, bytes.Length);
                    }
                }
                if (running) waveInAddBuffer(wave, pointer, HeaderSize);
            } catch { /* Exceptions may never escape a native audio callback. */ }
        }
        public byte[] Stop() {
            running = false;
            if (handle != IntPtr.Zero) { waveInStop(handle); waveInReset(handle); }
            byte[] result;
            lock (sync) { result = audio == null ? new byte[0] : audio.ToArray(); }
            Dispose(); return result;
        }
        public void Dispose() {
            running = false;
            if (handle != IntPtr.Zero) {
                waveInReset(handle);
                foreach (IntPtr header in headers) waveInUnprepareHeader(handle, header, HeaderSize);
                waveInClose(handle); handle = IntPtr.Zero;
            }
            foreach (IntPtr header in headers) Marshal.FreeHGlobal(header);
            foreach (IntPtr buffer in buffers) Marshal.FreeHGlobal(buffer);
            headers.Clear(); buffers.Clear();
            lock (sync) { if (audio != null) audio.Dispose(); audio = null; }
            level = 0;
        }
    }
}
