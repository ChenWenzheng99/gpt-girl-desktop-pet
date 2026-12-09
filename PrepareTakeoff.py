"""Build aligned takeoff and landing poses on the original standing canvas."""

from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage
from scipy.interpolate import RBFInterpolator

from PrepareHeadTurn import ART, load_pose, optical_flow, save_pose, warp


SOURCE = ART / "source"
WIDTH, HEIGHT = 372, 545
TWEEN_STEPS = 6


def ease(value):
    value = np.clip(value, 0, 1)
    return value * value * (3 - 2 * value)


def load_native(path):
    with Image.open(path) as image:
        pixels = np.asarray(image.convert("RGBA"), dtype=np.float32) / 255
    alpha = pixels[:, :, 3]
    labels, _ = ndimage.label(alpha >= 100 / 255)
    counts = np.bincount(labels.ravel())
    counts[0] = 0
    alpha[~ndimage.binary_dilation(labels == counts.argmax(), iterations=4)] = 0
    pixels[:, :, :3] *= alpha[:, :, None]
    return pixels


def sample(pose, x, y):
    return np.stack([
        ndimage.map_coordinates(channel, [y, x], order=1, mode="constant")
        for channel in pose.transpose(2, 0, 1)
    ], axis=-1)


def align(pose, foot_shift, flap=0):
    # Standing artwork occupies x=4..933 and y=132..1493 in the native canvas.
    # Give only the outer edges extra canvas for the wings; the face and body keep their scale.
    y, x = np.meshgrid(
        132 + (np.arange(HEIGHT) + 0.5) * 1361 / HEIGHT - 0.5,
        4 + (np.arange(WIDTH) + 0.5) * 929 / WIDTH - 0.5,
        indexing="ij",
    )
    edge = np.sign(x - 469) * ease((np.abs(x - 469) - 365) / 99)
    x += 31 * edge
    y -= foot_shift
    wing_band = ease((y - 704) / 96) * ease((1015 - y) / 87)
    left = ease((242 - x) / 176) * wing_band
    right = ease((x - 696) / 176) * wing_band
    x -= 22 * flap * (left - right)
    y += 117 * flap * (left + right)
    return sample(pose, x, y)


def point_map():
    # Each row is the same artwork landmark in neutral, half-raised, and raised poses.
    # Coordinates are in the normalized 372 x 545 sprite canvas.
    return np.asarray([
        # Hair, eyes, chin and collar.
        ((185,61),(185,61),(185,62)), ((72,92),(68,91),(68,93)), ((297,88),(298,88),(303,90)),
        ((151,215),(151,174),(151,168)), ((225,211),(223,174),(225,169)),
        ((189,244),(188,196),(188,190)), ((188,260),(187,242),(187,242)),
        ((191,273),(188,264),(189,266)), ((274,158),(269,146),(268,152)),
        ((47,234),(43,222),(43,220)), ((324,235),(328,222),(332,219)),
        # Shoulder, elbow, wrist, hand. Follow the arm while preserving the adjacent hair.
        ((147,301),(149,298),(149,298)), ((126,337),(120,339),(102,303)),
        ((115,358),(105,302),(86,253)), ((102,373),(82,288),(61,225)),
        ((227,302),(224,297),(222,297)), ((248,337),(253,339),(269,303)),
        ((260,356),(268,301),(286,253)), ((271,373),(291,287),(311,225)),
        # Wing tips, torso and lower garment remain anchored separately from the hands.
        ((22,326),(23,329),(12,298)), ((350,326),(349,329),(359,299)),
        ((76,354),(79,373),(68,363)), ((298,354),(294,373),(306,363)),
        ((191,340),(188,341),(188,339)), ((148,352),(148,355),(151,347)),
        ((220,351),(220,353),(222,344)), ((95,443),(92,451),(89,452)),
        ((302,444),(300,451),(304,446)), ((162,494),(163,496),(169,496)),
        ((219,493),(220,496),(196,496)), ((158,526),(159,527),(171,526)),
        ((217,526),(201,527),(197,526)), ((56,476),(55,475),(52,475)),
    ], dtype=np.float64)


def tween(first, second, first_points, second_points, fraction):
    target = first_points + (second_points - first_points) * fraction
    grid = np.stack(np.meshgrid(np.arange(WIDTH), np.arange(HEIGHT)), axis=-1).reshape(-1, 2)
    # Fit local displacement around the anatomical points, then sample each pose once.
    def warped(pose, points):
        displacement = RBFInterpolator(target, points - target, smoothing=6, neighbors=16)(grid)
        coords = (grid + displacement).reshape(HEIGHT, WIDTH, 2)
        return sample(pose, coords[:, :, 0], coords[:, :, 1])

    a = warped(first, first_points)
    b = warped(second, second_points)
    # Match neighboring outlines after the large joint motion has been guided.
    flow_grid = np.indices(a.shape[:2], dtype=np.float32)
    refined_a = warp(a, optical_flow(a, b), flow_grid, fraction)
    refined_b = warp(b, optical_flow(b, a), flow_grid, 1 - fraction)
    return refined_a + (refined_b - refined_a) * fraction


def build():
    standing = load_pose("standing")
    upper_body = (1 - ease((np.arange(HEIGHT) - 365) / 45))[:, None, None]

    def keep_lower_body(pose):
        # The upper body prepares for takeoff; the skirt and feet keep their standing shape.
        return standing + (pose - standing) * upper_body

    mid = keep_lower_body(align(load_native(SOURCE / "takeoff-mid.png"), 12))
    native = load_native(SOURCE / "takeoff-raised.png")
    raised = keep_lower_body(align(native, 17))
    for frame in range(7):
        save_pose(f"wings-{frame}", keep_lower_body(align(native, 17, (frame - 3) / 3)))

    anchors = point_map()
    stationary = anchors[:, 0, 1] >= 391
    anchors[stationary, 1:] = anchors[stationary, :1]
    borders = np.array([(x, y) for x in (0, WIDTH - 1) for y in (0, 110, 210, 435, HEIGHT - 1)]
                       + [(x, y) for y in (0, HEIGHT - 1) for x in (92, 186, 278)])
    anchors = np.concatenate([anchors, np.repeat(borders[:, None, :], 3, axis=1)])
    poses = [standing, mid, raised]
    for leg, (first, second) in enumerate(zip(poses, poses[1:])):
        for step in range(1, TWEEN_STEPS + 1):
            index = leg * TWEEN_STEPS + step
            if step == TWEEN_STEPS:
                if index == TWEEN_STEPS:
                    save_pose(f"lift-{index}", second)
                continue  # The last endpoint is already embedded as wings-3.
            blended = tween(first, second, anchors[:, leg], anchors[:, leg + 1], step / TWEEN_STEPS)
            save_pose(f"lift-{index}", keep_lower_body(blended))


if __name__ == "__main__":
    build()
