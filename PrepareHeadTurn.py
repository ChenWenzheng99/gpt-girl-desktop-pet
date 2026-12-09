"""Build the head-turn animation frames from the aligned neutral and side poses."""

from pathlib import Path

import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter, map_coordinates
from skimage.registration import optical_flow_tvl1


ART = Path(__file__).resolve().parent / "art"
HEAD_HEIGHT = 322
HEAD_FRAMES = 8


def load_pose(name):
    with Image.open(ART / f"{name}.png") as image:
        pixels = np.asarray(image.convert("RGBA"), dtype=np.float32) / 255
    pixels[:, :, :3] *= pixels[:, :, 3, None]
    return pixels


def optical_flow(source, target):
    luminance = np.array([0.2126, 0.7152, 0.0722], dtype=np.float32)

    def grayscale(pose):
        return pose[:, :, :3] @ luminance + 0.33 * (1 - pose[:, :, 3])

    flow = optical_flow_tvl1(
        grayscale(source), grayscale(target), attachment=17, num_warp=7, num_iter=16,
        prefilter=True,
    )
    return gaussian_filter(np.clip(flow, -34, 34), sigma=(0, 1.1, 1.1))


def warp(pose, flow, grid, fraction):
    # Invert the forward displacement so each output pixel is sampled once.
    coords = grid
    for _ in range(4):
        sampled_flow = np.stack([
            map_coordinates(component, coords, order=1, mode="nearest")
            for component in flow
        ])
        coords = grid - fraction * sampled_flow
    return np.stack([
        map_coordinates(channel, coords, order=1, mode="constant")
        for channel in pose.transpose(2, 0, 1)
    ], axis=-1)


def save_pose(name, pixels):
    pixels = pixels.copy()
    pixels[:, :, :3] /= np.maximum(pixels[:, :, 3, None], 1e-6)
    pixels = np.uint8(np.clip(np.rint(pixels * 255), 0, 255))
    Image.fromarray(pixels).save(ART / f"{name}.png", optimize=True)


def build_turn(standing, side):
    target = load_pose(f"look-{side}")
    if target.shape != standing.shape:
        raise ValueError(f"The {side} pose must be aligned to the standing canvas.")
    neutral_head = standing[:HEAD_HEIGHT]
    target_head = target[:HEAD_HEIGHT]
    forward = optical_flow(neutral_head, target_head)
    backward = optical_flow(target_head, neutral_head)
    grid = np.indices(neutral_head.shape[:2], dtype=np.float32)

    # Fade the head animation into the neutral artwork around the collar and shoulders.
    weight = np.clip((303 - grid[0]) / 65, 0, 1)
    weight = (weight * weight * (3 - 2 * weight))[:, :, None]
    for frame in range(1, HEAD_FRAMES + 1):
        amount = frame / HEAD_FRAMES
        if frame == HEAD_FRAMES:
            turned = target_head
        else:
            first = warp(neutral_head, forward, grid, amount)
            second = warp(target_head, backward, grid, 1 - amount)
            turned = first + (second - first) * amount
        pose = standing.copy()
        pose[:HEAD_HEIGHT] = neutral_head + weight * (turned - neutral_head)
        save_pose(f"turn-{side}-{frame}", pose)


if __name__ == "__main__":
    standing_pose = load_pose("standing")
    for direction in ("left", "right"):
        build_turn(standing_pose, direction)
