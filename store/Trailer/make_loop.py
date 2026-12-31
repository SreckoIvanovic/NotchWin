"""Turns the pictures of the short tour into the animation at the top of the README, and into the same in 16:9 for my profile.

    dotnet run -c Release --project store/Trailer -- loop store/out/loop
    python store/Trailer/make_loop.py store/out/loop docs/notchwin.webp

    dotnet run -c Release --project store/Trailer -- loop store/out/loop-wide wide
    python store/Trailer/make_loop.py store/out/loop-wide docs/notchwin-wide.webp

Needs Pillow, because Windows itself can't write animated WebP files.
"""
import sys
from pathlib import Path

from PIL import Image

pictures, target = Path(sys.argv[1]), Path(sys.argv[2])
first, *rest = [Image.open(p).convert("RGB") for p in sorted(pictures.glob("*.png"))]
# 33, 33 and 34 ms: thirty pictures take exactly a second
durations = [34 if i % 3 == 2 else 33 for i in range(len(rest) + 1)]
first.save(target, save_all=True, append_images=rest, duration=durations, loop=0, quality=82, method=4)
print(f"{target}: {len(rest) + 1} pictures, {target.stat().st_size / 1e6:.1f} MB")
