"""
KONTRA - converte os logos dos times (PNG) em SVG para o placar do CS:GO (Panorama).

Uso: python tools/logo2svg.py <pasta dos logos> <pasta csgo do jogo>

O placar do CS:GO so mostra logos de time em SVG feito de caminhos (path), com nome de
arquivo de menos de 5 letras, em csgo/materials/panorama/images/tournaments/teams/.
Cada "<nome>-logo.png" vira um SVG com codigo curto ("k" + 2 caracteres) e o mapa
id -> codigo vai para csgo/kontra/logos.ini (o plugin kontra_tdm usa em mp_teamlogo_1/2).
O SVG e feito de retangulos por cor (logo reduzido a 72 px e 24 cores): fica levemente
pixelado, mas no tamanho do placar nao aparece. Precisa do Pillow (PIL).
"""
import os
import sys

from PIL import Image

SIZE, COLORS = 48, 12  # menos cores e pixels = SVG mais leve para o Panorama desenhar
DIGITS = "0123456789abcdefghijklmnopqrstuvwxyz"


def to_svg(path):
    img = Image.open(path).convert("RGBA")
    box = img.getchannel("A").getbbox()
    if box:
        img = img.crop(box)
    img.thumbnail((SIZE, SIZE), Image.Resampling.LANCZOS)
    w, h = img.size
    alpha = img.getchannel("A")
    pal = img.convert("RGB").quantize(COLORS)
    colors = (pal.getpalette() or [])[: COLORS * 3]
    idx, a = pal.tobytes(), alpha.tobytes()
    runs = {}  # cor -> lista de retangulos (x, y, largura) de uma linha
    for y in range(h):
        x = 0
        while x < w:
            i = y * w + x
            if a[i] < 128:
                x += 1
                continue
            c, start = idx[i], x
            while x < w and idx[y * w + x] == c and a[y * w + x] >= 128:
                x += 1
            runs.setdefault(c, []).append(f"M{start} {y}h{x - start}v1h-{x - start}z")
    paths = "".join(
        f'<path fill="#{colors[c*3]:02x}{colors[c*3+1]:02x}{colors[c*3+2]:02x}" d="{"".join(d)}"/>'
        for c, d in sorted(runs.items())
    )
    # quadrado com o logo centralizado (o placar espera um icone quadrado)
    side = max(w, h)
    dx, dy = (side - w) / 2, (side - h) / 2
    return (f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {side} {side}" width="{side * 4}" height="{side * 4}" '
            f'shape-rendering="crispEdges"><g transform="translate({dx} {dy})">{paths}</g></svg>')


def main():
    if len(sys.argv) < 3:
        sys.exit(__doc__)
    logos, game = sys.argv[1], sys.argv[2]
    out_dir = os.path.join(game, "materials", "panorama", "images", "tournaments", "teams")
    os.makedirs(out_dir, exist_ok=True)
    os.makedirs(os.path.join(game, "kontra"), exist_ok=True)
    files = sorted(f for f in os.listdir(logos) if f.lower().endswith("-logo.png"))
    assert len(files) <= 36 * 36, "codigos de 2 caracteres acabaram"
    lines = []
    for n, f in enumerate(files):
        tid = f[:-9].lower().replace("-", "_")
        code = "k" + DIGITS[n // 36] + DIGITS[n % 36]  # menos de 5 letras, exigencia do CS:GO
        svg = to_svg(os.path.join(logos, f))
        assert svg.startswith("<svg") and "<path" in svg
        with open(os.path.join(out_dir, code + ".svg"), "w", encoding="utf-8") as fh:
            fh.write(svg)
        lines.append(f"{tid}={code}")
    with open(os.path.join(game, "kontra", "logos.ini"), "w", encoding="utf-8", newline="\n") as fh:
        fh.write("\n".join(lines) + "\n")
    print(f"{len(lines)} logo(s) em {out_dir}")


if __name__ == "__main__":
    main()
