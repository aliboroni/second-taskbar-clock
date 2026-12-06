using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace SecondTaskbarClock
{
    /// <summary>What to draw and where (all values in physical pixels).</summary>
    public sealed class OverlayFrame
    {
        public string TimeText;
        public string DateText;
        public bool DateRightToLeft;  // Persian date = RTL, English date = LTR
        public Color TextColor;
        public float TimeFontPx;
        public float DateFontPx;
        public bool AlignRight;       // false = centred lines
        public int AnchorRight;       // right edge of the clock (screen x)
        public int MinWidth;          // e.g. the width of the Windows clock that must be covered
        public int Top;               // top of the taskbar strip
        public int Height;            // taskbar strip height
        public bool MatchTaskbarBackground;  // false = fully transparent background
        public int TaskbarLeft, TaskbarRight;

        public string LayoutKey()
        {
            return TimeText + "|" + DateText + "|" + DateRightToLeft + "|" + TimeFontPx + "|" + DateFontPx + "|" + MinWidth + "|" + Height;
        }

        public string Key()
        {
            return LayoutKey() + "|" + TextColor.ToArgb() + "|" + AlignRight + "|" + AnchorRight + "|" + Top
                   + "|" + MatchTaskbarBackground;
        }
    }

    /// <summary>
    /// A per-pixel-alpha layered popup: no border, no shadow, click-through, never activated,
    /// not in Alt+Tab. The background is either fully transparent or a copy of the taskbar's
    /// own colour (sampled from the screen right next to the clock, so it also follows the
    /// light/dark theme and the acrylic tint). Drawn with UpdateLayeredWindow, so position and
    /// size are physical pixels and DPI changes never rescale it behind our back.
    /// </summary>
    public sealed class ClockOverlay : NativeWindow, IDisposable
    {
        private static readonly int TaskbarCreatedMsg = Native.RegisterWindowMessage("TaskbarCreated");

        private sealed class Layout
        {
            public int Width, Pad;
            public float TimeW, DateW, TimeLineH, DateLineH, Gap, Y0;
        }

        private sealed class Background
        {
            public Color[] LeftEdge, RightEdge;   // one colour per row
            public string Hash;
        }

        private string _lastKey;
        private bool _visible;
        private Font _timeFont, _dateFont;
        private float _timeFontPx, _dateFontPx;
        private string _layoutKey;
        private Layout _layout;
        private Background _background;
        private int _backgroundLeft = int.MinValue;
        private DateTime _backgroundAt = DateTime.MinValue;

        /// <summary>Raised for display / DPI / settings / time changes and Explorer restarts.</summary>
        public event EventHandler EnvironmentChanged;
        public event EventHandler TimeChanged;

        public RECT Bounds { get; private set; }
        public bool IsShown { get { return _visible; } }

        public ClockOverlay()
        {
            var cp = new CreateParams
            {
                Caption = "Second Taskbar Clock",
                Style = Native.WS_POPUP,
                ExStyle = Native.WS_EX_LAYERED | Native.WS_EX_TRANSPARENT | Native.WS_EX_TOOLWINDOW
                          | Native.WS_EX_NOACTIVATE | Native.WS_EX_TOPMOST,
                X = 0, Y = 0, Width = 1, Height = 1
            };
            CreateHandle(cp);
        }

        public void Present(OverlayFrame f)
        {
            Layout layout = GetLayout(f);
            int left = f.AnchorRight - layout.Width;

            Background bg = null;
            if (f.MatchTaskbarBackground)
            {
                // Re-sample once a second (the acrylic tint follows the wallpaper) or when we moved.
                if (_background == null || left != _backgroundLeft || (DateTime.UtcNow - _backgroundAt).TotalSeconds >= 1)
                {
                    _background = SampleBackground(f, left, layout.Width);
                    _backgroundLeft = left;
                    _backgroundAt = DateTime.UtcNow;
                }
                bg = _background;
            }

            string key = f.Key() + "|" + (bg != null ? bg.Hash : "");
            if (key != _lastKey)
            {
                Draw(f, layout, left, bg);
                _lastKey = key;
            }
            if (!_visible)
            {
                Native.ShowWindow(Handle, Native.SW_SHOWNOACTIVATE);
                _visible = true;
            }
        }

        public void Hide()
        {
            if (!_visible) return;
            Native.ShowWindow(Handle, Native.SW_HIDE);
            _visible = false;
        }

        /// <summary>Forces a full redraw (and background re-sample) on the next Present.</summary>
        public void Invalidate()
        {
            _lastKey = null;
            _layoutKey = null;
            _background = null;
        }

        // ---------------------------------------------------------------- layout

        private void EnsureFonts(OverlayFrame f)
        {
            if (_timeFont == null || _timeFontPx != f.TimeFontPx)
            {
                if (_timeFont != null) _timeFont.Dispose();
                _timeFont = new Font("Segoe UI", f.TimeFontPx, FontStyle.Regular, GraphicsUnit.Pixel);
                _timeFontPx = f.TimeFontPx;
            }
            if (_dateFont == null || _dateFontPx != f.DateFontPx)
            {
                if (_dateFont != null) _dateFont.Dispose();
                _dateFont = new Font("Segoe UI", f.DateFontPx, FontStyle.Regular, GraphicsUnit.Pixel);
                _dateFontPx = f.DateFontPx;
            }
        }

        private static StringFormat MakeFormat(bool rtl)
        {
            var sf = (StringFormat)StringFormat.GenericTypographic.Clone();
            sf.FormatFlags |= StringFormatFlags.NoWrap | StringFormatFlags.NoClip | StringFormatFlags.MeasureTrailingSpaces;
            if (rtl) sf.FormatFlags |= StringFormatFlags.DirectionRightToLeft;
            sf.Alignment = StringAlignment.Center;
            sf.LineAlignment = StringAlignment.Near;
            return sf;
        }

        private Layout GetLayout(OverlayFrame f)
        {
            string lk = f.LayoutKey();
            if (_layout != null && lk == _layoutKey) return _layout;

            EnsureFonts(f);
            var l = new Layout();
            using (var ltr = MakeFormat(false))
            using (var dateFormat = MakeFormat(f.DateRightToLeft))
            using (var probe = new Bitmap(1, 1))
            using (var g = Graphics.FromImage(probe))
            {
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                l.TimeW = g.MeasureString(f.TimeText, _timeFont, 4000, ltr).Width;
                l.DateW = g.MeasureString(f.DateText, _dateFont, 4000, dateFormat).Width;
            }
            l.Pad = Math.Max(2, (int)Math.Round(f.DateFontPx * 0.25f));
            l.Width = Math.Max(f.MinWidth, (int)Math.Ceiling(Math.Max(l.TimeW, l.DateW)) + l.Pad * 2);

            // Two lines, vertically centred in the taskbar strip like the Windows clock.
            l.TimeLineH = _timeFont.GetHeight(96f);
            l.DateLineH = _dateFont.GetHeight(96f);
            l.Gap = -f.DateFontPx * 0.08f;
            l.Y0 = (Math.Max(1, f.Height) - (l.TimeLineH + l.Gap + l.DateLineH)) / 2f;

            _layout = l;
            _layoutKey = lk;
            return l;
        }

        // ---------------------------------------------------------------- background

        /// <summary>
        /// Copies the taskbar colour from two pixel columns outside our window: just left of it
        /// and at the taskbar's right end. Each row is interpolated to our left/right edges, so
        /// vertical and horizontal tint gradients both match.
        /// </summary>
        private static Background SampleBackground(OverlayFrame f, int left, int width)
        {
            int h = Math.Max(1, f.Height);
            int right = left + width;

            int xa = Math.Max(f.TaskbarLeft, left - 3);
            Color[] a = SampleColumn(xa, f.Top, h);
            if (a == null) return null;

            int xb = f.TaskbarRight - 2;
            Color[] b = null;
            if (xb >= right && xb > xa) b = SampleColumn(xb, f.Top, h);
            // Ignore the far column if it is clearly not plain taskbar (hover highlight etc.).
            if (b != null)
                for (int y = 0; y < h; y++)
                    if (Diff(a[y], b[y]) > 36) { b = null; break; }

            var bg = new Background { LeftEdge = new Color[h], RightEdge = new Color[h] };
            var hash = new StringBuilder(h * 7);
            for (int y = 0; y < h; y++)
            {
                if (b == null)
                {
                    bg.LeftEdge[y] = bg.RightEdge[y] = a[y];
                }
                else
                {
                    bg.LeftEdge[y] = Lerp(a[y], b[y], (left - xa) / (double)(xb - xa));
                    bg.RightEdge[y] = Lerp(a[y], b[y], (right - xa) / (double)(xb - xa));
                }
                hash.Append(bg.LeftEdge[y].ToArgb().ToString("X")).Append(bg.RightEdge[y].ToArgb().ToString("X"));
            }
            bg.Hash = hash.ToString();
            return bg;
        }

        private static Color[] SampleColumn(int x, int top, int height)
        {
            try
            {
                using (var bmp = new Bitmap(1, height, PixelFormat.Format32bppArgb))
                {
                    using (var g = Graphics.FromImage(bmp))
                        g.CopyFromScreen(x, top, 0, 0, new Size(1, height), CopyPixelOperation.SourceCopy);
                    var c = new Color[height];
                    for (int y = 0; y < height; y++) c[y] = Color.FromArgb(255, bmp.GetPixel(0, y));
                    return c;
                }
            }
            catch (Exception) { return null; }   // e.g. secure desktop / screen locked
        }

        private static int Diff(Color a, Color b)
        {
            return Math.Max(Math.Abs(a.R - b.R), Math.Max(Math.Abs(a.G - b.G), Math.Abs(a.B - b.B)));
        }

        private static Color Lerp(Color a, Color b, double t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return Color.FromArgb(255,
                (int)Math.Round(a.R + (b.R - a.R) * t),
                (int)Math.Round(a.G + (b.G - a.G) * t),
                (int)Math.Round(a.B + (b.B - a.B) * t));
        }

        // ---------------------------------------------------------------- drawing

        private void Draw(OverlayFrame f, Layout l, int left, Background bg)
        {
            EnsureFonts(f);
            int height = Math.Max(1, f.Height);
            using (var ltr = MakeFormat(false))
            using (var dateFormat = MakeFormat(f.DateRightToLeft))
            {
                RenderLayered(l.Width, height, left, f.Top, g =>
                {
                    if (bg != null) FillBackground(g, bg, l.Width, height);

                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    using (var brush = new SolidBrush(f.TextColor))
                    {
                        DrawLine(g, f.TimeText, _timeFont, brush, ltr, l.TimeW, l.Width, l.Pad, l.Y0, l.TimeLineH, f.AlignRight);
                        DrawLine(g, f.DateText, _dateFont, brush, dateFormat, l.DateW, l.Width, l.Pad,
                                 l.Y0 + l.TimeLineH + l.Gap, l.DateLineH, f.AlignRight);
                    }
                });
            }
        }

        private static void FillBackground(Graphics g, Background bg, int width, int height)
        {
            g.SmoothingMode = SmoothingMode.None;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            for (int y = 0; y < height && y < bg.LeftEdge.Length; y++)
            {
                Color a = bg.LeftEdge[y], b = bg.RightEdge[y];
                if (a.ToArgb() == b.ToArgb() || width < 2)
                {
                    using (var s = new SolidBrush(a)) g.FillRectangle(s, 0, y, width, 1);
                }
                else
                {
                    using (var lg = new LinearGradientBrush(new Rectangle(-1, y, width + 2, 1), a, b, LinearGradientMode.Horizontal))
                        g.FillRectangle(lg, 0, y, width, 1);
                }
            }
            g.PixelOffsetMode = PixelOffsetMode.Default;
        }

        private static void DrawLine(Graphics g, string text, Font font, Brush brush, StringFormat sf,
                                     float textW, int boxW, int pad, float y, float lineH, bool alignRight)
        {
            float w = textW + 2;
            float x = alignRight ? boxW - pad - w : (boxW - w) / 2f;
            g.DrawString(text, font, brush, new RectangleF(x, y, w, lineH + 4), sf);
        }

        /// <summary>Draws into a premultiplied 32-bpp DIB and pushes it with UpdateLayeredWindow.</summary>
        private void RenderLayered(int width, int height, int x, int y, Action<Graphics> draw)
        {
            IntPtr screenDc = Native.GetDC(IntPtr.Zero);
            IntPtr memDc = Native.CreateCompatibleDC(screenDc);
            IntPtr bits;
            var bih = new BITMAPINFOHEADER
            {
                biSize = Marshal.SizeOf(typeof(BITMAPINFOHEADER)),
                biWidth = width,
                biHeight = -height,     // top-down
                biPlanes = 1,
                biBitCount = 32
            };
            IntPtr dib = Native.CreateDIBSection(screenDc, ref bih, 0, out bits, IntPtr.Zero, 0);
            IntPtr old = Native.SelectObject(memDc, dib);
            try
            {
                using (var bmp = new Bitmap(width, height, width * 4, PixelFormat.Format32bppPArgb, bits))
                using (var g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    draw(g);
                    g.Flush(FlushIntention.Sync);
                }

                var dst = new POINT(x, y);
                var size = new SIZE(width, height);
                var src = new POINT(0, 0);
                var blend = new BLENDFUNCTION
                {
                    BlendOp = Native.AC_SRC_OVER, SourceConstantAlpha = 255, AlphaFormat = Native.AC_SRC_ALPHA
                };
                Native.UpdateLayeredWindow(Handle, screenDc, ref dst, ref size, memDc, ref src, 0, ref blend, Native.ULW_ALPHA);
                Bounds = new RECT { Left = x, Top = y, Right = x + width, Bottom = y + height };
            }
            finally
            {
                Native.SelectObject(memDc, old);
                Native.DeleteObject(dib);
                Native.DeleteDC(memDc);
                Native.ReleaseDC(IntPtr.Zero, screenDc);
            }
        }

        // ---------------------------------------------------------------- z-order & messages

        /// <summary>Keeps the clock above the taskbar when Explorer raises the taskbar (e.g. after a click on it).</summary>
        public void EnsureAbove(IntPtr taskbar)
        {
            if (!_visible || taskbar == IntPtr.Zero) return;
            for (IntPtr h = Native.GetWindow(Handle, Native.GW_HWNDPREV); h != IntPtr.Zero; h = Native.GetWindow(h, Native.GW_HWNDPREV))
            {
                if (h == taskbar)
                {
                    Native.SetWindowPos(Handle, Native.HWND_TOPMOST, 0, 0, 0, 0,
                        Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER);
                    return;
                }
            }
        }

        protected override void WndProc(ref Message m)
        {
            switch (m.Msg)
            {
                case Native.WM_MOUSEACTIVATE:
                    m.Result = new IntPtr(Native.MA_NOACTIVATE);
                    return;
                case Native.WM_DPICHANGED:
                    // We size ourselves in physical pixels; ignore the suggested rectangle.
                    m.Result = IntPtr.Zero;
                    Raise(EnvironmentChanged);
                    return;
                case Native.WM_DISPLAYCHANGE:
                case Native.WM_SETTINGCHANGE:
                    Raise(EnvironmentChanged);
                    break;
                case Native.WM_TIMECHANGE:
                    Raise(TimeChanged);
                    break;
            }
            if (m.Msg == TaskbarCreatedMsg) Raise(EnvironmentChanged);   // Explorer restarted
            base.WndProc(ref m);
        }

        private void Raise(EventHandler h)
        {
            if (h != null) h(this, EventArgs.Empty);
        }

        public void Dispose()
        {
            if (_timeFont != null) _timeFont.Dispose();
            if (_dateFont != null) _dateFont.Dispose();
            if (Handle != IntPtr.Zero) DestroyHandle();
        }
    }
}
