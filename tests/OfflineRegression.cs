using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

// This test executable impersonates only the version resource, never a game process name.
[assembly: AssemblyFileVersion("16.0.2.0")]

namespace BossHP.Tests
{
    internal static class OfflineRegression
    {
        // Rise 16.0.2.0 sample. All pointers refer to data owned by this test process.
        private sealed class RiseScene : IDisposable
        {
            private readonly List<IntPtr> blocks = new List<IntPtr>();
            public readonly long Base, Stage, MonsterList, Current;
            public RiseScene()
            {
                long roots = Block(0x5000);
                Base = roots - 0x0F6E9000;
                Stage = Link(Base + 0x0F6E9268, 0);
                Int(Stage + 0x60, 5);
                MonsterList = Link(Base + 0x0F6ED1B8, 0, 0x80, 0x10);
                long monster = Link(MonsterList, 0x20);
                Marshal.WriteInt64(new IntPtr(MonsterList + 0x28), monster);
                Int(MonsterList + 0x1C, 3); // One duplicate slot and one empty slot.
                Int(monster + 0x2D4, 0); // Rathian
                long component = Link(monster, 0x308, 0x48, 0x10, 0x20, 0x10, 0x20);
                Current = Link(component, 0x10, 0x18) + 0x18;
                Float(component + 0x18, 10000);
                Float(Current, 7500);
            }

            private long Block(int bytes)
            {
                IntPtr block = Marshal.AllocHGlobal(bytes);
                blocks.Add(block);
                Marshal.Copy(new byte[bytes], 0, block, bytes);
                return block.ToInt64();
            }

            private long Link(long address, params int[] offsets)
            {
                foreach (int offset in offsets)
                {
                    long next = Block(0x400);
                    Marshal.WriteInt64(new IntPtr(address + offset), next);
                    address = next;
                }
                return address;
            }

            public static void Int(long address, int value) { Marshal.WriteInt32(new IntPtr(address), value); }
            public static void Float(long address, float value)
            {
                Marshal.Copy(BitConverter.GetBytes(value), 0, new IntPtr(address), sizeof(float));
            }

            public void Dispose()
            {
                foreach (IntPtr block in blocks) Marshal.FreeHGlobal(block);
            }
        }

        private static void Check(bool condition, string scenario)
        {
            if (!condition) throw new InvalidOperationException(scenario);
            Console.WriteLine("PASS " + scenario);
        }

        private static List<MonsterHp> Read(RiseReader reader, GameMemory memory)
        {
            List<MonsterHp> rows = reader.Read(memory);
            rows.RemoveAll(delegate(MonsterHp hp) { return !hp.IsAlive; });
            return rows;
        }

        private static Color PaintedBar(HealthOverlay overlay)
        {
            using (var bitmap = new Bitmap(overlay.ClientSize.Width, overlay.ClientSize.Height))
            {
                overlay.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
                return bitmap.GetPixel(20, 36);
            }
        }

        private static bool IsHigher(IntPtr higher, IntPtr lower)
        {
            for (IntPtr window = GetWindow(lower, 3); window != IntPtr.Zero; window = GetWindow(window, 3))
                if (window == higher) return true;
            return false;
        }

        private static void ExerciseScene()
        {
            Application.EnableVisualStyles();
            using (Process self = Process.GetCurrentProcess())
            using (var memory = new GameMemory(self))
            using (var scene = new RiseScene())
            using (var gameWindow = new Form { Text = "BossHP offline fixture", TopMost = true })
            using (var overlay = new HealthOverlay())
            {
                // Relocate the two fixture roots without reserving hundreds of MB at fixed addresses.
                typeof(GameMemory).GetProperty("BaseAddress").GetSetMethod(true)
                    .Invoke(memory, new object[] { scene.Base });
                Check(memory.FileVersion == "16.0.2.0", "actual Win32 file-version lookup");
                var reader = new RiseReader();
                List<MonsterHp> rows = Read(reader, memory);
                Check(rows.Count == 1 && rows[0].Name == "雌火龙" && rows[0].Current == 7500
                    && rows[0].Maximum == 10000, "7500/10000 from real ReadProcessMemory of the fixture, localized and deduplicated");
                var position = OverlayPosition.Load();
                position.SetCorner(ContentAlignment.TopRight);
                gameWindow.ClientSize = new Size(1280, 720);
                gameWindow.Show();
                gameWindow.Activate();
                Application.DoEvents();
                var game = gameWindow.RectangleToScreen(gameWindow.ClientRectangle);
                Check(GetActiveWindow() == gameWindow.Handle, "fixture window starts active");
                overlay.Present(rows, game, position, 96, "等待狩猎", gameWindow.Handle);
                Check(GetActiveWindow() == gameWindow.Handle, "first creation and show preserve game focus");
                Check(overlay.Visible && game.Contains(overlay.Bounds)
                    && PaintedBar(overlay).ToArgb() == Color.FromArgb(115, 208, 171).ToArgb(),
                    "actual WinForms overlay paints a visible healthy bar");
                Rectangle beforeMove = overlay.Bounds;
                RiseScene.Float(scene.Current, 1500);
                rows = Read(reader, memory);
                overlay.Present(rows, game, position, 96, "等待狩猎", gameWindow.Handle, -1, 1);
                Check(rows.Count == 1 && rows[0].Current == 1500
                    && PaintedBar(overlay).ToArgb() == Color.FromArgb(255, 159, 107).ToArgb(),
                    "an HP change updates the painted bar to critical");
                Check(overlay.Left < beforeMove.Left && overlay.Top > beforeMove.Top && game.Contains(overlay.Bounds),
                    "moving a live bar keeps it inside the game rectangle");
                // A game can reassert topmost while both windows still have WS_EX_TOPMOST.
                const uint noMoveSizeActivate = 0x0013;
                if (!SetWindowPos(gameWindow.Handle, new IntPtr(-1), 0, 0, 0, 0, noMoveSizeActivate))
                    throw new Win32Exception();
                Check(IsHigher(gameWindow.Handle, overlay.Handle), "topmost game can occlude a visible topmost overlay");
                overlay.Present(rows, game, position, 96, "等待狩猎", gameWindow.Handle);
                Check(IsHigher(overlay.Handle, gameWindow.Handle), "next presentation restores the overlay above the topmost game");
                RiseScene.Float(scene.Current, 0);
                Check(Read(reader, memory).Count == 0, "defeated monster is filtered");
                RiseScene.Float(scene.Current, 6000);
                RiseScene.Int(scene.Stage + 0x60, 4);
                rows = Read(reader, memory);
                Check(rows.Count == 0, "village has no live HUD rows");
                overlay.Present(rows, game, position, 96, "等待狩猎", gameWindow.Handle);
                Check(overlay.Visible && PaintedBar(overlay).ToArgb() != Color.FromArgb(255, 159, 107).ToArgb(),
                    "idle presentation clears the previous monster bar");
                RiseScene.Int(scene.Stage + 0x64, 5);
                rows = Read(reader, memory);
                overlay.Present(rows, game, position, 96, "等待狩猎", gameWindow.Handle);
                Check(rows.Count == 1 && PaintedBar(overlay).ToArgb() == Color.FromArgb(115, 208, 171).ToArgb(),
                    "reacquired monster replaces status with a painted HP row");
                overlay.Hide();
                ExerciseRefresh(gameWindow, memory, reader);
            }
        }

        private sealed class PendingReader : IGameReader
        {
            public List<MonsterHp> Read(GameMemory memory) { throw new System.IO.IOException(); }
        }

        private static void ExerciseRefresh(Form gameWindow, GameMemory memory, IGameReader reader)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            Type type = typeof(TrayApp);
            using (var app = new TrayApp(delegate { return gameWindow.Handle; }))
            {
                type.GetField("game", flags).SetValue(app, Process.GetCurrentProcess());
                type.GetField("gameName", flags).SetValue(app, "崛起");
                type.GetField("memory", flags).SetValue(app, memory);
                var source = type.GetField("reader", flags);
                var refresh = type.GetMethod("RefreshOverlay", flags);
                var overlay = (HealthOverlay)type.GetField("overlay", flags).GetValue(app);
                source.SetValue(app, new PendingReader());
                refresh.Invoke(app, null);
                Check(overlay.Visible && GetActiveWindow() == gameWindow.Handle,
                    "normal refresh keeps status visible when a read fails, without taking focus");
                source.SetValue(app, reader);
                refresh.Invoke(app, null);
                Check(overlay.Visible && PaintedBar(overlay).ToArgb() == Color.FromArgb(115, 208, 171).ToArgb(),
                    "normal refresh recovers from read failure and paints actual HP");
            }
        }

        private static int Main()
        {
            // Windows on this desktop never appear on the user's active input desktop.
            const uint desktopAccess = 0x0002 | 0x0001 | 0x0080; // Create window, read/write objects
            IntPtr desktop = CreateDesktop("BossHP-test-" + Guid.NewGuid().ToString("N"),
                null, IntPtr.Zero, 0, desktopAccess, IntPtr.Zero);
            if (desktop == IntPtr.Zero)
            {
                Console.Error.WriteLine("CreateDesktop failed (Win32 {0}).", Marshal.GetLastWin32Error());
                return 1;
            }
            Exception failure = null;
            try
            {
                Thread thread = new Thread(delegate()
                {
                    try
                    {
                        if (!SetThreadDesktop(desktop)) throw new Win32Exception();
                        ExerciseScene();
                    }
                    catch (Exception ex) { failure = ex; }
                });
                // Preinitializing a COM STA creates a hidden window on the input
                // desktop before the worker runs, which prevents SetThreadDesktop.
                thread.SetApartmentState(ApartmentState.MTA);
                thread.Start();
                thread.Join();
            }
            finally { CloseDesktop(desktop); }
            if (failure == null) return 0;
            Console.Error.WriteLine(failure);
            return 1;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateDesktop(string name, string device, IntPtr mode,
            uint flags, uint access, IntPtr security);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool SetThreadDesktop(IntPtr desktop);
        [DllImport("user32.dll")] private static extern bool CloseDesktop(IntPtr desktop);
        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr window, uint command);
        [DllImport("user32.dll")] private static extern IntPtr GetActiveWindow();
        [DllImport("user32.dll", SetLastError = true)] private static extern bool SetWindowPos(IntPtr window,
            IntPtr after, int x, int y, int width, int height, uint flags);
    }
}
