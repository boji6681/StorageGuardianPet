from pathlib import Path

from PIL import Image, ImageDraw


PROJECT = Path(__file__).resolve().parents[1]
THEMES = PROJECT / "StorageGuardianPet.App" / "Resources" / "Themes"


def fit_transparent(source: Path, output: Path, size: int = 384, padding: int = 18) -> None:
    """Crop transparent borders and place the mascot on a consistent square canvas."""
    with Image.open(source).convert("RGBA") as image:
        alpha = image.getchannel("A")
        bounds = alpha.getbbox()
        if bounds is None:
            raise RuntimeError(f"No visible mascot pixels in {source}")

        cropped = image.crop(bounds)
        available = size - padding * 2
        scale = min(available / cropped.width, available / cropped.height)
        target = (
            max(1, round(cropped.width * scale)),
            max(1, round(cropped.height * scale)),
        )
        resized = cropped.resize(target, Image.Resampling.LANCZOS)
        canvas = Image.new("RGBA", (size, size), (0, 0, 0, 0))
        position = ((size - target[0]) // 2, (size - target[1]) // 2)
        canvas.alpha_composite(resized, position)
        canvas.save(output, optimize=True)


def create_brand_icon(source: Path, png_output: Path, ico_output: Path) -> None:
    """Create transparent PNG/ICO branding from the cherry-cloud mascot."""
    size = 512
    canvas = Image.new("RGBA", (size, size), (0, 0, 0, 0))

    with Image.open(source).convert("RGBA") as mascot:
        bounds = mascot.getchannel("A").getbbox()
        if bounds is None:
            raise RuntimeError(f"No visible mascot pixels in {source}")
        mascot = mascot.crop(bounds)
        # Pillow.thumbnail() does not enlarge small source artwork. Explicitly
        # resize so the cat fills the ICO canvas and remains legible at 16 px.
        available = size - 8
        scale = min(available / mascot.width, available / mascot.height)
        mascot = mascot.resize(
            (round(mascot.width * scale), round(mascot.height * scale)),
            Image.Resampling.LANCZOS,
        )
        position = ((size - mascot.width) // 2, (size - mascot.height) // 2)
        canvas.alpha_composite(mascot, position)

    canvas.save(png_output, optimize=True)
    canvas.save(
        ico_output,
        format="ICO",
        sizes=[(16, 16), (20, 20), (24, 24), (32, 32), (40, 40), (48, 48), (64, 64), (128, 128), (256, 256)],
    )


def create_tray_icon(source: Path, png_output: Path, ico_output: Path) -> None:
    """Create a close-up icon so the mascot face stays legible in the Windows tray."""
    size = 512
    canvas = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    with Image.open(source).convert("RGBA") as mascot:
        # The source is a normalized 384 px mascot. Crop the head and chest
        # instead of shrinking the complete body into the tiny tray slot.
        close_up = mascot.crop((35, 0, 280, 245))
        close_up = close_up.resize((504, 504), Image.Resampling.LANCZOS)
        canvas.alpha_composite(close_up, (4, 4))

    canvas.save(png_output, optimize=True)
    canvas.save(
        ico_output,
        format="ICO",
        sizes=[(16, 16), (20, 20), (24, 24), (32, 32), (40, 40), (48, 48), (64, 64), (128, 128), (256, 256)],
    )


def create_preview(files: list[Path], output: Path) -> None:
    tile = 220
    columns = 5
    rows = 2
    preview = Image.new("RGB", (columns * tile, rows * tile), (238, 246, 255))
    draw = ImageDraw.Draw(preview)
    for index, source in enumerate(files):
        with Image.open(source).convert("RGBA") as image:
            image.thumbnail((190, 190), Image.Resampling.LANCZOS)
            x = (index % columns) * tile + (tile - image.width) // 2
            y = (index // columns) * tile + 8
            preview.paste(image, (x, y), image)
        draw.text(((index % columns) * tile + 8, (index // columns + 1) * tile - 24), source.stem, fill=(31, 58, 91))
    preview.save(output, optimize=True)


def main() -> None:
    pet_files = sorted(THEMES.glob("pet-*.png"))
    if len(pet_files) != 10:
        raise RuntimeError(f"Expected 10 theme mascots, found {len(pet_files)}")

    for pet_file in pet_files:
        temporary = pet_file.with_suffix(".processed.png")
        fit_transparent(pet_file, temporary)
        temporary.replace(pet_file)

    cherry = THEMES / "pet-cherry-cloud.png"
    create_brand_icon(
        cherry,
        THEMES / "brand-app-icon.png",
        THEMES.parent / "StorageGuardianPet.ico",
    )
    create_tray_icon(
        cherry,
        THEMES / "tray-app-icon.png",
        THEMES.parent / "StorageGuardianPetTray.ico",
    )
    create_preview(pet_files, THEMES / "theme-mascots-preview.png")


if __name__ == "__main__":
    main()
