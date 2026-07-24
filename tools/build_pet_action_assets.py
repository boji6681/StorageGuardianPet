"""Build normalized desktop-pet action frames from a 3x2 alpha sprite sheet.

The sheet order is fixed so the runtime can use the same state names for every
theme: idle, reading, writing, shy, content, angry.  Each output keeps a full
transparent canvas and a shared foot baseline; this prevents visible jumping
when the state image changes.
"""

from __future__ import annotations

import argparse
from pathlib import Path

from PIL import Image


STATES = ("idle", "reading", "writing", "shy", "content", "angry")


def normalize_cell(
    cell: Image.Image,
    size: int = 384,
    clear_left_edge: bool = False,
    clear_top_edge: bool = False,
) -> Image.Image:
    """Trim an action cell and place it on a stable transparent canvas."""
    # Image models can let a neighbouring pose cross a cell boundary by a few
    # pixels.  Clear a small gutter before measuring the sprite so those loose
    # fragments never become part of the runtime frame.
    edge_clear = 24
    clean_cell = cell.copy()
    if clear_top_edge:
        clean_cell.paste((0, 0, 0, 0), (0, 0, clean_cell.width, edge_clear))
    if clear_left_edge:
        clean_cell.paste((0, 0, 0, 0), (0, 0, edge_clear, clean_cell.height))

    alpha = clean_cell.getchannel("A")
    bounds = alpha.getbbox()
    if bounds is None:
        raise RuntimeError("The sprite cell does not contain visible pixels.")

    sprite = clean_cell.crop(bounds)
    horizontal_padding = 14
    top_padding = 10
    bottom_padding = 10
    available_width = size - horizontal_padding * 2
    available_height = size - top_padding - bottom_padding
    scale = min(
        available_width / sprite.width,
        available_height / sprite.height,
    )
    target_size = (
        max(1, round(sprite.width * scale)),
        max(1, round(sprite.height * scale)),
    )
    sprite = sprite.resize(target_size, Image.Resampling.LANCZOS)

    canvas = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    x = (size - sprite.width) // 2
    # All paws share the same baseline to avoid a jump between action states.
    y = size - bottom_padding - sprite.height
    canvas.alpha_composite(sprite, (x, y))
    return canvas


def build(source: Path, output_directory: Path, theme_id: str) -> None:
    output_directory.mkdir(parents=True, exist_ok=True)
    with Image.open(source).convert("RGBA") as sheet:
        if sheet.width % 3 != 0 or sheet.height % 2 != 0:
            raise RuntimeError(
                f"Expected a 3x2 sheet, got {sheet.width}x{sheet.height}."
            )

        cell_width = sheet.width // 3
        cell_height = sheet.height // 2
        for index, state in enumerate(STATES):
            column = index % 3
            row = index // 3
            cell = sheet.crop(
                (
                    column * cell_width,
                    row * cell_height,
                    (column + 1) * cell_width,
                    (row + 1) * cell_height,
                )
            )
            frame = normalize_cell(
                cell,
                clear_left_edge=column > 0,
                clear_top_edge=row > 0,
            )
            destination = output_directory / f"pet-{theme_id}-{state}.png"
            frame.save(destination, optimize=True)

            alpha = frame.getchannel("A")
            if alpha.getbbox() is None:
                raise RuntimeError(f"Generated an empty frame: {destination}")
            if any(
                alpha.getpixel(point) != 0
                for point in ((0, 0), (383, 0), (0, 383), (383, 383))
            ):
                raise RuntimeError(
                    f"Frame has non-transparent canvas corners: {destination}"
                )


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("source", type=Path)
    parser.add_argument("output_directory", type=Path)
    parser.add_argument("--theme-id", default="cherry-cloud")
    arguments = parser.parse_args()
    build(arguments.source, arguments.output_directory, arguments.theme_id)


if __name__ == "__main__":
    main()
