"""Painéis dos 17 ODS (texto e cor, desenho próprio) e do portal da Pedonal ODS → out/Textures/T_ODS_*.png"""
import os, sys
from PIL import Image, ImageDraw, ImageFont
OUT = sys.argv[1] if len(sys.argv) > 1 else "out/Textures"
BOLD = "/usr/share/fonts/truetype/google-fonts/Poppins-Bold.ttf"
ODS = [
    ("Erradicar\na pobreza", "#E5243B"), ("Erradicar\na fome", "#DDA63A"), ("Saúde de\nqualidade", "#4C9F38"),
    ("Educação de\nqualidade", "#C5192D"), ("Igualdade\nde género", "#FF3A21"), ("Água potável\ne saneamento", "#26BDE2"),
    ("Energias\nrenováveis\ne acessíveis", "#FCC30B"), ("Trabalho digno\ne crescimento\neconómico", "#A21942"),
    ("Indústria,\ninovação e\ninfraestruturas", "#FD6925"), ("Reduzir as\ndesigualdades", "#DD1367"),
    ("Cidades e\ncomunidades\nsustentáveis", "#FD9D24"), ("Produção\ne consumo\nsustentáveis", "#BF8B2E"),
    ("Ação\nclimática", "#3F7E44"), ("Proteger a\nvida marinha", "#0A97D9"), ("Proteger a\nvida terrestre", "#56C02B"),
    ("Paz, justiça\ne instituições\neficazes", "#00689D"), ("Parcerias para\na implementação\ndos objetivos", "#19486A"),
]
def font(size): return ImageFont.truetype(BOLD, size)
os.makedirs(OUT, exist_ok=True)
W, H = 512, 640
for i, (title, color) in enumerate(ODS, 1):
    im = Image.new("RGB", (W, H), color)
    d = ImageDraw.Draw(im)
    d.rectangle([10, 10, W - 11, H - 11], outline="white", width=6)
    d.text((40, 20), str(i), font=font(230), fill="white")
    d.text((W - 40, 44), "ODS", font=font(54), fill="white", anchor="ra")
    d.line([40, 318, W - 40, 318], fill="white", width=6)
    size = 58
    while size > 30:
        f = font(size)
        box = d.multiline_textbbox((0, 0), title.upper(), font=f, spacing=6)
        if box[2] - box[0] <= W - 80 and box[3] - box[1] <= 250: break
        size -= 2
    d.multiline_text((40, 345), title.upper(), font=f, fill="white", spacing=6)
    im.save(os.path.join(OUT, f"T_ODS_{i:02d}.png"))
# portal
im = Image.new("RGB", (1024, 512), "#12324d")
d = ImageDraw.Draw(im)
d.rectangle([10, 10, 1013, 501], outline="white", width=6)
d.text((512, 60), "NOS ZONA", font=font(52), fill="#7fd6ff", anchor="ma")
d.text((512, 130), "PEDONAL ODS", font=font(128), fill="white", anchor="ma")
d.text((512, 290), "SDGs Boulevard", font=font(64), fill="#ffd166", anchor="ma")
d.text((512, 378), "17 Objetivos de Desenvolvimento Sustentável", font=font(34), fill="white", anchor="ma")
w = (1024 - 60) / 17
for i, (_, color) in enumerate(ODS):
    d.rectangle([30 + i * w, 440, 30 + (i + 1) * w - 3, 480], fill=color)
im.save(os.path.join(OUT, "T_ODS_Portal.png"))
print("ok", len(os.listdir(OUT)))
