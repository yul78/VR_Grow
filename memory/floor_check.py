"""Compare two --floor CPU projections in ground coordinates, not headset frames."""
import argparse
from pathlib import Path

import cv2
import numpy as np


def assess(folder, label, xmin, xmax, distant=False):
    depths = 1/np.linspace(1/25,1/4.7,860) if distant else np.linspace(4.2,1.48,860)
    x,z = np.meshgrid(np.linspace(xmin,xmax,560),depths)
    pitch = np.radians(12 if distant else 41)
    focal = 950 if distant else 760
    angle = 5 if distant else 12
    prefix = 'lane' if distant else 'floor'

    def view(name,eye,forward,yaw):
        im = cv2.imread(str(folder/(prefix+name+'.ppm')),cv2.IMREAD_GRAYSCALE)
        if im is None or im.shape != (1008,1152):
            raise ValueError('Expected CorridorProof --floor output')
        yaw = np.radians(yaw)
        right = (x-eye)*np.cos(yaw)-(z-forward)*np.sin(yaw)
        ahead = (x-eye)*np.sin(yaw)+(z-forward)*np.cos(yaw)
        depth = ahead*np.cos(pitch)+1.55*np.sin(pitch)
        u = 575.5+focal*right/depth
        v = 503.5+focal*(1.55*np.cos(pitch)-ahead*np.sin(pitch))/depth
        gray = cv2.remap(im,u.astype('f'),v.astype('f'),cv2.INTER_LINEAR)
        return gray.astype('f'),(u>1)&(v>1)&(u<1150)&(v<1006)

    a,ma = view('A',-.12,.6,-angle)
    b,mb = view('B',.12,.78,angle)
    diff = np.abs(a-b)[ma&mb]
    print(f'{folder.name} {label} samples={diff.size} mean={diff.mean():.3f} '
          f'p99={np.percentile(diff,99):.1f} above8={(diff>8).mean():.3%}')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('folders',nargs='+',type=Path)
    for folder in parser.parse_args().folders:
        assess(folder,'center',-.64,.64)
        assess(folder,'right',1.12,1.39)
        assess(folder,'left',-1.59,-1.32)
        assess(folder,'far-center',-.64,.64,True)
        assess(folder,'far-right',1.12,1.39,True)
        assess(folder,'far-left',-1.59,-1.32,True)
