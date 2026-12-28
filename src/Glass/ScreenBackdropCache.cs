using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace MyFinderBattery
{
    public class RawBackdropCapture
    {
        public int OriginX;
        public int OriginY;
        public int Width;
        public int Height;
        public int[] Pixels;
    }

    // 整屏/区域双分辨率背景缓存（Full 清晰底图 + 2x/4x 降采样柔和散射底图）
    // 截屏仅在 UI 线程执行；模糊构建为纯托管 CPU 计算，可安全放在后台线程执行
    public class ScreenBackdropCache
    {
        private const uint WDA_NONE = 0x00000000;
        private const uint WDA_EXCLUDEFROMCAPTURE = 0x00000011;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("dwmapi.dll")]
        private static extern int DwmFlush();

        public int OriginX { get; private set; }
        public int OriginY { get; private set; }
        public int FullWidth { get; private set; }
        public int FullHeight { get; private set; }
        public int[] FullPixels { get; private set; }

        public int BlurScale { get; private set; }
        public int HalfWidth { get; private set; }
        public int HalfHeight { get; private set; }
        public int[] HalfBlurredPixels { get; private set; }

        public double DpiScale { get; private set; }

        public ScreenBackdropCache(int originX, int originY, int[] fullPixels, int fullW, int fullH, double dpiScale)
            : this(originX, originY, fullPixels, fullW, fullH, dpiScale, GlassParams.DefaultDip().BlurRadius, (fullW * fullH > 500000) ? 4 : 2)
        {
        }

        public ScreenBackdropCache(int originX, int originY, int[] fullPixels, int fullW, int fullH, double dpiScale, double blurRadiusDip, int blurScale)
        {
            OriginX = originX;
            OriginY = originY;
            FullWidth = fullW;
            FullHeight = fullH;
            FullPixels = fullPixels;
            DpiScale = dpiScale > 0 ? dpiScale : 1.0;
            BlurScale = blurScale == 4 ? 4 : 2;

            int blurW = Math.Max(1, fullW / BlurScale);
            int blurH = Math.Max(1, fullH / BlurScale);
            HalfWidth = blurW;
            HalfHeight = blurH;

            int[] ds;
            int blurRadius;
            if (BlurScale == 4)
            {
                ds = GlassProcessor.Downsample4xPublic(fullPixels, fullW, fullH, blurW, blurH);
                blurRadius = Math.Max(1, (int)Math.Round(blurRadiusDip * DpiScale / 4.0));
            }
            else
            {
                ds = GlassProcessor.Downsample2xPublic(fullPixels, fullW, fullH, blurW, blurH);
                blurRadius = Math.Max(1, (int)Math.Round(blurRadiusDip * DpiScale * 0.5));
            }
            HalfBlurredPixels = GlassProcessor.BoxBlur3PassPublic(ds, blurW, blurH, blurRadius);
        }

        // 必须在 UI 线程调用（避免后台线程调用 SetWindowDisplayAffinity 引发 WPF 竞态）
        public static RawBackdropCapture CaptureRawRegion(Rectangle rectPhys, IntPtr[] excludeHwnds)
        {
            if (rectPhys.Width <= 0 || rectPhys.Height <= 0) return null;
            if (GetForegroundWindow() == IntPtr.Zero) return null;

            IntPtr[] changed = null;
            int changedCount = 0;
            try
            {
                if (excludeHwnds != null && excludeHwnds.Length > 0)
                {
                    changed = new IntPtr[excludeHwnds.Length];
                    for (int i = 0; i < excludeHwnds.Length; i++)
                    {
                        IntPtr h = excludeHwnds[i];
                        if (h == IntPtr.Zero) continue;
                        if (SetWindowDisplayAffinity(h, WDA_EXCLUDEFROMCAPTURE))
                        {
                            changed[changedCount++] = h;
                        }
                        else if (i == 0)
                        {
                            // 旧版 Windows 10 (<2004) 不支持 WDA_EXCLUDEFROMCAPTURE，直接回退以免把自己截进背景造成重影
                            return null;
                        }
                    }
                    if (changedCount > 0)
                    {
                        try { DwmFlush(); } catch { }
                    }
                }

                Rectangle vs = System.Windows.Forms.SystemInformation.VirtualScreen;
                int clipL = Math.Max(vs.Left, rectPhys.Left);
                int clipT = Math.Max(vs.Top, rectPhys.Top);
                int clipR = Math.Min(vs.Right, rectPhys.Right);
                int clipB = Math.Min(vs.Bottom, rectPhys.Bottom);
                int clipW = clipR - clipL;
                int clipH = clipB - clipT;
                if (clipW <= 0 || clipH <= 0) return null;

                int[] fullPixels = new int[rectPhys.Width * rectPhys.Height];

                using (var bmp = new Bitmap(clipW, clipH, PixelFormat.Format32bppArgb))
                {
                    using (var g = Graphics.FromImage(bmp))
                    {
                        g.CopyFromScreen(clipL, clipT, 0, 0, new Size(clipW, clipH), CopyPixelOperation.SourceCopy);
                    }

                    BitmapData data = bmp.LockBits(new Rectangle(0, 0, clipW, clipH), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                    try
                    {
                        int stridePixels = data.Stride / 4;
                        int offX = clipL - rectPhys.Left;
                        int offY = clipT - rectPhys.Top;

                        if (clipW == rectPhys.Width && clipH == rectPhys.Height && stridePixels == clipW)
                        {
                            Marshal.Copy(data.Scan0, fullPixels, 0, fullPixels.Length);
                            for (int i = 0; i < fullPixels.Length; i++)
                                fullPixels[i] = fullPixels[i] | unchecked((int)0xFF000000u);
                        }
                        else
                        {
                            int[] clipPixels = new int[clipW * clipH];
                            if (stridePixels == clipW)
                            {
                                Marshal.Copy(data.Scan0, clipPixels, 0, clipPixels.Length);
                            }
                            else
                            {
                                int[] rowBuf = new int[stridePixels];
                                for (int r = 0; r < clipH; r++)
                                {
                                    Marshal.Copy(IntPtr.Add(data.Scan0, r * data.Stride), rowBuf, 0, stridePixels);
                                    Array.Copy(rowBuf, 0, clipPixels, r * clipW, clipW);
                                }
                            }

                            for (int dy = 0; dy < rectPhys.Height; dy++)
                            {
                                int sy = dy - offY;
                                if (sy < 0) sy = 0; else if (sy >= clipH) sy = clipH - 1;
                                int srow = sy * clipW;
                                int drow = dy * rectPhys.Width;

                                for (int dx = 0; dx < rectPhys.Width; dx++)
                                {
                                    int sx = dx - offX;
                                    if (sx < 0) sx = 0; else if (sx >= clipW) sx = clipW - 1;
                                    fullPixels[drow + dx] = clipPixels[srow + sx] | unchecked((int)0xFF000000u);
                                }
                            }
                        }
                    }
                    finally
                    {
                        bmp.UnlockBits(data);
                    }
                }

                var raw = new RawBackdropCapture();
                raw.OriginX = rectPhys.Left;
                raw.OriginY = rectPhys.Top;
                raw.Width = rectPhys.Width;
                raw.Height = rectPhys.Height;
                raw.Pixels = fullPixels;
                return raw;
            }
            catch (Exception ex)
            {
                if (GetForegroundWindow() != IntPtr.Zero)
                {
                    Log.Warn("ScreenBackdropCache.CaptureRawRegion", ex);
                }
                return null;
            }
            finally
            {
                if (changed != null && changedCount > 0)
                {
                    for (int i = 0; i < changedCount; i++)
                    {
                        try { SetWindowDisplayAffinity(changed[i], WDA_NONE); }
                        catch { }
                    }
                }
            }
        }

        public static ScreenBackdropCache FromRaw(RawBackdropCapture raw, double dpiScale, int blurScale)
        {
            if (raw == null || raw.Pixels == null || raw.Width <= 0 || raw.Height <= 0) return null;
            return new ScreenBackdropCache(raw.OriginX, raw.OriginY, raw.Pixels, raw.Width, raw.Height, dpiScale, GlassParams.DefaultDip().BlurRadius, blurScale);
        }

        public static ScreenBackdropCache CaptureRegion(Rectangle rectPhys, IntPtr[] excludeHwnds, double dpiScale)
        {
            RawBackdropCapture raw = CaptureRawRegion(rectPhys, excludeHwnds);
            if (raw == null) return null;
            int blurScale = (raw.Width * raw.Height > 500000) ? 4 : 2;
            return FromRaw(raw, dpiScale, blurScale);
        }
    }
}
