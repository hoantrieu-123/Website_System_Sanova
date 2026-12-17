"""Generate equally sized SANOVA bottle icons from the original icon_final photos.

Run from any directory: python scripts/generate_product_icons.py
Requires Pillow. Originals are read only. The 8 existing product/resource names
are preserved in React, ASP.NET MVC and Android (48dp at all five densities).
"""

import hashlib
import io
import json
from functools import reduce
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw

ROOT = Path(__file__).resolve().parents[1]
SOURCES = {
    "GENTLEMAN": "gentleman.png",
    "LAVENDER": "lavender.jpg",
    "LEMONGRASS": "lemongrass.jpg",
    "MELON": "melon.jpg",
    "MOTION": "motion.png",
    "OCEAN": "ocean.jpg",
    "PEACH": "peach.jpg",
    "VANI": "vanila.jpg",
}
ANDROID_SIZES = {"mdpi": 48, "hdpi": 72, "xhdpi": 96, "xxhdpi": 144, "xxxhdpi": 192}
WEB_SIZE = 192
CONTENT_HEIGHT = 0.88


def bottle_bounds(image):
    """Use colored bottle pixels; neutral white margins/shadows do not set scale.

    All supplied bottles have colored caps and bases. Channel spread separates
    those pixels from the gray ground shadow, including Lavender's large margin.
    The entire photo is resampled afterwards so the original shadow is retained.
    """
    channels = image.split()
    spread = ImageChops.subtract(
        reduce(ImageChops.lighter, channels), reduce(ImageChops.darker, channels)
    )
    bounds = spread.point(lambda value: 255 if value > 30 else 0).getbbox()
    if bounds is None:
        raise ValueError("Cannot identify a colored bottle in the source image")
    left, top, right, bottom = bounds
    if right - left < image.width * 0.1 or bottom - top < image.height * 0.4:
        raise ValueError(f"Unexpected bottle bounds: {bounds}")
    return bounds


def normalize(image, bounds, size):
    left, top, right, bottom = bounds
    scale = size * CONTENT_HEIGHT / (bottom - top)
    resized = image.resize(
        (round(image.width * scale), round(image.height * scale)), Image.Resampling.LANCZOS
    )
    # Use the actual rounded resize ratios to keep the body centered to one pixel.
    scale_x, scale_y = resized.width / image.width, resized.height / image.height
    offset = (
        round(size / 2 - (left + right) / 2 * scale_x),
        round(size / 2 - (top + bottom) / 2 * scale_y),
    )
    canvas = Image.new("RGB", (size, size), "white")
    canvas.paste(resized, offset)
    return canvas


def webp_bytes(image):
    buffer = io.BytesIO()
    image.save(buffer, "WEBP", lossless=True, method=6)
    return buffer.getvalue()


def main():
    # Validate every input before replacing any existing resource.
    inputs = {}
    for code, filename in SOURCES.items():
        source = ROOT / "icon_final" / filename
        with Image.open(source) as original:
            image = original.convert("RGB")
        inputs[code] = (source, image, bottle_bounds(image))

    review_dir = ROOT / "previews" / "icon-review" / "normalized"
    review_dir.mkdir(parents=True, exist_ok=True)
    contact = Image.new("RGB", (8 * WEB_SIZE, WEB_SIZE + 48), "white")
    drawing = ImageDraw.Draw(contact)
    manifest = []
    total_files = 0
    for index, (code, (source, image, bounds)) in enumerate(inputs.items()):
        web_image = normalize(image, bounds, WEB_SIZE)
        encoded = webp_bytes(web_image)
        destinations = [
            ROOT / "web/public/img/products" / f"{code}.webp",
            ROOT / "backend/src/Sanova.Web/wwwroot/img/products" / f"{code}.webp",
        ]
        for destination in destinations:
            destination.parent.mkdir(parents=True, exist_ok=True)
            destination.write_bytes(encoded)
            total_files += 1
        for density, size in ANDROID_SIZES.items():
            destination = ROOT / "android/app/src/main/res" / f"drawable-{density}" / f"ic_box_{code.lower()}.webp"
            destination.parent.mkdir(parents=True, exist_ok=True)
            destination.write_bytes(webp_bytes(normalize(image, bounds, size)))
            total_files += 1
        contact.paste(web_image, (index * WEB_SIZE, 20))
        drawing.text((index * WEB_SIZE + 15, WEB_SIZE + 28), code, fill="#173542")
        manifest.append({
            "code": code,
            "source": source.relative_to(ROOT).as_posix(),
            "sourceSha256": hashlib.sha256(source.read_bytes()).hexdigest(),
            "bottleBounds": list(bounds),
            "bodyHeightFraction": CONTENT_HEIGHT,
            "webCanvas": [WEB_SIZE, WEB_SIZE],
            "webSha256": hashlib.sha256(encoded).hexdigest(),
            "androidCanvas": {key: [value, value] for key, value in ANDROID_SIZES.items()},
        })
    # Guides are only on the review sheet, never on the product assets.
    for y in (round(WEB_SIZE * (1 - CONTENT_HEIGHT) / 2) + 20,
              round(WEB_SIZE * (1 + CONTENT_HEIGHT) / 2) + 20):
        drawing.line((0, y, contact.width, y), fill="#cfe7e5")
    contact.save(review_dir / "bottles-aligned.png")
    (review_dir / "manifest.json").write_text(
        json.dumps(manifest, ensure_ascii=False, indent=2) + "\n", encoding="utf-8"
    )
    print(f"Generated {total_files} icons: 8 products x (2 web locations + 5 Android densities).")
    print("Bottle height: 88% of each square canvas; proportions, source photos and shadows preserved.")


if __name__ == "__main__":
    main()
