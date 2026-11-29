using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace LocalWispr {
    public static class AppIcon {
        private static Bitmap Draw(Color color, int size) {
            var bitmap = new Bitmap(size, size);
            using (var g = Graphics.FromImage(bitmap)) {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                g.ScaleTransform(size / 32f, size / 32f);
                using (var brush = new SolidBrush(color)) g.FillEllipse(brush, 1, 1, 30, 30);
                using (var pen = new Pen(Color.White, 2)) {
                    int[] heights = { 5, 11, 18, 11, 5 };
                    for (int i = 0; i < heights.Length; i++) {
                        int h = heights[i];
                        g.DrawLine(pen, 8 + i * 4, 16 - h / 2, 8 + i * 4, 16 + h / 2);
                    }
                }
            }
            return bitmap;
        }

        public static Icon Create(Color color) {
            using (var bitmap = Draw(color, 32)) {
                IntPtr handle = bitmap.GetHicon();
                try { return (Icon)Icon.FromHandle(handle).Clone(); }
                finally { DestroyIcon(handle); }
            }
        }

        public static void Save(string path, Color color) {
            int[] sizes = { 16, 24, 32, 48, 64, 128, 256 };
            var frames = new List<byte[]>();
            foreach (int size in sizes) {
                using (var bitmap = Draw(color, size))
                using (var stream = new MemoryStream()) {
                    bitmap.Save(stream, ImageFormat.Png);
                    frames.Add(stream.ToArray());
                }
            }
            using (var writer = new BinaryWriter(File.Create(path))) {
                writer.Write((ushort)0); writer.Write((ushort)1); writer.Write((ushort)sizes.Length);
                int offset = 6 + sizes.Length * 16;
                for (int i = 0; i < sizes.Length; i++) {
                    writer.Write((byte)(sizes[i] == 256 ? 0 : sizes[i]));
                    writer.Write((byte)(sizes[i] == 256 ? 0 : sizes[i]));
                    writer.Write((byte)0); writer.Write((byte)0);
                    writer.Write((ushort)1); writer.Write((ushort)32);
                    writer.Write(frames[i].Length); writer.Write(offset);
                    offset += frames[i].Length;
                }
                foreach (byte[] frame in frames) writer.Write(frame);
            }
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr icon);
    }
}
