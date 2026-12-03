using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace BossHP
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            bool firstInstance;
            using (var gate = new Mutex(true, @"Local\BossHP.Overlay", out firstInstance))
            {
                if (!firstInstance) return;
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using (var app = new TrayApp())
                    Application.Run(app);
            }
        }
    }

    internal sealed class TrayApp : ApplicationContext
    {
        private static readonly string[] ProcessNames = { "MonsterHunterRise", "MonsterHunterWorld" };
        private readonly HealthOverlay overlay = new HealthOverlay();
        private readonly NotifyIcon tray;
        private readonly ContextMenuStrip menu = new ContextMenuStrip();
        private readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        private readonly System.Windows.Forms.Timer saveTimer = new System.Windows.Forms.Timer { Interval = 550 };
        private readonly ToolStripMenuItem status = new ToolStripMenuItem();
        private readonly ToolStripMenuItem corners = new ToolStripMenuItem("血条位置");
        private readonly OverlayPosition position = OverlayPosition.Load();
        private readonly MoveHotkeys hotkeys;
        private static readonly List<MonsterHp> NoMonsters = new List<MonsterHp>();
        private List<MonsterHp> visibleMonsters = NoMonsters;
        private DateTime previewUntil;
        private DateTime nextSearch;
        private int lastForeground;
        private Process game;
        private GameMemory memory;
        private IGameReader reader;
        private string gameName;

        public TrayApp()
        {
            status.Enabled = false;
            menu.Items.Add(status);
            menu.Items.Add(corners);
            AddCorner("右上", ContentAlignment.TopRight);
            AddCorner("左上", ContentAlignment.TopLeft);
            AddCorner("右下", ContentAlignment.BottomRight);
            AddCorner("左下", ContentAlignment.BottomLeft);
            corners.DropDownItems.Add(new ToolStripSeparator());
            corners.DropDownItems.Add(new ToolStripMenuItem("游戏内移动：Ctrl + Shift + 方向键") { Enabled = false });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("退出 BossHP", null, delegate { ExitThread(); });
            tray = new NotifyIcon { Icon = SystemIcons.Application, ContextMenuStrip = menu, Visible = true };
            SetStatus("等待切换到游戏");
            tray.ShowBalloonTip(3500, "BossHP 已就绪", "游戏内按 Ctrl + Shift + 方向键可移动血条，位置会自动保存。", ToolTipIcon.Info);
            hotkeys = new MoveHotkeys(MoveOverlay);
            saveTimer.Tick += delegate { saveTimer.Stop(); position.Save(); };
            timer.Interval = 300;
            timer.Tick += delegate { RefreshOverlay(); };
            timer.Start();
        }

        private void AddCorner(string label, ContentAlignment value)
        {
            var item = new ToolStripMenuItem(label) { Checked = position.Corner == value, Tag = value };
            item.Click += delegate
            {
                position.SetCorner(value);
                position.Save();
                UpdateCornerMenu();
            };
            corners.DropDownItems.Add(item);
        }

        private void UpdateCornerMenu()
        {
            foreach (ToolStripItem entry in corners.DropDownItems)
            {
                var item = entry as ToolStripMenuItem;
                if (item != null && item.Tag is ContentAlignment)
                    item.Checked = position.Corner == (ContentAlignment)item.Tag;
            }
        }

        private void SetStatus(string message)
        {
            if (status.Text == message) return;
            status.Text = message;
            string tip = "BossHP · " + message;
            tray.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;
        }

        private void Detach()
        {
            hotkeys.SetActive(false);
            visibleMonsters = NoMonsters;
            previewUntil = DateTime.MinValue;
            if (memory != null) memory.Dispose();
            if (game != null) game.Dispose();
            memory = null;
            game = null;
            reader = null;
        }

        private bool AttachForeground(int pid)
        {
            foreach (string name in ProcessNames)
            {
                bool attached = false;
                foreach (Process candidate in Process.GetProcessesByName(name))
                {
                    try
                    {
                        if (candidate.Id != pid) continue;
                        var nextMemory = new GameMemory(candidate);
                        Detach();
                        memory = nextMemory;
                        game = candidate;
                        bool rise = name == ProcessNames[0];
                        gameName = rise ? "崛起" : "世界";
                        reader = rise ? (IGameReader)new RiseReader() : new WorldReader();
                        attached = true;
                    }
                    finally { if (game != candidate) candidate.Dispose(); }
                }
                if (attached) return true;
            }
            return false;
        }

        private void RefreshOverlay()
        {
            try
            {
                IntPtr foreground = GetForegroundWindow();
                int pid;
                GetWindowThreadProcessId(foreground, out pid);
                if (game != null && game.HasExited)
                {
                    Detach();
                    SetStatus("等待切换到游戏");
                }
                if (game == null || game.Id != pid)
                {
                    overlay.Hide();
                    hotkeys.SetActive(false);
                    visibleMonsters = NoMonsters;
                    previewUntil = DateTime.MinValue;
                    if (lastForeground == pid && DateTime.UtcNow < nextSearch) return;
                    lastForeground = pid;
                    nextSearch = DateTime.UtcNow.AddSeconds(2);
                    if (pid == 0 || !AttachForeground(pid))
                    {
                        if (game == null) SetStatus("等待切换到游戏");
                        return;
                    }
                }

                hotkeys.SetActive(true);
                visibleMonsters = ReadMonsters();
                if ((visibleMonsters.Count == 0 && DateTime.UtcNow >= previewUntil) || foreground != GetForegroundWindow())
                {
                    overlay.Hide();
                    return;
                }
                Rectangle client;
                if (!GetGameRectangle(foreground, out client))
                {
                    overlay.Hide();
                    return;
                }
                overlay.Present(visibleMonsters, client, position, GetDpiForWindow(foreground));
            }
            catch (Win32Exception e)
            {
                Detach();
                HideWithStatus(e.NativeErrorCode == 5 ? "无法读取游戏，请检查两者的运行权限" : "等待读取游戏进程");
            }
            catch (InvalidOperationException) { Detach(); HideWithStatus("等待游戏进程"); }
        }

        private List<MonsterHp> ReadMonsters()
        {
            try
            {
                List<MonsterHp> monsters = reader.Read(memory);
                monsters.RemoveAll(delegate(MonsterHp monster) { return !monster.IsAlive; });
                SetStatus(gameName + (monsters.Count == 0 ? " · 等待大型怪物" : " · " + monsters.Count + " 只大型怪物"));
                return monsters;
            }
            catch (NotSupportedException e) { SetStatus(e.Message); }
            catch (IOException) { SetStatus(gameName + " · 等待狩猎数据"); }
            return NoMonsters;
        }

        private void MoveOverlay(int dx, int dy)
        {
            IntPtr foreground = GetForegroundWindow();
            int pid;
            GetWindowThreadProcessId(foreground, out pid);
            Rectangle client;
            if (game == null || game.Id != pid || !GetGameRectangle(foreground, out client)) return;
            previewUntil = DateTime.UtcNow.AddSeconds(2);
            overlay.Present(visibleMonsters, client, position, GetDpiForWindow(foreground), dx, dy);
            UpdateCornerMenu();
            saveTimer.Stop();
            saveTimer.Start();
        }

        private void HideWithStatus(string message)
        {
            overlay.Hide();
            SetStatus(message);
        }

        private static bool GetGameRectangle(IntPtr window, out Rectangle result)
        {
            NativeRect rect;
            var origin = new Point();
            result = Rectangle.Empty;
            if (!GetClientRect(window, out rect) || !ClientToScreen(window, ref origin)) return false;
            result = new Rectangle(origin, new Size(rect.Right - rect.Left, rect.Bottom - rect.Top));
            return result.Width > 0 && result.Height > 0;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                timer.Dispose();
                saveTimer.Dispose();
                position.Save();
                Detach();
                hotkeys.Dispose();
                tray.Visible = false;
                tray.Dispose();
                menu.Dispose();
                overlay.Dispose();
            }
            base.Dispose(disposing);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out int pid);
        [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr window, out NativeRect rect);
        [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr window, ref Point point);
        [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr window);
    }
}
