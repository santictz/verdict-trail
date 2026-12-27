"""Cleans a render of scene.py and sets it on the color of the page: python post.py RENDER.png PICTURE.webp [clear]

With "clear" the picture keeps a transparent background, as the one of the last section of the landing, which has a gradient behind it.
"""
import sys
import numpy as np
from PIL import Image

image = np.asarray(Image.open(sys.argv[1]).convert("RGBA")).astype(np.float32) / 255
color, alpha = image[..., :3], image[..., 3]
# Dark, half transparent pixels are contact shadows. They become a soft blue one.
shadow = np.clip((0.985 - alpha) / 0.03, 0, 1) * np.clip((0.35 - color.max(-1)) / 0.2, 0, 1)
color = color * (1 - shadow[..., None]) + np.array([0.10, 0.22, 0.52]) * shadow[..., None]
alpha = alpha * (1 - shadow) + alpha * 0.36 * shadow
page = np.array([0xF7, 0xF9, 0xFD]) / 255
if sys.argv[3:] == ["clear"]:
    result = np.dstack([color, alpha])
else:
    result = color * alpha[..., None] + page * (1 - alpha[..., None])
Image.fromarray((result.clip(0, 1) * 255 + 0.5).astype(np.uint8)).save(sys.argv[2], quality=90, method=6)
