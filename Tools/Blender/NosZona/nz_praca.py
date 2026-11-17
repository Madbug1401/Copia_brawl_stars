"""NOS Zona — "Praça Smart": recinto de grandes eventos no centro da rotunda (substitui a torre).

Palco coberto com cobertura em arco (painéis solares em cima), ecrã LED gigante, ecrãs laterais, colunas de som,
treliça com projetores, cabine de DJ e microfones; escadas para subir ao palco. Plateia com pavimento próprio,
anéis decorativos e anel de LED, cordões de luzes do palco aos postes, palmeiras em vasos com LED, bancos
inteligentes, placa de entrada "Praça Smart · Smart Square" e o Telemóvel Comunitário gigante (2,5 m) com ecrã
de notícias/apps.

Referencial do palco: S = centro do palco no chão; f = para a plateia; r = direita de quem olha para a plateia.
"""
import math, random
from shapely.geometry import Point, Polygon, LineString
from shapely.ops import unary_union
import nz_city as city
from nz_city import tris

MATS = {
    "MAT_Palco_Piso": ((0.30, 0.22, 0.17), None, False, None, 0.15),
    "MAT_Palco_Saia": ((0.10, 0.11, 0.14), None, True, None, 0.0),
    "MAT_Lona": ((0.97, 0.97, 0.95), None, True, None, 0.35),
    "MAT_Lona_Baixo": ((0.90, 0.91, 0.94), None, False, (0.10, 0.10, 0.11), 0.0),
    "MAT_Ecra_Palco": ((1.0, 1.0, 1.0), "T_NZ_Ecra_Palco", False, (0.12, 0.12, 0.14), 0.0),
    "MAT_Coluna_Som": ((0.08, 0.08, 0.09), None, True, None, 0.0),
    "MAT_Cone": ((0.22, 0.22, 0.24), None, False, None, 0.0),
    "MAT_LED_Magenta": ((1.0, 0.35, 0.85), None, False, (0.85, 0.20, 0.70), 0.0),
    "MAT_LED_Amarelo": ((1.0, 0.85, 0.35), None, False, (0.90, 0.70, 0.20), 0.0),
    "MAT_Lampada": ((1.0, 0.88, 0.60), None, False, (1.0, 0.80, 0.45), 0.0),
    "MAT_Fio": ((0.15, 0.15, 0.16), None, False, None, 0.0),
    "MAT_Telemovel": ((0.14, 0.15, 0.18), None, True, None, 0.25),
    "MAT_Ecra_Telemovel": ((1.0, 1.0, 1.0), "T_NZ_Ecra_Telemovel", False, (0.10, 0.10, 0.10), 0.0),
    "MAT_Placa_Praca": ((1.0, 1.0, 1.0), "T_NZ_Placa_Praca", False, (0.05, 0.05, 0.05), 0.0),
    "MAT_Praca_Eventos": ((0.54, 0.52, 0.50), "T_NZ_Praca_Eventos", False, None, 0.0),
    "MAT_Pedra_Escura": ((0.30, 0.31, 0.34), None, False, None, 0.0),
    "MAT_Vaso": ((0.88, 0.87, 0.84), None, True, None, 0.2),
}


class Frame:
    def __init__(self, S, f):
        self.S = S
        self.f = f
        self.r = (f[1], -f[0])

    def P(self, a, b, z=0.0):
        return (self.S[0] + self.r[0] * a + self.f[0] * b, self.S[1] + self.r[1] * a + self.f[1] * b, z)

    def xy(self, a, b):
        p = self.P(a, b)
        return p[0], p[1]


def face_quad(G, F, a0, a1, b, z0, z1, mat, front=True, uv=True):
    """Quad vertical paralelo a r, à profundidade b, visível de +f (front) ou de -f."""
    if front:
        pts = [F.P(max(a0, a1), b, z0), F.P(min(a0, a1), b, z0), F.P(min(a0, a1), b, z1), F.P(max(a0, a1), b, z1)]
    else:
        pts = [F.P(min(a0, a1), b, z0), F.P(max(a0, a1), b, z0), F.P(max(a0, a1), b, z1), F.P(min(a0, a1), b, z1)]
    G.quad(pts, mat, uv=[(0, 0), (1, 0), (1, 1), (0, 1)] if uv else None)


def stage(G, GX, F, extras):
    H = 1.2
    Wd, Dp = 16.0, 9.0
    r, f = F.r, F.f
    # plataforma + barra de LED na frente
    cx, cy = F.xy(0, 0)
    G.obox(cx, cy, r[0], r[1], Wd, Dp, 0.0, H, "MAT_Palco_Saia", top_mat="MAT_Palco_Piso")
    GX.obox(cx, cy, r[0], r[1], Wd, Dp, 0.0, H, "MAT_Colisor", bottom=True)
    fx, fy = F.xy(0, Dp / 2 + 0.02)
    G.obox(fx, fy, r[0], r[1], Wd - 0.2, 0.05, H - 0.16, H - 0.06, "MAT_LED_Ciano")
    G.obox(fx, fy, r[0], r[1], Wd - 0.2, 0.05, 0.10, 0.18, "MAT_LED_Magenta")
    # escadas ao centro (degraus de 24 cm)
    for i in range(1, 5):
        zt = H - i * 0.24
        b0, b1 = Dp / 2 + (i - 1) * 0.45, Dp / 2 + i * 0.45
        sx, sy = F.xy(0, (b0 + b1) / 2)
        G.obox(sx, sy, r[0], r[1], 5.0, 0.45, 0.0, zt, "MAT_Palco_Saia", top_mat="MAT_Pedra")
        GX.obox(sx, sy, r[0], r[1], 5.0, 0.45, 0.0, zt, "MAT_Colisor", bottom=True)
    # ecrã LED gigante ao fundo
    bw = -4.1
    wx, wy = F.xy(0, bw)
    G.obox(wx, wy, r[0], r[1], 13.6, 0.5, H, H + 6.4, "MAT_Coluna_Som")
    GX.obox(wx, wy, r[0], r[1], 13.6, 0.5, H, H + 6.4, "MAT_Colisor", bottom=True)
    face_quad(G, F, -6.5, 6.5, bw + 0.26, H + 0.3, H + 6.1, "MAT_Ecra_Palco")
    face_quad(G, F, -6.8, 6.8, bw - 0.26, H, H + 6.4, "MAT_Lona_Baixo", front=False, uv=False)
    # colunas da cobertura
    Hr, rise, tilt, half = 8.2, 2.4, 0.9, 9.4
    b_back, b_front = -5.8, 6.6

    def zroof(a, b):
        return Hr + rise * (1 - (a / half) ** 2) + tilt * (b - b_back) / (b_front - b_back)

    for a in (-7.9, 7.9):
        for b in (-4.9, 5.2):
            x, y = F.xy(a, b)
            G.cyl(x, y, 0.0, zroof(a, b) - 0.2, 0.24, 0.2, 10, "MAT_Metal_Claro")
            G.cyl(x, y, 0.0, 0.5, 0.36, 0.36, 10, "MAT_Pedra")
            G.cyl(x, y, 2.6, 2.75, 0.25, 0.25, 10, "MAT_LED_Ciano")
            GX.cyl(x, y, 0.0, 6.0, 0.3, 0.3, 6, "MAT_Colisor")
    # cobertura em arco (membrana branca por cima, cinza clara por baixo, faixa de LED na frente)
    N = 18
    th = 0.32
    for k in range(N):
        a0, a1 = -half + 2 * half * k / N, -half + 2 * half * (k + 1) / N
        G.quad([F.P(a0, b_back, zroof(a0, b_back)), F.P(a1, b_back, zroof(a1, b_back)),
                F.P(a1, b_front, zroof(a1, b_front)), F.P(a0, b_front, zroof(a0, b_front))], "MAT_Lona")
        G.quad([F.P(a0, b_front, zroof(a0, b_front) - th), F.P(a1, b_front, zroof(a1, b_front) - th),
                F.P(a1, b_back, zroof(a1, b_back) - th), F.P(a0, b_back, zroof(a0, b_back) - th)], "MAT_Lona_Baixo")
        for b, mat in ((b_front, "MAT_Lona"), (b_back, "MAT_Lona")):
            G.quad([F.P(a0, b, zroof(a0, b) - th), F.P(a1, b, zroof(a1, b) - th), F.P(a1, b, zroof(a1, b)), F.P(a0, b, zroof(a0, b))], mat, two=True)
        # LED a contornar o arco da frente
        bf = b_front + 0.02
        G.quad([F.P(a0, bf, zroof(a0, b_front) - th + 0.04), F.P(a1, bf, zroof(a1, b_front) - th + 0.04),
                F.P(a1, bf, zroof(a1, b_front) - th + 0.13), F.P(a0, bf, zroof(a0, b_front) - th + 0.13)], "MAT_LED_Ciano", two=True)
    for a in (-half, half):
        G.quad([F.P(a, b_back, zroof(a, b_back) - th), F.P(a, b_front, zroof(a, b_front) - th),
                F.P(a, b_front, zroof(a, b_front)), F.P(a, b_back, zroof(a, b_back))], "MAT_Lona", two=True)
    # painéis solares em cima da cobertura
    n_sol = 0
    for a in (-5.6, -4.4, -3.2, -2.0, -0.8, 0.4, 1.6, 2.8, 4.0, 5.2):
        for b in (-3.9, -1.9, 0.1, 2.1, 4.1):
            ac = a + 0.5
            a0, a1 = ac - 0.52, ac + 0.52
            b0, b1 = b - 0.85, b + 0.85
            G.quad([F.P(a0, b0, zroof(a0, b0) + 0.07), F.P(a1, b0, zroof(a1, b0) + 0.07),
                    F.P(a1, b1, zroof(a1, b1) + 0.07), F.P(a0, b1, zroof(a0, b1) + 0.07)], "MAT_Solar", uv=[(0, 0), (1, 0), (1, 1), (0, 1)])
            n_sol += 1
    extras["paineis_palco"] = n_sol
    # treliça de luzes e projetores coloridos
    for b in (4.6, -2.6):
        zt = Hr - 0.3
        tx, ty = F.xy(0, b)
        G.obox(tx, ty, r[0], r[1], 15.8, 0.42, zt, zt + 0.08, "MAT_Metal")
        G.obox(tx, ty, r[0], r[1], 15.8, 0.42, zt + 0.42, zt + 0.5, "MAT_Metal")
        for k in range(16):
            a = -7.6 + k * 15.2 / 15
            x, y = F.xy(a, b)
            G.seg_cyl((x, y, zt + 0.04), (x, y, zt + 0.46), 0.025, 0.025, 4, "MAT_Metal")
        cols = ["MAT_LED_Magenta", "MAT_LED_Ciano", "MAT_LED_Amarelo", "MAT_LED_Verde"]
        for k in range(8):
            a = -6.6 + k * 13.2 / 7
            p0 = F.P(a, b, zt - 0.05)
            tgt = F.P(a * 0.4, b - 3.0 if b > 0 else b + 3.5, H + 1.0)
            d = [tgt[i] - p0[i] for i in range(3)]
            L = math.sqrt(sum(x * x for x in d))
            d = [x / L for x in d]
            p1 = tuple(p0[i] + d[i] * 0.55 for i in range(3))
            G.seg_cyl(p0, p1, 0.17, 0.2, 8, "MAT_Coluna_Som")
            G.seg_cyl(p1, tuple(p1[i] + d[i] * 0.03 for i in range(3)), 0.18, 0.18, 8, cols[k % 4])
    # colunas de som (pilhas) aos lados
    for s in (-1, 1):
        a, b = s * 9.7, 3.4
        x, y = F.xy(a, b)
        G.obox(x, y, r[0], r[1], 1.4, 1.1, 0.0, 3.6, "MAT_Coluna_Som")
        GX.obox(x, y, r[0], r[1], 1.4, 1.1, 0.0, 3.6, "MAT_Colisor", bottom=True)
        for z, rad in ((0.75, 0.48), (1.85, 0.48), (2.85, 0.26), (3.3, 0.14)):
            p0 = F.P(a, b + 0.56, z)
            G.seg_cyl(p0, F.P(a, b + 0.6, z), rad, rad * 0.75, 12, "MAT_Cone")
        G.obox(*F.xy(a, b + 0.57), r[0], r[1], 1.3, 0.02, 3.45, 3.52, "MAT_LED_Magenta")
        # ecrãs laterais em postes
        sa, sb = s * 12.2, 1.5
        x, y = F.xy(sa, sb)
        for da in (-1.6, 1.6):
            px, py = F.xy(sa + da, sb)
            G.cyl(px, py, 0.0, 6.0, 0.1, 0.1, 6, "MAT_Metal")
            GX.cyl(px, py, 0.0, 3.0, 0.15, 0.15, 6, "MAT_Colisor")
        G.obox(x, y, r[0], r[1], 4.0, 0.25, 3.3, 5.75, "MAT_Coluna_Som")
        face_quad(G, F, sa - 1.85, sa + 1.85, sb + 0.13, 3.42, 5.63, "MAT_Ecra_Palco")
    # cabine de DJ, microfones e monitores
    x, y = F.xy(0, -1.2)
    G.obox(x, y, r[0], r[1], 2.8, 0.95, H, H + 1.05, "MAT_Coluna_Som")
    G.obox(*F.xy(0, -1.2 + 0.49), r[0], r[1], 2.6, 0.02, H + 0.35, H + 0.55, "MAT_LED_Magenta")
    G.obox(*F.xy(0, -1.2 + 0.49), r[0], r[1], 2.6, 0.02, H + 0.62, H + 0.7, "MAT_LED_Ciano")
    for da in (-0.7, 0.7):
        dx, dy = F.xy(da, -1.25)
        G.cyl(dx, dy, H + 1.05, H + 1.09, 0.3, 0.3, 12, "MAT_Cone")
    GX.obox(x, y, r[0], r[1], 2.8, 0.95, H, H + 1.05, "MAT_Colisor", bottom=True)
    for da in (-3.2, 3.2):
        mx, my = F.xy(da, 2.6)
        G.cyl(mx, my, H, H + 0.03, 0.22, 0.22, 8, "MAT_Metal")
        G.cyl(mx, my, H + 0.03, H + 1.55, 0.02, 0.02, 4, "MAT_Metal")
        G.blob(mx, my, H + 1.6, 0.06, 0.06, 0.08, "MAT_Coluna_Som", city.ICO_CACHE[1], int(da * 10) + 99, 0.0)
    for da in (-1.8, 1.8):
        mx, my = F.xy(da, 3.9)
        G.obox(mx, my, r[0], r[1], 0.8, 0.5, H, H + 0.38, "MAT_Coluna_Som")
    extras["palco"] = True


def plaza_floor(G, Z, c, stage_poly, z=0.125):
    """Anéis decorativos de pedra escura e anel de LED à volta do centro da praça."""
    out = []
    for rad, w, mat in ((10.5, 0.55, "MAT_Pedra_Escura"), (17.5, 0.16, "MAT_LED_Ciano"), (24.0, 0.55, "MAT_Pedra_Escura"),
                        (32.0, 0.55, "MAT_Pedra_Escura")):
        ring = c.buffer(rad + w / 2, 64).difference(c.buffer(rad - w / 2, 64)).intersection(Z).difference(stage_poly)
        for p in city.polys(ring):
            for t in tris(p):
                G.mb.face([(x, y, z) for x, y in t], G.m(mat))
        out.append(rad)
    return out


def catenary(G, p0, p1, sag, spacing=1.1):
    L = math.dist(p0[:2], p1[:2])
    n = max(4, int(L / spacing))
    pts = []
    for k in range(n + 1):
        t = k / n
        pts.append((p0[0] + (p1[0] - p0[0]) * t, p0[1] + (p1[1] - p0[1]) * t, p0[2] + (p1[2] - p0[2]) * t - sag * 4 * t * (1 - t)))
    for k in range(n):
        G.seg_cyl(pts[k], pts[k + 1], 0.012, 0.012, 3, "MAT_Fio")
        if 0 < k:
            x, y, zz = pts[k]
            G.obox(x, y, 1, 0, 0.13, 0.13, zz - 0.2, zz - 0.07, "MAT_Lampada", bottom=True)
    return n


def phone(G, GX, x, y, fx, fy):
    """Telemóvel Comunitário gigante (2,15 m): ecrã com notícias e apps, câmara atrás, base com LED."""
    rx, ry = fy, -fx
    W2, z0, z1, t = 0.56, 0.42, 2.62, 0.16
    # contorno arredondado no plano (a, z)
    R = 0.2
    pts = []
    for (ca, cz, a0) in ((W2 - R, z1 - R, 0), (-W2 + R, z1 - R, 90), (-W2 + R, z0 + R, 180), (W2 - R, z0 + R, 270)):
        for k in range(5):
            ang = math.radians(a0 + k * 22.5)
            pts.append((ca + R * math.cos(ang), cz + R * math.sin(ang)))
    poly = Polygon(pts)

    def Wp(a, z, off): return (x + rx * a + fx * off, y + ry * a + fy * off, z)

    for tri in tris(poly):
        G.mb.face([Wp(a, z, t / 2) for a, z in reversed(tri)], G.m("MAT_Telemovel"))      # frente (vista de +f)
        G.mb.face([Wp(a, z, -t / 2) for a, z in tri], G.m("MAT_Telemovel"))               # costas
    ring = list(poly.exterior.coords)
    for (a0, z0_), (a1, z1_) in zip(ring[:-1], ring[1:]):
        G.quad([Wp(a0, z0_, -t / 2), Wp(a1, z1_, -t / 2), Wp(a1, z1_, t / 2), Wp(a0, z0_, t / 2)], "MAT_Telemovel", two=True)
    # ecrã (visto de +f: começar pelo lado +r)
    e0, e1, h0, h1 = -0.47, 0.47, 0.58, 2.46
    G.quad([Wp(e1, h0, t / 2 + 0.006), Wp(e0, h0, t / 2 + 0.006), Wp(e0, h1, t / 2 + 0.006), Wp(e1, h1, t / 2 + 0.006)],
           "MAT_Ecra_Telemovel", uv=[(0, 0), (1, 0), (1, 1), (0, 1)])
    # câmara frontal, botões laterais, módulo de câmaras atrás e logótipo de LED
    G.seg_cyl(Wp(0.0, 2.53, t / 2), Wp(0.0, 2.53, t / 2 + 0.01), 0.035, 0.035, 8, "MAT_Coluna_Som")
    for zc in (1.95, 2.2):
        G.obox(*Wp(W2 + 0.01, zc, 0)[:2], rx, ry, 0.03, 0.05, zc - 0.09, zc + 0.09, "MAT_Metal_Claro")
    G.obox(*Wp(-0.25, 2.25, -t / 2 - 0.04)[:2], rx, ry, 0.36, 0.08, 2.05, 2.45, "MAT_Telemovel")
    for zc in (2.15, 2.35):
        G.seg_cyl(Wp(-0.32, zc, -t / 2 - 0.08), Wp(-0.32, zc, -t / 2 - 0.1), 0.07, 0.07, 10, "MAT_Coluna_Som")
    G.obox(*Wp(0.0, 1.4, -t / 2 - 0.006)[:2], rx, ry, 0.5, 0.012, 1.3, 1.5, "MAT_LED_Ciano")
    # base
    G.cyl(x, y, 0.0, 0.32, 0.95, 0.85, 16, "MAT_Vaso")
    G.cyl(x, y, 0.32, 0.38, 0.86, 0.86, 16, "MAT_LED_Ciano")
    G.cyl(x, y, 0.38, 0.42, 0.7, 0.7, 16, "MAT_Coluna_Som")
    GX.cyl(x, y, 0.0, 2.6, 0.9, 0.9, 8, "MAT_Colisor")


def sign(G, GX, x, y, fx, fy):
    """Placa de entrada "Praça Smart · Smart Square" (duas faces)."""
    rx, ry = fy, -fx
    w, z0, z1 = 0.66, 0.35, 3.6

    def Wp(a, z, off): return (x + rx * a + fx * off, y + ry * a + fy * off, z)

    G.obox(x, y, rx, ry, 1.5, 0.34, 0.0, 3.8, "MAT_Vaso")
    G.obox(x, y, rx, ry, 1.55, 0.38, 3.8, 3.9, "MAT_LED_Ciano")
    for s in (1, -1):
        off = s * 0.175
        quad = [Wp(w * s, z0, off), Wp(-w * s, z0, off), Wp(-w * s, z1, off), Wp(w * s, z1, off)]
        G.quad(quad, "MAT_Placa_Praca", uv=[(0, 0), (1, 0), (1, 1), (0, 1)])
    GX.obox(x, y, rx, ry, 1.5, 0.4, 0.0, 3.8, "MAT_Colisor", bottom=True)


def smart_bench(G, GX, x, y, fx, fy):
    """Banco inteligente: assento de madeira, encosto, mini cobertura solar e LED por baixo. (fx,fy) = para onde olha."""
    rx, ry = fy, -fx
    G.obox(x, y, rx, ry, 2.2, 0.7, 0.0, 0.42, "MAT_Vaso")
    G.obox(x, y, rx, ry, 2.25, 0.75, 0.42, 0.5, "MAT_Madeira")
    G.obox(x - fx * 0.33, y - fy * 0.33, rx, ry, 2.25, 0.08, 0.5, 1.0, "MAT_Madeira")
    G.obox(x + fx * 0.36, y + fy * 0.36, rx, ry, 2.0, 0.03, 0.06, 0.12, "MAT_LED_Ciano")
    for s in (-1, 1):
        G.cyl(x - fx * 0.38 + rx * s * 1.0, y - fy * 0.38 + ry * s * 1.0, 0.5, 2.3, 0.05, 0.05, 6, "MAT_Metal")
    G.obox(x - fx * 0.05, y - fy * 0.05, rx, ry, 2.4, 1.0, 2.3, 2.36, "MAT_Metal_Claro", bottom=True)
    c = [(x + rx * a * 1.15 + fx * b * 0.45 - fx * 0.05, y + ry * a * 1.15 + fy * b * 0.45 - fy * 0.05) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    if (c[1][0] - c[0][0]) * (c[2][1] - c[0][1]) - (c[2][0] - c[0][0]) * (c[1][1] - c[0][1]) < 0: c.reverse()
    G.quad([(px, py, 2.37) for px, py in c], "MAT_Solar", uv=[(0, 0), (2, 0), (2, 1), (0, 1)])
    GX.obox(x, y, rx, ry, 2.2, 0.75, 0.0, 1.0, "MAT_Colisor", bottom=True)


def palm_planter(G, GX, x, y, rnd, ico):
    G.cyl(x, y, 0.0, 0.6, 1.25, 1.15, 14, "MAT_Vaso")
    G.cyl(x, y, 0.6, 0.66, 1.16, 1.16, 14, "MAT_LED_Ciano", top=False)
    G.cyl(x, y, 0.5, 0.58, 1.05, 1.05, 14, "MAT_Relva_Escura")
    for k in range(5):
        a = k * math.tau / 5 + 0.3
        G.blob(x + math.cos(a) * 0.7, y + math.sin(a) * 0.7, 0.7, 0.22, 0.22, 0.16, "MAT_Flores_Rosa" if k % 2 else "MAT_Flores_Amarelas", ico, k + 7, 0.1)
    city.tree_palm(G, x, y, 1.2, rnd, ico)
    GX.cyl(x, y, 0.0, 0.66, 1.25, 1.25, 10, "MAT_Colisor")
    GX.obox(x, y, 1, 0, 0.5, 0.5, 0.0, 3.0, "MAT_Colisor", bottom=True)


def footprint(c, f, off):
    F = Frame((c.x - f[0] * off, c.y - f[1] * off), f)
    hull = Polygon([F.xy(a, b) for a, b in ((-10.6, -6.2), (10.6, -6.2), (10.6, 6.8), (13.9, 6.8), (13.9, -1), (-13.9, -1), (-13.9, 6.8), (-10.6, 6.8))]).convex_hull
    return unary_union([hull, Polygon([F.xy(a, b) for a, b in ((-2.8, 4.5), (2.8, 4.5), (2.8, 6.6), (-2.8, 6.6))])])


def build(G, GX, c, f, Z, blockers, rnd, ico, off=12.6, avoid=()):
    """c = centro da praça (Point); f = direção palco → plateia (unitária); Z = polígono da praça.
    blockers: geometria a evitar (edifícios). Devolve (stage_poly, extras, hides_extra, livres) para o resto do mapa."""
    extras = {}
    S = (c.x - f[0] * off, c.y - f[1] * off)
    F = Frame(S, f)
    stage(G, GX, F, extras)
    stage_poly = footprint(c, f, off)
    plaza_floor(G, Z, c, stage_poly)
    used = [stage_poly.buffer(1.0)]

    def free(p, rad):
        if not Z.buffer(-0.3).contains(p.buffer(rad)): return False
        if blockers.distance(p) < rad + 0.8: return False
        if any(p.distance(q) < rad + rq for q, rq in avoid): return False
        return not any(u.distance(p) < rad for u in used)

    # postes dos cordões de luzes à volta da plateia + cordões radiais desde a frente do palco
    A = (c.x + f[0] * 5.0, c.y + f[1] * 5.0)
    r = F.r
    poles = []
    for th in (-118, -88, -58, -28, 0, 28, 58, 88, 118):
        t = math.radians(th)
        for R in (19.0, 17.0, 15.0):
            p = Point(A[0] + (f[0] * math.cos(t) + r[0] * math.sin(t)) * R, A[1] + (f[1] * math.cos(t) + r[1] * math.sin(t)) * R)
            if free(p, 0.5):
                poles.append((p, th)); used.append(p.buffer(1.0)); break
    bulbs = 0
    for p, th in poles:
        G.cyl(p.x, p.y, 0.0, 0.4, 0.22, 0.2, 8, "MAT_Pedra")
        G.cyl(p.x, p.y, 0.4, 6.3, 0.08, 0.06, 6, "MAT_Metal")
        G.cyl(p.x, p.y, 6.3, 6.45, 0.12, 0.12, 8, "MAT_LED_Amarelo")
        GX.cyl(p.x, p.y, 0.0, 3.0, 0.2, 0.2, 6, "MAT_Colisor")
    for (p, _), (q, _) in zip(poles[:-1], poles[1:]):
        bulbs += catenary(G, (p.x, p.y, 6.2), (q.x, q.y, 6.2), 0.9)
    roof_front = [F.P(a, 6.55, 8.2 + 2.4 * (1 - (a / 9.4) ** 2) + 0.9 - 0.3) for a in (-8.5, -4.5, 0.0, 4.5, 8.5)]
    for p, th in poles:
        if abs(th) < 20: continue
        tgt = min(roof_front, key=lambda q: (q[0] - p.x) ** 2 + (q[1] - p.y) ** 2)
        bulbs += catenary(G, tgt, (p.x, p.y, 6.2), 1.4)
    extras["lampadas"] = bulbs
    extras["postes"] = len(poles)

    # telemóvel comunitário: à esquerda da plateia, virado para a entrada (lado da pedonal)
    E = (c.x + f[0] * 40, c.y + f[1] * 40)
    phone_pt = None
    for a, b in ((-9.0, 16.0), (-10.5, 14.0), (9.0, 16.0), (-8.0, 20.0)):
        p = Point(S[0] + r[0] * a + f[0] * b, S[1] + r[1] * a + f[1] * b)
        if free(p, 1.6):
            phone_pt = p; break
    if phone_pt is not None:
        dx, dy = E[0] - phone_pt.x, E[1] - phone_pt.y
        L = math.hypot(dx, dy)
        phone(G, GX, phone_pt.x, phone_pt.y, dx / L, dy / L)
        used.append(phone_pt.buffer(2.2))
    # placa de entrada junto à abertura para a pedonal
    sign_pt = None
    for R in (36.0, 33.0, 30.0, 27.0):
        for side in (6.0, -6.0, 9.0, -9.0):
            p = Point(c.x + f[0] * R + r[0] * side, c.y + f[1] * R + r[1] * side)
            if free(p, 1.2):
                sign_pt = p; break
        if sign_pt: break
    if sign_pt is not None:
        sign(G, GX, sign_pt.x, sign_pt.y, f[0], f[1])
        used.append(sign_pt.buffer(1.5))
    # palmeiras em vasos e bancos inteligentes à volta da praça
    palms = benches = 0
    for k in range(36):
        t = k * math.tau / 36
        for R in (34.0, 30.0, 27.0, 21.0):
            p = Point(c.x + math.cos(t) * R, c.y + math.sin(t) * R)
            if free(p, 2.4):
                if k % 3 == 1:
                    fx, fy = c.x - p.x, c.y - p.y
                    L = math.hypot(fx, fy)
                    smart_bench(G, GX, p.x, p.y, fx / L, fy / L); benches += 1
                    used.append(p.buffer(2.6))
                else:
                    palm_planter(G, GX, p.x, p.y, random.Random(k * 13 + 1), ico); palms += 1
                    used.append(p.buffer(3.4))
                break
    # totens de informação digital e ecopontos inteligentes junto às entradas da praça
    totems = []
    for k in range(48):
        t = k * math.tau / 48
        p = Point(c.x + math.cos(t) * 26.0, c.y + math.sin(t) * 26.0)
        if len(totems) < 4 and free(p, 1.4) and all(p.distance(q) > 18 for q in totems):
            dx, dy = c.x - p.x, c.y - p.y
            L = math.hypot(dx, dy); dx, dy = dx / L, dy / L
            city.info_totem(G, p.x, p.y, dy, -dx)
            GX.obox(p.x, p.y, dy, -dx, 1.0, 0.35, 0.0, 2.4, "MAT_Colisor", bottom=True)
            bx, by = p.x + dy * 1.6, p.y - dx * 1.6
            city.smart_bins(G, bx, by, dy, -dx)
            GX.obox(bx, by, dy, -dx, 1.9, 0.6, 0.0, 1.1, "MAT_Colisor", bottom=True)
            totems.append(p); used.append(p.buffer(3.0))
    extras["totens"] = len(totems)
    extras.update(palmeiras_vaso=palms, bancos=benches, telemovel=(round(phone_pt.x, 1), round(phone_pt.y, 1)) if phone_pt else None, placa=(round(sign_pt.x, 1), round(sign_pt.y, 1)) if sign_pt else None)
    hides_extra = [F.P(4.6, 1.8, 0.0), F.P(-5.4, -2.6, 0.0)]          # esconderijos da gema em cima do palco
    hides_extra = [(h[0], h[1], 1.2 + 0.6) for h in hides_extra]
    return stage_poly, extras, hides_extra, used
