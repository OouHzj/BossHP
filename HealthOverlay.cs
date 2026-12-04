using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace BossHP
{
    internal sealed class HealthOverlay : Form
    {
        private List<MonsterHp> rows = new List<MonsterHp>();
        private string idleMessage;
        private float scale = 1;
        private const int RowHeight = 49;
        private readonly Brush track = new SolidBrush(Color.FromArgb(72, 78, 78));
        private readonly Brush healthy = new SolidBrush(Color.FromArgb(115, 208, 171));
        private readonly Brush critical = new SolidBrush(Color.FromArgb(255, 159, 107));

        public HealthOverlay()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Color.FromArgb(29, 34, 35);
            Opacity = 0.93;
            DoubleBuffered = true;
        }

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get
            {
                // Form.TopMost reapplies the flag during handle creation and can activate
                // a still-hidden form. Set the native topmost style at creation instead.
                const int NoActivate = 0x08000000, Transparent = 0x20, ToolWindow = 0x80, Layered = 0x80000, Topmost = 8;
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NoActivate | Transparent | ToolWindow | Layered | Topmost;
                return cp;
            }
        }

        private int Px(float amount) { return (int)Math.Round(amount * scale); }

        public void Present(List<MonsterHp> monsters, Rectangle game, OverlayPosition position, uint dpi,
            string idleMessage, IntPtr gameWindow, int moveX = 0, int moveY = 0)
        {
            rows = monsters;
            this.idleMessage = idleMessage;
            int rowCount = Math.Max(1, rows.Count);
            float idealScale = dpi == 0 ? 1 : dpi / 96f;
            scale = Math.Min(idealScale, Math.Min(game.Width / 335f, game.Height / (float)(RowHeight * rowCount + 52)));
            var panel = new Size(Math.Max(1, Px(295)), Math.Max(1, Px(6 + rowCount * RowHeight)));
            int margin = Math.Max(Px(18), game.Height / 7);
            Rectangle bounds = position.BoundsFor(game, panel, Px(20), margin);
            if (moveX != 0 || moveY != 0)
            {
                int step = Math.Max(1, Px(12));
                position.Move(game, bounds, moveX * step, moveY * step);
                bounds = position.BoundsFor(game, panel, Px(20), margin);
            }
            Bounds = bounds;
            if (!Visible) Show();
            RestoreAboveGame(gameWindow);
            Invalidate();
        }

        private void RestoreAboveGame(IntPtr gameWindow)
        {
            const uint previousWindow = 3; // GW_HWNDPREV moves upwards in Z order.
            IntPtr window = GetWindow(Handle, previousWindow);
            for (int i = 0; i < 256 && window != IntPtr.Zero; i++, window = GetWindow(window, previousWindow))
            {
                if (window != gameWindow) continue;
                const uint noSize = 1, noMove = 2, noActivate = 0x10, noOwnerZOrder = 0x0200;
                SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, noSize | noMove | noActivate | noOwnerZOrder);
                return;
            }
        }

        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr window, uint command);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr insertAfter,
            int x, int y, int width, int height, uint flags);

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            const TextFormatFlags common = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine
                | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            using (var label = new Font("Microsoft YaHei UI", Math.Max(1, Px(15)), FontStyle.Bold, GraphicsUnit.Pixel))
            using (var numbers = new Font("Segoe UI", Math.Max(1, Px(13)), FontStyle.Regular, GraphicsUnit.Pixel))
            {
                if (rows.Count == 0)
                {
                    int pad = Px(12);
                    int width = Math.Max(0, ClientSize.Width - 2 * pad);
                    TextRenderer.DrawText(e.Graphics, "BossHP", label,
                        new Rectangle(pad, Px(4), width, Px(23)), Color.WhiteSmoke, common);
                    TextRenderer.DrawText(e.Graphics, idleMessage, numbers,
                        new Rectangle(pad, Px(28), width, Px(21)), Color.Gainsboro, common);
                    return;
                }
                for (int i = 0; i < rows.Count; i++)
                {
                    MonsterHp row = rows[i];
                    float ratio = row.Current / row.Maximum;
                    int y = Px(5 + RowHeight * i);
                    int pad = Px(12), usable = ClientSize.Width - 2 * pad;
                    int numbersWidth = Px(126);
                    var titleRect = new Rectangle(pad, y, usable - numbersWidth - Px(3), Px(24));
                    var hpRect = new Rectangle(ClientSize.Width - pad - numbersWidth, y, numbersWidth, Px(24));
                    TextRenderer.DrawText(e.Graphics, row.Name, label, titleRect, Color.WhiteSmoke, common);
                    string hp = string.Format(CultureInfo.InvariantCulture, "{0:N0} / {1:N0}", row.Current, row.Maximum);
                    TextRenderer.DrawText(e.Graphics, hp, numbers, hpRect, Color.Gainsboro, common | TextFormatFlags.Right);
                    int trackWidth = usable - Px(46), trackY = y + Px(30), trackHeight = Math.Max(1, Px(5));
                    e.Graphics.FillRectangle(track, pad, trackY, trackWidth, trackHeight);
                    e.Graphics.FillRectangle(ratio > 0.25f ? healthy : critical, pad, trackY,
                        Math.Max(1, (int)Math.Round(trackWidth * ratio)), trackHeight);
                    var percentRect = new Rectangle(pad + trackWidth, y + Px(22), usable - trackWidth, Px(20));
                    string percent = ratio.ToString("0%", CultureInfo.InvariantCulture);
                    TextRenderer.DrawText(e.Graphics, percent, numbers, percentRect, Color.Gainsboro, common | TextFormatFlags.Right);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { track.Dispose(); healthy.Dispose(); critical.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
