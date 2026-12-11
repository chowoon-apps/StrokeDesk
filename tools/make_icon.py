from pathlib import Path
from PIL import Image,ImageDraw
image=Image.new("RGBA",(512,512))
points=[(82,28),(437,336),(293,332),(355,464),(276,499),(215,363),(106,463)]
d=ImageDraw.Draw(image)
d.polygon(points,fill="white",outline="#101010",width=22)
image.save(Path(__file__).resolve().parents[1] / "assets" / "pointer.ico",sizes=[(n,n) for n in [16,20,24,32,40,48,64,128,256]])
