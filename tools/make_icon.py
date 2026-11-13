"""Program icon of FlukeCollector: the letters FC in yellow on a dark tile.
The letters are drawn from plain shapes, no font and no existing logo is used."""
import sys
from PIL import Image, ImageDraw

YELLOW = (255, 204, 40, 255)
TILE = (27, 31, 34, 255)
EDGE = (70, 76, 82, 255)
SS = 8  # supersampling

def draw(size):
    n = size * SS
    img = Image.new('RGBA', (n, n), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    small = size <= 24
    def R(x0, y0, x1, y1, r, fill):
        d.rounded_rectangle([x0 * n, y0 * n, x1 * n - 1, y1 * n - 1], radius=r * n, fill=fill)

    # Tile
    inset = 0.0 if small else 0.03
    R(inset, inset, 1 - inset, 1 - inset, 0.20, EDGE)
    edge = 0.0 if small else 0.012
    R(inset + edge, inset + edge, 1 - inset - edge, 1 - inset - edge, 0.20 - edge, TILE)

    # Letters: thicker strokes and less margin for the small sizes
    t = 0.150 if small else 0.118          # stroke
    y0, y1 = (0.20, 0.80) if small else (0.235, 0.765)
    fx0, fx1 = (0.105, 0.44) if small else (0.145, 0.445)
    cx0, cx1 = (0.525, 0.895) if small else (0.515, 0.855)
    cap = t * 0.18                          # slightly rounded stroke ends

    # F: stem, top bar, shorter middle bar
    R(fx0, y0, fx0 + t, y1, cap, YELLOW)
    R(fx0, y0, fx1, y0 + t, cap, YELLOW)
    ym = y0 + (y1 - y0) * 0.47
    R(fx0, ym - t / 2, fx1 - (fx1 - fx0) * 0.14, ym + t / 2, cap, YELLOW)

    # C: rounded frame, open at the right
    ro = (cx1 - cx0) * 0.42
    R(cx0, y0, cx1, y1, ro, YELLOW)
    R(cx0 + t, y0 + t, cx1 - t, y1 - t, max(ro - t, 0.02), TILE)
    R(cx0 + (cx1 - cx0) * 0.58, y0 + t * 1.62, cx1 + 0.01, y1 - t * 1.62, 0, TILE)

    return img.resize((size, size), Image.LANCZOS)

sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]
images = {s: draw(s) for s in sizes}
images[256].save(sys.argv[1], format='ICO', sizes=[(s, s) for s in sizes],
                 append_images=[images[s] for s in sizes if s != 256])

# Preview: every size at its real size, and the small ones enlarged, on light and dark
sheet = Image.new('RGBA', (860, 420), (216, 216, 208, 255))
ImageDraw.Draw(sheet).rectangle([430, 0, 860, 420], fill=(32, 32, 32, 255))
for half in (0, 430):
    x = half + 12
    for s in (256,):
        sheet.alpha_composite(images[s], (x, 12))
    x2 = half + 280
    y = 12
    for s in (64, 48, 32, 24, 16):
        sheet.alpha_composite(images[s], (x2, y)); y += s + 10
    y = 280
    x3 = half + 12
    for s in (16, 24, 32):
        big = images[s].resize((s * 4, s * 4), Image.NEAREST)
        sheet.alpha_composite(big, (x3, y)); x3 += s * 4 + 12
sheet.save(sys.argv[2])
