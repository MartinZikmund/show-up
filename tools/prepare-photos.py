"""Turns the original photos into the app's program photos: cropped to 16:9, black and white, 1400x788, dimmed so
that white text stays readable on top, and at most 80 KB each.

    python tools/prepare-photos.py <folder with StockSnap_<id>.jpg files> [output folder]

Prints the rows for THIRD-PARTY-NOTICES.md. See docs/photos.md.
"""
import hashlib
import io
import sys
from pathlib import Path
from typing import NamedTuple

from PIL import Image, ImageFilter, ImageOps

SIZE = (1400, 788)
BRIGHTEST = 0x99
BRIGHTEST_ENCODED = 0xA9  # JPEG overshoots a little; white text on this still has 4.5:1 under the tint
MEAN = 0x40
MAX_BYTES = 80_000
OUTPUT = Path(__file__).resolve().parent.parent / "src" / "ShowUp" / "Assets" / "Photos"


class Photo(NamedTuple):
    id: str
    slug: str
    author: str
    author_page: str
    # The crop, as shares of the (mirrored) original: left and top edge, and the width
    left: float = 0
    top: float = 0
    width: float = 1
    mirror: bool = False
    # Softens fine detail such as ripples, which would not fit in the size limit
    blur: float = 0


PHOTOS = {
    "ropes": Photo("MRTPJW5I7U", "girl-woman", "Scott Webb", "5007", top=0.155, mirror=True),
    "headphones": Photo("O8HQW8Q465", "bodybuilder-muscles", "Leeroy", "374", top=0.2, width=0.9),
    "kick": Photo("CBZ63WHPRO", "girl-kickboxing", "Khusen Rustamov", "34661", top=0.14, width=0.82),
    "yoga": Photo("F1W6UYF8HR", "yoga-woman", "Matt Moloney", "mattmoloney", left=0.07, top=0.35, width=0.76),
    "run": Photo("MOCYVPKFSG", "jogging-person", "Wyncliffe", "wyncliffe", left=0.3, top=0.31, width=0.6, mirror=True, blur=1.6),
    "back": Photo("ZFIQC5CZRP", "girl-woman", "Scott Webb", "5007", top=0.04, width=0.9),
    "barbell": Photo("3H89EH3WIJ", "weights-fitness", "Łukasz Popardowski", "22031", top=0.08, mirror=True),
    "steps": Photo("OJRAM6WIRV", "fitness-runner", "Direct Media", "directmedia", top=0.26, width=0.7),
    "pushup": Photo("JULNNLCZ8X", "push-ups", "Direct Media", "directmedia", top=0.04),
    "jump": Photo("Q0RDNV0WUK", "valley-cliff", "Joshua Earle", "306", top=0.05, width=0.8),
    "ring": Photo("7683881689", "kickboxing-fighting", "Skitter Photo", "402", top=0.2),
    "handstand": Photo("93SV2CNFGG", "man-handstand", "Spencer Selover", "spencerselover", top=0.05, width=0.88, mirror=True),
}


def tone_curve(histogram: list[int], brightest: int) -> list[int]:
    """Caps the highlights and evens out the brightness, so all photos look equally bright on small tiles."""

    def curve(gamma: float) -> list[int]:
        return [round((value / 255) ** gamma * brightest) for value in range(256)]

    def mean(gamma: float) -> float:
        return sum(count * value for count, value in zip(histogram, curve(gamma))) / sum(histogram)

    low, high = 0.45, 2.4
    for _ in range(20):
        middle = (low + high) / 2
        low, high = (middle, high) if mean(middle) > MEAN else (low, middle)
    return curve(low)


def encode(key: str, picture: Image.Image) -> bytes:
    for quality in range(88, 39, -4):
        buffer = io.BytesIO()
        picture.save(buffer, "JPEG", quality=quality, optimize=True, progressive=True)
        if buffer.tell() <= MAX_BYTES:
            print(f"{key}: quality {quality}", file=sys.stderr)
            return buffer.getvalue()

    raise SystemExit(f"{key} does not fit in {MAX_BYTES // 1000} KB")


def prepare(key: str, photo: Photo, source: Path) -> bytes:
    with Image.open(source) as raw:
        picture = ImageOps.grayscale(ImageOps.exif_transpose(raw))

    if photo.mirror:
        picture = ImageOps.mirror(picture)

    width = photo.width * picture.width
    height = width * SIZE[1] / SIZE[0]
    left, top = photo.left * picture.width, photo.top * picture.height
    if left + width > picture.width + 1 or top + height > picture.height + 1:
        raise SystemExit(f"{key}: the crop leaves the picture")

    picture = picture.resize(SIZE, Image.Resampling.LANCZOS, box=(left, top, min(left + width, picture.width), min(top + height, picture.height)))
    if photo.blur:
        picture = picture.filter(ImageFilter.GaussianBlur(photo.blur))

    brightest = BRIGHTEST
    while True:
        data = encode(key, picture.point(tone_curve(picture.histogram(), brightest)))
        encoded = Image.open(io.BytesIO(data)).getextrema()[1]
        if encoded <= BRIGHTEST_ENCODED:
            print(f"{key}: {len(data) / 1000:.0f} KB, brightest {encoded:#x}", file=sys.stderr)
            return data
        brightest -= 2


def main() -> None:
    if len(sys.argv) not in (2, 3):
        raise SystemExit(__doc__)

    sys.stdout.reconfigure(encoding="utf-8")
    output = Path(sys.argv[2]) if len(sys.argv) == 3 else OUTPUT
    output.mkdir(parents=True, exist_ok=True)
    for key, photo in PHOTOS.items():
        data = prepare(key, photo, next(Path(sys.argv[1]).glob(f"StockSnap?{photo.id}.jpg")))
        (output / f"{key}.jpg").write_bytes(data)
        page = f"https://stocksnap.io/photo/{photo.slug}-{photo.id}"
        author = f"[{photo.author}](https://stocksnap.io/author/{photo.author_page})"
        print(f"| `src/ShowUp/Assets/Photos/{key}.jpg` | {author} | {page} | `{hashlib.sha256(data).hexdigest()}` |")


if __name__ == "__main__":
    main()
