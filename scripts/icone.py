"""Dessine l'icone de l'app (le logo Demarrer de la barre) dans src/barre.ico."""
import pathlib
from PIL import Image, ImageDraw

T = 1024
im = Image.new("RGBA", (T, T), (0, 0, 0, 0))
d = ImageDraw.Draw(im)
d.rounded_rectangle((32, 32, T - 32, T - 32), 230, fill=(28, 24, 23, 255))
c, e, m = 300, 60, (T - 660) // 2
for i, r in enumerate((96, 150, 150, 96)):
    x, y = m + (i % 2) * (c + e), m + (i // 2) * (c + e)
    d.rounded_rectangle((x, y, x + c, y + c), r, fill=(255, 143, 69, 255) if i == 0 else (246, 243, 240, 255))
im.resize((256, 256), Image.LANCZOS).save(pathlib.Path(__file__).parent.parent / "src" / "barre.ico", sizes=[(s, s) for s in (16, 20, 24, 32, 48, 64, 128, 256)])
