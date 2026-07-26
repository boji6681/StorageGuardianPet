"""Validate the complete desktop-pet action library and build a contact sheet."""

from __future__ import annotations

import argparse
from pathlib import Path

from PIL import Image, ImageDraw


STATES = ("idle", "reading", "writing", "shy", "content", "angry")


def validate(root: Path, preview_path: Path | None) -> None:
    theme_directories = sorted(path for path in root.iterdir() if path.is_dir())
    if len(theme_directories) != 10:
        raise RuntimeError(f"Expected 10 themes, found {len(theme_directories)}.")

    preview_cell = 132
    label_height = 24
    preview = Image.new(
        "RGB",
        (preview_cell * len(STATES), (preview_cell + label_height) * len(theme_directories)),
        "white",
    )
    draw = ImageDraw.Draw(preview)

    validated = 0
    for row, theme_directory in enumerate(theme_directories):
        theme_id = theme_directory.name
        for column, state in enumerate(STATES):
            path = theme_directory / f"pet-{theme_id}-{state}.png"
            if not path.is_file():
                raise RuntimeError(f"Missing action frame: {path}")

            with Image.open(path).convert("RGBA") as frame:
                if frame.size != (384, 384):
                    raise RuntimeError(f"Unexpected frame size {frame.size}: {path}")

                alpha = frame.getchannel("A")
                bounds = alpha.getbbox()
                if bounds is None:
                    raise RuntimeError(f"Empty action frame: {path}")
                if any(
                    alpha.getpixel(point) != 0
                    for point in ((0, 0), (383, 0), (0, 383), (383, 383))
                ):
                    raise RuntimeError(f"Non-transparent canvas corner: {path}")

                # The normalized library keeps the paws near one shared baseline.
                if bounds[3] < 360 or bounds[3] > 376:
                    raise RuntimeError(f"Unexpected foot baseline {bounds[3]}: {path}")

                thumbnail = frame.copy()
                thumbnail.thumbnail((preview_cell - 8, preview_cell - 8), Image.Resampling.LANCZOS)
                x = column * preview_cell + (preview_cell - thumbnail.width) // 2
                y = row * (preview_cell + label_height) + (preview_cell - thumbnail.height) // 2
                preview.paste(thumbnail, (x, y), thumbnail)
                validated += 1

        label_y = row * (preview_cell + label_height) + preview_cell + 4
        draw.text((6, label_y), theme_id, fill="#24324a")

    if preview_path is not None:
        preview_path.parent.mkdir(parents=True, exist_ok=True)
        preview.save(preview_path, optimize=True)

    print(f"Validated {validated} frames across {len(theme_directories)} themes.")


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("root", type=Path)
    parser.add_argument("--preview", type=Path)
    arguments = parser.parse_args()
    validate(arguments.root, arguments.preview)


if __name__ == "__main__":
    main()
