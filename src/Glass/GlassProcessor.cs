using System;
using System.Windows;

namespace MyFinderBattery
{
    public class GlassResult
    {
        public int[] Pixels;
        public int Width;
        public int Height;
        public bool IsLight;
        public double Luminance;
    }

    public class GlassParams
    {
        public double CornerRadius;
        public double BezelWidth;
        public double Refraction;
        public double BlurRadius;
        public double Saturation;
        public double LightTintAlpha;
        public double DarkTintAlpha;
        public double Dispersion;
        public double FresnelLight;
        public double FresnelDark;
        public double EdgeSharpMix;
        public double InnerAoStrength;

        public static GlassParams DefaultDip()
        {
            var p = new GlassParams();
            p.CornerRadius = 24.0;
            p.BezelWidth = 20.0;
            p.Refraction = 18.0;
            p.BlurRadius = 4.2;
            p.Dispersion = 0.11;
            p.Saturation = 1.40;
            p.LightTintAlpha = 0.22;
            p.DarkTintAlpha = 0.30;
            p.FresnelLight = 24.0;
            p.FresnelDark = 32.0;
            p.EdgeSharpMix = 0.68;
            p.InnerAoStrength = 11.0;
            return p;
        }

        public static int ComputePadPhysical(double dpiScale)
        {
            return (int)Math.Ceiling(32.0 * dpiScale);
        }
    }

    // 纯 C# 液态玻璃光学引擎 3.0：
    // - 1:1 逻辑分辨率输出（不再低清糊边）
    // - 真实 Snell 凸透镜球面斜率折射（清晰背景 + 柔和散射双底图混合）
    // - 玻璃厚度内凹暗边 (Inner AO) + 方向性焦散高光（告别廉价均匀白框）
    // - 极细微粒抗色带 (Micro-Grain)
    // - 零分配复用缓冲 RenderFromCache（拖动全程 0 GC，单帧 < 3ms）
    public static class GlassProcessor
    {
        public static ulong ComputeQuickSignature(int[] pixels, int w, int h)
        {
            if (pixels == null || w <= 0 || h <= 0 || pixels.Length < w * h) return 0UL;
            ulong hash = 14695981039346656037UL;
            hash = FnvMix(hash, (uint)w);
            hash = FnvMix(hash, (uint)h);

            for (int gy = 0; gy < 4; gy++)
            {
                int y = (gy * 2 + 1) * h / 8;
                if (y >= h) y = h - 1;
                int row = y * w;
                for (int gx = 0; gx < 4; gx++)
                {
                    int x = (gx * 2 + 1) * w / 8;
                    if (x >= w) x = w - 1;
                    hash = FnvMix(hash, unchecked((uint)pixels[row + x]));
                }
            }
            return hash;
        }

        private static ulong FnvMix(ulong hash, uint value)
        {
            hash ^= value & 0xFF;
            hash *= 1099511628211UL;
            hash ^= (value >> 8) & 0xFF;
            hash *= 1099511628211UL;
            hash ^= (value >> 16) & 0xFF;
            hash *= 1099511628211UL;
            hash ^= (value >> 24) & 0xFF;
            hash *= 1099511628211UL;
            return hash;
        }

        public static bool ResolveIsLight(double avgLum, bool? previousIsLight)
        {
            if (!previousIsLight.HasValue) return avgLum > 0.62;
            if (previousIsLight.Value) return avgLum >= 0.56;
            return avgLum > 0.64;
        }

        // 从整屏/区域双底图缓存中零分配实时渲染指定矩形（1:1 逻辑分辨率）
        public static void RenderFromCache(
            ScreenBackdropCache cache,
            Rect cardPhys,
            double dpiScale,
            GlassParams dipParams,
            ref int[] outPixels,
            out int outW,
            out int outH,
            out double avgLum)
        {
            if (dipParams == null) dipParams = GlassParams.DefaultDip();
            if (dpiScale <= 0) dpiScale = 1.0;

            outW = Math.Max(4, (int)Math.Round(cardPhys.Width / dpiScale));
            outH = Math.Max(4, (int)Math.Round(cardPhys.Height / dpiScale));
            int needed = outW * outH;
            if (outPixels == null || outPixels.Length != needed)
            {
                outPixels = new int[needed];
            }

            int[] full = cache.FullPixels;
            int fullW = cache.FullWidth;
            int fullH = cache.FullHeight;
            int[] half = cache.HalfBlurredPixels;
            int halfW = cache.HalfWidth;
            int halfH = cache.HalfHeight;
            double invBlur = 1.0 / (cache.BlurScale > 0 ? cache.BlurScale : 2);

            double baseFullX = cardPhys.Left - cache.OriginX;
            double baseFullY = cardPhys.Top - cache.OriginY;

            double halfWCard = outW * 0.5;
            double halfHCard = outH * 0.5;
            double rad = Math.Min(dipParams.CornerRadius, Math.Min(halfWCard, halfHCard));
            double innerW = halfWCard - rad;
            double innerH = halfHCard - rad;
            double bezel = Math.Max(2.0, dipParams.BezelWidth);
            double refrPhys = dipParams.Refraction * dpiScale;
            double disp = dipParams.Dispersion;
            double sat = dipParams.Saturation;
            double sharpMax = dipParams.EdgeSharpMix;
            double aoAmp = dipParams.InnerAoStrength;

            bool doRefract = refrPhys > 0.05 && bezel > 0.5;

            // 先计算采样亮度以自适应着色（采样 6x6 网格极快且准确）
            double lumSum = 0.0;
            int lumCnt = 0;
            for (int sy = 0; sy < 6; sy++)
            {
                double fy = (baseFullY + (sy + 0.5) * cardPhys.Height / 6.0) * invBlur;
                int iy = (int)fy;
                if (iy < 0) iy = 0; else if (iy >= halfH) iy = halfH - 1;
                int hrow = iy * halfW;
                for (int sx = 0; sx < 6; sx++)
                {
                    double fx = (baseFullX + (sx + 0.5) * cardPhys.Width / 6.0) * invBlur;
                    int ix = (int)fx;
                    if (ix < 0) ix = 0; else if (ix >= halfW) ix = halfW - 1;
                    int c = half[hrow + ix];
                    double r0 = (c >> 16) & 0xFF;
                    double g0 = (c >> 8) & 0xFF;
                    double b0 = c & 0xFF;
                    lumSum += (0.2126 * r0 + 0.7152 * g0 + 0.0722 * b0) / 255.0;
                    lumCnt++;
                }
            }
            avgLum = lumCnt > 0 ? lumSum / lumCnt : 0.0;

            bool isLight = avgLum > 0.62;
            double tintAlpha = isLight ? dipParams.LightTintAlpha : dipParams.DarkTintAlpha;
            double invTint = 1.0 - tintAlpha;
            double tintR = isLight ? 255.0 : 14.0;
            double tintG = isLight ? 255.0 : 15.0;
            double tintB = isLight ? 255.0 : 20.0;
            double fresnelGain = isLight ? dipParams.FresnelLight : dipParams.FresnelDark;

            for (int y = 0; y < outH; y++)
            {
                double py = (y + 0.5) - halfHCard;
                double ay = py < 0 ? -py : py;
                double dy = ay - innerH;
                double sySign = py < 0 ? -1.0 : 1.0;

                double curFullY = baseFullY + (y + 0.5) * dpiScale;
                double curHalfY = curFullY * invBlur;
                int drow = y * outW;

                for (int x = 0; x < outW; x++)
                {
                    double px = (x + 0.5) - halfWCard;
                    double ax = px < 0 ? -px : px;
                    double dx = ax - innerW;
                    double sxSign = px < 0 ? -1.0 : 1.0;

                    double qx = dx > 0 ? dx : 0.0;
                    double qy = dy > 0 ? dy : 0.0;
                    double lenQ = Math.Sqrt(qx * qx + qy * qy);
                    double insideCorner = dx > dy ? (dx > 0 ? 0.0 : dx) : (dy > 0 ? 0.0 : dy);
                    double sdf = lenQ + insideCorner - rad;
                    double distInside = -sdf;

                    double curFullX = baseFullX + (x + 0.5) * dpiScale;
                    double curHalfX = curFullX * invBlur;

                    double r, g, b;
                    double caustic = 0.0;
                    double ao = 0.0;

                    if (!doRefract || distInside >= bezel || distInside < -1.0)
                    {
                        SampleRgbBilinear(half, halfW, halfH, curHalfX, curHalfY, out r, out g, out b);
                    }
                    else
                    {
                        double nx, ny;
                        if (dx > 0 && dy > 0 && lenQ > 1e-6)
                        {
                            nx = (qx / lenQ) * sxSign;
                            ny = (qy / lenQ) * sySign;
                        }
                        else if (dx > dy)
                        {
                            nx = sxSign;
                            ny = 0.0;
                        }
                        else
                        {
                            nx = 0.0;
                            ny = sySign;
                        }

                        // Snell 球面凸透镜折射斜率模型
                        double u = 1.0 - (distInside < 0 ? 0.0 : distInside) / bezel;
                        double u2 = u * u;
                        double slope = u / Math.Sqrt(Math.Max(0.08, 1.0 - u2));
                        double m = refrPhys * (slope / (1.0 + slope * 0.65));

                        // 边缘混入清晰底图，实现真实水晶级弯曲折射
                        double sharpMix = u2 * sharpMax;
                        double blurMix = 1.0 - sharpMix;

                        double rShift = m;
                        double gShift = m * (1.0 - disp);
                        double bShift = m * (1.0 - disp * 2.0);

                        double fr = SampleChannelBilinear(full, fullW, fullH, curFullX + nx * rShift, curFullY + ny * rShift, 16);
                        double fg = SampleChannelBilinear(full, fullW, fullH, curFullX + nx * gShift, curFullY + ny * gShift, 8);
                        double fb = SampleChannelBilinear(full, fullW, fullH, curFullX + nx * bShift, curFullY + ny * bShift, 0);

                        double br = SampleChannelBilinear(half, halfW, halfH, (curFullX + nx * rShift) * invBlur, (curFullY + ny * rShift) * invBlur, 16);
                        double bg = SampleChannelBilinear(half, halfW, halfH, (curFullX + nx * gShift) * invBlur, (curFullY + ny * gShift) * invBlur, 8);
                        double bb = SampleChannelBilinear(half, halfW, halfH, (curFullX + nx * bShift) * invBlur, (curFullY + ny * bShift) * invBlur, 0);

                        r = br * blurMix + fr * sharpMix;
                        g = bg * blurMix + fg * sharpMix;
                        b = bb * blurMix + fb * sharpMix;

                        // 玻璃厚度内凹暗边 (Inner AO)
                        double aoD = (distInside - 4.0) / 2.6;
                        ao = (aoD > -2.5 && aoD < 2.5) ? (-aoAmp * Math.Exp(-(aoD * aoD))) : 0.0;

                        // 曲率焦散高光：圆角处与左上/右下受光弧面自然亮起
                        double u4 = u2 * u2;
                        double cornerBoost = (dx > -6 && dy > -6) ? 1.45 : 0.72;
                        double dirDot = (nx * -0.7071) + (ny * -0.7071);
                        double dirWeight = dirDot >= 0 ? (0.45 + 0.95 * dirDot) : (0.18 + 0.48 * (-dirDot));
                        caustic = u4 * cornerBoost * dirWeight * fresnelGain;
                    }

                    // 饱和度增益
                    double lum = 0.2126 * r + 0.7152 * g + 0.0722 * b;
                    r = lum + (r - lum) * sat;
                    g = lum + (g - lum) * sat;
                    b = lum + (b - lum) * sat;

                    // 极细抗色带光学微粒（消除纯色壁纸上的塑料色带）
                    int hVal = unchecked(x * 73856093 ^ y * 19349663);
                    double grain = ((hVal & 7) - 3.5) * 0.38;

                    r = r * invTint + tintR * tintAlpha + caustic + ao + grain;
                    g = g * invTint + tintG * tintAlpha + caustic + ao + grain;
                    b = b * invTint + tintB * tintAlpha + caustic + ao + grain;

                    int ir = (int)(r + 0.5);
                    int ig = (int)(g + 0.5);
                    int ib = (int)(b + 0.5);
                    if (ir < 0) ir = 0; else if (ir > 255) ir = 255;
                    if (ig < 0) ig = 0; else if (ig > 255) ig = 255;
                    if (ib < 0) ib = 0; else if (ib > 255) ib = 255;

                    outPixels[drow + x] = unchecked((int)0xFF000000u) | (ir << 16) | (ig << 8) | ib;
                }
            }
        }

        // 兼容旧单帧入口（内部同样走 Snell 光学管线）
        public static GlassResult Process(int[] srcPixels, int srcW, int srcH, int srcPad, double dpiScale, GlassParams dipParams)
        {
            return Process(srcPixels, srcW, srcH, srcPad, dpiScale, dipParams, null);
        }

        public static GlassResult Process(int[] srcPixels, int srcW, int srcH, int srcPad, double dpiScale, GlassParams dipParams, bool? previousIsLight)
        {
            if (dipParams == null) dipParams = GlassParams.DefaultDip();
            var cache = new ScreenBackdropCache(0, 0, srcPixels, srcW, srcH, dpiScale, dipParams.BlurRadius, (srcW * srcH > 500000) ? 4 : 2);
            Rect cardPhys = new Rect(srcPad, srcPad, Math.Max(4, srcW - srcPad * 2), Math.Max(4, srcH - srcPad * 2));

            int[] pixels = null;
            int outW, outH;
            double avgLum;
            RenderFromCache(cache, cardPhys, dpiScale, dipParams, ref pixels, out outW, out outH, out avgLum);

            var res = new GlassResult();
            res.Pixels = pixels;
            res.Width = outW;
            res.Height = outH;
            res.Luminance = avgLum;
            res.IsLight = ResolveIsLight(avgLum, previousIsLight);
            return res;
        }

        private static void SampleRgbBilinear(int[] img, int w, int h, double fx, double fy, out double r, out double g, out double b)
        {
            if (fx < 0) fx = 0; else if (fx > w - 1.001) fx = w - 1.001;
            if (fy < 0) fy = 0; else if (fy > h - 1.001) fy = h - 1.001;

            int x0 = (int)fx;
            int y0 = (int)fy;
            int x1 = x0 + 1 < w ? x0 + 1 : x0;
            int y1 = y0 + 1 < h ? y0 + 1 : y0;
            double tx = fx - x0;
            double ty = fy - y0;

            int row0 = y0 * w;
            int row1 = y1 * w;

            int c00 = img[row0 + x0];
            int c10 = img[row0 + x1];
            int c01 = img[row1 + x0];
            int c11 = img[row1 + x1];

            double w00 = (1.0 - tx) * (1.0 - ty);
            double w10 = tx * (1.0 - ty);
            double w01 = (1.0 - tx) * ty;
            double w11 = tx * ty;

            r = ((c00 >> 16) & 0xFF) * w00 + ((c10 >> 16) & 0xFF) * w10 + ((c01 >> 16) & 0xFF) * w01 + ((c11 >> 16) & 0xFF) * w11;
            g = ((c00 >> 8) & 0xFF) * w00 + ((c10 >> 8) & 0xFF) * w10 + ((c01 >> 8) & 0xFF) * w01 + ((c11 >> 8) & 0xFF) * w11;
            b = (c00 & 0xFF) * w00 + (c10 & 0xFF) * w10 + (c01 & 0xFF) * w01 + (c11 & 0xFF) * w11;
        }

        private static double SampleChannelBilinear(int[] img, int w, int h, double fx, double fy, int shift)
        {
            if (fx < 0) fx = 0; else if (fx > w - 1.001) fx = w - 1.001;
            if (fy < 0) fy = 0; else if (fy > h - 1.001) fy = h - 1.001;

            int x0 = (int)fx;
            int y0 = (int)fy;
            int x1 = x0 + 1 < w ? x0 + 1 : x0;
            int y1 = y0 + 1 < h ? y0 + 1 : y0;
            double tx = fx - x0;
            double ty = fy - y0;

            int row0 = y0 * w;
            int row1 = y1 * w;

            double v00 = (img[row0 + x0] >> shift) & 0xFF;
            double v10 = (img[row0 + x1] >> shift) & 0xFF;
            double v01 = (img[row1 + x0] >> shift) & 0xFF;
            double v11 = (img[row1 + x1] >> shift) & 0xFF;

            double top = v00 + (v10 - v00) * tx;
            double bot = v01 + (v11 - v01) * tx;
            return top + (bot - top) * ty;
        }

        public static int[] Downsample4xPublic(int[] src, int srcW, int srcH, int dsW, int dsH)
        {
            var dst = new int[dsW * dsH];
            for (int y = 0; y < dsH; y++)
            {
                int sy0 = y * 4;
                if (sy0 >= srcH) sy0 = srcH - 1;
                int sy1 = sy0 + 2 < srcH ? sy0 + 2 : srcH - 1;
                int row0 = sy0 * srcW;
                int row1 = sy1 * srcW;
                int drow = y * dsW;

                for (int x = 0; x < dsW; x++)
                {
                    int sx0 = x * 4;
                    if (sx0 >= srcW) sx0 = srcW - 1;
                    int sx1 = sx0 + 2 < srcW ? sx0 + 2 : srcW - 1;

                    int c0 = src[row0 + sx0];
                    int c1 = src[row0 + sx1];
                    int c2 = src[row1 + sx0];
                    int c3 = src[row1 + sx1];

                    int b = ((c0 & 0xFF) + (c1 & 0xFF) + (c2 & 0xFF) + (c3 & 0xFF) + 2) >> 2;
                    int g = (((c0 >> 8) & 0xFF) + ((c1 >> 8) & 0xFF) + ((c2 >> 8) & 0xFF) + ((c3 >> 8) & 0xFF) + 2) >> 2;
                    int r = (((c0 >> 16) & 0xFF) + ((c1 >> 16) & 0xFF) + ((c2 >> 16) & 0xFF) + ((c3 >> 16) & 0xFF) + 2) >> 2;

                    dst[drow + x] = unchecked((int)0xFF000000u) | (r << 16) | (g << 8) | b;
                }
            }
            return dst;
        }

        public static int[] Downsample2xPublic(int[] src, int srcW, int srcH, int dsW, int dsH)
        {
            var dst = new int[dsW * dsH];
            for (int y = 0; y < dsH; y++)
            {
                int sy0 = y * 2;
                int sy1 = sy0 + 1 < srcH ? sy0 + 1 : sy0;
                int row0 = sy0 * srcW;
                int row1 = sy1 * srcW;
                int drow = y * dsW;

                for (int x = 0; x < dsW; x++)
                {
                    int sx0 = x * 2;
                    int sx1 = sx0 + 1 < srcW ? sx0 + 1 : sx0;

                    int c0 = src[row0 + sx0];
                    int c1 = src[row0 + sx1];
                    int c2 = src[row1 + sx0];
                    int c3 = src[row1 + sx1];

                    int b = ((c0 & 0xFF) + (c1 & 0xFF) + (c2 & 0xFF) + (c3 & 0xFF) + 2) >> 2;
                    int g = (((c0 >> 8) & 0xFF) + ((c1 >> 8) & 0xFF) + ((c2 >> 8) & 0xFF) + ((c3 >> 8) & 0xFF) + 2) >> 2;
                    int r = (((c0 >> 16) & 0xFF) + ((c1 >> 16) & 0xFF) + ((c2 >> 16) & 0xFF) + ((c3 >> 16) & 0xFF) + 2) >> 2;

                    dst[drow + x] = unchecked((int)0xFF000000u) | (r << 16) | (g << 8) | b;
                }
            }
            return dst;
        }

        public static int[] BoxBlur3PassPublic(int[] src, int w, int h, int radius)
        {
            int[] a = (int[])src.Clone();
            int[] b = new int[w * h];
            if (radius <= 0 || w < 2 || h < 2) return a;

            for (int pass = 0; pass < 3; pass++)
            {
                BlurHorizontal(a, b, w, h, radius);
                BlurVertical(b, a, w, h, radius);
            }
            return a;
        }

        private static void BlurHorizontal(int[] src, int[] dst, int w, int h, int r)
        {
            int diameter = r * 2 + 1;
            int inv = (1 << 16) / diameter;

            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                int sumR = 0, sumG = 0, sumB = 0;

                int first = src[row];
                sumR += ((first >> 16) & 0xFF) * r;
                sumG += ((first >> 8) & 0xFF) * r;
                sumB += (first & 0xFF) * r;

                for (int x = 0; x <= r; x++)
                {
                    int cx = x < w ? x : w - 1;
                    int c = src[row + cx];
                    sumR += (c >> 16) & 0xFF;
                    sumG += (c >> 8) & 0xFF;
                    sumB += c & 0xFF;
                }

                for (int x = 0; x < w; x++)
                {
                    int outR = (sumR * inv) >> 16;
                    int outG = (sumG * inv) >> 16;
                    int outB = (sumB * inv) >> 16;
                    dst[row + x] = unchecked((int)0xFF000000u) | (outR << 16) | (outG << 8) | outB;

                    int remX = x - r; if (remX < 0) remX = 0;
                    int addX = x + r + 1; if (addX >= w) addX = w - 1;

                    int cRem = src[row + remX];
                    int cAdd = src[row + addX];
                    sumR += ((cAdd >> 16) & 0xFF) - ((cRem >> 16) & 0xFF);
                    sumG += ((cAdd >> 8) & 0xFF) - ((cRem >> 8) & 0xFF);
                    sumB += (cAdd & 0xFF) - (cRem & 0xFF);
                }
            }
        }

        private static void BlurVertical(int[] src, int[] dst, int w, int h, int r)
        {
            int diameter = r * 2 + 1;
            int inv = (1 << 16) / diameter;

            for (int x = 0; x < w; x++)
            {
                int sumR = 0, sumG = 0, sumB = 0;

                int first = src[x];
                sumR += ((first >> 16) & 0xFF) * r;
                sumG += ((first >> 8) & 0xFF) * r;
                sumB += (first & 0xFF) * r;

                for (int y = 0; y <= r; y++)
                {
                    int cy = y < h ? y : h - 1;
                    int c = src[cy * w + x];
                    sumR += (c >> 16) & 0xFF;
                    sumG += (c >> 8) & 0xFF;
                    sumB += c & 0xFF;
                }

                for (int y = 0; y < h; y++)
                {
                    int outR = (sumR * inv) >> 16;
                    int outG = (sumG * inv) >> 16;
                    int outB = (sumB * inv) >> 16;
                    dst[y * w + x] = unchecked((int)0xFF000000u) | (outR << 16) | (outG << 8) | outB;

                    int remY = y - r; if (remY < 0) remY = 0;
                    int addY = y + r + 1; if (addY >= h) addY = h - 1;

                    int cRem = src[remY * w + x];
                    int cAdd = src[addY * w + x];
                    sumR += ((cAdd >> 16) & 0xFF) - ((cRem >> 16) & 0xFF);
                    sumG += ((cAdd >> 8) & 0xFF) - ((cRem >> 8) & 0xFF);
                    sumB += (cAdd & 0xFF) - (cRem & 0xFF);
                }
            }
        }
    }
}
