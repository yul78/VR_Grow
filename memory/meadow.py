"""Local calibration for the second shortlist frame. Run from the PCVR root."""
import argparse
import hashlib
import json
from pathlib import Path

import cv2
import numpy as np

from corridor import HEIGHT, PLAYER_SCALE, axis, encode, infer, sample, smooth

W, H, F = 1706, 1280, 1310.
# Estimate roll from the long roof and pitch from pedestrian eye level.
C = 1 / np.hypot(1, 72/F)
S = C * 72/F
R = 1 / np.hypot(1, .024)


def rays(x, y):
    a, b = (x-853)/F, (y-640)/F
    u, v = R*(a+.024*b), R*(b-.024*a)
    return u, S+C*v, C-S*v


# Image silhouettes and ground contacts. Anchor whole figures at their shoes.
OBJECTS = [
    (326, 717, [317,585,315,572,321,565,333,565,336,573,332,586,345,590,350,608,
                347,639,340,644,335,695,344,713,341,718,319,714,306,640,301,634,303,593]),
    (397, 710, [389,606,385,594,391,590,400,591,406,606,413,618,416,650,411,654,
                411,697,416,711,403,710,396,658,392,707,379,706,382,653,378,650,380,612]),
    (532, 681, [472,661,482,603,558,607,574,641,567,657,570,680,553,683,545,674,479,667]),
    (1050, 681, [1013,672,1018,644,1051,650,1058,641,1057,629,1066,630,1077,655,
                 1086,666,1080,683,1068,683,1062,677,1022,677]),
    (784, 660, [766,660,766,624,773,608,780,617,783,636,788,610,796,610,805,630,797,658]),
    (239, 659, [212,658,217,640,230,644,248,627,264,640,265,659]),
    (1229, 665, [1175,551,1195,517,1232,528,1263,508,1292,548,1255,666,1204,666]),
    (1360, 665, [1318,557,1350,509,1398,511,1424,559,1366,667,1351,665]),
    (24, 684, [0,521,33,535,56,650,23,686,0,688]),
]


def build(im, depth):
    ids = np.zeros((H,W), np.uint8)
    for i, (_, _, polygon) in enumerate(OBJECTS, 1):
        cv2.fillPoly(ids, [np.array(polygon, np.int32).reshape(-1,2)], i)
    # Fill along scanlines so the path continues behind both walkers.
    mask = cv2.dilate(ids, np.ones((7,7),np.uint8)) > 0
    clean = im.copy()
    for row in np.flatnonzero(mask.any(1)):
        for channel in clean[row].T:
            channel[mask[row]] = np.interp(np.flatnonzero(mask[row]),
                np.flatnonzero(~mask[row]), channel[~mask[row]])
    # Below the distant tree line only the fixed mesh and cutouts are visible.
    # Avoid copying distant facades into the ground revealed by head motion.
    ground = clean.copy()
    for x in range(W):
        top = round(602+.024*(x-853))
        ground[:top,x] = clean[top,x]

    layers = []
    def add(x,y,z,bgr,sx,sy,opacity,protect,turn=None):
        u,v,w = rays(x,y)
        pos = np.stack((u*z/w,-v*z/w,z),axis=-1)
        scale = np.stack((sx,sy,.32*np.minimum(sx,sy)),axis=-1)*(.86*z/w/F/PLAYER_SCALE)[:,None]
        if turn is not None:
            # Spread only the extrapolated strips around the observer.
            sn,cs = np.sin(turn),np.cos(turn)
            pos[:,0],pos[:,2] = cs*pos[:,0]+sn*z,cs*z-sn*pos[:,0]
            # Angular spacing grows faster than the tangent-plane sample pitch.
            side = turn != 0
            scale[side,0] *= 2.2
            scale[side,2] = scale[side,0]
        layers.append((pos,bgr,opacity,scale,np.zeros_like(pos),protect))

    # Independent horizontal/vertical spacing keeps the peripheral fill cheap.
    xs, ys = axis(W,2.25,1050,1050), axis(655,2.25,940,0)
    x,y = np.meshgrid(xs,ys)
    use = y < 607+.024*(x-853)
    sx,sy = np.meshgrid(np.gradient(xs),np.gradient(ys))
    x,y,sx,sy = (a[use] for a in (x,y,sx,sy))
    # OpenCV remap requires both map dimensions below 32767.
    outside = np.maximum.reduce([-x,x-W+1,np.zeros_like(x)])
    # Reflect only the outer trees and a shallow sky band, never the tower.
    mx = x - np.sign(x-853)*(outside+155*np.abs(np.sin(outside/155)))
    row = y+.024*(mx-x)
    my = np.where(row<0,110*np.abs(np.sin(row/110)),row)
    def lookup(image):
        return np.concatenate([sample(image,a[:,None],b[:,None])[:,0]
                               for a,b in zip(np.array_split(mx,32),np.array_split(my,32))])
    d = lookup(cv2.GaussianBlur(depth,(0,0),2))
    z = np.clip(1/(1/73 + .205*d), 29, 73)
    u,v,w = rays(x,y)
    z = np.minimum(z, 92*w/np.sqrt(u*u+v*v+w*w))
    z = np.minimum(z, HEIGHT*w/np.maximum(v,.001)-.06)
    fade = smooth((1050-outside)/225)*smooth(1+np.minimum(y,0)/940)
    color = lookup(clean).astype('f')
    blend = smooth(-y/260)[:,None]
    color = color*(1-blend)+blend*np.median(clean[:45],axis=(0,1))
    add(x,y,z,color,sx,sy,fade,(d>.015)&(y<575)&(outside==0),
        np.sign(x-853)*outside*.00063)
    for i,(cx,cy,_) in enumerate(OBJECTS,1):
        y,x = np.where(ids==i)
        _,v,w = rays(cx,cy)
        z = np.full(len(x),HEIGHT*w/v-.035)
        ones = np.ones_like(z)
        add(x,y,z,im[y,x],ones,ones,ones,ones*(i<=6))
    fields = [np.concatenate(group) for group in zip(*layers)]
    print('points',len(fields[0]),'nearest distance',np.linalg.norm(fields[0],axis=1).min())
    return ground, encode(*fields,[W,H])


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('output',type=Path)
    parser.add_argument('--depth',type=Path)
    args = parser.parse_args()
    base = Path('Converted')
    photo = base/(base/'shortlist-vr.txt').read_text(encoding='utf-8-sig').splitlines()[1]
    im = cv2.imdecode(np.fromfile(photo,np.uint8),1)
    if im.shape != (H,W,3):
        raise ValueError('Expected shortlist landscape')
    args.output.mkdir()
    d = np.load(args.depth) if args.depth else infer(base/'DepthTest/depth.onnx',im,landscape=True)
    if d.shape != (H,W) or not np.isfinite(d).all():
        raise ValueError('Invalid depth')
    np.save(args.output/'depth.npy',d)
    ground,(scene,flags,meta) = build(im,d)
    print('protected',sum(flags))
    png = cv2.imencode('.png',ground)[1].tobytes()
    (args.output/'ground.png').write_bytes(png)
    ground[:,:,::-1].tofile(args.output/'ground.rgb')
    (args.output/'ground.sha256').write_text(hashlib.sha256(png).hexdigest(),encoding='ascii')
    (args.output/'scene.protect').write_bytes(flags)
    (args.output/'scene.json').write_text(json.dumps(meta),encoding='utf8')
    (args.output/'scene.spz').write_bytes(scene)


if __name__ == '__main__':
    main()
