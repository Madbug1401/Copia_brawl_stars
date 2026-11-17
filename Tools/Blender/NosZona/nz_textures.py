"""NOS Zona — texturas procedurais do mapa (desenho próprio, sem assets externos).

Uso: python nz_textures.py out/Textures
Todas são "tileable" (repetem sem costura). As de chão vêm a cores; as de parede/telhado/toldo são quase
brancas e recebem a cor do material (assim uma textura serve para várias cores de fachada).
"""
import os, sys, math, random
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

OUT = sys.argv[1] if len(sys.argv) > 1 else "out/Textures"
os.makedirs(OUT, exist_ok=True)
BOLD = "/usr/share/fonts/truetype/google-fonts/Poppins-Bold.ttf"
rng = np.random.default_rng(2026)


def font(size): return ImageFont.truetype(BOLD, size)


def tile_noise(n, scale, octaves=4, seed=0):
    """Ruído de valor periódico (tileable) em [0,1]."""
    r = np.random.default_rng(seed)
    acc = np.zeros((n, n)); amp = 1.0; tot = 0.0
    for o in range(octaves):
        g = int(scale * 2 ** o)
        grid = r.random((g, g))
        # interpolação bicúbica periódica via PIL (wrap manual)
        big = np.tile(grid, (3, 3))
        im = Image.fromarray((big * 255).astype(np.uint8)).resize((n * 3, n * 3), Image.BICUBIC)
        a = np.asarray(im, dtype=float)[n:2 * n, n:2 * n] / 255.0
        acc += a * amp; tot += amp; amp *= 0.5
    return acc / tot


def save(name, arr):
    arr = np.clip(arr, 0, 255).astype(np.uint8)
    Image.fromarray(arr).save(os.path.join(OUT, name + ".png"))


def colorize(base_rgb, var, n, amount):
    base = np.array(base_rgb, dtype=float)[None, None, :]
    return base * (1.0 + (var[..., None] - 0.5) * amount)


N = 512

# ---------------------------------------------------------------- asfalto (4 m)
v = tile_noise(N, 8, 5, 1)
a = colorize((92, 95, 102), v, N, 0.35)
spk = rng.random((N, N))
a[spk > 0.985] *= 1.45; a[spk < 0.012] *= 0.6
save("T_NZ_Asfalto", a)

# ---------------------------------------------------------------- ciclovia (3 m): asfalto avermelhado
v = tile_noise(N, 8, 5, 2)
c = colorize((176, 82, 66), v, N, 0.25)
spk = rng.random((N, N)); c[spk > 0.99] *= 1.25
save("T_NZ_Ciclovia", c)

# ---------------------------------------------------------------- passeio (2 m): lajetas 50 x 25 cm
im = Image.new("RGB", (N, N), (150, 146, 138))
d = ImageDraw.Draw(im)
rows, cols = 8, 4                       # 25 cm x 50 cm
ch, cw = N // rows, N // cols
for r in range(rows):
    off = (cw // 2) * (r % 2)
    for k in range(-1, cols + 1):
        x0 = k * cw + off
        t = 196 + int(rng.integers(-10, 11))
        d.rectangle([x0 + 2, r * ch + 2, x0 + cw - 3, r * ch + ch - 3], fill=(t, t - 3, t - 9))
arr = np.asarray(im, dtype=float) * (0.92 + 0.16 * tile_noise(N, 16, 3, 3))[..., None]
save("T_NZ_Passeio", arr)

# ---------------------------------------------------------------- calçada portuguesa (6 m) para a pedonal
S = 1024
v = tile_noise(S, 4, 3, 4)
yy, xx = np.mgrid[0:S, 0:S] / S
wave = np.sin((xx * 2 + 0.18 * np.sin(yy * 2 * math.pi * 2)) * 2 * math.pi)       # ondas do "mar largo"
dark = np.abs(wave) < 0.09
img = np.zeros((S, S, 3))
img[...] = (236, 230, 216)
img[dark] = (52, 56, 64)
# pedras: células de 1,5 cm com junta escura
cell = 10
jit = rng.random((S // cell + 2, S // cell + 2))
gy, gx = np.mgrid[0:S, 0:S]
inner = ((gx % cell) > 0) & ((gy % cell) > 0)
shade = jit[gy // cell, gx // cell]
img *= (0.86 + 0.18 * shade)[..., None]
img[~inner] *= 0.72
img *= (0.94 + 0.12 * v)[..., None]
save("T_NZ_Calcada", img)

# ---------------------------------------------------------------- relva (3 m)
v1 = tile_noise(N, 6, 5, 5); v2 = tile_noise(N, 32, 2, 6)
g = np.zeros((N, N, 3))
g[..., 0] = 96 + 40 * v1 - 20 * v2; g[..., 1] = 156 + 45 * v1 + 10 * v2; g[..., 2] = 72 + 20 * v1
blades = rng.random((N, N)) > 0.93
g[blades] *= 1.18
save("T_NZ_Relva", g)

# ---------------------------------------------------------------- terra seca (8 m): solo cabo-verdiano com pedras
v = tile_noise(N, 5, 5, 7)
t = colorize((178, 140, 98), v, N, 0.45)
im = Image.fromarray(np.clip(t, 0, 255).astype(np.uint8))
d = ImageDraw.Draw(im)
for _ in range(260):
    x, y, r = rng.integers(0, N), rng.integers(0, N), rng.integers(2, 7)
    s = int(rng.integers(90, 150))
    for dx in (-N, 0, N):
        for dy in (-N, 0, N):
            d.ellipse([x + dx - r, y + dy - r, x + dx + r, y + dy + r], fill=(s, s - 12, s - 24))
save("T_NZ_Terra", np.asarray(im))

# ---------------------------------------------------------------- lote (2 m): mosaico de pedra clara
im = Image.new("RGB", (N, N), (170, 160, 140))
d = ImageDraw.Draw(im)
q = N // 4
for r in range(4):
    for k in range(4):
        t = 214 + int(rng.integers(-12, 12))
        d.rectangle([k * q + 3, r * q + 3, k * q + q - 4, r * q + q - 4], fill=(t, t - 8, t - 22))
arr = np.asarray(im, dtype=float) * (0.93 + 0.14 * tile_noise(N, 12, 3, 8))[..., None]
save("T_NZ_Lote", arr)

# ---------------------------------------------------------------- reboco (3 m): quase branco, tinge pela cor da parede
v = tile_noise(N, 10, 5, 9)
r = 230 + 22 * v
save("T_NZ_Reboco", np.stack([r, r, r], -1))

# ---------------------------------------------------------------- laje de cobertura (4 m)
v = tile_noise(N, 8, 4, 10)
r = 205 + 40 * v
arr = np.stack([r, r, r], -1)
arr[::128, :] *= 0.8; arr[:, ::128] *= 0.8
save("T_NZ_Laje", arr)

# ---------------------------------------------------------------- painel solar (UV 0-1 por painel)
W, H = 256, 384
im = Image.new("RGB", (W, H), (190, 196, 204))
d = ImageDraw.Draw(im)
d.rectangle([6, 6, W - 7, H - 7], fill=(24, 40, 82))
for i in range(1, 6): d.line([6, 6 + i * (H - 12) / 6, W - 7, 6 + i * (H - 12) / 6], fill=(120, 140, 175), width=2)
for i in range(1, 4): d.line([6 + i * (W - 12) / 4, 6, 6 + i * (W - 12) / 4, H - 7], fill=(120, 140, 175), width=2)
arr = np.asarray(im, dtype=float)
yy, xx = np.mgrid[0:H, 0:W]
glare = np.clip(1 - np.abs((xx / W + yy / H) - 0.9) * 3.0, 0, 1) * 70
arr[..., :] += glare[..., None] * np.array([0.6, 0.8, 1.0])
save("T_NZ_Solar", arr)

# ---------------------------------------------------------------- vidro (UV 0-1 por janela): reflexo do céu
W = H = 128
yy, xx = np.mgrid[0:H, 0:W] / 127.0
top = np.array([150, 200, 235]); bot = np.array([40, 70, 110])
arr = bot[None, None, :] + (top - bot)[None, None, :] * (1 - yy)[..., None] ** 1.4
streak = np.exp(-((xx - yy * 0.6 - 0.15) * 7) ** 2) * 60
arr += streak[..., None]
save("T_NZ_Vidro", arr)

# ---------------------------------------------------------------- toldo às riscas (UV u ao longo da largura)
W, H = 256, 64
arr = np.zeros((H, W, 3))
for i in range(W):
    arr[:, i] = 255 if (i // 32) % 2 == 0 else 196
save("T_NZ_Toldo", arr)

# ---------------------------------------------------------------- ecrãs e sinalética smart
def screen(name, w, h, draw_fn, bg=(10, 28, 48)):
    im = Image.new("RGB", (w, h), bg)
    d = ImageDraw.Draw(im)
    draw_fn(d, w, h)
    im.save(os.path.join(OUT, name + ".png"))


def paragem(d, w, h):
    d.rectangle([0, 0, w, 70], fill=(0, 150, 200))
    d.text((24, 12), "NOS ZONA  ·  SMART BUS", font=font(38), fill="white")
    rows = [("L1", "Rotunda Central", "2 min"), ("L3", "Miradouro", "6 min"), ("L7", "Praia Centro", "11 min"),
            ("E2", "Shuttle elétrico", "14 min")]
    for i, (l, dest, t) in enumerate(rows):
        y = 100 + i * 78
        d.rounded_rectangle([24, y, 104, y + 56], 10, fill=(255, 196, 40) if i == 0 else (60, 200, 140))
        d.text((64, y + 28), l, font=font(30), fill=(10, 28, 48), anchor="mm")
        d.text((128, y + 8), dest, font=font(34), fill="white")
        d.text((w - 24, y + 8), t, font=font(34), fill=(120, 230, 255), anchor="ra")
    d.text((24, h - 50), "Wi-Fi grátis  ·  Ar: Bom  ·  29 °C", font=font(26), fill=(150, 200, 230))


screen("T_NZ_Ecra_Paragem", 640, 480, paragem)


def totem(d, w, h):
    d.rectangle([0, 0, w, 120], fill=(0, 150, 200))
    d.text((w / 2, 62), "NOS ZONA", font=font(64), fill="white", anchor="mm")
    d.text((w / 2, 165), "SMART CITY", font=font(46), fill=(120, 230, 255), anchor="mm")
    # mapa esquemático
    d.rounded_rectangle([40, 220, w - 40, 620], 18, fill=(24, 52, 80))
    d.ellipse([100, 260, 220, 380], outline=(120, 230, 255), width=8)
    d.line([160, 380, 300, 520, 420, 600], fill=(255, 196, 40), width=12)
    d.line([60, 470, w - 60, 330], fill=(200, 210, 220), width=10)
    d.ellipse([292, 512, 316, 536], fill=(255, 90, 90))
    d.text((330, 500), "Está aqui", font=font(26), fill="white")
    icons = ["Wi-Fi", "EV", "Bike", "ODS"]
    for i, t in enumerate(icons):
        x = 60 + i * (w - 120) / 3
        d.ellipse([x - 42, 660, x + 42, 744], fill=(0, 150, 200))
        d.text((x, 702), t, font=font(24), fill="white", anchor="mm")
    d.text((w / 2, h - 50), "Toque para explorar", font=font(30), fill=(150, 200, 230), anchor="mm")


screen("T_NZ_Totem", 512, 900, totem)


def carregador(d, w, h):
    d.text((w / 2, 40), "EV", font=font(60), fill=(80, 255, 170), anchor="mm")
    d.rounded_rectangle([30, 90, w - 30, 130], 10, outline=(80, 255, 170), width=4)
    d.rounded_rectangle([36, 96, 36 + (w - 72) * 0.82, 124], 6, fill=(80, 255, 170))
    d.text((w / 2, 175), "82%", font=font(44), fill="white", anchor="mm")
    d.text((w / 2, 225), "Solar 100%", font=font(24), fill=(150, 220, 255), anchor="mm")


screen("T_NZ_Ecra_EV", 256, 256, carregador)


def faixa(d, w, h):
    txt = "NOS ZONA  ·  SMART CITY  ·  CABO VERDE  ·  "
    d.rectangle([0, 0, w, h], fill=(8, 20, 36))
    d.text((10, h / 2), txt * 2, font=font(int(h * 0.62)), fill=(120, 230, 255), anchor="lm")


screen("T_NZ_Faixa", 2048, 128, faixa)

print("texturas:", sorted(f for f in os.listdir(OUT) if f.startswith("T_NZ_")))


# ================================================================ Praça Smart (centro de eventos)
ODS_COLS = ["#E5243B", "#DDA63A", "#4C9F38", "#C5192D", "#FF3A21", "#26BDE2", "#FCC30B", "#A21942", "#FD6925",
            "#DD1367", "#FD9D24", "#BF8B2E", "#3F7E44", "#0A97D9", "#56C02B", "#00689D", "#19486A"]


def palco_ecra():
    W, H = 1024, 448
    yy, xx = np.mgrid[0:H, 0:W]
    arr = np.zeros((H, W, 3))
    arr[..., 0] = 30 + 90 * (xx / W); arr[..., 1] = 10 + 20 * (yy / H); arr[..., 2] = 90 + 110 * (1 - xx / W)
    # feixes de luz
    for k, cx in enumerate((0.15, 0.38, 0.62, 0.85)):
        beam = np.clip(1 - np.abs((xx / W - cx) - (yy / H - 1) * 0.25 * (1 if k % 2 else -1)) * 9, 0, 1) * (yy / H)
        arr += beam[..., None] * np.array([90, 60, 120])
    im = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    d = ImageDraw.Draw(im)
    d.text((W / 2, 70), "NOS ZONA", font=font(118), fill="white", anchor="mm")
    d.text((W / 2, 168), "SMART CITY FEST", font=font(64), fill=(120, 235, 255), anchor="mm")
    d.text((W / 2, 230), "Inovação  ·  Sustentabilidade  ·  Comunidade", font=font(30), fill=(255, 220, 120), anchor="mm")
    # equalizador
    rr = random.Random(5)
    n = 40
    for i in range(n):
        h = int(30 + 110 * abs(math.sin(i * 0.55)) * rr.uniform(0.5, 1.0))
        x0 = 60 + i * (W - 120) / n
        col = ODS_COLS[i % 17]
        d.rectangle([x0, H - 40 - h, x0 + (W - 120) / n - 6, H - 40], fill=col)
    d.rectangle([0, H - 26, W, H], fill=(10, 10, 30))
    for i, col in enumerate(ODS_COLS):
        d.rectangle([i * W / 17, H - 22, (i + 1) * W / 17 - 2, H - 4], fill=col)
    im.save(os.path.join(OUT, "T_NZ_Ecra_Palco.png"))


def telemovel():
    W, H = 512, 1024
    im = Image.new("RGB", (W, H), (12, 24, 44))
    yy = np.mgrid[0:H, 0:W][0]
    grad = np.zeros((H, W, 3)); grad[..., 0] = 10 + 30 * yy / H; grad[..., 1] = 40 + 80 * (1 - yy / H); grad[..., 2] = 90 + 90 * (1 - yy / H)
    im = Image.fromarray(grad.astype(np.uint8)); d = ImageDraw.Draw(im)
    d.text((40, 30), "09:41", font=font(30), fill="white")
    d.text((W - 40, 30), "5G  Wi-Fi  100%", font=font(24), fill="white", anchor="ra")
    d.text((W / 2, 110), "NOS ZONA", font=font(54), fill="white", anchor="mm")
    d.text((W / 2, 160), "Telemóvel Comunitário", font=font(28), fill=(150, 235, 255), anchor="mm")
    # cartão de notícias
    d.rounded_rectangle([30, 200, W - 30, 380], 24, fill=(255, 255, 255))
    d.text((56, 220), "NOTÍCIAS", font=font(22), fill=(0, 140, 200))
    d.text((56, 252), "Hoje às 20h: concerto", font=font(28), fill=(20, 30, 50))
    d.text((56, 290), "na Praça Smart", font=font(28), fill=(20, 30, 50))
    d.text((56, 334), "Entrada livre  ·  Palco solar", font=font(22), fill=(90, 100, 120))
    apps = [("Notícias", "#E5243B"), ("Eventos", "#FD6925"), ("Meteo", "#26BDE2"), ("Bus", "#4C9F38"),
            ("Mapa", "#0A97D9"), ("Wi-Fi", "#19486A"), ("ODS", "#FCC30B"), ("SOS", "#C5192D"),
            ("Cultura", "#A21942"), ("Câmara", "#3F7E44"), ("Energia", "#56C02B"), ("Ajuda", "#DD1367")]
    for i, (name, col) in enumerate(apps):
        cx = 92 + (i % 4) * 110; cy = 470 + (i // 4) * 150
        d.rounded_rectangle([cx - 44, cy - 44, cx + 44, cy + 44], 22, fill=col)
        d.text((cx, cy), name[:1], font=font(46), fill="white", anchor="mm")
        d.text((cx, cy + 66), name, font=font(20), fill="white", anchor="mm")
    d.rounded_rectangle([40, 900, W - 40, 960], 30, fill=(255, 255, 255))
    d.text((W / 2, 930), "Toque para usar  ·  Grátis", font=font(26), fill=(20, 30, 50), anchor="mm")
    d.rounded_rectangle([W / 2 - 70, 990, W / 2 + 70, 1000], 5, fill="white")
    im.save(os.path.join(OUT, "T_NZ_Ecra_Telemovel.png"))


def placa_praca():
    W, H = 512, 1280
    im = Image.new("RGB", (W, H), (250, 250, 246)); d = ImageDraw.Draw(im)
    d.rectangle([0, 0, W, 330], fill=(0, 120, 190))
    d.text((W / 2, 80), "NOS ZONA", font=font(64), fill="white", anchor="mm")
    d.text((W / 2, 160), "Praça Smart", font=font(70), fill="white", anchor="mm")
    d.text((W / 2, 240), "Smart Square", font=font(46), fill=(160, 235, 255), anchor="mm")
    rows = [("Wi-Fi grátis", "#0A97D9"), ("Carregamento solar", "#FCC30B"), ("Eventos ao vivo", "#E5243B"),
            ("Info em tempo real", "#4C9F38"), ("Ar limpo  ·  0 emissões", "#56C02B"), ("Acessível a todos", "#A21942")]
    for i, (t, col) in enumerate(rows):
        y = 400 + i * 120
        d.ellipse([40, y - 40, 120, y + 40], fill=col)
        d.line([62, y + 2, 76, y + 16, 100, y - 14], fill="white", width=9)
        d.text((140, y), t, font=font(30), fill=(20, 40, 70), anchor="lm")
    d.rectangle([0, H - 140, W, H], fill=(20, 40, 70))
    for i, col in enumerate(ODS_COLS):
        d.rectangle([i * W / 17, H - 140, (i + 1) * W / 17, H - 120], fill=col)
    d.text((W / 2, H - 65), "Espaço de grandes eventos", font=font(32), fill="white", anchor="mm")
    im.save(os.path.join(OUT, "T_NZ_Placa_Praca.png"))


def praca_piso():
    N = 512                                                # 4 m: lajes de 1 m x 0,5 m em espinha
    im = Image.new("RGB", (N, N), (150, 146, 140)); d = ImageDraw.Draw(im)
    rr = random.Random(9)
    q = N // 8
    for r in range(8):
        for k in range(4):
            t = 214 + rr.randint(-10, 10)
            x0 = k * 2 * q + (q if r % 2 else 0)
            for dx in (-N, 0, N):
                d.rectangle([x0 + dx + 2, r * q + 2, x0 + dx + 2 * q - 3, r * q + q - 3], fill=(t, t - 4, t - 12))
    arr = np.asarray(im, dtype=float) * (0.94 + 0.12 * tile_noise(N, 10, 3, 21))[..., None]
    save("T_NZ_Praca_Eventos", arr)


palco_ecra(); telemovel(); placa_praca(); praca_piso()
print("praça: ok")
