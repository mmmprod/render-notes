"""Fabrique les vidéos d'essai : chaque image porte son numéro, en chiffres et en code lisible par un programme.

Code : quatre coins magenta, puis en bas quatorze cases. Case 1 noire, case 2 blanche (témoins),
cases 3 à 14 : le numéro en binaire, poids fort d'abord, blanc = 1. La première image porte le numéro 1.
Usage : python3 fabriquer.py <dossier de sortie> <h264|vp9>
"""
import subprocess, sys
from PIL import Image, ImageDraw, ImageFont

POLICE = '/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf'
CODEC = {'h264': ['-c:v', 'libx264', '-preset', 'medium', '-crf', '23', '-bf', '3', '-g', '96', '-pix_fmt', 'yuv420p'],
         'vp9': ['-c:v', 'libvpx-vp9', '-crf', '36', '-b:v', '0', '-g', '96', '-cpu-used', '6', '-row-mt', '1', '-pix_fmt', 'yuv420p']}


def image(n, l, h, fond, titre):
    im = Image.new('RGB', (l, h), fond); d = ImageDraw.Draw(im); c = h // 24
    for x in (0, l - c):
        for y in (0, h - c):
            d.rectangle((x, y, x + c - 1, y + c - 1), fill=(255, 0, 255))
    t = ImageFont.truetype(POLICE, h // 3); s = str(n); a, b, e, f = d.textbbox((0, 0), s, font=t)
    d.text(((l - e + a) / 2 - a, h * .28 - b), s, font=t, fill=(240, 240, 240))
    d.text((l * .06, h * .1), titre, font=ImageFont.truetype(POLICE, h // 18), fill=(240, 240, 240))
    x = int((n * 7) % (l - h // 6)); d.ellipse((x, h * .66, x + h // 8, h * .66 + h // 8), fill=(220, 150, 40))  # ce qui bouge
    u = l * .9 / 14; y = int(h * .84)
    for i in range(14):
        blanc = i == 1 or (i > 1 and n >> (13 - i) & 1)
        d.rectangle((l * .05 + i * u, y, l * .05 + (i + 1) * u - 4, y + int(h * .11)), fill=(255, 255, 255) if blanc else (0, 0, 0))
    return im


def film(sortie, codec, images, cadence, l, h, fond, titre, son, lourd=False):
    cmd = ['ffmpeg', '-y', '-v', 'error', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-s', f'{l}x{h}', '-r', str(cadence), '-i', '-']
    if son:
        cmd += ['-f', 'lavfi', '-i', f'sine=frequency=330:sample_rate=48000:duration={images / cadence}', '-c:a', 'aac', '-b:a', '48k', '-af', 'volume=0.05']
    if lourd:  # du grain et 21 Mbit/s, le poids d'un vrai rendu
        cmd += ['-vf', 'noise=alls=30:allf=t']
    p = subprocess.Popen(cmd + CODEC[codec] + (['-crf', '-1', '-b:v', '21M'] if lourd else []) + ['-movflags', '+faststart', sortie], stdin=subprocess.PIPE)
    for n in range(1, images + 1):
        p.stdin.write(image(n, l, h, fond, titre).tobytes())
    p.stdin.close()
    if p.wait():
        sys.exit('ffmpeg a échoué')


if __name__ == '__main__':
    ici, codec = sys.argv[1], sys.argv[2]
    film(f'{ici}/essai une minute.mp4', codec, 1440, 24, 1280, 720, (52, 78, 96), 'Vidéo d\'essai, une minute', True)
    film(f'{ici}/essai deux, été.mp4', codec, 300, 30, 1280, 720, (96, 60, 52), 'Deuxième vidéo d\'essai', False)
    film(f'{ici}/essai lourd.mp4', codec, 360, 24, 1920, 1080, (60, 74, 60), 'Vidéo d\'essai, lourde', True, lourd=True)
    image(1234, 1000, 1400, (70, 70, 58), 'Image d\'essai').save(f'{ici}/essai image.png')
