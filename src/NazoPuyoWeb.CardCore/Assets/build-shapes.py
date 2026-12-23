"""Rasterize all 16 connection combinations of the Studio PuyoShape outline.
Pillow build-time only. The exact cubic segments mirror PuyoShape.razor.
"""
import gzip, pathlib, struct
from PIL import Image,ImageDraw

here=pathlib.Path(__file__).parent
raw=bytearray()
size=128
for mask in range(16):
    up,right,down,left=(bool(mask&(1<<i)) for i in range(4))
    points=[(20,20)]
    def line(x,y): points.append((x,y))
    def curve(x1,y1,x2,y2,x3,y3):
        x0,y0=points[-1]
        for i in range(1,33):
            t=i/32;u=1-t
            points.append((u**3*x0+3*u*u*t*x1+3*u*t*t*x2+t**3*x3,
                           u**3*y0+3*u*u*t*y1+3*u*t*t*y2+t**3*y3))
    if up: curve(30,10,32,5,32,0); line(68,0); curve(68,5,70,10,80,20)
    else: curve(36,4,64,4,80,20)
    if right: curve(90,30,95,32,100,32); line(100,68);curve(95,68,90,70,80,80)
    else: curve(96,36,96,64,80,80)
    if down: curve(70,90,68,95,68,100);line(32,100);curve(32,95,30,90,20,80)
    else: curve(64,96,36,96,20,80)
    if left: curve(10,70,5,68,0,68);line(0,32);curve(5,32,10,30,20,20)
    else: curve(4,64,4,36,20,20)
    im=Image.new('L',(size*4,size*4))
    ImageDraw.Draw(im).polygon([(x*size*4/100,y*size*4/100) for x,y in points],fill=255)
    raw.extend(im.resize((size,size),Image.Resampling.LANCZOS).tobytes())
(here/'CardShapes.gz').write_bytes(gzip.compress(raw,mtime=0))
