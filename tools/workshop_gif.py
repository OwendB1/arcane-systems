"""Compose an Arcane Systems Workshop preview GIF from in-game footage.

Matches Arcane Power's src/thumb.gif: a 480x270 near-black band, a cream
ExtraBold title centred on top and the footage inset at (40, 38) as 400x227.
The palette and frame rate step down until the file is under Steam's 1 MB.

    python3 tools/workshop_gif.py CLIP.mp4 "ARCANE THRUSTERS" ArcaneThrusters/src/thumb.gif \
        --start 3.0 --seconds 9.2 [--crop W:H:X:Y]
"""
import argparse
import subprocess
import sys
import tempfile
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

SANS = '/usr/share/fonts/nerd-fonts/Overpass/OverpassNerdFont-ExtraBold.otf'
SIZE = (480, 270)
INSET = (40, 38, 400, 227)
BAND = (14, 16, 18)
TITLE = (254, 249, 225)
LIMIT = 1_000_000


def band(title):
    im = Image.new('RGB', SIZE, BAND)
    draw = ImageDraw.Draw(im)
    font = ImageFont.truetype(SANS, 26)
    left, top, right, bottom = draw.textbbox((0, 0), title, font=font)
    draw.text(((SIZE[0] - (right - left)) // 2 - left, 6 - top), title, font=font, fill=TITLE)
    return im


def frames(clip, start, seconds, fps, crop):
    x, y, w, h = INSET
    scale = (crop + ',' if crop else '') + 'scale=%d:%d:force_original_aspect_ratio=increase:flags=lanczos,crop=%d:%d' % (w, h, w, h)
    out = Path(tempfile.mkdtemp(prefix='workshop-gif-'))
    subprocess.run(['ffmpeg', '-v', 'error', '-ss', str(start), '-t', str(seconds), '-i', str(clip),
                    '-vf', 'fps=%g,%s' % (fps, scale),
                    str(out / '%04d.png')], check=True)
    return sorted(out.glob('*.png'))


def compose(clip, title, target, start, seconds, crop):
    base = band(title)
    for fps, colours in ((12.5, 256), (12.5, 192), (10, 192), (10, 128), (8, 128), (8, 96)):
        shots = frames(clip, start, seconds, fps, crop)
        if not shots: sys.exit('no frames decoded from %s' % clip)
        composed = []
        for shot in shots:
            frame = base.copy()
            frame.paste(Image.open(shot).convert('RGB'), INSET[:2])
            composed.append(frame)
        # One shared palette keeps the band and title stable between frames.
        palette = composed[len(composed) // 2].quantize(colours, method=Image.Quantize.MEDIANCUT)
        indexed = [f.quantize(palette=palette, dither=Image.Dither.FLOYDSTEINBERG) for f in composed]
        indexed[0].save(target, save_all=True, append_images=indexed[1:], duration=round(1000 / fps),
                        loop=0, optimize=True, disposal=1)
        size = Path(target).stat().st_size
        print('%s: %d frames at %g fps, %d colours, %d bytes' % (target, len(indexed), fps, colours, size))
        if size < LIMIT: return
    sys.exit('could not fit %s under 1 MB; shorten --seconds' % target)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument('clip')
    parser.add_argument('title')
    parser.add_argument('target')
    parser.add_argument('--start', type=float, default=0)
    parser.add_argument('--seconds', type=float, default=9.2)
    parser.add_argument('--crop', help='ffmpeg crop W:H:X:Y applied before scaling')
    args = parser.parse_args()
    compose(args.clip, args.title, args.target, args.start, args.seconds,
            'crop=' + args.crop if args.crop else None)
