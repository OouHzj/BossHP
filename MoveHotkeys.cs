using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace BossHP
{
    internal sealed class MoveHotkeys : NativeWindow, IDisposable
    {
        private const int HotkeyMessage = 0x0312;
        private const uint ControlShift = 0x0002 | 0x0004;
        private static readonly Keys[] Arrows = { Keys.Left, Keys.Right, Keys.Up, Keys.Down };
        private static readonly Point[] Steps = {
            new Point(-1, 0), new Point(1, 0), new Point(0, -1), new Point(0, 1)
        };

        private readonly Action<int, int> move;
        private readonly bool[] registered = new bool[Arrows.Length];
        private readonly long[] nextRepeat = new long[Arrows.Length];
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly Timer fallback = new Timer { Interval = 20 };
        private bool active;

        public MoveHotkeys(Action<int, int> move)
        {
            this.move = move;
            // HWND_MESSAGE receives WM_HOTKEY without a visible or focusable window.
            CreateHandle(new CreateParams { Parent = new IntPtr(-3) });
            fallback.Tick += PollUnregisteredKeys;
        }

        public void SetActive(bool value)
        {
            if (active == value) return;
            active = value;
            fallback.Stop();
            bool needsFallback = false;
            for (int i = 0; i < Arrows.Length; i++)
            {
                nextRepeat[i] = 0;
                if (active)
                {
                    // Normal Windows keyboard repeat applies while the chord is held.
                    registered[i] = RegisterHotKey(Handle, i + 1, ControlShift, (uint)Arrows[i]);
                    if (!registered[i]) needsFallback = true;
                }
                else if (registered[i])
                {
                    UnregisterHotKey(Handle, i + 1);
                    registered[i] = false;
                }
            }
            if (needsFallback) fallback.Start();
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == HotkeyMessage)
            {
                int i = message.WParam.ToInt32() - 1;
                if (active && i >= 0 && i < Arrows.Length && registered[i])
                    move(Steps[i].X, Steps[i].Y);
                return;
            }
            base.WndProc(ref message);
        }

        private void PollUnregisteredKeys(object sender, EventArgs args)
        {
            // Another program can reserve one of these combinations. Sample only
            // the failed registrations while the game is active.
            bool chord = IsDown(Keys.ControlKey) && IsDown(Keys.ShiftKey)
                && !IsDown(Keys.Menu) && !IsDown(Keys.LWin) && !IsDown(Keys.RWin);
            long now = clock.ElapsedMilliseconds;
            for (int i = 0; i < Arrows.Length; i++)
            {
                if (registered[i]) continue;
                if (!chord || !IsDown(Arrows[i]))
                {
                    nextRepeat[i] = 0;
                    continue;
                }
                if (now < nextRepeat[i]) continue;
                nextRepeat[i] = now + (nextRepeat[i] == 0 ? 300 : 45);
                move(Steps[i].X, Steps[i].Y);
            }
        }

        private static bool IsDown(Keys key)
        {
            return (GetAsyncKeyState((int)key) & 0x8000) != 0;
        }

        public void Dispose()
        {
            SetActive(false);
            fallback.Dispose();
            DestroyHandle();
        }

        [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
        [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr window, int id);
        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    }
}
