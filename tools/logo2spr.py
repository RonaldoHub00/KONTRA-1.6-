"""
KONTRA 1.6 - converte logos de times (PNG) em sprites do HUD do CS 1.6.

Uso: python tools/logo2spr.py <pasta dos logos> <pasta cstrike do MOD> [--force]

Cada "<nome>-logo.png" vira cstrike/sprites/tdm_logo_<id>.spr (id: "eternal-fire" -> "eternal_fire").
O StatusIcon do CS pinta o sprite de uma cor so, entao o sprite e uma silhueta:
pixel visivel = indice 0 (branco), transparente = indice 255 (alphatest).
Tamanho: ate 64x48. Sem --force, sprites que ja existem nao sao refeitos.
Tambem acrescenta as entradas que faltam em configs/hud_tdm_logo_entries.txt (o deploy.ps1
copia so as que tem sprite para o hud.txt).
Precisa do Pillow (PIL).
"""
import math
import os
import struct
import sys

from PIL import Image

MAX_W, MAX_H = 64, 48


def sprite_bytes(img):
    a = img.convert("RGBA").getchannel("A")
    box = a.getbbox()
    if box:
        a = a.crop(box)
    scale = min(MAX_W / a.width, MAX_H / a.height)
    w, h = max(1, round(a.width * scale)), max(1, round(a.height * scale))
    a = a.resize((w, h), Image.Resampling.LANCZOS)
    pixels = bytes(0 if v > 127 else 255 for v in a.tobytes())  # modo L: 1 byte por pixel
    palette = bytearray(768)
    palette[0:3] = b"\xff\xff\xff"
    palette[765:768] = b"\xff\x00\xff"
    # cabecalho IDSP v2: tipo 2 (paralelo a tela), textura 3 (alphatest), 1 quadro
    head = struct.pack("<4siiifiiifi", b"IDSP", 2, 2, 3, math.hypot(w, h) / 2, w, h, 1, 0.0, 1)
    frame = struct.pack("<iiiii", 0, -(w // 2), h // 2, w, h)
    return head + struct.pack("<h", 256) + bytes(palette) + frame + pixels, w, h


def main():
    if len(sys.argv) < 3:
        sys.exit(__doc__)
    logos, cstrike, force = sys.argv[1], sys.argv[2], "--force" in sys.argv
    entries_path = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "configs", "hud_tdm_logo_entries.txt")
    entries = open(entries_path, encoding="utf-8").read().splitlines() if os.path.exists(entries_path) else []
    known = {e.split()[0] for e in entries if e.strip()}
    made = 0
    for f in sorted(os.listdir(logos)):
        if not f.lower().endswith("-logo.png"):
            continue
        tid = f[:-9].lower().replace("-", "_")
        name = "tdm_logo_" + tid
        out = os.path.join(cstrike, "sprites", name + ".spr")
        if os.path.exists(out) and not force and name in known:
            continue
        data, w, h = sprite_bytes(Image.open(os.path.join(logos, f)))
        assert data[:4] == b"IDSP" and len(data) == 40 + 2 + 768 + 20 + w * h  # formato que o engine le
        with open(out, "wb") as fh:
            fh.write(data)
        made += 1
        entries = [e for e in entries if e.split()[:1] != [name]]
        entries += [f"{name}\t{res} {name}\t0\t0\t{w}\t{h}" for res in (320, 640)]
        print(f"{name}: {w}x{h}")
    with open(entries_path, "w", encoding="utf-8", newline="\n") as fh:
        fh.write("\n".join(entries) + "\n")
    print(f"{made} sprite(s) gerado(s)")


if __name__ == "__main__":
    main()
