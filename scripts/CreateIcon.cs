using System.Drawing;

namespace LocalWispr {
    internal static class CreateIcon {
        private static void Main(string[] args) {
            AppIcon.Save(args[0], Color.FromArgb(43, 48, 46));
        }
    }
}
