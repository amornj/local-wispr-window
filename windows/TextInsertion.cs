using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Automation.Text;

namespace LocalWispr {
    public static class Native {
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
        [DllImport("user32.dll", SetLastError = true)] private static extern uint SendInput(uint count, Input[] inputs, int size);
        [StructLayout(LayoutKind.Sequential)] public struct KeyboardInput {
            public ushort key, scan; public uint flags, time; public UIntPtr extra;
        }
        [StructLayout(LayoutKind.Sequential)] public struct MouseInput {
            public int x, y; public uint data, flags, time; public UIntPtr extra;
        }
        [StructLayout(LayoutKind.Explicit)] public struct InputUnion {
            [FieldOffset(0)] public KeyboardInput keyboard;
            [FieldOffset(0)] public MouseInput mouse;
        }
        [StructLayout(LayoutKind.Sequential)] public struct Input { public uint type; public InputUnion data; }
        public static bool IsOwnWindow(IntPtr window) {
            uint id; GetWindowThreadProcessId(window, out id); return id == Process.GetCurrentProcess().Id;
        }
        public static bool Down(int key) { return (GetAsyncKeyState(key) & 0x8000) != 0; }
        public static bool ModifiersDown() { return Down(0x10) || Down(0x11) || Down(0x12) || Down(0x5B) || Down(0x5C); }
        public static Input[] UnicodeEvents(string text) {
            if (text.Any(c => Char.IsControl(c))) throw new InvalidOperationException("Automatic typing accepts a single line only. Copy this formatted text manually.");
            return text.SelectMany(c => new[] {
                new Input { type = 1, data = new InputUnion { keyboard = new KeyboardInput { scan = c, flags = 4 } } },
                new Input { type = 1, data = new InputUnion { keyboard = new KeyboardInput { scan = c, flags = 6 } } }
            }).ToArray();
        }
        public static void SendUnicode(string text) {
            Input[] inputs = UnicodeEvents(text);
            uint sent = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(Input)));
            if (sent != inputs.Length) throw new InvalidOperationException("Windows blocked some typing events. Check the destination; automatic retry is disabled to avoid duplicate text.");
        }
    }

    public sealed class TextDestination {
        public IntPtr Window;
        public AutomationElement Element;
        public int[] RuntimeId;
        public string Before;
        public string Selection;
        public TextPatternRange Caret;
    }
    public static class TextInsertion {
        private static TextPatternRange Selection(AutomationElement element) {
            object pattern;
            if (!element.TryGetCurrentPattern(TextPattern.Pattern, out pattern)) return null;
            TextPatternRange[] ranges = ((TextPattern)pattern).GetSelection();
            return ranges.Length == 1 ? ranges[0] : null;
        }
        private static string Value(AutomationElement element) {
            object pattern;
            if (element.TryGetCurrentPattern(ValuePattern.Pattern, out pattern)) return ((ValuePattern)pattern).Current.Value;
            if (element.TryGetCurrentPattern(TextPattern.Pattern, out pattern)) return ((TextPattern)pattern).DocumentRange.GetText(-1);
            return null;
        }
        public static TextDestination Capture() {
            IntPtr window = Native.GetForegroundWindow();
            if (window == IntPtr.Zero || Native.IsOwnWindow(window)) return null;
            var element = AutomationElement.FocusedElement;
            if (element == null || element.Current.IsPassword || !element.Current.IsEnabled || !element.Current.HasKeyboardFocus)
                throw new InvalidOperationException("Click an editable text field before holding the dictation key.");
            object valueObject, textObject;
            bool hasValue = element.TryGetCurrentPattern(ValuePattern.Pattern, out valueObject);
            bool hasText = element.TryGetCurrentPattern(TextPattern.Pattern, out textObject);
            if (hasValue && ((ValuePattern)valueObject).Current.IsReadOnly)
                throw new InvalidOperationException("This field is read-only. Click an editable text field.");
            if (!hasValue && !(hasText && element.Current.ControlType == ControlType.Document))
                throw new InvalidOperationException("This editor does not expose an editable text field. Use the microphone for preview and copy the result.");
            if (!hasValue && hasText) {
                object readOnly = ((TextPattern)textObject).DocumentRange.GetAttributeValue(TextPattern.IsReadOnlyAttribute);
                if (!(readOnly is bool) || (bool)readOnly)
                    throw new InvalidOperationException("This editor does not expose a writable document.");
            }
            TextPatternRange selection = Selection(element);
            if (selection == null) throw new InvalidOperationException("This editor does not expose the cursor position. Record a preview and copy the text.");
            return new TextDestination { Window = window, Element = element, RuntimeId = element.GetRuntimeId(),
                Before = Value(element), Selection = selection.GetText(-1), Caret = selection.Clone() };
        }
        public static bool StillFocused(TextDestination destination) {
            if (destination == null || Native.GetForegroundWindow() != destination.Window) return false;
            try {
                AutomationElement current = AutomationElement.FocusedElement;
                if (current == null || current.Current.IsPassword || !current.GetRuntimeId().SequenceEqual(destination.RuntimeId)) return false;
                if (Value(current) != destination.Before) return false;
                TextPatternRange selection = Selection(current);
                return selection != null && selection.CompareEndpoints(TextPatternRangeEndpoint.Start, destination.Caret, TextPatternRangeEndpoint.Start) == 0 &&
                    selection.CompareEndpoints(TextPatternRangeEndpoint.End, destination.Caret, TextPatternRangeEndpoint.End) == 0;
            } catch (Exception) { return false; }
        }
        public static async Task<bool> Insert(string text, TextDestination destination) {
            // Never activate a window, touch the clipboard, paste, or send Enter.
            if (!StillFocused(destination)) throw new InvalidOperationException("The app, text field or cursor changed. Your text is ready here; nothing was inserted.");
            for (int i = 0; Native.ModifiersDown() && i < 30; i++) await Task.Delay(30);
            if (Native.ModifiersDown() || !StillFocused(destination)) throw new InvalidOperationException("Release modifier keys and keep the cursor in place. Your text is ready here.");
            object patternObject;
            if (!destination.Element.TryGetCurrentPattern(TextPattern.Pattern, out patternObject))
                throw new InvalidOperationException("The editor no longer exposes a cursor. Your text is ready here.");
            TextPatternRange prefix = ((TextPattern)patternObject).DocumentRange.Clone();
            prefix.MoveEndpointByRange(TextPatternRangeEndpoint.End, destination.Caret, TextPatternRangeEndpoint.Start);
            int offset = prefix.GetText(-1).Length;
            string before = destination.Before;
            if (before == null || offset > before.Length || offset + destination.Selection.Length > before.Length)
                throw new InvalidOperationException("The editor's text could not be verified. Copy the result manually.");
            string expected = before.Substring(0, offset) + text + before.Substring(offset + destination.Selection.Length);
            Native.SendUnicode(text);
            await Task.Delay(140);
            // A green confirmation requires exact readback, including text outside the selection.
            try { return Value(destination.Element) == expected; } catch (Exception) { return false; }
        }
    }
}
