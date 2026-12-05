#!/usr/bin/env python
"""Build state-coloured tray icons from the approved app icon (white bird on brand green):
only the background colour changes, the bird form is untouched."""
from PIL import Image
SRC = 'gozar-brand-assets-v1/png/app-icon-en-{}.png'
SIZES = [16, 20, 24, 32, 40, 48, 64, 128, 256]
STATES = {  # file -> background colour
    'NotifyIcon1.ico': (0x6B, 0x72, 0x80),  # disconnected: grey
    'NotifyIcon2.ico': (0x00, 0x63, 0x4B),  # System Proxy connected: brand green
    'NotifyIcon3.ico': (0x6B, 0x72, 0x80),  # upstream "unchanged": grey
    'NotifyIcon4.ico': (0x15, 0x65, 0xC0),  # TUN connected: blue
}
def recolour(im, bg):
    im = im.convert('RGBA')
    px = im.load()
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, a = px[x, y]
            t = r / 255.0  # brand green has R=0, the white bird R=255; edges blend
            px[x, y] = tuple(round(t * 255 + (1 - t) * c) for c in bg) + (a,)
    return im
import sys
out = sys.argv[1]
for name, bg in STATES.items():
    frames = [recolour(Image.open(SRC.format(s)), bg) for s in SIZES]
    frames[-1].save(f'{out}/{name}', format='ICO', sizes=[(s, s) for s in SIZES], append_images=frames[:-1])
    print('wrote', name)
