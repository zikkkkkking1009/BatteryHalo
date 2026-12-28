# -*- coding: utf-8 -*-
"""生成「电量光环」应用图标：深色圆角底 + 绿色电量圆环 + 白色闪电。"""
import os
from PIL import Image, ImageDraw, ImageFilter

BASE = os.path.dirname(os.path.abspath(__file__))
ASSETS_DIR = os.path.join(BASE, "assets")
os.makedirs(ASSETS_DIR, exist_ok=True)
S = 2048          # 超采样画布
FINAL = 1024
GREEN = (48, 209, 88, 255)
TRACK = (58, 58, 60, 255)
WHITE = (246, 246, 248, 255)

img = Image.new("RGBA", (S, S), (0, 0, 0, 0))

# ---- 深色圆角底板 ----
margin = 128
box = (margin, margin, S - margin, S - margin)
radius = 420

grad = Image.new("RGBA", (S, S), (0, 0, 0, 0))
gdraw = ImageDraw.Draw(grad)
for y in range(S):
    t = y / (S - 1)
    r = int(38 - 22 * t)
    g = int(38 - 22 * t)
    b = int(41 - 24 * t)
    gdraw.line([(0, y), (S, y)], fill=(r, g, b, 255))

mask = Image.new("L", (S, S), 0)
md = ImageDraw.Draw(mask)
md.rounded_rectangle(box, radius=radius, fill=255)
img.paste(grad, (0, 0), mask)

d = ImageDraw.Draw(img)
# 外描边与内高光
d.rounded_rectangle(box, radius=radius, outline=(74, 74, 78, 255), width=3)
inner = (margin + 10, margin + 10, S - margin - 10, S - margin - 10)
d.rounded_rectangle(inner, radius=radius - 10, outline=(255, 255, 255, 26), width=3)

# ---- 圆环位置 ----
cx = cy = S // 2
ring_out = 610
ring_w = 148
ring_box = (cx - ring_out, cy - ring_out, cx + ring_out, cy + ring_out)

# 圆环轨道
d.arc(ring_box, 0, 360, fill=TRACK, width=ring_w)

# 绿色圆环发光层
glow = Image.new("RGBA", (S, S), (0, 0, 0, 0))
gd = ImageDraw.Draw(glow)
gd.arc(ring_box, -90, 198, fill=(48, 209, 88, 150), width=ring_w)
glow = glow.filter(ImageFilter.GaussianBlur(42))
img = Image.alpha_composite(img, glow)
d = ImageDraw.Draw(img)

# 绿色圆环本体（约 78% 电量）
d.arc(ring_box, -90, 198, fill=GREEN, width=ring_w)

# 圆弧两端做圆头
import math
def pt(angle_deg, radius):
    a = math.radians(angle_deg)
    return (cx + radius * math.cos(a), cy + radius * math.sin(a))

r_mid = ring_out - ring_w / 2
for ang in (-90, 198):
    x, y = pt(ang, r_mid)
    rr = ring_w / 2
    d.ellipse((x - rr, y - rr, x + rr, y + rr), fill=GREEN)

# ---- 中心闪电 ----
bolt = [(1080, 690), (900, 1110), (1010, 1110), (958, 1380), (1158, 940), (1048, 940)]
# 阴影
shadow = Image.new("RGBA", (S, S), (0, 0, 0, 0))
sd = ImageDraw.Draw(shadow)
sd.polygon([(x + 18, y + 22) for x, y in bolt], fill=(0, 0, 0, 120))
shadow = shadow.filter(ImageFilter.GaussianBlur(22))
img = Image.alpha_composite(img, shadow)
d = ImageDraw.Draw(img)
d.polygon(bolt, fill=WHITE)

# 闪电内的一点绿色渐变感（顶部薄薄一层）
d.polygon([(1080, 690), (1010, 850), (1060, 850)], fill=(210, 255, 220, 255))

# ---- 输出 ----
final = img.resize((FINAL, FINAL), Image.LANCZOS)
final.save(os.path.join(ASSETS_DIR, "app_icon.png"))

ico = final
ico.save(os.path.join(BASE, "app.ico"), format="ICO",
         sizes=[(256, 256), (128, 128), (64, 64), (48, 48), (40, 40), (32, 32), (24, 24), (20, 20), (16, 16)])
print("saved app.ico and assets/app_icon.png")
