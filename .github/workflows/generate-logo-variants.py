# /// script
# requires-python = ">=3.12"
# dependencies = ["pillow", "resvg-py"]
# ///
"""Draws MosaicShell's logo, four tiles around a diamond, at every size and in every place it is used.

This file is the source of truth. Run from anywhere: uv run .github/workflows/generate-logo-variants.py
The panels in packaging/setup hold the logo too, but are not made here.
"""

import io
import math
import shutil
from pathlib import Path

import resvg_py
from PIL import Image

repo = Path(__file__).resolve().parents[2]
res = repo / ".github/res"
out = res / "logo-variants"

# From the top left to the bottom right of each piece.
TILES = [
    ("#82B4FF", "#5C8CF0"),
    ("#CB9CFF", "#A272EE"),
    ("#7FE6D3", "#4CC2B6"),
    ("#FFB07C", "#F08A5A"),
]
HEART = ("#7F6CFF", "#4330DC")


def rounded(corners):
    """A path through corners, each a point and how far from it its curve starts."""
    path = ""
    for i, (point, cut) in enumerate(corners):
        ends = []
        for other in (corners[i - 1][0], corners[(i + 1) % len(corners)][0]):
            part = cut / math.dist(point, other)
            ends.append(
                [p + (o - p) * part for p, o in zip(point, other, strict=False)]
            )
        (ax, ay), (bx, by) = ends
        path += f"{'L' if path else 'M'}{ax:.4g} {ay:.4g}Q{point[0]:.4g} {point[1]:.4g} {bx:.4g} {by:.4g}"
    return path + "Z"


def pieces(edge=18.0, gap=16.0, heart=54.0, corner=16.0):
    """The four tiles and the diamond on a 256 grid. The gap is the same between tiles and around the diamond."""
    near = 128 - gap / 2
    slant = near - (heart + gap * math.sqrt(2) - gap / 2)
    tile = [
        ((edge, edge), corner),
        ((near, edge), corner),
        ((near, slant), corner / 2),
        ((slant, near), corner / 2),
        ((edge, near), corner),
    ]
    for right, low in ((False, False), (True, False), (False, True), (True, True)):
        yield rounded(
            [
                ((256 - x if right else x, 256 - y if low else y), cut)
                for (x, y), cut in tile
            ]
        )
    tips = [
        (128, 128 - heart),
        (128 + heart, 128),
        (128, 128 + heart),
        (128 - heart, 128),
    ]
    yield rounded([(tip, corner * 0.75) for tip in tips])


def svg(color=None, **shape):
    fills = paths = ""
    for i, (path, (light, dark)) in enumerate(
        zip(pieces(**shape), [*TILES, HEART], strict=False)
    ):
        fills += f'<linearGradient id="g{i}" x1="0" y1="0" x2=".6" y2="1"><stop stop-color="{light}"/><stop offset="1" stop-color="{dark}"/></linearGradient>'
        paths += f'<path fill="{color or f"url(#g{i})"}" d="{path}"/>'
    defs = "" if color else f"<defs>{fills}</defs>"
    return f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 256 256">{defs}{paths}</svg>\n'


def small(size):
    """The shape for the smallest sizes: whole pixels keep them sharp."""
    pixel = 256 / size
    return {
        "edge": pixel,
        "gap": 2 * pixel,
        "heart": (3 if size == 16 else 5) * pixel,
        "corner": 1.5 * pixel,
    }


def logo(size, color=None):
    drawing = svg(color, **(small(size) if size <= 24 else {}))
    png = resvg_py.svg_to_bytes(svg_string=drawing, width=size, height=size)
    return Image.open(io.BytesIO(bytes(png))).convert("RGBA")


def framed(size, share, path):
    """The logo in the middle of a clear square, as wide as share of it."""
    inner = round(size * share)
    inner += (size - inner) % 2
    image = Image.new("RGBA", (size, size))
    image.paste(logo(inner), ((size - inner) // 2,) * 2)
    image.save(path, optimize=True)


def main():
    (res / "MosaicShell.svg").write_text(svg(), encoding="utf-8", newline="\n")
    logo(1500).save(res / "MosaicShell.png", optimize=True)
    for size in (512, 256, 128, 64, 32):
        logo(size).save(out / f"compact-{size}.png", optimize=True)
    for size in (24, 16):
        logo(size).save(out / f"micro-{size}.png", optimize=True)
    for size in (512, 256, 128, 64):
        logo(size, "#FFFFFF").save(out / f"monochrome-white-{size}.png", optimize=True)
        logo(size, "#0B1020").save(out / f"monochrome-dark-{size}.png", optimize=True)

    images = [logo(size) for size in (256, 128, 64, 48, 32, 24, 16)]
    icon = out / "favicon.ico"
    images[0].save(icon, sizes=[i.size for i in images], append_images=images[1:])
    shutil.copy(icon, repo / "host/MosaicShell.Host/Assets/mosaicshell.ico")

    store = {"Square150x150Logo": 150, "Square44x44Logo": 44, "StoreLogo": 50}
    for name, size in store.items():
        framed(size, 0.9, repo / f"packaging/msix/Assets/{name}.png")
    for size in (58, 77, 97, 124, 159):
        framed(size, 0.76, repo / f"packaging/setup/logo-{size}.png")


if __name__ == "__main__":
    main()
