"""Build review-only assets. Does not write to web/, android/, or icon_final/."""
import base64
import io
import json
from pathlib import Path

from PIL import Image

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
PRODUCTS = [
    ("GENTLEMAN", "Gentleman", "gentleman.png", 64, "T001"),
    ("LAVENDER", "Lavender", "lavender.jpg", 72, "T003"),
    ("LEMONGRASS", "Lemongrass", "lemongrass.jpg", 88, "T005"),
    ("MELON", "Melon", "melon.jpg", 56, "T008"),
    ("MOTION", "Motion", "motion.png", 48, "T011"),
    ("OCEAN", "Ocean", "ocean.jpg", 80, "T014"),
    ("PEACH", "Peach", "peach.jpg", 64, "T018"),
    ("VANI", "Vani", "vanila.jpg", 48, "T022"),
]


def data_image(path, jpeg=False):
    image = Image.open(path)
    if jpeg:
        image = image.convert("RGB")
        image.thumbnail((240, 240), Image.Resampling.LANCZOS)
        buffer = io.BytesIO()
        image.save(buffer, format="JPEG", quality=92, optimize=True)
        return "data:image/jpeg;base64," + base64.b64encode(buffer.getvalue()).decode()
    return "data:image/webp;base64," + base64.b64encode(path.read_bytes()).decode()


rows = []
for code, name, filename, boxes, shelf in PRODUCTS:
    rows.append({
        "code": code, "name": name, "boxes": boxes, "shelf": shelf,
        "newImage": data_image(ROOT / "icon_final" / filename, jpeg=True),
        "oldWeb": data_image(ROOT / "web/public/img/products" / f"{code}.webp"),
        "oldAndroid": data_image(ROOT / "android/app/src/main/res/drawable-xxxhdpi" / f"ic_box_{code.lower()}.webp"),
    })

template = (HERE / "sanova-icon-demo.template.html").read_text(encoding="utf-8")
fragment = template.replace("__ICON_DATA__", json.dumps(rows, ensure_ascii=False))
assert len(fragment.encode("utf-8")) < 1_000_000
assert sum(p[3] for p in PRODUCTS) == 520
assert len(rows) == 8
target = HERE / "sanova-icon-demo.html"
target.write_text(fragment, encoding="utf-8")
print(f"Preview ready: {len(fragment.encode('utf-8')):,} bytes; 8 products; web + Android; old + new.")
