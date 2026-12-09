"""Prepare an arc from the halfway lift to the matched overhead pose."""

import numpy as np

from PrepareHeadTurn import load_pose, save_pose
from PrepareTakeoff import SOURCE, WIDTH, HEIGHT, ease, load_native, sample, tween


def aligned(path, source_x_shift=0, source_y_shift=0):
    sprite = load_native(path)
    y, x = np.meshgrid(
        132 + (np.arange(HEIGHT) + 0.5) * 1361 / HEIGHT - 0.5,
        4 + (np.arange(WIDTH) + 0.5) * 929 / WIDTH - 0.5,
        indexing="ij",
    )
    return sample(sprite, x + source_x_shift, y + source_y_shift)


def build():
    standing = load_pose('standing')
    lower = (1 - ease((np.arange(HEIGHT) - 365) / 45))[:, None, None]

    def hold_legs(pose):
        return standing + (pose - standing) * lower

    poses = [load_pose('lift-6'), hold_legs(aligned(SOURCE / 'board-mid.png')),
             hold_legs(aligned(SOURCE / 'board-raised.png', -26, 141))]
    anchors = np.asarray([
        ((186,53),(186,60),(186,59)), ((70,87),(70,91),(69,91)), ((298,85),(299,87),(302,93)),
        ((150,174),(152,199),(150,194)), ((223,174),(226,194),(224,191)),
        ((187,199),(188,231),(186,221)), ((188,243),(187,252),(186,248)),
        ((148,298),(145,280),(144,258)), ((119,338),(96,291),(75,223)),
        ((103,302),(71,227),(57,128)), ((78,284),(53,207),(50,58)),
        ((225,297),(229,279),(228,258)), ((253,339),(277,291),(298,222)),
        ((268,301),(301,227),(315,125)), ((293,284),(323,207),(315,58)),
        ((26,324),(19,328),(21,329)), ((346,324),(352,326),(350,329)),
        ((189,333),(188,333),(187,334)), ((151,354),(152,353),(151,352)), ((224,354),(223,353),(221,352)),
    ], dtype=np.float64)
    border = [(x, y) for x in (0, WIDTH-1) for y in (0, 85, 181, 307, 421, HEIGHT-1)]
    border += [(x, y) for x in (91,185,277) for y in (0, 412, HEIGHT-1)]
    anchors = np.concatenate([anchors, np.repeat(np.array(border)[:, None, :], 3, axis=1)])
    for section in range(2):
        for step in range(1,5):
            fraction = step / 4
            sprite = poses[section+1] if step == 4 else tween(poses[section], poses[section+1],
                anchors[:, section], anchors[:, section+1], fraction)
            save_pose(f'board-{section*4+step}', hold_legs(sprite))


if __name__ == '__main__':
    build()
