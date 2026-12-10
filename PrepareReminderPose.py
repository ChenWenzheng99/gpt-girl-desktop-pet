"""Align the pointing pose and render its transition from standing."""

import numpy as np

from PrepareHeadTurn import load_pose, save_pose
from PrepareTakeoff import HEIGHT, SOURCE, WIDTH, ease, load_native, sample, tween


def align(name):
    native = load_native(SOURCE / name)
    y, x = np.indices((HEIGHT, WIDTH), dtype=np.float32)
    return sample(native, (x - 2 + 0.5) / 0.354 - 0.5, (y - 4 + 0.5) / 0.354 - 0.5)


def build():
    standing = load_pose("standing")
    lifting = align("reminder-lifting.png")
    pointed = align("reminder-pointing.png")
    upper = (1 - ease((np.arange(HEIGHT) - 365) / 38))[:, None, None]

    def keep_feet(pose):
        return standing + (pose - standing) * upper

    anchors = np.array([
        # Hair, cheeks, eyes and the smiling mouth.
        ((183, 61), (183, 64), (183, 64)), ((85, 49), (86, 52), (86, 52)),
        ((305, 44), (304, 47), (304, 47)), ((150, 216), (150, 215), (150, 215)),
        ((228, 214), (224, 211), (224, 211)), ((187, 242), (188, 242), (188, 240)),
        ((186, 260), (187, 258), (187, 258)), ((277, 162), (276, 161), (276, 161)),
        ((43, 215), (43, 214), (43, 214)), ((335, 211), (338, 211), (338, 211)),
        # Clock hand, pointing hand and their sleeves.
        ((148, 302), (147, 305), (146, 300)), ((123, 338), (136, 344), (115, 323)),
        ((112, 356), (125, 339), (100, 314)), ((100, 371), (104, 331), (79, 302)),
        ((227, 302), (223, 298), (220, 298)), ((246, 337), (217, 342), (212, 330)),
        ((260, 356), (194, 317), (162, 291)), ((272, 373), (154, 292), (126, 268)),
        # Wings, waist and lower outline provide fixed boundaries around the gesture.
        ((21, 329), (21, 333), (21, 333)), ((351, 330), (352, 334), (352, 334)),
        ((152, 356), (155, 357), (154, 350)), ((222, 354), (218, 358), (218, 357)),
        ((192, 341), (188, 343), (188, 343)), ((80, 386), (80, 386), (80, 386)),
        ((298, 390), (298, 390), (298, 390)), ((107, 424), (107, 424), (107, 424)),
        ((255, 424), (255, 424), (255, 424)),
    ], dtype=np.float64)
    borders = [(x, y) for x in (0, WIDTH - 1) for y in (0, 80, 170, 270, 380, HEIGHT - 1)]
    borders += [(x, y) for x in (92, 186, 278) for y in (0, 413, HEIGHT - 1)]
    fixed = np.repeat(np.array(borders)[:, None, :], 3, axis=1)
    anchors = np.concatenate([anchors, fixed])
    for frame in range(1, 3):
        pose = tween(standing, lifting, anchors[:, 0], anchors[:, 1], frame / 3)
        save_pose(f"reminder-{frame}", keep_feet(pose))
    save_pose("reminder-3", keep_feet(lifting))

    # Preserve the shape of the clock as it moves from the torso to the shoulder.
    clock = np.array([
        ((109, 242), (88, 213)), ((109, 296), (88, 267)),
        ((77, 296), (55, 267)), ((141, 296), (119, 267)),
        ((89, 269), (67, 240)), ((128, 269), (107, 240)), ((109, 325), (88, 297)),
    ], dtype=np.float64)
    raise_points = np.concatenate([anchors[:, 1:], clock])
    for frame in range(4, 7):
        pose = tween(lifting, pointed, raise_points[:, 0], raise_points[:, 1], (frame - 3) / 4)
        save_pose(f"reminder-{frame}", keep_feet(pose))
    save_pose("reminder-7", keep_feet(pointed))


if __name__ == "__main__":
    build()
