"""Build the fixed Japanese label bitmap atlas from Noto Sans CJK JP Bold.
Usage: python build-glyphs.py /path/to/NotoSansCJK-Bold.ttc
Pillow is a build-time dependency only; the server has none.
"""
import gzip, io, pathlib, re, struct, sys
from PIL import Image, ImageDraw, ImageFont

here=pathlib.Path(__file__).resolve().parent
models=here.parent.parent/'NazoPuyoWeb.Pages'/'Models'
# Include all literal Japanese characters in shared presentation helpers,
# all printable ASCII and the few card-only labels/symbols.
text="謎ぷよ Studio クリア条件 操作列 次の手 連結数 盤面 水中 通常 大回転 クロス回転 待ち おじゃま投入 壁 鉄 固 他 手 操作 続き 全操作 プレイする ＋（）：・→×"
for filename in ('GoalPresentation.cs','RulePresentation.cs','PuzzleSpec.cs'):
    text+=(models/filename).read_text(encoding='utf-8')
text+=(here.parent/"CardRenderer.cs").read_text(encoding="utf-8")
chars=sorted(set(chr(x) for x in range(32,127))|
             {c for c in text if ord(c)>127 and not c.isspace()})
font=ImageFont.truetype(sys.argv[1],size=56,index=0)
assert 'JP' in font.getname()[0],font.getname()
raw=io.BytesIO(); raw.write(struct.pack('<I',len(chars)))
for c in chars:
    im=Image.new('L',(64,72))
    d=ImageDraw.Draw(im)
    d.text((2,58),c,font=font,fill=255,anchor='ls')
    raw.write(struct.pack('<HH',ord(c),round(font.getlength(c))))
    raw.write(im.tobytes())
(here/'CardGlyphs.gz').write_bytes(gzip.compress(raw.getvalue(),mtime=0))
print(len(chars),'glyphs')
