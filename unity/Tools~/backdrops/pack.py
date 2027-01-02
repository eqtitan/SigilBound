"""Packs a baked range's two renders into its sheet: python pack.py <bake prefix> <out.png>"""
import sys; from PIL import Image
a = Image.open(sys.argv[1] + '.lit.png').convert('RGBA'); b = Image.open(sys.argv[1] + '.id.png').convert('RGBA')
Image.merge('RGBA', (a.getchannel(0), b.getchannel(1), b.getchannel(2), a.getchannel(3))).save(sys.argv[2], optimize=True)
