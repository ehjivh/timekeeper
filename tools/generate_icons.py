#!/usr/bin/env python3
"""Generate Windows MSIX/ICO and macOS iconset assets for TimeKeeper.

Requires only the Python standard library and Pillow (pip install pillow).
Draws an antialiased stopwatch emblem inspired by web/favicon.svg so no
binary icon files need to be committed to the repository.
"""

from __future__ import annotations

import argparse
from pathlib import Path
from PIL import Image, ImageDraw


def _render_emblem(size: int, padding_ratio: float = 0.08, draw_background: bool = True) -> Image.Image:
    """Render a supersampled rounded-badge stopwatch icon at the given square size."""
    scale = 4
    canvas_size = size * scale
    img = Image.new("RGBA", (canvas_size, canvas_size), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)

    pad = canvas_size * padding_ratio
    inner = canvas_size - pad * 2.0

    if draw_background:
        bg_radius = inner * 0.22
        draw.rounded_rectangle(
            [pad, pad, pad + inner, pad + inner],
            radius=bg_radius,
            fill=(18, 18, 18, 255),
        )

    # Stopwatch geometry inside the padded area
    cx = canvas_size / 2.0
    cy = pad + inner * 0.56
    outer_r = inner * 0.34
    ring_w = max(2.0, inner * 0.075)
    white = (255, 255, 255, 255)

    # Top crown stem and button
    stem_w = inner * 0.09
    stem_top = cy - outer_r - inner * 0.11
    draw.rectangle(
        [cx - stem_w / 2, stem_top, cx + stem_w / 2, cy - outer_r + ring_w * 0.4],
        fill=white,
    )
    btn_w = inner * 0.20
    btn_h = inner * 0.065
    draw.rounded_rectangle(
        [cx - btn_w / 2, stem_top - btn_h * 0.75, cx + btn_w / 2, stem_top + btn_h * 0.35],
        radius=btn_h * 0.4,
        fill=white,
    )

    # Side pusher button (upper-right 45 degrees)
    pusher_cx = cx + outer_r * 0.78
    pusher_cy = cy - outer_r * 0.78
    pusher_r = inner * 0.055
    draw.line(
        [(cx + outer_r * 0.56, cy - outer_r * 0.56), (pusher_cx, pusher_cy)],
        fill=white,
        width=int(max(2, inner * 0.06)),
    )
    draw.ellipse(
        [pusher_cx - pusher_r, pusher_cy - pusher_r, pusher_cx + pusher_r, pusher_cy + pusher_r],
        fill=white,
    )

    # Main outer ring
    draw.ellipse(
        [cx - outer_r, cy - outer_r, cx + outer_r, cy + outer_r],
        outline=white,
        width=int(ring_w),
    )

    # Clock hand pointing straight up (12 o'clock)
    hand_len = outer_r * 0.58
    hand_w = max(2, int(inner * 0.065))
    draw.line([(cx, cy), (cx, cy - hand_len)], fill=white, width=hand_w)

    # Center pivot cap
    hub_r = inner * 0.052
    draw.ellipse([cx - hub_r, cy - hub_r, cx + hub_r, cy + hub_r], fill=white)

    return img.resize((size, size), Image.Resampling.LANCZOS)


def _render_wide_tile(width: int, height: int) -> Image.Image:
    """Render a centered stopwatch emblem on a solid dark background for wide tiles/splash."""
    img = Image.new("RGBA", (width, height), (0, 0, 0, 255))
    emblem_size = int(min(width, height) * 0.62)
    emblem = _render_emblem(emblem_size, padding_ratio=0.04, draw_background=False)
    offset_x = (width - emblem_size) // 2
    offset_y = (height - emblem_size) // 2
    img.alpha_composite(emblem, (offset_x, offset_y))
    return img


def generate_windows_assets(output_dir: Path) -> None:
    output_dir.mkdir(parents=True, exist_ok=True)

    square_targets = {
        "StoreLogo.png": 50,
        "StoreLogo.scale-200.png": 100,
        "Square44x44Logo.png": 44,
        "Square44x44Logo.scale-200.png": 88,
        "Square44x44Logo.targetsize-24_altform-unplated.png": 24,
        "Square44x44Logo.targetsize-48_altform-unplated.png": 48,
        "Square150x150Logo.png": 150,
        "Square150x150Logo.scale-200.png": 300,
    }
    for filename, px in square_targets.items():
        icon = _render_emblem(px, padding_ratio=0.06, draw_background=True)
        icon.save(output_dir / filename, format="PNG")

    wide_targets = {
        "Wide310x150Logo.png": (310, 150),
        "Wide310x150Logo.scale-200.png": (620, 300),
        "SplashScreen.png": (620, 300),
        "SplashScreen.scale-200.png": (1240, 600),
    }
    for filename, (w, h) in wide_targets.items():
        tile = _render_wide_tile(w, h)
        tile.save(output_dir / filename, format="PNG")

    # Multi-resolution Windows ICO
    ico_sizes = [16, 24, 32, 48, 64, 128, 256]
    base_ico = _render_emblem(256, padding_ratio=0.04, draw_background=True)
    base_ico.save(
        output_dir / "app.ico",
        format="ICO",
        sizes=[(s, s) for s in ico_sizes],
    )


def generate_macos_iconset(output_dir: Path) -> None:
    iconset_dir = output_dir / "TimeKeeper.iconset"
    iconset_dir.mkdir(parents=True, exist_ok=True)

    # Apple Dock guideline: ~10% transparent outer margin around the rounded badge.
    entries = {
        "icon_16x16.png": 16,
        "icon_16x16@2x.png": 32,
        "icon_32x32.png": 32,
        "icon_32x32@2x.png": 64,
        "icon_128x128.png": 128,
        "icon_128x128@2x.png": 256,
        "icon_256x256.png": 256,
        "icon_256x256@2x.png": 512,
        "icon_512x512.png": 512,
        "icon_512x512@2x.png": 1024,
    }
    for filename, px in entries.items():
        icon = _render_emblem(px, padding_ratio=0.10, draw_background=True)
        icon.save(iconset_dir / filename, format="PNG")


def main() -> None:
    parser = argparse.ArgumentParser(description="Generate icons for TimeKeeper")
    parser.add_argument(
        "--target",
        choices=("windows", "macos", "all"),
        required=True,
        help="Target platform icon set to generate",
    )
    parser.add_argument(
        "--output",
        type=Path,
        required=True,
        help="Output directory",
    )
    args = parser.parse_args()

    if args.target in ("windows", "all"):
        generate_windows_assets(args.output)
    if args.target in ("macos", "all"):
        generate_macos_iconset(args.output)


if __name__ == "__main__":
    main()
