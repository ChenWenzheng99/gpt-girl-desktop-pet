"""Prepare the menu expression on the exact neutral sprite canvas."""

import numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import gaussian_filter

from PrepareHeadTurn import ART, load_pose, optical_flow, save_pose, warp


STEPS = 8
FACE_BOX = (84, 132, 286, 279)


def menu_face(standing):
    width, height = standing.shape[1::-1]
    with Image.open(ART / "source/silly-dragon.png") as image:
        aligned = image.convert("RGBA").crop((4, 132, 933, 1493)).resize((width, height), Image.Resampling.LANCZOS)
        pixels = np.asarray(aligned, dtype=np.float32) / 255
    pixels[:, :, :3] *= pixels[:, :, 3, None]
    return pixels


def render_expression(standing, edited, name, boundary):
    left, top, right, bottom = FACE_BOX
    area = np.s_[top:bottom, left:right]
    base_face, end_face = standing[area], edited[area]
    forward = optical_flow(base_face, end_face)
    backward = optical_flow(end_face, base_face)
    grid = np.indices(base_face.shape[:2], dtype=np.float32)

    mask = Image.new("L", (right - left, bottom - top))
    ImageDraw.Draw(mask).polygon([(x - left, y - top) for x, y in boundary], fill=255)
    weight = gaussian_filter(np.asarray(mask, dtype=np.float32) / 255, sigma=3.3)[:, :, None]
    for i in range(1, STEPS + 1):
        time = i / STEPS
        if i == STEPS:
            expression = end_face
        else:
            first = warp(base_face, forward, grid, time)
            second = warp(end_face, backward, grid, 1 - time)
            expression = first + (second - first) * time
        result = standing.copy()
        result[area] = base_face + weight * (expression - base_face)
        save_pose(f"{name}-{i}", result)


def build():
    standing = load_pose("standing")
    # Only the eyes, eyebrows, cheeks and mouth are replaced.
    boundary = [(99, 208), (110, 169), (139, 145), (226, 143), (254, 155),
                (267, 185), (263, 224), (247, 254), (213, 263), (160, 260), (123, 245)]
    render_expression(standing, menu_face(standing), "silly", boundary)


if __name__ == "__main__":
    build()
