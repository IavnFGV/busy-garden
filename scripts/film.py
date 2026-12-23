"""Makes docs/images/garden-light.gif and garden-dark.gif for README. Needs Pillow and a built gallery."""
import os, pathlib, subprocess, tempfile
from PIL import Image

SHARE = max(1, (os.cpu_count() or 2) // 2 + 1)
root = pathlib.Path(__file__).resolve().parent.parent
gallery = root / 'gallery/BusyGarden.Gallery/bin/Release/net10.0-windows/BusyGarden.Gallery.exe'
with tempfile.TemporaryDirectory() as folder:
    parts = [subprocess.Popen([gallery, '--film', folder, str(i), str(SHARE)]) for i in range(SHARE)]
    assert [part.wait(100) for part in parts] == [0] * SHARE, 'the gallery has failed'
    for theme in ('light', 'dark'):
        frames = [Image.open(file).convert('RGB') for file in sorted(pathlib.Path(folder, theme).glob('*.png'))]
        # One palette for all the frames: with their own ones the still parts would flicker.
        some = frames[::12]
        sheet = Image.new('RGB', (some[0].width, some[0].height * len(some)))
        for i, frame in enumerate(some):
            sheet.paste(frame, (0, i * frame.height))
        palette = sheet.quantize(128, method=Image.Quantize.MEDIANCUT)
        frames = [frame.quantize(palette=palette, dither=Image.Dither.NONE) for frame in frames]
        file = root / f'docs/images/garden-{theme}.gif'
        frames[0].save(file, save_all=True, append_images=frames[1:], duration=50, loop=0, optimize=False)
        print(file.name, len(frames), 'frames', file.stat().st_size // 1024, 'KB')
