using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Security;

namespace BossHP
{
    internal sealed class OverlayPosition
    {
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
        private double xFraction;
        private double yFraction;
        private bool dirty;

        public ContentAlignment? Corner { get; private set; }

        private OverlayPosition()
        {
            Corner = ContentAlignment.TopRight;
        }

        private static string SettingsPath()
        {
            string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return string.IsNullOrEmpty(root) ? null : Path.Combine(root, "BossHP", "position.txt");
        }

        public static OverlayPosition Load()
        {
            var position = new OverlayPosition();
            try
            {
                string path = SettingsPath();
                if (path == null || !File.Exists(path)) return position;
                string value;
                using (var stream = File.OpenRead(path))
                using (var reader = new StreamReader(stream))
                {
                    if (stream.Length > 256) return position;
                    value = reader.ReadToEnd().Trim();
                }
                ContentAlignment corner;
                if (Enum.TryParse(value, out corner) && IsCorner(corner))
                    position.Corner = corner;
                else
                {
                    string[] parts = value.Split(' ');
                    double x, y;
                    if (parts.Length == 2 && TryFraction(parts[0], out x) && TryFraction(parts[1], out y))
                    {
                        position.Corner = null;
                        position.xFraction = x;
                        position.yFraction = y;
                    }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (SecurityException) { }
            return position;
        }

        private static bool TryFraction(string value, out double fraction)
        {
            return double.TryParse(value, NumberStyles.Float, Invariant, out fraction)
                && fraction >= 0 && fraction <= 1;
        }

        private static bool IsCorner(ContentAlignment value)
        {
            return value == ContentAlignment.TopLeft || value == ContentAlignment.TopRight
                || value == ContentAlignment.BottomLeft || value == ContentAlignment.BottomRight;
        }

        public void SetCorner(ContentAlignment value)
        {
            if (!IsCorner(value)) throw new ArgumentOutOfRangeException("value");
            if (Corner == value) return;
            Corner = value;
            dirty = true;
        }

        private static int Clamp(int value, int maximum)
        {
            return Math.Max(0, Math.Min(value, maximum));
        }

        public Rectangle BoundsFor(Rectangle client, Size panel, int sideMargin, int verticalMargin)
        {
            int width = Clamp(panel.Width, client.Width), height = Clamp(panel.Height, client.Height);
            int availableX = client.Width - width, availableY = client.Height - height;
            int x, y;
            if (Corner.HasValue)
            {
                bool right = Corner == ContentAlignment.TopRight || Corner == ContentAlignment.BottomRight;
                bool bottom = Corner == ContentAlignment.BottomLeft || Corner == ContentAlignment.BottomRight;
                int horizontal = Clamp(sideMargin, availableX), vertical = Clamp(verticalMargin, availableY);
                x = right ? availableX - horizontal : horizontal;
                y = bottom ? availableY - vertical : vertical;
            }
            else
            {
                // Anchor to the game client so newly appearing rows grow down from the same point.
                x = Clamp((int)Math.Round(xFraction * client.Width), availableX);
                y = Clamp((int)Math.Round(yFraction * client.Height), availableY);
            }
            return new Rectangle(client.X + x, client.Y + y, width, height);
        }

        public void Move(Rectangle client, Rectangle panel, int dxPixels, int dyPixels)
        {
            if (client.Width <= 0 || client.Height <= 0) return;
            int oldX = panel.X - client.X, oldY = panel.Y - client.Y;
            int x = Clamp(oldX + dxPixels, client.Width - panel.Width);
            int y = Clamp(oldY + dyPixels, client.Height - panel.Height);
            if (x == oldX && y == oldY) return;

            // A horizontal nudge must preserve the saved Y even when additional rows currently clamp it.
            if (Corner.HasValue || x != oldX) xFraction = x / (double)client.Width;
            if (Corner.HasValue || y != oldY) yFraction = y / (double)client.Height;
            Corner = null;
            dirty = true;
        }

        public void Save()
        {
            if (!dirty) return;
            string temp = null;
            try
            {
                string path = SettingsPath();
                if (path == null) return;
                string directory = Path.GetDirectoryName(path);
                Directory.CreateDirectory(directory);
                temp = Path.Combine(directory, Path.GetRandomFileName());
                string value = Corner.HasValue ? Corner.Value.ToString()
                    : xFraction.ToString("R", Invariant) + " " + yFraction.ToString("R", Invariant);
                File.WriteAllText(temp, value);
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
                temp = null;
                dirty = false;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (SecurityException) { }
            finally
            {
                if (temp != null)
                {
                    try { File.Delete(temp); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                    catch (SecurityException) { }
                }
            }
        }
    }
}
