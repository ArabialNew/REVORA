"""Export the approved Night pilot as the Windows and Unity icon.

Requires Pillow and resvg-py. The standalone pilot remains transparent.
"""
from io import BytesIO
from pathlib import Path
from PIL import Image, ImageDraw
from resvg_py import svg_to_bytes

root = Path(__file__).parent
source = root.parents[1]
pilot = (root / "Night.svg").read_text(encoding="utf-8")
art = pilot.split("</title>", 1)[1].split("</svg>", 1)[0]
svg = f'''<svg xmlns="http://www.w3.org/2000/svg" width="1024" height="1024" viewBox="0 0 160 160">
  <title>REVORA — Полночь</title>
  <defs>
    <linearGradient id="sky" x1="0" x2="0.18" y1="0" y2="1">
      <stop stop-color="#B0C1E1"/>
      <stop offset=".62" stop-color="#97A0BD"/>
      <stop offset="1" stop-color="#7485A9"/>
    </linearGradient>
    <clipPath id="tile"><rect width="160" height="160" rx="37"/></clipPath>
  </defs>
  <g clip-path="url(#tile)">
    <rect width="160" height="160" fill="url(#sky)"/>
    <g transform="translate(-2.4 6.8) scale(1.03)">{art}    </g>
  </g>
</svg>
'''
(root / "REVORA.svg").write_text(svg, encoding="utf-8")
master = Image.open(BytesIO(svg_to_bytes(svg_string=svg,width=2048,height=2048))).convert("RGBA")
def size(n):
    return master.resize((n,n),Image.Resampling.LANCZOS)

png = size(1024)
png.save(source / "REVORA/Assets/REVORA.png")
sizes = [16,20,24,32,40,48,64,96,128,256]
png.save(root / "REVORA.ico", sizes=[(n,n) for n in sizes])

preview = Image.new("RGB",(640,308),"#181D2B")
ImageDraw.Draw(preview).rectangle((324,154,639,307),fill="#EBEFF7")
for x,y,n in [(162,154,252)]+[(x,y,n) for y in (77,231) for x,n in [(398,88),(496,48),(564,32),(612,16)]]:
    im = size(n)
    preview.paste(im,(x-n//2,y-n//2),im)
preview.save(root / "IconPreview.png")
