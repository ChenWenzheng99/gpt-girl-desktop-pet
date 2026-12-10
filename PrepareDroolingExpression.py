"""Build the drooling click expression without moving the rest of the sprite."""

import numpy as np
from PIL import Image

from PrepareHeadTurn import ART, load_pose
from PrepareSillyDragon import render_expression


def build():
    standing = load_pose("standing")
    canvas = Image.new("RGBA", standing.shape[1::-1])
    with Image.open(ART / "source/drooling-dragon.png") as image:
        scale = 0.354
        size = (round(image.width * scale), round(image.height * scale))
        canvas.alpha_composite(image.convert("RGBA").resize(size, Image.Resampling.LANCZOS), (2, 4))
    edited = np.asarray(canvas, dtype=np.float32) / 255
    edited[:, :, :3] *= edited[:, :, 3, None]

    # The cheeks, eyes and drool move within the face. The horns, hairline, and silhouette stay locked.
    face = [(105, 212), (114, 170), (141, 148), (226, 145), (256, 166),
            (269, 197), (264, 226), (246, 247), (213, 263), (167, 263), (137, 251), (116, 237)]
    render_expression(standing, edited, "drool", face)


if __name__ == "__main__":
    build()
