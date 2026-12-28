using System;
using System.Windows;

namespace MyFinderBattery
{
    // 纯函数弹窗定位与四边磁吸（便于 SelfTest 验证）
    public static class PopupPlacement
    {
        public static Rect Compute(Rect workArea, Rect screenBounds, Point cursor, Size cardSize, double gap)
        {
            double leftThick = Math.Max(0, workArea.Left - screenBounds.Left);
            double topThick = Math.Max(0, workArea.Top - screenBounds.Top);
            double rightThick = Math.Max(0, screenBounds.Right - workArea.Right);
            double bottomThick = Math.Max(0, screenBounds.Bottom - workArea.Bottom);

            double x;
            double y;

            if (topThick > bottomThick && topThick >= leftThick && topThick >= rightThick)
            {
                x = cursor.X - cardSize.Width * 0.5;
                y = workArea.Top + gap;
            }
            else if (leftThick > rightThick && leftThick >= bottomThick && leftThick > 0)
            {
                x = workArea.Left + gap;
                y = cursor.Y - cardSize.Height * 0.5;
            }
            else if (rightThick > leftThick && rightThick >= bottomThick && rightThick > 0)
            {
                x = workArea.Right - cardSize.Width - gap;
                y = cursor.Y - cardSize.Height * 0.5;
            }
            else
            {
                x = cursor.X - cardSize.Width * 0.5;
                y = workArea.Bottom - cardSize.Height - gap;
            }

            double minX = workArea.Left + gap;
            double maxX = workArea.Right - cardSize.Width - gap;
            if (maxX < minX) x = workArea.Left + Math.Max(0, (workArea.Width - cardSize.Width) * 0.5);
            else x = Math.Max(minX, Math.Min(maxX, x));

            double minY = workArea.Top + gap;
            double maxY = workArea.Bottom - cardSize.Height - gap;
            if (maxY < minY) y = workArea.Top + Math.Max(0, (workArea.Height - cardSize.Height) * 0.5);
            else y = Math.Max(minY, Math.Min(maxY, y));

            return new Rect(x, y, cardSize.Width, cardSize.Height);
        }

        public static string DetectTaskbarEdge(Rect workArea, Rect screenBounds)
        {
            double leftThick = Math.Max(0, workArea.Left - screenBounds.Left);
            double topThick = Math.Max(0, workArea.Top - screenBounds.Top);
            double rightThick = Math.Max(0, screenBounds.Right - workArea.Right);
            double bottomThick = Math.Max(0, screenBounds.Bottom - workArea.Bottom);

            if (topThick > bottomThick && topThick >= leftThick && topThick >= rightThick) return "top";
            if (leftThick > rightThick && leftThick >= bottomThick && leftThick > 0) return "left";
            if (rightThick > leftThick && rightThick >= bottomThick && rightThick > 0) return "right";
            return "bottom";
        }

        // 强边界夹取：保证卡片完全落在工作区 margin 内
        public static Point ClampToWorkArea(Rect card, Rect workArea, double margin)
        {
            double x = card.Left;
            double y = card.Top;

            double minX = workArea.Left + margin;
            double maxX = workArea.Right - card.Width - margin;
            if (maxX < minX) x = workArea.Left + Math.Max(0, (workArea.Width - card.Width) * 0.5);
            else x = Math.Max(minX, Math.Min(maxX, x));

            double minY = workArea.Top + margin;
            double maxY = workArea.Bottom - card.Height - margin;
            if (maxY < minY) y = workArea.Top + Math.Max(0, (workArea.Height - card.Height) * 0.5);
            else y = Math.Max(minY, Math.Min(maxY, y));

            return new Point(x, y);
        }

        // 尺寸变化时保持靠边象限的锚点不动（如右下角胶囊放大时右下角不动，向左上方生长），并强夹取至工作区内
        public static Point AdjustRectOnResize(Rect oldCard, Size newCardSize, Rect workArea, double margin)
        {
            double leftSpace = oldCard.Left - workArea.Left;
            double rightSpace = workArea.Right - oldCard.Right;
            double topSpace = oldCard.Top - workArea.Top;
            double bottomSpace = workArea.Bottom - oldCard.Bottom;

            double x = rightSpace < leftSpace
                ? (oldCard.Right - newCardSize.Width)
                : oldCard.Left;
            double y = bottomSpace < topSpace
                ? (oldCard.Bottom - newCardSize.Height)
                : oldCard.Top;

            return ClampToWorkArea(new Rect(x, y, newCardSize.Width, newCardSize.Height), workArea, margin);
        }

        // 四边磁吸：拖动结束时若卡片距工作区边缘小于 threshold，则自动吸附到 margin 处
        public static Point SnapToWorkAreaEdges(Rect card, Rect workArea, double threshold, double margin)
        {
            double x = card.Left;
            double y = card.Top;

            double distLeft = Math.Abs((card.Left - workArea.Left) - margin);
            double distRight = Math.Abs((workArea.Right - card.Right) - margin);
            if (card.Left - workArea.Left < threshold || distLeft < threshold)
            {
                x = workArea.Left + margin;
            }
            else if (workArea.Right - card.Right < threshold || distRight < threshold)
            {
                x = workArea.Right - card.Width - margin;
            }

            double distTop = Math.Abs((card.Top - workArea.Top) - margin);
            double distBottom = Math.Abs((workArea.Bottom - card.Bottom) - margin);
            if (card.Top - workArea.Top < threshold || distTop < threshold)
            {
                y = workArea.Top + margin;
            }
            else if (workArea.Bottom - card.Bottom < threshold || distBottom < threshold)
            {
                y = workArea.Bottom - card.Height - margin;
            }

            return ClampToWorkArea(new Rect(x, y, card.Width, card.Height), workArea, margin);
        }
    }
}
