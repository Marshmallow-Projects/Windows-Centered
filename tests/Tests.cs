using System;
using System.Drawing;
using System.Windows.Forms;

namespace WindowsCentered.Tests
{
    internal static class Program
    {
        private static int failures;

        private static int Main()
        {
            CenterMathTests();
            AnimationTests();
            HotkeyTests();

            Console.WriteLine(failures == 0 ? "All tests passed." : failures + " test(s) failed.");
            return failures == 0 ? 0 : 1;
        }

        private static void CenterMathTests()
        {
            Rectangle fullHd = R(0, 0, 1920, 1040); // 1920x1080 with a 40px taskbar at the bottom

            Equal("centers a window without invisible borders",
                new Point(560, 220), CenterMath.CenteredLocation(R(0, 0, 800, 600), R(0, 0, 800, 600), fullHd));

            // Typical Windows 10/11 window: 7px invisible borders on the left, right and bottom.
            Equal("centers the visible frame, not the invisible borders",
                new Point(553, 220), CenterMath.CenteredLocation(R(-7, 0, 814, 607), R(0, 0, 800, 600), fullHd));

            Equal("uses the work area of a monitor to the right",
                new Point(2700, 300), CenterMath.CenteredLocation(R(0, 0, 1000, 800), R(0, 0, 1000, 800), R(1920, 0, 2560, 1400)));

            Equal("handles a monitor left of the primary (negative coordinates)",
                new Point(-1360, 220), CenterMath.CenteredLocation(R(0, 0, 800, 600), R(0, 0, 800, 600), R(-1920, 0, 1920, 1040)));

            Equal("respects a taskbar at the top",
                new Point(560, 264), CenterMath.CenteredLocation(R(0, 0, 800, 600), R(0, 0, 800, 600), R(0, 48, 1920, 1032)));

            Equal("pins a window taller than the work area to the top",
                new Point(560, 0), CenterMath.CenteredLocation(R(0, 0, 800, 2000), R(0, 0, 800, 2000), fullHd));

            Equal("pins a window larger than the work area to the top-left",
                new Point(0, 0), CenterMath.CenteredLocation(R(0, 0, 3000, 2000), R(0, 0, 3000, 2000), fullHd));

            Equal("is a no-op for an already centered window",
                new Point(553, 220), CenterMath.CenteredLocation(R(553, 220, 814, 607), R(560, 220, 800, 600), fullHd));
        }

        private static void AnimationTests()
        {
            Equal("easing starts at 0", 0.0, CenterMath.EaseInOut(0));
            Equal("easing ends at 1", 1.0, CenterMath.EaseInOut(1));
            Equal("easing is halfway at the midpoint", 0.5, CenterMath.EaseInOut(0.5));
            Equal("easing starts gently", 0.0625, CenterMath.EaseInOut(0.25));
            Equal("easing settles gently", 0.9375, CenterMath.EaseInOut(0.75));
            Equal("easing clamps below 0", 0.0, CenterMath.EaseInOut(-0.5));
            Equal("easing clamps above 1", 1.0, CenterMath.EaseInOut(2));

            double previous = 0;
            bool increasing = true;
            for (int i = 1; i <= 100; i++)
            {
                double value = CenterMath.EaseInOut(i / 100.0);
                increasing &= value > previous;
                previous = value;
            }

            True("easing never moves backwards", increasing);

            Point from = new Point(-100, 40);
            Point to = new Point(300, 240);
            Equal("interpolation starts at the start", from, CenterMath.Interpolate(from, to, 0));
            Equal("interpolation ends at the target", to, CenterMath.Interpolate(from, to, 1));
            Equal("interpolation reaches the midpoint", new Point(100, 140), CenterMath.Interpolate(from, to, 0.5));
        }

        private static void HotkeyTests()
        {
            Equal("default shortcut", "Win+Alt+C", Hotkey.Default.ToString());

            foreach (string text in new[] { "Win+Alt+C", "Ctrl+Shift+F12", "Win+Ctrl+Alt+Shift+PageDown", "Alt+5", "Ctrl+Enter", "Win+OemQuestion", "Ctrl+Alt+Backspace" })
            {
                Hotkey parsed;
                True("parses " + text, Hotkey.TryParse(text, out parsed));
                Equal("round-trips " + text, text, parsed.ToString());
            }

            Hotkey lower;
            True("parse is case-insensitive", Hotkey.TryParse(" ctrl + alt + c ", out lower));
            Equal("normalizes case and spacing", "Ctrl+Alt+C", lower.ToString());
            Equal("normalizes modifier order", "Win+Alt+C", Parse("Alt+Win+C").ToString());
            Equal("maps digits to D0-D9", Keys.D7, Parse("Win+7").Key);
            Equal("accepts enum aliases", Keys.Next, Parse("Win+Next").Key);

            foreach (string text in new[] { null, "", "C", "Shift+C", "Win+Alt+", "Win+Alt+Foo", "Win+Alt+67", "Win+Alt+ControlKey", "Win+LWin", "Hyper+C", "Win+Alt+C, Alt", "Win+Alt+Control" })
            {
                Hotkey ignored;
                True("rejects " + (text ?? "null"), !Hotkey.TryParse(text, out ignored));
            }

            True("Shift alone is not enough", !new Hotkey(HotkeyModifiers.Shift, Keys.C).IsValid);
            True("a modifier key is not a valid main key", !new Hotkey(HotkeyModifiers.Win, Keys.LWin).IsValid);
            True("Ctrl+key is valid", new Hotkey(HotkeyModifiers.Control, Keys.F1).IsValid);
        }

        private static Hotkey Parse(string text)
        {
            Hotkey hotkey;
            if (!Hotkey.TryParse(text, out hotkey))
            {
                Fail("could not parse " + text);
            }

            return hotkey;
        }

        private static Rectangle R(int x, int y, int width, int height)
        {
            return new Rectangle(x, y, width, height);
        }

        private static void Equal<T>(string name, T expected, T actual)
        {
            if (!Equals(expected, actual))
            {
                Fail(name + ": expected " + expected + ", got " + actual);
            }
        }

        private static void True(string name, bool condition)
        {
            if (!condition)
            {
                Fail(name);
            }
        }

        private static void Fail(string message)
        {
            failures++;
            Console.WriteLine("FAIL " + message);
        }
    }
}
